"""SPEC.md section 23.1: golden fixture test. Must match C# ReportStatisticsTests.cs
exactly, both built from testdata/report_fixture_01.json."""
import json
from decimal import Decimal
from pathlib import Path

from cv_analysis.metrics import compute_report_core

FIXTURE_PATH = Path(__file__).resolve().parent.parent.parent / "testdata" / "report_fixture_01.json"


def load_fixture():
    with FIXTURE_PATH.open("r", encoding="utf-8") as f:
        return json.load(f)


def test_golden_fixture_matches_hand_computed_expected():
    fixture = load_fixture()
    bands = fixture["bands"]
    core = compute_report_core(
        fixture["trials"],
        Decimal(str(bands["higher_min"])),
        Decimal(str(bands["mixed_min"])),
    )
    expected = fixture["expected"]

    assert core["total_trials"] == expected["total_trials"]
    assert core["valid_trials"] == expected["valid_trials"]
    assert core["detected_trials"] == expected["detected_trials"]
    assert core["missed_trials"] == expected["missed_trials"]
    assert core["late_trials"] == expected["late_trials"]
    assert core["invalid_trials"] == expected["invalid_trials"]
    assert float(core["overall_detection_rate"]) == expected["overall_detection_rate"]
    assert core["mean_rt_ms"] == expected["mean_rt_ms"]
    assert core["median_rt_ms"] == expected["median_rt_ms"]
    assert core["missed_pattern"] == expected["missed_pattern"]

    for actual_region, expected_region in zip(core["regions"], expected["regions"]):
        assert actual_region["region"] == expected_region["region"]
        assert actual_region["trials"] == expected_region["trials"]
        assert actual_region["detected"] == expected_region["detected"]
        assert actual_region["missed"] == expected_region["missed"]
        assert actual_region["late"] == expected_region["late"]
        assert actual_region["band"] == expected_region["band"]
        actual_rate = actual_region["detection_rate"]
        assert (float(actual_rate) if actual_rate is not None else None) == expected_region["detection_rate"]
        actual_share = actual_region["not_detected_share"]
        assert (float(actual_share) if actual_share is not None else None) == expected_region["not_detected_share"]
        assert actual_region["mean_rt_ms"] == expected_region["mean_rt_ms"]


def test_invariants_hold():
    fixture = load_fixture()
    bands = fixture["bands"]
    core = compute_report_core(
        fixture["trials"],
        Decimal(str(bands["higher_min"])),
        Decimal(str(bands["mixed_min"])),
    )
    assert core["total_trials"] == core["detected_trials"] + core["missed_trials"] + core["late_trials"] + core["invalid_trials"]
    assert core["valid_trials"] == core["detected_trials"] + core["missed_trials"] + core["late_trials"]
    assert core["valid_trials"] == sum(r["trials"] for r in core["regions"])


def test_no_valid_trials_gives_null_rate_not_zero():
    trials = [{"region": "UL", "trial_validity": "invalid", "response_validity": "none", "detected": False, "reaction_time_ms": None}]
    core = compute_report_core(trials, Decimal("0.8"), Decimal("0.6"))
    assert core["overall_detection_rate"] is None
    assert core["mean_rt_ms"] is None
    assert core["median_rt_ms"] is None
    for region in core["regions"]:
        if region["trials"] == 0:
            assert region["detection_rate"] is None
            assert region["band"] == "none"


def test_round_half_to_even():
    # 0.125 at 2 decimal places: half-to-even rounds to 0.12, not 0.13.
    from cv_analysis.metrics import round_half_even
    assert round_half_even(Decimal("0.125"), 2) == Decimal("0.12")
    assert round_half_even(Decimal("0.135"), 2) == Decimal("0.14")
