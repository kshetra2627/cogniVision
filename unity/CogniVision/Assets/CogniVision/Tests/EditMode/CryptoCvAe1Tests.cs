using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Security;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// SPEC.md Step 1 check (c): verify CryptoCvAe1.cs reproduces and rejects every vector
    /// in testdata/crypto_vectors.json, generated independently with OpenSSL (see
    /// testdata/crypto_vectors_README.md). Mirrors analysis/tests/test_crypto_cv_ae1.py.
    /// </summary>
    public class CryptoCvAe1Tests
    {
        [Serializable]
        private class KeyDerivation
        {
            public string type;
            public string password;
            public string salt_hex;
            public int iterations;
            public string mk_hex;
        }

        [Serializable]
        private class PositiveVector
        {
            public string name;
            public string magic;
            public KeyDerivation key_derivation;
            public string ke_hex;
            public string km_hex;
            public string iv_hex;
            public string plaintext_hex;
            public string expected_blob_hex;
        }

        [Serializable]
        private class NegativeVector
        {
            public string name;
            public string reason;
            public string magic;
            public string ke_hex;
            public string km_hex;
            public string blob_hex;
        }

        [Serializable]
        private class CryptoVectorsFile
        {
            public string generated_with;
            public PositiveVector[] positive_vectors;
            public NegativeVector[] negative_vectors;
        }

        private static CryptoVectorsFile _vectors;

        private static CryptoVectorsFile LoadVectors()
        {
            if (_vectors != null) return _vectors;
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "crypto_vectors.json"));
            var json = File.ReadAllText(path);
            _vectors = JsonUtility.FromJson<CryptoVectorsFile>(json);
            return _vectors;
        }

        private static byte[] HexToBytes(string hex) =>
            Enumerable.Range(0, hex.Length / 2)
                .Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16))
                .ToArray();

        private static byte[] MagicFor(string name) => name switch
        {
            "wrapped_key" => CryptoCvAe1.MagicWrappedKey,
            "export" => CryptoCvAe1.MagicExport,
            "emergency" => CryptoCvAe1.MagicEmergency,
            _ => throw new ArgumentException(name),
        };

        [Test]
        public void PositiveVectors_DecryptToExpectedPlaintext(
            [ValueSource(nameof(PositiveVectorNames))] string name)
        {
            var v = LoadVectors().positive_vectors.First(p => p.name == name);
            var plaintext = CryptoCvAe1.Decrypt(HexToBytes(v.expected_blob_hex), MagicFor(v.magic), HexToBytes(v.ke_hex), HexToBytes(v.km_hex));
            Assert.That(plaintext, Is.EqualTo(HexToBytes(v.plaintext_hex)));
        }

        [Test]
        public void PositiveVectors_KeyDerivationMatchesOpenSsl(
            [ValueSource(nameof(PositiveVectorNames))] string name)
        {
            var v = LoadVectors().positive_vectors.First(p => p.name == name);
            byte[] ke, km;
            if (v.key_derivation.type == "password")
            {
                (ke, km) = CryptoCvAe1.DeriveKeysFromPassword(v.key_derivation.password, HexToBytes(v.key_derivation.salt_hex), v.key_derivation.iterations);
            }
            else
            {
                (ke, km) = CryptoCvAe1.DeriveKeysFromMk(HexToBytes(v.key_derivation.mk_hex));
            }
            Assert.That(BitConverter.ToString(ke).Replace("-", "").ToLowerInvariant(), Is.EqualTo(v.ke_hex));
            Assert.That(BitConverter.ToString(km).Replace("-", "").ToLowerInvariant(), Is.EqualTo(v.km_hex));
        }

        [Test]
        public void PositiveVectors_OwnEncryptReproducesOpenSslBlobWithSameIv(
            [ValueSource(nameof(PositiveVectorNames))] string name)
        {
            var v = LoadVectors().positive_vectors.First(p => p.name == name);
            var salt = v.key_derivation.type == "password" ? HexToBytes(v.key_derivation.salt_hex) : Array.Empty<byte>();
            var iterations = v.key_derivation.type == "password" ? v.key_derivation.iterations : 0;

            var blob = CryptoCvAe1.Encrypt(
                MagicFor(v.magic), HexToBytes(v.ke_hex), HexToBytes(v.km_hex),
                salt, iterations, HexToBytes(v.plaintext_hex), HexToBytes(v.iv_hex));

            Assert.That(BitConverter.ToString(blob).Replace("-", "").ToLowerInvariant(), Is.EqualTo(v.expected_blob_hex));
        }

        [Test]
        public void NegativeVectors_AreRejected(
            [ValueSource(nameof(NegativeVectorNames))] string name)
        {
            var v = LoadVectors().negative_vectors.First(n => n.name == name);
            var ex = Assert.Throws<CryptoCvAe1.CvAe1Exception>(() =>
                CryptoCvAe1.Decrypt(HexToBytes(v.blob_hex), MagicFor(v.magic), HexToBytes(v.ke_hex), HexToBytes(v.km_hex)));
            Assert.That(ex.Message, Is.EqualTo(CryptoCvAe1.GenericError));
        }

        [Test]
        public void WrongMagicForDifferentExpectedMagic_Rejected()
        {
            var v = LoadVectors().positive_vectors.First(p => p.magic == "wrapped_key");
            Assert.Throws<CryptoCvAe1.CvAe1Exception>(() =>
                CryptoCvAe1.Decrypt(HexToBytes(v.expected_blob_hex), CryptoCvAe1.MagicExport, HexToBytes(v.ke_hex), HexToBytes(v.km_hex)));
        }

        private static string[] PositiveVectorNames() => LoadVectors().positive_vectors.Select(v => v.name).ToArray();
        private static string[] NegativeVectorNames() => LoadVectors().negative_vectors.Select(v => v.name).ToArray();
    }
}
