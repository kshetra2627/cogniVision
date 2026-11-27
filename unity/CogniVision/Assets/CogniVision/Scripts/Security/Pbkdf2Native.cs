using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace CogniVision.Security
{
    /// <summary>SPEC.md section 17.3 key derivation, implemented via Windows CNG
    /// (BCryptDeriveKeyPBKDF2 in bcrypt.dll) rather than .NET's Rfc2898DeriveBytes.
    /// Measured: one 600,000-iteration PBKDF2-HMAC-SHA256 derivation took 11.3 seconds under
    /// Unity's Mono runtime with Rfc2898DeriveBytes (managed HMAC loop) -- far past the
    /// requirement that a login or setup never makes the clinician wait seconds, and the
    /// direct cause of CryptoCvAe1Tests/SecurityTests occasionally exceeding NUnit's 180s
    /// default timeout under load. The iteration count is unchanged (SPEC forbids lowering
    /// it); only the derivation engine changed, verified byte-for-byte against the same
    /// OpenSSL-generated testdata/crypto_vectors.json this project already uses as its
    /// independent reference (see DECISIONS.md). Windows-only, matching DpapiProtector.cs's
    /// existing P/Invoke pattern and this app's Windows-laptop-only scope (SPEC 2.1).</summary>
    public static class Pbkdf2Native
    {
        private const string Sha256AlgorithmId = "SHA256";
        private const uint BcryptAlgHandleHmacFlag = 0x00000008;
        private const int StatusSuccess = 0;

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(
            out IntPtr phAlgorithm, string pszAlgId, string pszImplementation, uint dwFlags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptCloseAlgorithmProvider(IntPtr hAlgorithm, uint dwFlags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptDeriveKeyPBKDF2(
            IntPtr hPrf, byte[] pbPassword, int cbPassword, byte[] pbSalt, int cbSalt,
            ulong iterationCount, byte[] pbDerivedKey, int cbDerivedKey, uint dwFlags);

        /// <summary>Derives dkLen bytes via PBKDF2-HMAC-SHA256(passwordBytes, salt,
        /// iterations). passwordBytes must already be the UTF-8 bytes of the
        /// Unicode-NFC-normalized password (SPEC 17.3); this method does no normalization
        /// of its own, matching CryptoCvAe1's existing contract.</summary>
        public static byte[] DeriveBytes(byte[] passwordBytes, byte[] salt, int iterations, int dkLen)
        {
            IntPtr algHandle = IntPtr.Zero;
            try
            {
                int status = BCryptOpenAlgorithmProvider(out algHandle, Sha256AlgorithmId, null, BcryptAlgHandleHmacFlag);
                if (status != StatusSuccess)
                {
                    throw new CryptographicException($"BCryptOpenAlgorithmProvider failed (status 0x{status:X8})");
                }

                var derived = new byte[dkLen];
                status = BCryptDeriveKeyPBKDF2(
                    algHandle, passwordBytes, passwordBytes.Length, salt, salt.Length,
                    (ulong)iterations, derived, dkLen, 0);
                if (status != StatusSuccess)
                {
                    throw new CryptographicException($"BCryptDeriveKeyPBKDF2 failed (status 0x{status:X8})");
                }

                return derived;
            }
            finally
            {
                if (algHandle != IntPtr.Zero)
                {
                    BCryptCloseAlgorithmProvider(algHandle, 0);
                }
            }
        }
    }
}
