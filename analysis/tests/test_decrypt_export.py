"""SPEC.md section 17.7: "analysis/tools/decrypt_export.py decrypts it." Proves the tool's
decrypt function actually round-trips a real CV-AE1-encrypted export built the same way
ExportService.cs builds one (random salt, the fixed accepted PBKDF2 iteration count),
and rejects a wrong password with the generic error, never a partial/garbage result.
"""
import os
import sys
import zipfile
from io import BytesIO
from pathlib import Path

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

from cv_analysis import crypto_cv_ae1 as cvae1
from cv_analysis import security_constants as sc
import decrypt_export


def _build_sample_zip_bytes() -> bytes:
    buf = BytesIO()
    with zipfile.ZipFile(buf, "w") as zf:
        zf.writestr("sessions.csv", "session_id,patient_id\nsess-1,pat-1\n")
        zf.writestr("README.txt", "For research/screening-support use only; not a substitute for clinical visual-field testing.")
    return buf.getvalue()


def _build_sample_export_blob(password: str) -> bytes:
    zip_bytes = _build_sample_zip_bytes()
    salt = os.urandom(sc.SALT_BYTES)
    iterations = sc.PBKDF2_ITERATIONS
    ke, km = cvae1.derive_keys_from_password(password, salt, iterations)
    return cvae1.encrypt(cvae1.MAGIC_EXPORT, ke, km, salt, iterations, zip_bytes)


def test_decrypt_export_bytes_correct_password_roundtrips_the_zip():
    blob = _build_sample_export_blob("correct horse battery staple")
    zip_bytes = decrypt_export.decrypt_export_bytes(blob, "correct horse battery staple")

    with zipfile.ZipFile(BytesIO(zip_bytes)) as zf:
        names = set(zf.namelist())
        assert "sessions.csv" in names
        assert "README.txt" in names
        assert "sess-1" in zf.read("sessions.csv").decode("utf-8")


def test_decrypt_export_bytes_wrong_password_raises_generic_error():
    blob = _build_sample_export_blob("correct horse battery staple")

    with pytest.raises(cvae1.CvAe1Error) as excinfo:
        decrypt_export.decrypt_export_bytes(blob, "wrong password entirely")

    assert str(excinfo.value) == "wrong password or damaged file"


def test_decrypt_export_bytes_damaged_blob_raises_generic_error_not_a_crash():
    blob = _build_sample_export_blob("correct horse battery staple")
    damaged = blob[:-1] + bytes([blob[-1] ^ 0xFF])  # allow-literal: flips the last byte to corrupt the MAC tag, test data only

    with pytest.raises(cvae1.CvAe1Error):
        decrypt_export.decrypt_export_bytes(damaged, "correct horse battery staple")


def test_main_cli_writes_extracted_files_to_out_dir(tmp_path, monkeypatch, capsys):
    blob = _build_sample_export_blob("correct horse battery staple")
    export_path = tmp_path / "123456.cvx"
    export_path.write_bytes(blob)
    out_dir = tmp_path / "extracted"

    monkeypatch.setattr(decrypt_export.getpass, "getpass", lambda prompt="": "correct horse battery staple")

    exit_code = decrypt_export.main(["--export", str(export_path), "--out", str(out_dir)])

    assert exit_code == 0
    assert (out_dir / "sessions.csv").read_text(encoding="utf-8").startswith("session_id,patient_id")
    assert "Decrypted export extracted" in capsys.readouterr().out


def test_main_cli_wrong_password_exits_1_writes_nothing(tmp_path, monkeypatch, capsys):
    blob = _build_sample_export_blob("correct horse battery staple")
    export_path = tmp_path / "123456.cvx"
    export_path.write_bytes(blob)
    out_dir = tmp_path / "extracted"

    monkeypatch.setattr(decrypt_export.getpass, "getpass", lambda prompt="": "wrong one")

    exit_code = decrypt_export.main(["--export", str(export_path), "--out", str(out_dir)])

    assert exit_code == 1
    assert not out_dir.exists()
    assert "wrong password or damaged file" in capsys.readouterr().err
