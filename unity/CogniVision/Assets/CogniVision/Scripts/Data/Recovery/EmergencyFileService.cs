using System.IO;
using System.Text;
using CogniVision.Security;

namespace CogniVision.Data.Recovery
{
    /// <summary>SPEC.md section 16.4 emergency files: "the queued records are written as an
    /// encrypted .cvd file (section 17.3 format, keys derived from the master key)". Content
    /// is a JSON array of queued-record payloads (caller's serialization); this class only
    /// handles the CV-AE1 envelope, not what is inside it.</summary>
    public static class EmergencyFileService
    {
        private static readonly byte[] EmptySalt = new byte[0];
        private const int EmergencyIterations = 0; // SPEC 17.3: "0 when keys are not password-derived"

        public static byte[] Encrypt(byte[] masterKey, string jsonPayload)
        {
            var (ke, km) = CryptoCvAe1.DeriveKeysFromMk(masterKey);
            try
            {
                return CryptoCvAe1.Encrypt(CryptoCvAe1.MagicEmergency, ke, km, EmptySalt, EmergencyIterations, Encoding.UTF8.GetBytes(jsonPayload));
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(ke);
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(km);
            }
        }

        public static string Decrypt(byte[] masterKey, byte[] blob)
        {
            var (ke, km) = CryptoCvAe1.DeriveKeysFromMk(masterKey);
            try
            {
                var plaintext = CryptoCvAe1.Decrypt(blob, CryptoCvAe1.MagicEmergency, ke, km);
                return Encoding.UTF8.GetString(plaintext);
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(ke);
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(km);
            }
        }

        public static void WriteToFile(byte[] masterKey, string jsonPayload, string filePath)
        {
            var blob = Encrypt(masterKey, jsonPayload);
            File.WriteAllBytes(filePath, blob);
        }

        public static string ReadFromFile(byte[] masterKey, string filePath)
        {
            var blob = File.ReadAllBytes(filePath);
            return Decrypt(masterKey, blob);
        }
    }
}
