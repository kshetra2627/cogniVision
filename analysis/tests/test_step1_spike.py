"""SPEC.md Step 1 (section 22) dependency spike, checks (a)/(b): prove SQLCipher-4 raw-key
interop between Unity (SQLite3 Multiple Ciphers, 'sqlcipher' cipher scheme, legacy=4) and
Python's real sqlcipher3 package, per SPEC section 4.1's exact key interface.

Run order (see Step1SpikeTests.cs for the matching Unity-side docstring):
  1. Unity EditMode suite (creates testdata/step1_spike/unity_created.db)
  2. this file via pytest (creates python_created.db; opens unity_created.db)
  3. Unity EditMode suite again (now opens python_created.db)
"""
import sqlite3
from pathlib import Path

import pytest
import sqlcipher3

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
TESTDATA_DIR = REPO_ROOT / "testdata" / "step1_spike"

# Fixed 32-byte (64 hex char) test key. NOT a production secret -- used only to prove
# cross-language SQLCipher-4 interop for this one-time spike. Mirrored in
# TEST_KEY_DO_NOT_USE_IN_PRODUCTION.txt and Step1SpikeTests.cs.
TEST_KEY_HEX = "15501fc63ac7a2d1098c8facc0d84af1158fba144aae9819c43b7494ef3c0400"
WRONG_KEY_HEX = "00000000000000000000000000000000000000000000000000000000000000"

UNITY_CREATED_DB = TESTDATA_DIR / "unity_created.db"
PYTHON_CREATED_DB = TESTDATA_DIR / "python_created.db"


def open_sqlcipher(path: Path, key_hex: str):
    """SPEC 4.1 connection order: open -> PRAGMA key (first) -> PRAGMA cipher_compatibility=4
    -> SELECT count(*) FROM sqlite_master (verifies key) -> PRAGMA cipher_version non-empty
    -> PRAGMA foreign_keys=ON -> PRAGMA secure_delete=ON -> PRAGMA query_only=ON (Python only).
    """
    conn = sqlcipher3.connect(str(path))
    conn.execute(f"PRAGMA key = \"x'{key_hex}'\";")
    conn.execute("PRAGMA cipher_compatibility = 4;")
    conn.execute("SELECT count(*) FROM sqlite_master;")  # raises on wrong/missing key
    version = conn.execute("PRAGMA cipher_version;").fetchone()[0]
    assert version and version.startswith("4."), f"expected SQLCipher 4.x, got {version!r}"
    conn.execute("PRAGMA foreign_keys = ON;")
    conn.execute("PRAGMA secure_delete = ON;")
    return conn


def open_sqlcipher_writer(path: Path, key_hex: str):
    conn = open_sqlcipher(path, key_hex)
    return conn


@pytest.fixture(autouse=True)
def _ensure_testdata_dir():
    TESTDATA_DIR.mkdir(parents=True, exist_ok=True)


def test_python_creates_fixture_for_unity_interop():
    if PYTHON_CREATED_DB.exists():
        PYTHON_CREATED_DB.unlink()
    conn = open_sqlcipher_writer(PYTHON_CREATED_DB, TEST_KEY_HEX)
    conn.execute("CREATE TABLE interop (id INTEGER PRIMARY KEY, written_by TEXT);")
    conn.execute("INSERT INTO interop (written_by) VALUES ('python');")
    conn.commit()
    conn.close()
    assert PYTHON_CREATED_DB.exists()


def test_python_right_key_roundtrip():
    path = TESTDATA_DIR / "python_right_key_roundtrip.db"
    if path.exists():
        path.unlink()
    conn = open_sqlcipher_writer(path, TEST_KEY_HEX)
    conn.execute("CREATE TABLE t (id INTEGER PRIMARY KEY, value TEXT);")
    conn.execute("INSERT INTO t (value) VALUES ('hello');")
    conn.commit()
    conn.close()

    conn2 = open_sqlcipher(path, TEST_KEY_HEX)
    row = conn2.execute("SELECT value FROM t WHERE id = 1;").fetchone()
    assert row[0] == "hello"
    conn2.close()


def test_python_opens_unity_created_db():
    if not UNITY_CREATED_DB.exists():
        pytest.skip(
            "unity_created.db does not exist yet. Run the Unity EditMode suite "
            "(Step1SpikeTests.cs) first, then re-run this test."
        )
    conn = open_sqlcipher(UNITY_CREATED_DB, TEST_KEY_HEX)
    row = conn.execute("SELECT written_by FROM interop WHERE id = 1;").fetchone()
    assert row[0] == "unity"
    conn.close()


def test_wrong_key_fails():
    path = TESTDATA_DIR / "python_wrong_key_test.db"
    if path.exists():
        path.unlink()
    conn = open_sqlcipher_writer(path, TEST_KEY_HEX)
    conn.execute("CREATE TABLE t (id INTEGER PRIMARY KEY);")
    conn.commit()
    conn.close()

    bad = sqlcipher3.connect(str(path))
    bad.execute(f"PRAGMA key = \"x'{WRONG_KEY_HEX}'\";")
    with pytest.raises(sqlcipher3.DatabaseError):
        bad.execute("SELECT count(*) FROM sqlite_master;")
    bad.close()


def test_no_key_fails():
    path = TESTDATA_DIR / "python_no_key_test.db"
    if path.exists():
        path.unlink()
    conn = open_sqlcipher_writer(path, TEST_KEY_HEX)
    conn.execute("CREATE TABLE t (id INTEGER PRIMARY KEY);")
    conn.commit()
    conn.close()

    no_key = sqlcipher3.connect(str(path))
    with pytest.raises(sqlcipher3.DatabaseError):
        no_key.execute("SELECT count(*) FROM sqlite_master;")
    no_key.close()


def test_plain_sqlite3_cannot_read_unity_created_db():
    if not UNITY_CREATED_DB.exists():
        pytest.skip("unity_created.db does not exist yet; run the Unity EditMode suite first.")
    conn = sqlite3.connect(str(UNITY_CREATED_DB))
    with pytest.raises(sqlite3.DatabaseError):
        conn.execute("SELECT count(*) FROM sqlite_master;")
    conn.close()


def test_plain_sqlite3_cannot_read_python_created_db():
    conn = sqlite3.connect(str(PYTHON_CREATED_DB))
    with pytest.raises(sqlite3.DatabaseError):
        conn.execute("SELECT count(*) FROM sqlite_master;")
    conn.close()
