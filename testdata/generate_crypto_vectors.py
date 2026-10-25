#!/usr/bin/env python
"""Generates testdata/crypto_vectors.json for SPEC.md section 17.3 (CV-AE1) using the
OpenSSL command-line tool for every cryptographic primitive (PBKDF2, AES-256-CBC, HMAC-
SHA256), independently of the project's own C# and Python crypto code, per SPEC's
requirement that vectors come from "an independent reference ... not the project's own
code." Run this script, then both the C# and Python CV-AE1 implementations are tested
against the vectors it writes; agreement cannot hide a shared bug because this script
never calls either implementation.

Exact commands used (see testdata/crypto_vectors_README.md for the full write-up):
  openssl kdf -keylen 64 -kdfopt digest:SHA256 -kdfopt pass:<pw> -kdfopt hexsalt:<salt>
    -kdfopt iter:<n> PBKDF2
  openssl enc -aes-256-cbc -K <hex> -iv <hex> -in <plaintext file> -out <ciphertext file>
  openssl dgst -sha256 -mac HMAC -macopt hexkey:<hex> -binary <input file>
"""
import json
import secrets
import shutil
import struct
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
TESTDATA_DIR = REPO_ROOT / "testdata"
SCRATCH_DIR = TESTDATA_DIR / "_vector_scratch"

MAGIC = {"wrapped_key": b"CVK1", "export": b"CVX1", "emergency": b"CVD1"}
VERSION = 0x01
ACCEPTED_ITERATIONS = 600_000

# Header layout: magic(4) + version(1) + salt_len(1) + salt(N) + iterations(4, big-endian)
MAGIC_OFFSET = 0
VERSION_OFFSET = 4
SALT_LEN_OFFSET = 5
SALT_OFFSET = 6


def run_openssl(args, input_bytes=None):
    result = subprocess.run(["openssl"] + args, input=input_bytes, capture_output=True, check=True)
    return result.stdout


def openssl_version_string():
    out = subprocess.run(["openssl", "version"], capture_output=True, check=True, text=True)
    return out.stdout.strip()


def pbkdf2(password: str, salt: bytes, iterations: int, dklen: int = 64) -> bytes:
    out = run_openssl([
        "kdf", "-keylen", str(dklen),
        "-kdfopt", "digest:SHA256",
        "-kdfopt", f"pass:{password}",
        "-kdfopt", f"hexsalt:{salt.hex()}",
        "-kdfopt", f"iter:{iterations}",
        "PBKDF2",
    ])
    return bytes.fromhex(out.decode().strip().replace(":", ""))


def aes_256_cbc_encrypt(key: bytes, iv: bytes, plaintext: bytes) -> bytes:
    assert len(key) == 32 and len(iv) == 16
    SCRATCH_DIR.mkdir(exist_ok=True)
    pt_path = SCRATCH_DIR / "pt.bin"
    ct_path = SCRATCH_DIR / "ct.bin"
    pt_path.write_bytes(plaintext)
    subprocess.run(
        ["openssl", "enc", "-aes-256-cbc", "-K", key.hex(), "-iv", iv.hex(),
         "-in", str(pt_path), "-out", str(ct_path)],
        check=True,
    )
    return ct_path.read_bytes()


def hmac_sha256(key: bytes, data: bytes) -> bytes:
    return run_openssl(
        ["dgst", "-sha256", "-mac", "HMAC", "-macopt", f"hexkey:{key.hex()}", "-binary"],
        input_bytes=data,
    )


def build_header(magic: bytes, salt: bytes, iterations: int) -> bytes:
    return magic + bytes([VERSION]) + bytes([len(salt)]) + salt + struct.pack(">I", iterations)


def cv_ae1_encrypt(magic: bytes, ke: bytes, km: bytes, salt: bytes, iterations: int, iv: bytes, plaintext: bytes) -> bytes:
    header = build_header(magic, salt, iterations)
    ciphertext = aes_256_cbc_encrypt(ke, iv, plaintext)
    tag = hmac_sha256(km, header + iv + ciphertext)
    assert len(tag) == 32
    return header + iv + ciphertext + tag


def derive_password_keys(password: str, salt: bytes, iterations: int):
    dk = pbkdf2(password, salt, iterations, 64)
    return dk[:32], dk[32:]


def derive_mk_keys(mk: bytes):
    return hmac_sha256(mk, b"cv-dump-enc"), hmac_sha256(mk, b"cv-dump-mac")


def make_positive_vector(name, magic_name, *, password=None, mk_hex=None, plaintext=b""):
    magic = MAGIC[magic_name]
    iv = secrets.token_bytes(16)

    if password is not None:
        salt = secrets.token_bytes(16)
        iterations = ACCEPTED_ITERATIONS
        ke, km = derive_password_keys(password, salt, iterations)
        key_derivation = {"type": "password", "password": password, "salt_hex": salt.hex(), "iterations": iterations}
    else:
        salt = b""
        iterations = 0
        mk = bytes.fromhex(mk_hex)
        ke, km = derive_mk_keys(mk)
        key_derivation = {"type": "mk", "mk_hex": mk_hex}

    blob = cv_ae1_encrypt(magic, ke, km, salt, iterations, iv, plaintext)
    return {
        "name": name,
        "magic": magic_name,
        "key_derivation": key_derivation,
        "ke_hex": ke.hex(),
        "km_hex": km.hex(),
        "iv_hex": iv.hex(),
        "plaintext_hex": plaintext.hex(),
        "expected_blob_hex": blob.hex(),
    }


