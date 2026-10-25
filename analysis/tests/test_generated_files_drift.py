"""Step 0 harness proof: tools/generate.py output matches its committed sources (no drift)."""
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent.parent


def test_generate_py_has_no_drift():
    result = subprocess.run(
        [sys.executable, str(REPO_ROOT / "tools" / "generate.py"), "--check"],
        capture_output=True,
        text=True,
    )
    assert result.returncode == 0, result.stdout + result.stderr


def test_check_hardcoding_passes():
    result = subprocess.run(
        [sys.executable, str(REPO_ROOT / "tools" / "check_hardcoding.py")],
        capture_output=True,
        text=True,
    )
    assert result.returncode == 0, result.stdout + result.stderr
