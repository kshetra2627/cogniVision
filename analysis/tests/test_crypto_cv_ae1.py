"""SPEC.md Step 1 check (c): verify analysis/cv_analysis/crypto_cv_ae1.py reproduces and
rejects every vector in testdata/crypto_vectors.json, generated independently with OpenSSL
(see testdata/crypto_vectors_README.md)."""
import json
from pathlib import Path

import pytest

from cv_analysis import crypto_cv_ae1 as cvae1

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
VECTORS_PATH = REPO_ROOT / "testdata" / "crypto_vectors.json"

MAGIC_BY_NAME = {
    "wrapped_key": cvae1.MAGIC_WRAPPED_KEY,
    "export": cvae1.MAGIC_EXPORT,
    "emergency": cvae1.MAGIC_EMERGENCY,
}


def _load_vectors():
    return json.loads(VECTORS_PATH.read_text(encoding="utf-8"))


VECTORS = _load_vectors()


@pytest.mark.parametrize("vector", VECTORS["positive_vectors"], ids=lambda v: v["name"])
def test_positive_vector_decrypts_to_expected_plaintext(vector):
    magic = MAGIC_BY_NAME[vector["magic"]]
    ke = bytes.fromhex(vector["ke_hex"])
    km = bytes.fromhex(vector["km_hex"])
    blob = bytes.fromhex(vector["expected_blob_hex"])
    expected_plaintext = bytes.fromhex(vector["plaintext_hex"])

    plaintext = cvae1.decrypt(blob, magic, ke, km)
    assert plaintext == expected_plaintext


@pytest.mark.parametrize("vector", VECTORS["positive_vectors"], ids=lambda v: v["name"])
def test_positive_vector_key_derivation_matches_openssl(vector):
    kd = vector["key_derivation"]
    if kd["type"] == "password":
        ke, km = cvae1.derive_keys_from_password(kd["password"], bytes.fromhex(kd["salt_hex"]), kd["iterations"])
    else:
        ke, km = cvae1.derive_keys_from_mk(bytes.fromhex(kd["mk_hex"]))
    assert ke.hex() == vector["ke_hex"]
    assert km.hex() == vector["km_hex"]


@pytest.mark.parametrize("vector", VECTORS["positive_vectors"], ids=lambda v: v["name"])
def test_own_encrypt_reproduces_openssl_blob_with_same_iv(vector):
    magic = MAGIC_BY_NAME[vector["magic"]]
    ke = bytes.fromhex(vector["ke_hex"])
    km = bytes.fromhex(vector["km_hex"])
    iv = bytes.fromhex(vector["iv_hex"])
    plaintext = bytes.fromhex(vector["plaintext_hex"])
    kd = vector["key_derivation"]
    salt = bytes.fromhex(kd["salt_hex"]) if kd["type"] == "password" else b""
    iterations = kd["iterations"] if kd["type"] == "password" else 0

    blob = cvae1.encrypt(magic, ke, km, salt, iterations, plaintext, iv=iv)
    assert blob.hex() == vector["expected_blob_hex"]


@pytest.mark.parametrize("vector", VECTORS["negative_vectors"], ids=lambda v: v["name"])
def test_negative_vector_rejected(vector):
    magic = MAGIC_BY_NAME[vector["magic"]]
    ke = bytes.fromhex(vector["ke_hex"])
    km = bytes.fromhex(vector["km_hex"])
    blob = bytes.fromhex(vector["blob_hex"])

    with pytest.raises(cvae1.CvAe1Error) as exc_info:
        cvae1.decrypt(blob, magic, ke, km)
    assert str(exc_info.value) == cvae1.GENERIC_ERROR


def test_wrong_magic_for_different_expected_magic_rejected():
    """A CVK1 blob presented where a CVX1 was expected must be rejected (magic mismatch)."""
    wrapped = next(v for v in VECTORS["positive_vectors"] if v["magic"] == "wrapped_key")
    blob = bytes.fromhex(wrapped["expected_blob_hex"])
    ke = bytes.fromhex(wrapped["ke_hex"])
    km = bytes.fromhex(wrapped["km_hex"])
    with pytest.raises(cvae1.CvAe1Error):
        cvae1.decrypt(blob, cvae1.MAGIC_EXPORT, ke, km)
