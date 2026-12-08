"""SPEC.md section 18.2-18.4: confirmation retest reporting. Computes the
confirmation_results report block from already-logged trials (phase = confirmation / control).
Flagging is not re-derived from a threshold here: a region is flagged exactly when it has at
least one phase = 'confirmation' trial logged for this session -- that is what "flagged"
operationally means by the time analysis runs (the scheduler already decided which regions
got confirmation trials, per section 18.2; re-deriving it here from main-phase counts could
only ever disagree with what actually happened). Mirrors
Scripts/Analysis/ReportStatistics.cs's ComputeConfirmationResults exactly (section 23.1).
"""
from typing import List, Optional, TypedDict

CANONICAL_REGIONS = ["UL", "U", "UR", "R", "BR", "B", "BL", "L"]
REGION_FULL_NAMES = {
    "UL": "Upper-left", "U": "Upper", "UR": "Upper-right", "R": "Right",
    "BR": "Bottom-right", "B": "Bottom", "BL": "Bottom-left", "L": "Left",
}


class ConfirmationTrialRow(TypedDict):
    region: str
    phase: str  # "confirmation" or "control"
    trial_validity: str  # "valid" / "invalid"
    detected: bool


def compute_confirmation_results(
    trials: List[ConfirmationTrialRow],
    confirm_min_not_detected: int,
) -> Optional[dict]:
    """Returns None when no confirmation-phase trial exists at all (SPEC 16.2:
    "confirmation_results itself is null when no region was flagged")."""
    confirmation_trials = [t for t in trials if t["phase"] == "confirmation"]
    control_trials = [t for t in trials if t["phase"] == "control"]

    if not confirmation_trials:
        return None

    flagged_regions = sorted(
        {t["region"] for t in confirmation_trials}, key=CANONICAL_REGIONS.index
    )

    regions_out = []
    for region in flagged_regions:
        region_trials = [t for t in confirmation_trials if t["region"] == region]
        valid = [t for t in region_trials if t["trial_validity"] == "valid"]
        detected = sum(1 for t in valid if t["detected"])
        not_detected = len(valid) - detected

        if len(valid) < confirm_min_not_detected:
            status = "INCONCLUSIVE"
        elif not_detected >= confirm_min_not_detected:
            status = "CONFIRMED"
        else:
            status = "NOT_CONFIRMED"

        regions_out.append({
            "region": region,
            "flagged": True,
            "confirmation_trials": len(valid),
            "detected": detected,
            "not_detected": not_detected,
            "status": status,
        })

    return {
        "regions": regions_out,
        "control_trials_shown": len(control_trials),
        "control_trials_detected": sum(1 for t in control_trials if t["detected"]),
    }
