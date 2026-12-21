"""SPEC.md section 18.5: the per-eye screening result, plus (Step 13) the between-eye check
and visit-level combination function. Both are pure threshold logic over already-computed
statistics -- never reads Patient.follow_up_outcome (that field is not even a parameter of
either function, by construction, so it cannot be an input). Reason-string ordering is fixed
by testdata/screening_fixture_01.json's "reason_ordering_convention" note, mirrored exactly by
Scripts/Analysis/ReportStatistics.cs's ComputePerEyeScreening/ComputeVisitScreening (section
23.1). [v2.13] compute_visit_screening is the ONE function called by both the Results
Dashboard and export code paths to get a visit result (SPEC 18.5 "One function, every
surface.") -- never re-derived or reworded by either caller.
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
    between_eye_diff_min: Decimal


class EyeScreeningResult(TypedDict):
    result: str  # FURTHER_TESTS_RECOMMENDED / NO_FURTHER_TESTS_INDICATED / REPEAT_TEST
    reasons: List[str]
    overall_rate: Optional[Decimal]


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
    control_trials_shown: int = 0,
    control_trials_detected: int = 0,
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

    # PROVISIONAL rule, HUMAN_CHECKS 2026-12-20 (DECISIONS.md): SPEC 18.5 has no rule for
    # near-zero engagement. "A person who never responds can't be told apart from total
    # field loss" -- an overall detection rate at or below min_engagement_rate (default
    # 0.05), or every control trial missed (control trials are drawn from unflagged
    # regions specifically because a patient paying attention should detect them easily),
    # is too unreliable to call a result either way and must require a repeat instead.
    min_engagement_rate = thresholds.get("min_engagement_rate", Decimal("0.05"))  # allow-literal: PROVISIONAL default, see DECISIONS.md
    if overall_rate is not None and overall_rate <= min_engagement_rate:
        reasons.append(f"Almost no responses were detected ({_pct(overall_rate)}%); too unreliable to distinguish from a genuine total field loss")
    if control_trials_shown > 0 and control_trials_detected == 0:
        reasons.append("Every control trial (an easy, unflagged region) was missed; the result is not reliable")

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


def compute_visit_screening(
    this_eye_result: EyeScreeningResult,
    fellow_eye_result: Optional[EyeScreeningResult],
    within_visit_window: bool,
    thresholds: ScreeningThresholds,
) -> dict:
    """SPEC 18.5 "Between-eye check" and "Visit result". Pure, stateless function of two
    already-computed per-eye results (never does its own DB access, never stored anywhere --
    SPEC 18.5 "computed on demand ... by every place that shows a visit result"). Called once
    per eye, from that eye's perspective: `this_eye_result` is the eye whose card/row is being
    shown, `fellow_eye_result` is the other eye's already-computed per-eye result (or None if
    no fellow-eye session exists for this patient at all).

    When there is no fellow eye, or the two sessions were not started within
    `visit_window_hours` of each other, the "visit result" is just this eye's own result
    (SPEC 18.5: "the visit result is reported as just that one eye's own result") -- no
    between-eye check runs at all in that case.

    When both exist and are within the visit window, the combined visit result is computed
    per the fixed priority (SPEC 18.5 "Visit result"): FURTHER_TESTS_RECOMMENDED (either eye's
    per-eye result was that, or the between-eye rate difference trips) beats REPEAT_TEST
    (either eye's per-eye result was that) beats NO_FURTHER_TESTS_INDICATED. The between-eye
    reason sentence's wording is fixed regardless of call order (SPEC 20/23.5 fixture:
    "Right eye and left eye detection rates differ by N%")."""
    if fellow_eye_result is None or not within_visit_window:
        return {"result": this_eye_result["result"], "reasons": list(this_eye_result["reasons"])}

    recommended_reasons: List[str] = []
    if this_eye_result["result"] == "FURTHER_TESTS_RECOMMENDED":
        recommended_reasons.extend(this_eye_result["reasons"])
    if fellow_eye_result["result"] == "FURTHER_TESTS_RECOMMENDED":
        recommended_reasons.extend(fellow_eye_result["reasons"])

    this_rate = this_eye_result.get("overall_rate")
    fellow_rate = fellow_eye_result.get("overall_rate")
    if this_rate is not None and fellow_rate is not None:
        diff = abs(this_rate - fellow_rate)
        if diff >= thresholds["between_eye_diff_min"]:
            recommended_reasons.append(f"Right eye and left eye detection rates differ by {_pct(diff)}%")

    if recommended_reasons:
        return {"result": "FURTHER_TESTS_RECOMMENDED", "reasons": recommended_reasons}

    repeat_reasons: List[str] = []
    if this_eye_result["result"] == "REPEAT_TEST":
        repeat_reasons.extend(this_eye_result["reasons"])
    if fellow_eye_result["result"] == "REPEAT_TEST":
        repeat_reasons.extend(fellow_eye_result["reasons"])
    if repeat_reasons:
        return {"result": "REPEAT_TEST", "reasons": repeat_reasons}

    return {"result": "NO_FURTHER_TESTS_INDICATED", "reasons": []}
