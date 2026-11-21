namespace CogniVision.Security
{
    /// <summary>
    /// SPEC.md section 17.2: deliberately compile-time, never config. An editable file would
    /// let anyone weaken security. Mirrored in analysis/cv_analysis/security_constants.py.
    /// </summary>
    public static class SecurityConstants
    {
        public const int MasterKeyBytes = 32;
        public const int Pbkdf2Iterations = 600_000;
        public static readonly int[] AcceptedPbkdf2Iterations = { 600_000 };
        public const int SaltBytes = 16;
        public const int MinPasswordLength = 10;
        public const int MaxFailedAttempts = 5;
        public const int LockoutBaseSeconds = 300;
        public const int RecoveryKeyGroups = 6;
        public const int RecoveryKeyCharsPerGroup = 5;
        public const int RecoveryKeyTotalChars = RecoveryKeyGroups * RecoveryKeyCharsPerGroup; // 30

        /// <summary>DECISIONS.md: Crockford's Base32 alphabet (no ambiguous chars: excludes
        /// I, L, O, U), chosen since SPEC says only "base32, no ambiguous chars" without
        /// pinning an exact alphabet.</summary>
        public const string RecoveryKeyAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public const int LockoutMaxSeconds = 3600; // SPEC 17.2: doubling per further lock, max 1 hour
        public const int MaxBufferedLoginFailures = 200;
        public const int MaxWrappedKeyBytes = 1024;
        public const int MaxExportBytes = 512 * 1024 * 1024;
        public const int MaxEmergencyFileBytes = 256 * 1024 * 1024;

        // CV-AE1 (section 17.3) structural sizes.
        public const int Cvae1IvBytes = 16;
        public const int Cvae1TagBytes = 32;
        public const int Cvae1MagicBytes = 4;
        public const int Cvae1IterationFieldBytes = 4;
        public const byte Cvae1VersionByte = 0x01;
        public const int Cvae1AesBlockBits = 128;

        // SPEC 4.1 raw SQLCipher/SQLite3MC key: 32 bytes as 64 lowercase hex characters.
        public const int RawKeyHexChars = 64;

        // SPEC 4.1 / DECISIONS.md: SQLCipher 4 compatibility via SQLite3MC's 'sqlcipher'
        // cipher scheme.
        public const int SqlCipherCompatibilityVersion = 4;
        public const int SqlCipherLegacyPageSize = 4096;
    }
}
