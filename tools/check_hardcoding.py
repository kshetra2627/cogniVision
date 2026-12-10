#!/usr/bin/env python
"""No-hardcoding checker (SPEC.md section 0.3).

Scans C# under unity/CogniVision/Assets/CogniVision/Scripts/ and Python under analysis/
for literals that should live in config/catalog/profile/string-table/design-tokens files
instead of in code.

Excluded: Tests/, analysis/tests/, test fixture files, Generated/ folders,
SecurityConstants.cs, UnitConstants.cs, units.py.

An inline `// allow-literal: <reason>` (`# allow-literal:` in Python) on the same line
suppresses a finding; every allowed exception is printed so it can be reviewed.
"""
import argparse
import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
CSHARP_ROOT = REPO_ROOT / "unity" / "CogniVision" / "Assets" / "CogniVision" / "Scripts"
PYTHON_ROOT = REPO_ROOT / "analysis"

EXCLUDED_DIR_NAMES = {"Tests", "tests", "Generated", "generated", ".venv", "__pycache__", "Editor"}
EXCLUDED_FILE_NAMES = {"SecurityConstants.cs", "UnitConstants.cs", "units.py", "security_constants.py", "CvLog.cs"}

ALLOWED_NUMERIC_VALUES = {0.0, 1.0, -1.0, 2.0, 0.5}

NUMERIC_LITERAL_RE = re.compile(r"(?<![\w.-])-?\d+(\.\d+)?(?![\w])")
HEX_COLOR_RE = re.compile(r"#[0-9a-fA-F]{6}\b")
KEY_NAME_RE = re.compile(r"KeyCode\.\w+|\"Space\"|<Keyboard>/")
ABS_PATH_RE = re.compile(r"[A-Za-z]:\\\\|[A-Za-z]:/(?!/)")
UI_TEXT_ASSIGN_RE = re.compile(r"\.text\s*=|SetText\s*\(")
# A hex-key-shaped string literal (e.g. a raw SQLCipher/PBKDF2 key) has every digit
# letter-adjacent, so NUMERIC_LITERAL_RE's word-boundary requirement never isolates a
# single digit run inside it -- found by the Step 8 independent review as a real blind
# spot: a 64-hex-char key embedded in source had no detection path at all. Matches a
# quoted run of 32+ hex characters (long enough to be key-shaped, short enough to avoid
# matching unrelated long hex-looking identifiers).
HEX_STRING_LITERAL_RE = re.compile(r'"[0-9a-fA-F]{32,}"')
# SPEC.md section 17.6: all logging goes through CvLog (message-catalog ids + an allowlisted
# parameter-key enum, enforced at compile time there) -- a raw UnityEngine.Debug.Log* call
# anywhere else can accept any free-form string, including identifying data, with nothing
# to stop it. CvLog.cs itself is excluded above (it is the one permitted implementation).
DEBUG_LOG_RE = re.compile(r"\bDebug\.Log(Warning|Error)?\s*\(")


def is_excluded(path: Path) -> bool:
    if path.name in EXCLUDED_FILE_NAMES:
        return True
    return any(part in EXCLUDED_DIR_NAMES for part in path.parts)


def iter_source_files():
    if CSHARP_ROOT.exists():
        for path in CSHARP_ROOT.rglob("*.cs"):
            if not is_excluded(path):
                yield path
    if PYTHON_ROOT.exists():
        for path in PYTHON_ROOT.rglob("*.py"):
            if not is_excluded(path):
                yield path


def allow_literal_on_line(line: str) -> bool:
    return "allow-literal:" in line


def strip_trailing_comment(line: str, marker: str) -> str:
    """Truncates a line at a trailing comment marker ('//' or '#'), but only when the
    marker appears outside a double-quoted string (so a '#' or '//' inside a string literal
    is not mistaken for a comment start)."""
    in_string = False
    i = 0
    while i < len(line):
        c = line[i]
        if c == '"' and (i == 0 or line[i - 1] != "\\"):
            in_string = not in_string
        elif not in_string and line.startswith(marker, i):
            return line[:i]
        i += 1
    return line


def scan_file(path: Path):
    findings = []
    allowed = []
    is_python = path.suffix == ".py"
    in_docstring = False
    in_block_comment = False
    for lineno, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        stripped = line.strip()

        if is_python:
            triple_count = stripped.count('"""') + stripped.count("'''")
            if in_docstring:
                in_docstring = triple_count % 2 == 0
                continue
            if triple_count % 2 == 1:
                in_docstring = True
                continue
            if triple_count >= 2 and (stripped.startswith('"""') or stripped.startswith("'''")):
                continue  # single-line docstring
            if stripped.startswith("#"):
                continue
        else:
            if in_block_comment:
                if "*/" in stripped:
                    in_block_comment = False
                continue
            if stripped.startswith("/*"):
                if "*/" not in stripped:
                    in_block_comment = True
                continue
            if stripped.startswith("//") or stripped.startswith("///"):
                continue

        code_part = strip_trailing_comment(line, "#" if is_python else "//")

        reasons = []
        for match in NUMERIC_LITERAL_RE.finditer(code_part):
            try:
                literal_value = float(match.group(0))
            except ValueError:
                literal_value = None
            if literal_value is None or literal_value not in ALLOWED_NUMERIC_VALUES:
                reasons.append(f"numeric literal '{match.group(0)}'")
        for match in HEX_COLOR_RE.finditer(code_part):
            reasons.append(f"hex color '{match.group(0)}'")
        for match in KEY_NAME_RE.finditer(code_part):
            reasons.append(f"key name '{match.group(0)}'")
        for match in ABS_PATH_RE.finditer(code_part):
            reasons.append(f"absolute path '{match.group(0)}'")
        for match in HEX_STRING_LITERAL_RE.finditer(code_part):
            reasons.append(f"hex-key-shaped string literal '{match.group(0)}'")
        if UI_TEXT_ASSIGN_RE.search(code_part):
            reasons.append("UI text assignment")
        if not is_python and DEBUG_LOG_RE.search(code_part):
            reasons.append("Debug.Log* call outside CvLog (SPEC 17.6)")

        if reasons:
            if allow_literal_on_line(line):
                allowed.append((path, lineno, reasons, stripped))
            else:
                findings.append((path, lineno, reasons, stripped))
    return findings, allowed


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.parse_args()

    all_findings = []
    all_allowed = []
    for path in iter_source_files():
        findings, allowed = scan_file(path)
        all_findings.extend(findings)
        all_allowed.extend(allowed)

    if all_allowed:
        print(f"check_hardcoding.py: {len(all_allowed)} allowed exception(s):")
        for path, lineno, reasons, line in all_allowed:
            rel = path.relative_to(REPO_ROOT)
            print(f"  ALLOWED {rel}:{lineno}: {', '.join(reasons)} -- {line}")

    if all_findings:
        print(f"check_hardcoding.py: FAILED, {len(all_findings)} finding(s):", file=sys.stderr)
        for path, lineno, reasons, line in all_findings:
            rel = path.relative_to(REPO_ROOT)
            print(f"  {rel}:{lineno}: {', '.join(reasons)} -- {line}", file=sys.stderr)
        return 1

    print("check_hardcoding.py: passed, no hardcoded literals found.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
