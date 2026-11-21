using System.Security.Cryptography;
using System.Text;
using CogniVision.Core.Constants;

namespace CogniVision.Core.Random
{
    /// <summary>
    /// SPEC.md section 3.4: scene_seed = first 8 bytes of SHA-256 of the UTF-8 string
    /// "&lt;random_seed&gt;|scene|&lt;galaxy_id&gt;" (decimal random_seed, no spaces), read as
    /// an unsigned big-endian 64-bit integer, masked with 0x7FFFFFFFFFFFFFFF so it fits a
    /// signed 64-bit database integer. Mirrored exactly in
    /// analysis/cv_analysis/scene_seed.py (SPEC 23.5: C# and Python must give identical
    /// values).
    /// </summary>
    public static class SceneSeed
    {
        public static long Derive(uint randomSeed, string galaxyId)
        {
            string input = $"{randomSeed}|scene|{galaxyId}";
            byte[] hash;
            using (var sha = SHA256.Create())
            {
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
            }

            ulong value = 0;
            for (int i = 0; i < UnitConstants.Sha256PrefixBytesForSceneSeed; i++)
            {
                value = (value << UnitConstants.BitsPerByte) | hash[i];
            }
            value &= 0x7FFFFFFFFFFFFFFF;
            return (long)value;
        }
    }
}