def negative_from(name, reason, base: dict, mutate):
    """base is a positive vector dict; mutate(bytearray) -> bytearray transforms its blob."""
    blob = bytearray(bytes.fromhex(base["expected_blob_hex"]))
    blob = mutate(blob)
    return {
        "name": name,
        "reason": reason,
        "magic": base["magic"],
        "ke_hex": base["ke_hex"],
        "km_hex": base["km_hex"],
        "blob_hex": bytes(blob).hex(),
    }


def main():
    positives = [
        make_positive_vector("wrapped_key_small", "wrapped_key", password="correct horse battery staple", plaintext=b"0123456789abcdef"),
        make_positive_vector("export_multi_block", "export", password="another-test-password-123", plaintext=b"The quick brown fox jumps over the lazy dog. " * 3),
        make_positive_vector("emergency_mk_derived", "emergency", mk_hex="00112233445566778899aabbccddeeff00112233445566778899aabbccddee", plaintext=b"emergency file contents go here"),
        make_positive_vector("wrapped_key_empty_plaintext", "wrapped_key", password="empty-plaintext-case", plaintext=b""),
    ]

    base = positives[0]
    salt_len = 16
    header_len = 4 + 1 + 1 + salt_len + 4  # = 26
    iv_offset = header_len
    ciphertext_offset = header_len + 16
    total_len = len(bytes.fromhex(base["expected_blob_hex"]))
    tag_offset = total_len - 32

    def flip(offset):
        def _f(b: bytearray) -> bytearray:
            b[offset] ^= 0xFF
            return b
        return _f

    def set_byte(offset, value):
        def _f(b: bytearray) -> bytearray:
            b[offset] = value
            return b
        return _f

    def set_magic(magic_bytes):
        def _f(b: bytearray) -> bytearray:
            b[0:4] = magic_bytes
            return b
        return _f

    def set_iterations(value):
        def _f(b: bytearray) -> bytearray:
            b[SALT_OFFSET + salt_len:SALT_OFFSET + salt_len + 4] = struct.pack(">I", value)
            return b
        return _f

    def truncate(n):
        return lambda b: bytearray(bytes(b)[:-n])

    def append_trailing(n):
        return lambda b: bytearray(bytes(b) + b"\x00" * n)

    def shrink_ciphertext_by_one():
        def _f(b: bytearray) -> bytearray:
            return bytearray(bytes(b)[:ciphertext_offset + 1] + bytes(b)[ciphertext_offset + 2:])
        return _f

    negatives = [
        negative_from("tamper_header", "flipped a header (magic) byte", base, flip(MAGIC_OFFSET)),
        negative_from("tamper_iv", "flipped the first IV byte", base, flip(iv_offset)),
        negative_from("tamper_ciphertext", "flipped the first ciphertext byte", base, flip(ciphertext_offset)),
        negative_from("tamper_tag", "flipped the last tag byte", base, flip(total_len - 1)),
        negative_from("wrong_magic", "CVX1 magic presented where CVK1 (wrapped_key) was expected", base, set_magic(b"CVX1")),
        negative_from("wrong_version", "version byte set to 0x02", base, set_byte(VERSION_OFFSET, 0x02)),
        negative_from("wrong_salt_length", "salt length byte set to 15 instead of 16", base, set_byte(SALT_LEN_OFFSET, 15)),
        negative_from("iteration_count_not_accepted", "iteration count set to 1000, not in AcceptedPbkdf2Iterations", base, set_iterations(1000)),
        negative_from("truncated", "last 10 bytes removed", base, truncate(10)),
        negative_from("trailing_bytes", "16 extra zero bytes appended after the tag", base, append_trailing(16)),
        negative_from("ciphertext_not_multiple_of_16", "one byte removed from inside the ciphertext region", base, shrink_ciphertext_by_one()),
    ]

    vectors = {
        "generated_with": openssl_version_string(),
        "security_constants": {
            "accepted_pbkdf2_iterations": [ACCEPTED_ITERATIONS],
            "master_key_bytes": 32,
            "salt_bytes": 16,
            "max_wrapped_key_bytes": 1024,
        },
        "positive_vectors": positives,
        "negative_vectors": negatives,
    }

    out_path = TESTDATA_DIR / "crypto_vectors.json"
    out_path.write_text(json.dumps(vectors, indent=2), encoding="utf-8")
    print(f"Wrote {out_path} with {len(positives)} positive and {len(negatives)} negative vectors.")

    shutil.rmtree(SCRATCH_DIR, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main())
