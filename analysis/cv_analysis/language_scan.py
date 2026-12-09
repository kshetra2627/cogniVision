"""SPEC.md section 23.3 user-facing language test, as a reusable scanner module.

Scans exactly the surfaces a user can see -- never SPEC.md, source comments or developer
docs (SPEC 20's "developer-doc language vs. user-visible language" rule). Callers so far:
`analysis/tests/test_language.py` (strings/en.json, the Step 20 staging legal-text file, and
a rendered report's text fields). Step 15's export code (built on a parallel line, not yet
merged into this branch) should import `scan_text`/`scan_strings_table` from this module to
scan the export README.txt and any printed-report text it generates, rather than writing a
second scanner -- keeping exactly one implementation of the forbidden-phrase list's matching
rules (SPEC 20: "forbidden_phrases.json and the language test are updated... matched
verbatim, not just containing 'glaucoma'").
"""
import json
import re
import unicodedata
from pathlib import Path
from typing import Dict, List, Optional

EM_DASH = "—"

# Unicode emoji ranges (SPEC 14.6/23.3 "no emoji anywhere"). Covers the common blocks; this
# is a pragmatic allowlist-by-exclusion scanner, not a full Unicode emoji database.
_EMOJI_RANGES = [
    (0x1F300, 0x1FAFF),  # misc symbols/pictographs, emoticons, transport, supplemental symbols
    (0x2600, 0x27BF),    # misc symbols, dingbats
    (0x2190, 0x21FF),    # arrows (many emoji-adjacent glyphs live here too; deliberately broad)
    (0xFE00, 0xFE0F),    # variation selectors (emoji presentation)
    (0x1F1E6, 0x1F1FF),  # regional indicator symbols (flag emoji)
]


def _is_emoji_char(ch: str) -> bool:
    code = ord(ch)
    return any(lo <= code <= hi for lo, hi in _EMOJI_RANGES)


def load_forbidden_phrases(path: Path) -> dict:
    with Path(path).open("r", encoding="utf-8") as f:
        return json.load(f)


def _is_allowed_exact(text: str, forbidden: dict) -> bool:
    return text in forbidden.get("allowed_exact_sentences", [])


def _contains_whole_word(haystack_lower: str, needle: str) -> bool:
    """Whole-word match, not substring containment. Real bug found 2026-12-09 (DECISIONS.md
    "Step 13 merge"): short region codes like "BR" and words like "age" are substrings of
    entirely innocent words ("break", "message"), so a naive `needle in haystack` check
    flagged ordinary patient-facing sentences as forbidden. `\\b` treats the hyphen in names
    like "Upper-left" as a non-word character, so the whole hyphenated name still anchors
    correctly at both ends without extra handling.

    A punctuation-only needle (e.g. "%") has no `\\w` character at all, so `\\b` never
    anchors meaningfully around it (there is no word/non-word transition to find at the end
    of a string right after a symbol) -- found as a second real bug while fixing the first:
    the word-boundary fix alone made "72%" stop matching "%". Falls back to plain substring
    containment for exactly that case, which carries no false-positive risk for a bare
    symbol."""
    needle_lower = needle.lower()
    if not re.search(r"\w", needle_lower):
        return needle_lower in haystack_lower
    pattern = r"\b" + re.escape(needle_lower) + r"\b"
    return re.search(pattern, haystack_lower) is not None


def scan_text(text: str, forbidden: dict, *, patient_screen: bool = False) -> List[str]:
    """Returns a list of human-readable violation descriptions, empty if text is clean.
    If `text` exactly equals one of forbidden['allowed_exact_sentences'], it is skipped
    entirely (SPEC 20: matched verbatim, not merely containing a flagged substring)."""
    violations: List[str] = []
    if _is_allowed_exact(text, forbidden):
        return violations

    lowered = text.lower()
    for phrase in forbidden.get("forbidden_phrases", []):
        if phrase.lower() in lowered:
            violations.append(f"forbidden phrase '{phrase}'")

    for pattern in forbidden.get("forbidden_regex_phrases", {}).get("patterns", []):
        regex = re.escape(pattern).replace(re.escape("*"), ".*")
        if re.search(regex, lowered):
            violations.append(f"forbidden pattern '{pattern}'")

    if EM_DASH in text:
        violations.append("em dash character found")  # allow-literal: diagnostic label text, not a tunable value

    for ch in text:
        if _is_emoji_char(ch):
            violations.append(f"emoji character (U+{ord(ch):04X})")
            break

    if patient_screen:
        extra = forbidden.get("patient_screen_additional_forbidden", {})
        for region in extra.get("region_names", []):
            if _contains_whole_word(lowered, region):
                violations.append(f"patient-screen forbidden region name '{region}'")
        for word in extra.get("extra_words", []):
            if _contains_whole_word(lowered, word):
                violations.append(f"patient-screen forbidden word '{word}'")

    return violations


def scan_strings_table(strings: Dict[str, str], forbidden: dict) -> Dict[str, List[str]]:
    """Scans every value in a {key: value} string table (e.g. strings/en.json's "strings"
    object). Keys under disclaimer.*/about.*/screening.*/training.* get no special pass here
    beyond the allowed_exact_sentences check inside scan_text -- a key is exempt only because
    its *value* exactly equals an approved sentence, never because of its key name alone."""
    results: Dict[str, List[str]] = {}
    for key, value in strings.items():
        patient_screen = key.startswith("patient.")
        violations = scan_text(value, forbidden, patient_screen=patient_screen)
        if violations:
            results[key] = violations
    return results


def render_template(template: str, values: Dict[str, object]) -> str:
    """Minimal named-placeholder renderer for SPEC 23.3's 'dynamic and exported text' test:
    templates use {name} placeholders; every named value is substituted, nothing else."""
    def _sub(match):
        name = match.group(1)
        if name not in values:
            raise KeyError(f"template placeholder '{{{name}}}' has no value supplied")
        return str(values[name])
    return re.sub(r"\{(\w+)\}", _sub, template)


def collect_report_text_fields(report: object) -> List[str]:
    """Walks a generated report dict (or any nested JSON-shaped structure) and returns every
    string value found -- used to scan analyze.py's output (reasons, missed-pattern
    sentences, labels) for forbidden language, the same way strings/en.json is scanned."""
    found: List[str] = []

    def _walk(node):
        if isinstance(node, dict):
            for v in node.values():
                _walk(v)
        elif isinstance(node, list):
            for v in node:
                _walk(v)
        elif isinstance(node, str):
            found.append(node)

    _walk(report)
    return found
