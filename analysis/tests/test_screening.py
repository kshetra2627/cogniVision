"""SPEC.md section 23.1: golden fixture test for the per-eye screening result (section
18.5) and, [v2.13, Step 13] the between-eye check / visit-level combination function
(compute_visit_screening). Must match C# ConfirmationAndScreeningStatisticsTests.cs exactly,
both built from testdata/screening_fixture_01.json."""
import json
from decimal import Decimal
from pathlib import Path

import pytest

from cv_analysis.screening import compute_per_eye_screening, compute_visit_screening

FIXTURE_PATH = Path(__file__).resolve().parent.parent.parent / "testdata" / "screening_fixture_01.json"


def load_fixture():
    with FIXTURE_PATH.open("r", encoding="utf-8") as f:
        return json.load(f)


def _decimal_or_none(value):
    return Decimal(str(value)) if value is not None else None


FIXTURE = load_fixture()
THRESHOLDS = {
    "hemifield_diff_min": Decimal(str(FIXTURE["thresholds"]["hemifield_diff_min"])),
    "min_trials_per_half": FIXTURE["thresholds"]["min_trials_per_half"],
    "overall_rate_min": Decimal(str(FIXTURE["thresholds"]["overall_rate_min"])),
    "between_eye_diff_min": Decimal(str(FIXTURE["thresholds"]["between_eye_diff_min"])),
    "min_engagement_rate": Decimal(str(FIXTURE["thresholds"]["min_engagement_rate"])),
}


def _eye_result(data):
    if data is None:
        return None
    return {
        "result": data["result"],
        "reasons": list(data["reasons"]),
        "overall_rate": _decimal_or_none(data.get("overall_rate")),
    }


@pytest.mark.parametrize("case", FIXTURE["per_eye_cases"], ids=lambda c: c["case"])
def test_per_eye_screening_golden_fixture(case):
    inputs = case["input"]
    result = compute_per_eye_screening(
        quality_flag=inputs["quality_flag"],
        confirmation_statuses=inputs["confirmation_statuses"],
        upper_rate=_decimal_or_none(inputs["upper_rate"]),
        lower_rate=_decimal_or_none(inputs["lower_rate"]),
        valid_trials_upper=inputs["valid_trials_upper"],
        valid_trials_lower=inputs["valid_trials_lower"],
        overall_rate=_decimal_or_none(inputs["overall_rate"]),
        thresholds=THRESHOLDS,
        control_trials_shown=inputs.get("control_trials_shown", 0),
        control_trials_detected=inputs.get("control_trials_detected", 0),
    )
    assert result["result"] == case["expected"]["result"]
    assert result["reasons"] == case["expected"]["reasons"]


def test_reasons_non_empty_iff_not_no_further_tests_indicated():
    for case in FIXTURE["per_eye_cases"]:
        inputs = case["input"]
        result = compute_per_eye_screening(
            quality_flag=inputs["quality_flag"],
            confirmation_statuses=inputs["confirmation_statuses"],
            upper_rate=_decimal_or_none(inputs["upper_rate"]),
            lower_rate=_decimal_or_none(inputs["lower_rate"]),
            valid_trials_upper=inputs["valid_trials_upper"],
            valid_trials_lower=inputs["valid_trials_lower"],
            overall_rate=_decimal_or_none(inputs["overall_rate"]),
            thresholds=THRESHOLDS,
        )
        assert (len(result["reasons"]) > 0) == (result["result"] != "NO_FURTHER_TESTS_INDICATED")


def test_follow_up_outcome_is_not_a_function_parameter():
    """SPEC 18.5 'What this is not': proven by construction -- the function signature has
    no follow_up_outcome parameter at all, so it cannot be an input to any case above."""
    import inspect
    params = inspect.signature(compute_per_eye_screening).parameters
    assert "follow_up_outcome" not in params
    params2 = inspect.signature(compute_visit_screening).parameters
    assert "follow_up_outcome" not in params2


@pytest.mark.parametrize("case", FIXTURE["visit_cases"], ids=lambda c: c["case"])
def test_visit_screening_golden_fixture(case):
    within_window = case["within_visit_window"]
    left = _eye_result(case["left_eye"])
    right = _eye_result(case["right_eye"])

    if "expected" in case:
        # Single combined visit result -- symmetric: computing from either eye's
        # perspective must give the identical result (SPEC 18.5 "One function, every
        # surface" implies a well-defined, order-independent combination).
        result_from_right = compute_visit_screening(right, left, within_window, THRESHOLDS)
        assert result_from_right["result"] == case["expected"]["result"]
        assert result_from_right["reasons"] == case["expected"]["reasons"]

        if left is not None:
            result_from_left = compute_visit_screening(left, right, within_window, THRESHOLDS)
            assert result_from_left["result"] == case["expected"]["result"]
    else:
        # Outside the visit window: each eye reports its own result only, computed from
        # that eye's own perspective (no between-eye check at all).
        result_left = compute_visit_screening(left, right, within_window, THRESHOLDS)
        assert result_left["result"] == case["expected_left"]["result"]
        assert result_left["reasons"] == case["expected_left"]["reasons"]

        result_right = compute_visit_screening(right, left, within_window, THRESHOLDS)
        assert result_right["result"] == case["expected_right"]["result"]
        assert result_right["reasons"] == case["expected_right"]["reasons"]


def test_visit_screening_no_db_access_pure_function():
    """SPEC 18.5: 'no DB access of their own' -- proven by construction: the function takes
    only already-computed per-eye result dicts and primitive flags/thresholds, never a patient
    id, session id or database handle."""
    import inspect
    params = list(inspect.signature(compute_visit_screening).parameters)
    assert params == ["this_eye_result", "fellow_eye_result", "within_visit_window", "thresholds"]
