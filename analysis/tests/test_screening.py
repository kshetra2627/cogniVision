"""SPEC.md section 23.1: golden fixture test for the per-eye screening result (section
18.5). Must match C# ReportStatisticsTests.cs's PerEyeScreening tests exactly, both built
from testdata/screening_fixture_01.json. Only per_eye_cases are exercised here -- visit_cases
test the between-eye/visit combination function, which is Step 13 scope (SPEC section 22),
not implemented yet."""
import json
from decimal import Decimal
from pathlib import Path

import pytest

from cv_analysis.screening import compute_per_eye_screening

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
