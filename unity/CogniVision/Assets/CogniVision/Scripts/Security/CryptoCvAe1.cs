using System;
using System.Security.Cryptography;
using System.Text;

namespace CogniVision.Security
{
    /// <summary>
    /// CV-AE1 authenticated encryption, per SPEC.md section 17.3 -- exact, no improvisation.
    /// Implemented independently of the Python version (analysis/cv_analysis/crypto_cv_ae1.py);
    /// both are tested against the same testdata/crypto_vectors.json, generated independently
    /// with OpenSSL (testdata/generate_crypto_vectors.py), so agreement cannot hide a shared bug.
    /// </summary>
    public static class CryptoCvAe1
    {
        public static readonly byte[] MagicWrappedKey = Encoding.ASCII.GetBytes("CVK1");
        public static readonly byte[] MagicExport = Encoding.ASCII.GetBytes("CVX1");
        public static readonly byte[] MagicEmergency = Encoding.ASCII.GetBytes("CVD1");

        public const string GenericError = "wrong password or damaged file";

        public class CvAe1Exception : Exception
        {
            public CvAe1Exception() : base(GenericError) { }
        }

        private static int MaxSizeFor(byte[] magic)
        {
            if (SequenceEqual(magic, MagicWrappedKey)) return SecurityConstants.MaxWrappedKeyBytes;
            if (SequenceEqual(magic, MagicExport)) return SecurityConstants.MaxExportBytes;
            if (SequenceEqual(magic, MagicEmergency)) return SecurityConstants.MaxEmergencyFileBytes;
            return -1;
        }

        private static int ExpectedSaltLenFor(byte[] magic)
        {
            if (SequenceEqual(magic, MagicEmergency)) return 0;
            return SecurityConstants.SaltBytes;
        }

        public static (byte[] ke, byte[] km) DeriveKeysFromPassword(string password, byte[] salt, int iterations)
        {
            var normalized = password.Normalize(NormalizationForm.FormC);
            var passwordBytes = Encoding.UTF8.GetBytes(normalized);
            // Windows CNG (bcrypt.dll), not Rfc2898DeriveBytes: measured 11.3s per derivation
            // under Unity's Mono runtime at this iteration count -- see Pbkdf2Native.cs and
            // DECISIONS.md. Same iteration count, byte-for-byte verified against the same
            // OpenSSL-generated test vectors.
            var dk = Pbkdf2Native.DeriveBytes(passwordBytes, salt, iterations, SecurityConstants.MasterKeyBytes * 2);
            var ke = new byte[SecurityConstants.MasterKeyBytes];
            var km = new byte[SecurityConstants.MasterKeyBytes];
            Array.Copy(dk, 0, ke, 0, SecurityConstants.MasterKeyBytes);
            Array.Copy(dk, SecurityConstants.MasterKeyBytes, km, 0, SecurityConstants.MasterKeyBytes);
            return (ke, km);
        }

        public static (byte[] ke, byte[] km) DeriveKeysFromMk(byte[] mk)
        {
            using var hmacEnc = new HMACSHA256(mk);
            using var hmacMac = new HMACSHA256(mk);
            var ke = hmacEnc.ComputeHash(Encoding.ASCII.GetBytes("cv-dump-enc"));
            var km = hmacMac.ComputeHash(Encoding.ASCII.GetBytes("cv-dump-mac"));
            return (ke, km);
        }

        private static byte[] BuildHeader(byte[] magic, byte[] salt, int iterations)
        {
            var magicLen = SecurityConstants.Cvae1MagicBytes;
            var iterFieldLen = SecurityConstants.Cvae1IterationFieldBytes;
            var header = new byte[magicLen + 2 + salt.Length + iterFieldLen];
            Array.Copy(magic, 0, header, 0, magicLen);
            header[magicLen] = SecurityConstants.Cvae1VersionByte;
            header[magicLen + 1] = (byte)salt.Length;
            Array.Copy(salt, 0, header, magicLen + 2, salt.Length);
            var iterBytes = BitConverter.GetBytes((uint)iterations);
            if (BitConverter.IsLittleEndian) Array.Reverse(iterBytes);
            Array.Copy(iterBytes, 0, header, magicLen + 2 + salt.Length, iterFieldLen);
            return header;
        }

