using System;
using System.Security.Cryptography;
using System.Text;

namespace CogniVision.Security
{
    /// <summary>
    /// SPEC.md section 17.3: recovery key shown as 6 groups of 5 characters separated by
    /// hyphens, base32 with no ambiguous characters. Normalization (section 17.3 [v2.7]):
    /// convert to upper case, remove spaces and hyphens, require exactly 30 characters from
    /// the recovery-key alphabet, then use those 30 characters (ASCII) as the PBKDF2
    /// password.
    /// </summary>
    public static class RecoveryKey
    {
        public class InvalidRecoveryKeyException : Exception
        {
            public InvalidRecoveryKeyException(string message) : base(message) { }
        }

        /// <summary>Generates a fresh random recovery key from the cryptographic RNG,
        /// formatted as 6 groups of 5 characters separated by hyphens.</summary>
        public static string Generate()
        {
            var chars = new char[SecurityConstants.RecoveryKeyTotalChars];
            using (var rng = RandomNumberGenerator.Create())
            {
                var buffer = new byte[SecurityConstants.RecoveryKeyTotalChars];
                rng.GetBytes(buffer);
                int alphabetLen = SecurityConstants.RecoveryKeyAlphabet.Length;
                for (int i = 0; i < chars.Length; i++)
                {
                    chars[i] = SecurityConstants.RecoveryKeyAlphabet[buffer[i] % alphabetLen];
                }
            }
            return FormatWithHyphens(new string(chars));
        }

        public static string FormatWithHyphens(string rawThirtyChars)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < SecurityConstants.RecoveryKeyGroups; i++)
            {
                if (i > 0) sb.Append('-');
                sb.Append(rawThirtyChars, i * SecurityConstants.RecoveryKeyCharsPerGroup, SecurityConstants.RecoveryKeyCharsPerGroup);
            }
            return sb.ToString();
        }

        /// <summary>Normalizes user-typed input (any case, with or without spaces/hyphens)
        /// to the canonical 30-character form used as the PBKDF2 password. Throws if the
        /// result isn't exactly 30 characters from the recovery-key alphabet.</summary>
        public static string Normalize(string typedInput)
        {
            if (typedInput == null) throw new InvalidRecoveryKeyException("recovery key is required");

            var sb = new StringBuilder(typedInput.Length);
            foreach (char c in typedInput)
            {
                if (c == ' ' || c == '-' || c == '\t' || c == '\r' || c == '\n') continue;
                sb.Append(char.ToUpperInvariant(c));
            }

            string normalized = sb.ToString();
            if (normalized.Length != SecurityConstants.RecoveryKeyTotalChars)
            {
                throw new InvalidRecoveryKeyException(
                    $"recovery key must be exactly {SecurityConstants.RecoveryKeyTotalChars} characters, got {normalized.Length}");
            }

            foreach (char c in normalized)
            {
                if (SecurityConstants.RecoveryKeyAlphabet.IndexOf(c) < 0)
                {
                    // SPEC 17.6: never echo key material (even a single typed character) in
                    // an exception message.
                    throw new InvalidRecoveryKeyException("recovery key contains a character outside its alphabet");
                }
            }

            return normalized;
        }
    }
}
