"""SPEC.md section 17.2: deliberately compile-time, never config. An editable file would let
anyone weaken security. Mirrored in
unity/CogniVision/Assets/CogniVision/Scripts/Security/SecurityConstants.cs.
"""

MASTER_KEY_BYTES = 32
PBKDF2_ITERATIONS = 600_000
ACCEPTED_PBKDF2_ITERATIONS = {600_000}
SALT_BYTES = 16
MIN_PASSWORD_LENGTH = 10
MAX_FAILED_ATTEMPTS = 5
LOCKOUT_BASE_SECONDS = 300
RECOVERY_KEY_GROUPS = 6
RECOVERY_KEY_CHARS_PER_GROUP = 5
RECOVERY_KEY_TOTAL_CHARS = RECOVERY_KEY_GROUPS * RECOVERY_KEY_CHARS_PER_GROUP  # 30

# DECISIONS.md: Crockford's Base32 alphabet (no ambiguous chars: excludes I, L, O, U),
# chosen since SPEC says only "base32, no ambiguous chars" without pinning an exact alphabet.
RECOVERY_KEY_ALPHABET = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"

LOCKOUT_MAX_SECONDS = 3600  # SPEC 17.2: doubling per further lock, max 1 hour
MAX_BUFFERED_LOGIN_FAILURES = 200
MAX_WRAPPED_KEY_BYTES = 1024
MAX_EXPORT_BYTES = 512 * 1024 * 1024
MAX_EMERGENCY_FILE_BYTES = 256 * 1024 * 1024

# CV-AE1 (section 17.3) structural sizes.
CVAE1_IV_BYTES = 16
CVAE1_TAG_BYTES = 32
CVAE1_MAGIC_BYTES = 4
CVAE1_ITERATION_FIELD_BYTES = 4
CVAE1_VERSION_BYTE = 0x01
CVAE1_AES_BLOCK_BITS = 128

# SPEC 4.1 raw SQLCipher/SQLite3MC key: 32 bytes as 64 lowercase hex characters.
RAW_KEY_HEX_CHARS = 64

# SPEC 4.1 / DECISIONS.md: SQLCipher 4 compatibility.
SQLCIPHER_COMPATIBILITY_VERSION = 4
SQLCIPHER_LEGACY_PAGE_SIZE = 4096