        public static byte[] Encrypt(byte[] magic, byte[] ke, byte[] km, byte[] salt, int iterations, byte[] plaintext, byte[] iv = null)
        {
            if (iv == null)
            {
                iv = new byte[SecurityConstants.Cvae1IvBytes];
                using var rng = RandomNumberGenerator.Create();
                rng.GetBytes(iv);
            }
            if (iv.Length != SecurityConstants.Cvae1IvBytes) throw new ArgumentException("iv must be Cvae1IvBytes long");
            if (ke.Length != SecurityConstants.MasterKeyBytes || km.Length != SecurityConstants.MasterKeyBytes)
                throw new ArgumentException("ke/km must be MasterKeyBytes long");

            var header = BuildHeader(magic, salt, iterations);

            byte[] ciphertext;
            using (var aes = Aes.Create())
            {
                aes.Key = ke;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var encryptor = aes.CreateEncryptor();
                ciphertext = encryptor.TransformFinalBlock(plaintext, 0, plaintext.Length);
            }

            byte[] macInput = Concat(header, iv, ciphertext);
            using var hmac = new HMACSHA256(km);
            var tag = hmac.ComputeHash(macInput);

            return Concat(header, iv, ciphertext, tag);
        }

        private struct ParsedHeader
        {
            public byte[] HeaderBytes;
            public byte[] Salt;
            public int Iterations;
        }

        private static ParsedHeader ParseAndValidateHeader(byte[] blob, byte[] expectedMagic)
        {
            var magicLen = SecurityConstants.Cvae1MagicBytes;
            var ivLen = SecurityConstants.Cvae1IvBytes;
            var tagLen = SecurityConstants.Cvae1TagBytes;
            var fixedHeaderLen = magicLen + 2; // magic + version byte + salt-length byte

            if (blob.Length < fixedHeaderLen) throw new CvAe1Exception();

            var magic = new byte[magicLen];
            Array.Copy(blob, 0, magic, 0, magicLen);
            if (!SequenceEqual(magic, expectedMagic)) throw new CvAe1Exception();

            var maxSize = MaxSizeFor(magic);
            if (maxSize < 0 || blob.Length > maxSize) throw new CvAe1Exception();

            var version = blob[magicLen];
            if (version != SecurityConstants.Cvae1VersionByte) throw new CvAe1Exception();

            var saltLen = blob[magicLen + 1];
            var expectedSaltLen = ExpectedSaltLenFor(magic);
            if (saltLen != expectedSaltLen) throw new CvAe1Exception();

            var iterFieldLen = SecurityConstants.Cvae1IterationFieldBytes;
            var headerLen = fixedHeaderLen + saltLen + iterFieldLen;
            if (blob.Length < headerLen) throw new CvAe1Exception();

            var salt = new byte[saltLen];
            Array.Copy(blob, fixedHeaderLen, salt, 0, saltLen);

            var iterBytes = new byte[iterFieldLen];
            Array.Copy(blob, fixedHeaderLen + saltLen, iterBytes, 0, iterFieldLen);
            if (BitConverter.IsLittleEndian) Array.Reverse(iterBytes);
            var iterations = (int)BitConverter.ToUInt32(iterBytes, 0);

            bool isEmergency = SequenceEqual(magic, MagicEmergency);
            if (isEmergency)
            {
                if (iterations != 0) throw new CvAe1Exception();
            }
            else
            {
                bool accepted = false;
                foreach (var a in SecurityConstants.AcceptedPbkdf2Iterations) if (a == iterations) accepted = true;
                if (!accepted) throw new CvAe1Exception();
            }

            var remainderLen = blob.Length - headerLen;
            if (remainderLen < ivLen + tagLen) throw new CvAe1Exception();

            var ciphertextLen = remainderLen - ivLen - tagLen;
            if (ciphertextLen < ivLen || ciphertextLen % ivLen != 0) throw new CvAe1Exception();

            var expectedTotal = headerLen + ivLen + ciphertextLen + tagLen;
            if (expectedTotal != blob.Length) throw new CvAe1Exception();

            var headerBytes = new byte[headerLen];
            Array.Copy(blob, 0, headerBytes, 0, headerLen);

            return new ParsedHeader { HeaderBytes = headerBytes, Salt = salt, Iterations = iterations };
        }

