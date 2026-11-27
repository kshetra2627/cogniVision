"""SPEC.md section 4.1: Python's exact read-only SQLCipher connection order. Mirrors
unity/CogniVision/Assets/CogniVision/Scripts/Data/EncryptedConnection.cs (which uses a
different, SQLite3MC-adapted order -- see DECISIONS.md for why the two differ).
"""
import sqlcipher3

from cv_analysis import security_constants


class WrongKeyError(Exception):
    """Raised when the DB cannot be opened with the given key (wrong or missing key,
    or the file is not a SQLCipher database at all)."""


def open_readonly(db_path: str, key_hex: str):
    """Opens db_path read-only with key_hex (64 lowercase hex characters, 32 raw bytes).
    Exact SPEC 4.1 Python order: open -> PRAGMA key (first) -> PRAGMA cipher_compatibility=4
    -> SELECT count(*) FROM sqlite_master (verifies the key) -> PRAGMA cipher_version
    non-empty -> PRAGMA foreign_keys=ON -> PRAGMA secure_delete=ON -> PRAGMA query_only=ON.
    """
    if key_hex is None or len(key_hex) != security_constants.RAW_KEY_HEX_CHARS:
        raise ValueError("key_hex must be exactly RAW_KEY_HEX_CHARS hex characters")

    conn = sqlcipher3.connect(db_path)
    try:
        conn.execute(f"PRAGMA key = \"x'{key_hex}'\";")
        conn.execute(f"PRAGMA cipher_compatibility = {security_constants.SQLCIPHER_COMPATIBILITY_VERSION};")

        try:
            conn.execute("SELECT count(*) FROM sqlite_master;").fetchone()
        except sqlcipher3.DatabaseError as exc:
            raise WrongKeyError("wrong key or not a SQLCipher database") from exc

        version = conn.execute("PRAGMA cipher_version;").fetchone()[0]
        if not version:
            raise WrongKeyError("PRAGMA cipher_version returned empty; not a real SQLCipher database")

        conn.execute("PRAGMA foreign_keys = ON;")
        conn.execute("PRAGMA secure_delete = ON;")
        conn.execute("PRAGMA query_only = ON;")
    except Exception:
        conn.close()
        raise

    return conn
