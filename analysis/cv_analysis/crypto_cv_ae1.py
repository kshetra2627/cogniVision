"""CV-AE1 authenticated encryption, per SPEC.md section 17.3 -- exact, no improvisation.

Used for key wrapping, exports and emergency files. Implemented independently of the C#
version (Scripts/Security/CryptoCvAe1.cs); both are tested against the same
testdata/crypto_vectors.json, generated independently with OpenSSL
(testdata/generate_crypto_vectors.py), so agreement cannot hide a shared bug.
"""
from __future__ import annotations

import hashlib
import hmac
import os
import struct
import unicodedata
from dataclasses import dataclass

from cryptography.hazmat.primitives import padding
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
from cryptography.hazmat.primitives.kdf.pbkdf2 import PBKDF2HMAC
from cryptography.hazmat.primitives.hashes import SHA256

from cv_analysis import security_constants as sc

MAGIC_WRAPPED_KEY = b"CVK1"
MAGIC_EXPORT = b"CVX1"
MAGIC_EMERGENCY = b"CVD1"

MAX_SIZE_BY_MAGIC = {
    MAGIC_WRAPPED_KEY: sc.MAX_WRAPPED_KEY_BYTES,
    MAGIC_EXPORT: sc.MAX_EXPORT_BYTES,
    MAGIC_EMERGENCY: sc.MAX_EMERGENCY_FILE_BYTES,
}
EXPECTED_SALT_LEN_BY_MAGIC = {
    MAGIC_WRAPPED_KEY: sc.SALT_BYTES,
    MAGIC_EXPORT: sc.SALT_BYTES,
    MAGIC_EMERGENCY: 0,
}

GENERIC_ERROR = "wrong password or damaged file"

_FIXED_HEADER_LEN = sc.CVAE1_MAGIC_BYTES + 2  # magic + version byte + salt-length byte


class CvAe1Error(Exception):
    """Raised for any CV-AE1 failure. Message is always the generic SPEC-mandated text."""

    def __init__(self):
        super().__init__(GENERIC_ERROR)


def derive_keys_from_password(password: str, salt: bytes, iterations: int) -> tuple[bytes, bytes]:
    """SPEC 17.3: PBKDF2-HMAC-SHA256(NFC-normalized UTF-8 password, salt, iterations,
    dkLen=2*MasterKeyBytes). Ke = first half, Km = second half. No trimming or case change
    (NFC normalization only)."""
    normalized = unicodedata.normalize("NFC", password)
    dklen = sc.MASTER_KEY_BYTES * 2
    kdf = PBKDF2HMAC(algorithm=SHA256(), length=dklen, salt=salt, iterations=iterations)
    dk = kdf.derive(normalized.encode("utf-8"))
    return dk[:sc.MASTER_KEY_BYTES], dk[sc.MASTER_KEY_BYTES:]


def derive_keys_from_mk(mk: bytes) -> tuple[bytes, bytes]:
    """SPEC 17.3: Ke = HMAC-SHA256(MK, "cv-dump-enc"), Km = HMAC-SHA256(MK, "cv-dump-mac")."""
    ke = hmac.new(mk, b"cv-dump-enc", hashlib.sha256).digest()
    km = hmac.new(mk, b"cv-dump-mac", hashlib.sha256).digest()
    return ke, km


def _build_header(magic: bytes, salt: bytes, iterations: int) -> bytes:
    return magic + bytes([sc.CVAE1_VERSION_BYTE]) + bytes([len(salt)]) + salt + struct.pack(">I", iterations)


def encrypt(magic: bytes, ke: bytes, km: bytes, salt: bytes, iterations: int, plaintext: bytes, iv: bytes | None = None) -> bytes:
    """Encrypts per SPEC 17.3. iv is normally random; a caller may pass a fixed iv only for
    reproducing test vectors."""
    if iv is None:
        iv = os.urandom(sc.CVAE1_IV_BYTES)
    assert len(iv) == sc.CVAE1_IV_BYTES
    assert len(ke) == sc.MASTER_KEY_BYTES and len(km) == sc.MASTER_KEY_BYTES

    header = _build_header(magic, salt, iterations)

    padder = padding.PKCS7(sc.CVAE1_AES_BLOCK_BITS).padder()
    padded = padder.update(plaintext) + padder.finalize()

    encryptor = Cipher(algorithms.AES(ke), modes.CBC(iv)).encryptor()
    ciphertext = encryptor.update(padded) + encryptor.finalize()

    tag = hmac.new(km, header + iv + ciphertext, hashlib.sha256).digest()
    return header + iv + ciphertext + tag


