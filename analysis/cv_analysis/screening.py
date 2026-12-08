"""SPEC.md section 18.5: the per-eye screening result. Pure threshold logic over
already-computed statistics -- never reads Patient.follow_up_outcome (that field is not even
a parameter of this function, by construction, so it cannot be an input). The between-eye
check and visit-level combination are explicitly Step 13 scope (SPEC section 22: "the
dashboard screening-result card and the between-eye/visit combination function go into Step
13"), not implemented here. Reason-string ordering is fixed by
testdata/screening_fixture_01.json's "reason_ordering_convention" note, mirrored exactly by
Scripts/Analysis/ReportStatistics.cs's ComputePerEyeScreening (section 23.1).
"""
from decimal import ROUND_HALF_EVEN, Decimal
from typing import List, Optional, TypedDict

from cv_analysis.confirmation import CANONICAL_REGIONS, REGION_FULL_NAMES


class ConfirmationStatus(TypedDict):
    region: str
    status: str  # CONFIRMED / NOT_CONFIRMED / INCONCLUSIVE / NOT_TESTED


class ScreeningThresholds(TypedDict):
    hemifield_diff_min: Decimal
    min_trials_per_half: int
    overall_rate_min: Decimal


def _pct(value: Decimal) -> str:
    whole = (value * 100).to_integral_value(rounding=ROUND_HALF_EVEN)  # allow-literal: converting a rate fraction to a whole percent, a units conversion, not a tunable value
    return str(int(whole))


def compute_per_eye_screening(
    quality_flag: str,
    confirmation_statuses: List[ConfirmationStatus],
    upper_rate: Optional[Decimal],
    lower_rate: Optional[Decimal],
    valid_trials_upper: int,
    valid_trials_lower: int,
    overall_rate: Optional[Decimal],
    thresholds: ScreeningThresholds,
) -> dict:
    reasons: List[str] = []

    # Rule 1 (SPEC 18.5): REPEAT_TEST, checked first, takes priority over everything below.
    if quality_flag == "invalid":
        reasons.append("Assessment quality was INVALID")

    inconclusive_regions = sorted(
        (c["region"] for c in confirmation_statuses if c["status"] == "INCONCLUSIVE"),
        key=CANONICAL_REGIONS.index,
    )
    for region in inconclusive_regions:
        reasons.append(f"Confirmation result for {REGION_FULL_NAMES[region]} was inconclusive")

    if valid_trials_upper < thresholds["min_trials_per_half"]:
        reasons.append("Not enough valid trials in the upper half to evaluate the hemifield check")
    if valid_trials_lower < thresholds["min_trials_per_half"]:
        reasons.append("Not enough valid trials in the lower half to evaluate the hemifield check")

    if reasons:
        return {"result": "REPEAT_TEST", "reasons": reasons}

    # Rule 2 (SPEC 18.5): otherwise FURTHER_TESTS_RECOMMENDED if any sub-rule trips.
    confirmed_regions = sorted(
        (c["region"] for c in confirmation_statuses if c["status"] == "CONFIRMED"),
        key=CANONICAL_REGIONS.index,
    )
    for region in confirmed_regions:
        reasons.append(f"Confirmed reduced detection in {REGION_FULL_NAMES[region]}")

    if upper_rate is not None and lower_rate is not None:
        hemi_diff = abs(upper_rate - lower_rate)
        if hemi_diff >= thresholds["hemifield_diff_min"]:
            pct = _pct(hemi_diff)
            if lower_rate < upper_rate:
                reasons.append(f"Lower half weaker than upper half by {pct}%")
            else:
                reasons.append(f"Upper half weaker than lower half by {pct}%")

    if overall_rate is not None and overall_rate < thresholds["overall_rate_min"]:
        reasons.append(f"Overall detection rate below screening threshold ({_pct(overall_rate)}%)")

    if reasons:
        return {"result": "FURTHER_TESTS_RECOMMENDED", "reasons": reasons}

    # Rule 3: otherwise NO_FURTHER_TESTS_INDICATED.
    return {"result": "NO_FURTHER_TESTS_INDICATED", "reasons": []}