        /// <summary>Convenience wrapper for wrapping the master key with a password-derived
        /// key (SPEC 17.3 keystore: "wrapped_mk (a CVK1 blob using that account's
        /// password)"). Generates a fresh random salt.</summary>
        public static byte[] WrapMkWithPassword(byte[] mk, string password, int iterations)
        {
            var salt = new byte[SecurityConstants.SaltBytes];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }
            var (ke, km) = DeriveKeysFromPassword(password, salt, iterations);
            try
            {
                return Encrypt(MagicWrappedKey, ke, km, salt, iterations, mk);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ke);
                CryptographicOperations.ZeroMemory(km);
            }
        }

        /// <summary>Convenience unwrap: reads the salt/iterations from the blob's own header,
        /// derives keys from the given password, and decrypts. Throws CvAe1Exception (the
        /// one generic error) on any failure, including a wrong password.</summary>
        public static byte[] UnwrapMkWithPassword(byte[] blob, string password)
        {
            var parsed = ParseAndValidateHeader(blob, MagicWrappedKey);
            var (ke, km) = DeriveKeysFromPassword(password, parsed.Salt, parsed.Iterations);
            try
            {
                return Decrypt(blob, MagicWrappedKey, ke, km);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(ke);
                CryptographicOperations.ZeroMemory(km);
            }
        }

        public static byte[] Decrypt(byte[] blob, byte[] expectedMagic, byte[] ke, byte[] km)
        {
            var ivLen = SecurityConstants.Cvae1IvBytes;
            var tagLen = SecurityConstants.Cvae1TagBytes;
            try
            {
                var parsed = ParseAndValidateHeader(blob, expectedMagic);
                var headerLen = parsed.HeaderBytes.Length;

                var iv = new byte[ivLen];
                Array.Copy(blob, headerLen, iv, 0, ivLen);

                var ciphertextLen = blob.Length - headerLen - ivLen - tagLen;
                var ciphertext = new byte[ciphertextLen];
                Array.Copy(blob, headerLen + ivLen, ciphertext, 0, ciphertextLen);

                var tag = new byte[tagLen];
                Array.Copy(blob, blob.Length - tagLen, tag, 0, tagLen);

                using var hmac = new HMACSHA256(km);
                var expectedTag = hmac.ComputeHash(Concat(parsed.HeaderBytes, iv, ciphertext));

                if (!CryptographicOperations.FixedTimeEquals(tag, expectedTag))
                {
                    throw new CvAe1Exception();
                }

                using var aes = Aes.Create();
                aes.Key = ke;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using var decryptor = aes.CreateDecryptor();
                return decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
            }
            catch (CvAe1Exception)
            {
                throw;
            }
            catch
            {
                throw new CvAe1Exception();
            }
        }

        private static bool SequenceEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static byte[] Concat(params byte[][] parts)
        {
            int total = 0;
            foreach (var p in parts) total += p.Length;
            var result = new byte[total];
            int offset = 0;
            foreach (var p in parts)
            {
                Array.Copy(p, 0, result, offset, p.Length);
                offset += p.Length;
            }
            return result;
        }
    }
}