@dataclass
class ParsedHeader:
    magic: bytes
    version: int
    salt: bytes
    iterations: int
    header_bytes: bytes


def _parse_and_validate_header(blob: bytes, expected_magic: bytes) -> ParsedHeader:
    """SPEC 17.3 strict header validation, checked BEFORE any key derivation or large
    allocation, in the order given in the spec table."""
    magic_len = sc.CVAE1_MAGIC_BYTES
    iv_len = sc.CVAE1_IV_BYTES
    tag_len = sc.CVAE1_TAG_BYTES

    if len(blob) < _FIXED_HEADER_LEN:
        raise CvAe1Error()

    magic = blob[0:magic_len]
    if magic != expected_magic:
        raise CvAe1Error()

    max_size = MAX_SIZE_BY_MAGIC.get(magic)
    if max_size is None or len(blob) > max_size:
        raise CvAe1Error()

    version = blob[magic_len]
    if version != sc.CVAE1_VERSION_BYTE:
        raise CvAe1Error()

    salt_len = blob[magic_len + 1]
    expected_salt_len = EXPECTED_SALT_LEN_BY_MAGIC[magic]
    if salt_len != expected_salt_len:
        raise CvAe1Error()

    header_len = _FIXED_HEADER_LEN + salt_len + sc.CVAE1_ITERATION_FIELD_BYTES
    if len(blob) < header_len:
        raise CvAe1Error()

    salt = blob[_FIXED_HEADER_LEN:_FIXED_HEADER_LEN + salt_len]
    iterations = struct.unpack(">I", blob[_FIXED_HEADER_LEN + salt_len:header_len])[0]

    if magic == MAGIC_EMERGENCY:
        if iterations != 0:
            raise CvAe1Error()
    else:
        if iterations not in sc.ACCEPTED_PBKDF2_ITERATIONS:
            raise CvAe1Error()

    remainder = blob[header_len:]
    if len(remainder) < iv_len + tag_len:
        raise CvAe1Error()

    ciphertext_len = len(remainder) - iv_len - tag_len
    if ciphertext_len < iv_len or ciphertext_len % iv_len != 0:
        raise CvAe1Error()

    expected_total = header_len + iv_len + ciphertext_len + tag_len
    if expected_total != len(blob):
        raise CvAe1Error()

    return ParsedHeader(magic=magic, version=version, salt=salt, iterations=iterations, header_bytes=blob[:header_len])


def decrypt(blob: bytes, expected_magic: bytes, ke: bytes, km: bytes) -> bytes:
    """SPEC 17.3: parse and length-check the header; recompute the tag; constant-time
    compare; only if it matches, decrypt and unpad. Any failure returns the one generic
    error and produces no partial output."""
    iv_len = sc.CVAE1_IV_BYTES
    tag_len = sc.CVAE1_TAG_BYTES
    try:
        parsed = _parse_and_validate_header(blob, expected_magic)

        header_len = len(parsed.header_bytes)
        iv = blob[header_len:header_len + iv_len]
        ciphertext = blob[header_len + iv_len:-tag_len]
        tag = blob[-tag_len:]

        expected_tag = hmac.new(km, parsed.header_bytes + iv + ciphertext, hashlib.sha256).digest()
        if not hmac.compare_digest(tag, expected_tag):
            raise CvAe1Error()

        decryptor = Cipher(algorithms.AES(ke), modes.CBC(iv)).decryptor()
        padded = decryptor.update(ciphertext) + decryptor.finalize()

        unpadder = padding.PKCS7(sc.CVAE1_AES_BLOCK_BITS).unpadder()
        plaintext = unpadder.update(padded) + unpadder.finalize()
        return plaintext
    except CvAe1Error:
        raise
    except Exception:
        raise CvAe1Error()
