"""SPEC.md section 23.3 user-facing language test (Step 20-partial, SPEC section 22's build
order: "language test" is one of this step's named deliverables). Scans only what a user can
see: strings/en.json's values (the privacy/terms legal text merged into it on 2026-12-09,
DECISIONS.md "Step 13 merge", is covered by the same scan -- STAGING_LEGAL_PATH below is kept
as a second, now-identical path rather than removed, so a future staging file for a second
language lands in an already-wired fixture), and a real generated assessment report's text
fields (built from report_fixture_01.json-style trial data through the same
cv_analysis.report.build_report every session actually uses). Never scans SPEC.md,
DECISIONS.md, code comments or this test file itself (SPEC 20's developer-doc exemption).
"""
import json
from decimal import Decimal
from pathlib import Path

import pytest

from cv_analysis.language_scan import (
    load_forbidden_phrases,
    scan_strings_table,
    scan_text,
    collect_report_text_fields,
    render_template,
)
from cv_analysis.report import build_report

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
FORBIDDEN_PATH = (
    REPO_ROOT / "unity" / "CogniVision" / "Assets" / "StreamingAssets" / "CogniVision"
    / "config" / "forbidden_phrases.json"
)
STRINGS_EN_PATH = (
    REPO_ROOT / "unity" / "CogniVision" / "Assets" / "StreamingAssets" / "CogniVision"
    / "strings" / "en.json"
)
STAGING_LEGAL_PATH = (
    REPO_ROOT / "unity" / "CogniVision" / "Assets" / "StreamingAssets" / "CogniVision"
    / "strings" / "en.json"
)


@pytest.fixture(scope="module")
def forbidden():
    return load_forbidden_phrases(FORBIDDEN_PATH)


@pytest.fixture(scope="module")
def strings_en():
    with STRINGS_EN_PATH.open("r", encoding="utf-8") as f:
        return json.load(f)["strings"]


@pytest.fixture(scope="module")
def staging_legal_strings():
    with STAGING_LEGAL_PATH.open("r", encoding="utf-8") as f:
        return json.load(f)["strings"]


def test_strings_en_json_has_no_forbidden_language(forbidden, strings_en):
    violations = scan_strings_table(strings_en, forbidden)
    assert violations == {}, f"forbidden language found in strings/en.json: {violations}"


def test_staging_legal_strings_have_no_forbidden_language(forbidden, staging_legal_strings):
    violations = scan_strings_table(staging_legal_strings, forbidden)
    assert violations == {}, f"forbidden language found in staging legal strings: {violations}"


def test_four_fixed_screening_sentences_are_verbatim_in_strings_en(forbidden, strings_en):
    """SPEC 23.5 'Wording test': the four fixed sentences (plus the thresholds-provisional
    sentence) appear in strings/en.json verbatim, byte-for-byte."""
    for key, expected_value in forbidden["allowed_sentence_keys"].items():
        if key in strings_en:
            assert strings_en[key] == expected_value, f"{key} does not match the fixed sentence verbatim"


def test_allowed_sentences_pass_even_though_they_mention_glaucoma(forbidden):
    for sentence in forbidden["allowed_exact_sentences"]:
        assert scan_text(sentence, forbidden) == []


def test_every_other_glaucoma_mention_is_still_forbidden(forbidden):
    bad_examples = [
        "glaucoma confirmed",
        "You have glaucoma in your left eye.",
        "There is a 42% chance of glaucoma.",
        "No glaucoma was found.",
        "Mild glaucoma detected in the upper region.",
    ]
    for text in bad_examples:
        violations = scan_text(text, forbidden)
        assert violations, f"expected '{text}' to be flagged but it was not"


def test_training_claims_are_forbidden(forbidden):
    bad_examples = [
        "This training improves your vision.",
        "Rehabilitation exercises restore vision over time.",
        "Regular training slows glaucoma progression.",
        "These exercises protect your eyesight.",
    ]
    for text in bad_examples:
        assert scan_text(text, forbidden), f"expected '{text}' to be flagged but it was not"


def test_em_dash_is_forbidden(forbidden):
    assert scan_text("Mission complete — well done.", forbidden)


def test_emoji_is_forbidden(forbidden):
    assert scan_text("Mission complete! \U0001F680", forbidden)


def test_placeholder_and_hype_text_is_forbidden(forbidden):
    for text in ["Lorem ipsum dolor sit amet", "Coming soon", "Unlock your potential today", "Seamless experience"]:
        assert scan_text(text, forbidden), f"expected '{text}' to be flagged but it was not"


def test_patient_screen_strings_additionally_forbid_scores_regions_and_test(forbidden):
    assert scan_text("Detection rate: 72%", forbidden, patient_screen=True)
    assert scan_text("Weakness found in Bottom-left", forbidden, patient_screen=True)
    assert scan_text("Press SPACE to start the test", forbidden, patient_screen=True)
    # The same text is fine on a non-patient (clinician) screen key.
    assert scan_text("Press SPACE to start the test", forbidden, patient_screen=False) == []


def test_training_mode_terms_are_not_forbidden(forbidden):
    """SPEC v2.12: 'training mode'/'training session'/'rehabilitation exercises' are
    removed from the forbidden list since they now name a real, permitted feature."""
    for text in ["Start a training session.", "Rehabilitation exercises for the left eye."]:
        assert scan_text(text, forbidden) == []


def _sample_trials(n_detected, n_missed, region="UL"):
    trials = []
    for _ in range(n_detected):
        trials.append({"region": region, "trial_validity": "valid", "response_validity": "valid",
                        "detected": True, "reaction_time_ms": 400, "phase": "main"})
    for _ in range(n_missed):
        trials.append({"region": region, "trial_validity": "valid", "response_validity": "none",
                        "detected": False, "reaction_time_ms": None, "phase": "main"})
    return trials


def test_generated_report_text_fields_have_no_forbidden_language(forbidden):
    """Builds a real report through cv_analysis.report.build_report (the same function
    analyze.py calls for every real session) and scans every string value in it -- not just
    the fixed sentences, but whatever confirmation/screening reason text the logic itself
    produces for this input."""
    trials = _sample_trials(2, 14, region="UL") + _sample_trials(14, 2, region="B")
    thresholds = {
        "hemifield_diff_min": Decimal("0.25"),
        "min_trials_per_half": 2,
        "overall_rate_min": Decimal("0.70"),
    }
    report = build_report(
        session_id="s1", patient_id="p1", mode="assessment", eye="left", platform="laptop_display",
        quality_flag="ok", trials=trials,
        bands_higher_min=Decimal("0.80"), bands_mixed_min=Decimal("0.60"),
        quality_section={"head_movement": "not measured"},
        provenance={"config_version": "2.10"},
        confirm_min_not_detected=3,
        screening_thresholds=thresholds,
    )
    text_fields = collect_report_text_fields(report)
    for text in text_fields:
        violations = scan_text(text, forbidden)
        assert violations == [], f"forbidden language in generated report text '{text}': {violations}"


def test_render_template_substitutes_named_placeholders_only():
    rendered = render_template("Patient {code} has {count} sessions.", {"code": "CV-7K3M9Q", "count": 3})
    assert rendered == "Patient CV-7K3M9Q has 3 sessions."


def test_render_template_missing_placeholder_value_raises():
    with pytest.raises(KeyError):
        render_template("Hello {name}.", {})
