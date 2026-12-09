"""SPEC.md section 17.7: "analysis/tools/decrypt_export.py decrypts it [an encrypted
export]." A clinician/admin's own offline tool for opening a <timestamp>.cvx encrypted
export file -- it never talks to the app or the database, only to the .cvx blob itself.

Usage:
    python decrypt_export.py --export <path-to.cvx> --out <output-folder>

Prompts for the export password interactively (never as a command-line argument, which
would be visible in the process list and shell history -- same reasoning as analyze.py's
"key on stdin only" rule, SPEC 17.6). Writes the decrypted ZIP's contents into --out.
"""
from __future__ import annotations

import argparse
import getpass
import sys
import zipfile
from io import BytesIO
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from cv_analysis import crypto_cv_ae1 as cvae1
from cv_analysis import security_constants as sc


def decrypt_export_bytes(blob: bytes, password: str) -> bytes:
    """Returns the export's plaintext ZIP bytes, or raises CvAe1Error (generic "wrong
    password or damaged file") on any failure -- mirrors the header-driven salt/iterations
    SPEC 17.3 already requires every CV-AE1 reader to parse, rather than assuming today's
    PBKDF2 iteration count."""
    parsed = cvae1._parse_and_validate_header(blob, cvae1.MAGIC_EXPORT)
    ke, km = cvae1.derive_keys_from_password(password, parsed.salt, parsed.iterations)
    return cvae1.decrypt(blob, cvae1.MAGIC_EXPORT, ke, km)


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--export", required=True, help="path to the <timestamp>.cvx file")
    parser.add_argument("--out", required=True, help="folder to extract the decrypted export into")
    args = parser.parse_args(argv)

    export_path = Path(args.export)
    if not export_path.is_file():
        print(f"error: export file not found: {export_path}", file=sys.stderr)
        return 1

    blob = export_path.read_bytes()
    if len(blob) > sc.MAX_EXPORT_BYTES:
        print("error: wrong password or damaged file", file=sys.stderr)
        return 1

    password = getpass.getpass("Export password: ")

    try:
        zip_bytes = decrypt_export_bytes(blob, password)
    except cvae1.CvAe1Error:
        print("error: wrong password or damaged file", file=sys.stderr)
        return 1

    out_dir = Path(args.out)
    out_dir.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(BytesIO(zip_bytes)) as zf:
        zf.extractall(out_dir)

    print(f"Decrypted export extracted to {out_dir}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
