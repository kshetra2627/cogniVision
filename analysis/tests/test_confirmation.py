"""SPEC.md section 23.1/23.2: golden fixture test for confirmation_results (section
18.2-18.4). Must match C# ReportStatisticsTests.cs's ConfirmationResults tests exactly, both
built from testdata/confirmation_fixture_01.json."""
import json
from pathlib import Path

from cv_analysis.confirmation import compute_confirmation_results

FIXTURE_PATH = Path(__file__).resolve().parent.parent.parent / "testdata" / "confirmation_fixture_01.json"


def load_fixture():
    with FIXTURE_PATH.open("r", encoding="utf-8") as f:
        return json.load(f)


def test_golden_fixture_matches_hand_computed_expected():
    fixture = load_fixture()
    result = compute_confirmation_results(
        fixture["confirmation_and_control_trials"],
        fixture["config"]["confirm_min_not_detected"],
    )
    expected = fixture["expected"]["confirmation_results"]

    assert result["regions"] == expected["regions"]
    assert result["control_trials_shown"] == expected["control_trials_shown"]
    assert result["control_trials_detected"] == expected["control_trials_detected"]

    flagged = [r["region"] for r in result["regions"]]
    assert flagged == fixture["expected"]["flagged_regions"]
    for region in result["regions"]:
        assert region["flagged"] is True


def test_no_confirmation_trials_returns_none():
    control_only = [
        {"region": "U", "phase": "control", "trial_validity": "valid", "detected": True},
    ]
    assert compute_confirmation_results(control_only, confirm_min_not_detected=3) is None


def test_invariant_confirmation_trials_equals_detected_plus_not_detected():
    fixture = load_fixture()
    result = compute_confirmation_results(
        fixture["confirmation_and_control_trials"],
        fixture["config"]["confirm_min_not_detected"],
    )
    for region in result["regions"]:
        assert region["confirmation_trials"] == region["detected"] + region["not_detected"]
