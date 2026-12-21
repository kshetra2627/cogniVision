"""SPEC.md section 16: builds the full Assessment Report envelope from DB rows already
read by analyze.py. Pure function of its inputs so it is unit-testable without a database.
"""
import datetime
from decimal import Decimal
from typing import List, Optional

from cv_analysis.confirmation import compute_confirmation_results
from cv_analysis.metrics import compute_report_core, TrialRow
from cv_analysis.quality import compute_quality_flag, QualityInputs
from cv_analysis.screening import compute_per_eye_screening

SCHEMA_VERSION = "2.1"  # allow-literal: SPEC 16.2 example envelope; bumped only with a spec-approved change
ANALYSIS_VERSION = "1.0"

# SPEC 18.5: upper pools UL/U/UR, lower pools BL/B/BR; L and R sit on the horizontal
# meridian and are excluded from this specific comparison (they still appear everywhere
# else, section 9/18.4).
_UPPER_HEMIFIELD_REGIONS = {"UL", "U", "UR"}
_LOWER_HEMIFIELD_REGIONS = {"BL", "B", "BR"}


def _hemifield_rate_and_count(region_stats: list, regions: set):
    detected = sum(r["detected"] for r in region_stats if r["region"] in regions)
    valid = sum(r["trials"] for r in region_stats if r["region"] in regions)
    rate = (Decimal(detected) / Decimal(valid)).quantize(Decimal("0.0001")) if valid > 0 else None  # allow-literal: SPEC 16.2 exact "rounded to 4 decimal places"
    return rate, valid


def _decimal_or_none(value: Optional[Decimal]) -> Optional[float]:
    """JSON has no Decimal type; convert at the very last step, after all rounding is
    already done in exact decimal arithmetic (SPEC 16.2 numeric rules)."""
    return float(value) if value is not None else None


def build_report(
    session_id: str,
    patient_id: str,
    mode: str,
    eye: str,
    platform: str,
    quality_flag: str,
    trials: List[TrialRow],
    bands_higher_min: Decimal,
    bands_mixed_min: Decimal,
    quality_section: dict,
    provenance: dict,
    confirm_min_not_detected: int,
    screening_thresholds: Optional[dict],
    comparison: Optional[dict] = None,
) -> dict:
    # SPEC 18.4: main-phase statistics use phase = main trials only, unchanged in shape from
    # pre-18.2 sessions. Trials logged before Trial.phase existed have no "phase" key at all
    # and are treated as main (Migration0002 backfills the column itself to "main" for the
    # same historical reason -- see DECISIONS.md).
    main_trials = [t for t in trials if t.get("phase", "main") == "main"]
    other_trials = [t for t in trials if t.get("phase", "main") != "main"]

    core = compute_report_core(main_trials, bands_higher_min, bands_mixed_min)

    confirmation_results = compute_confirmation_results(other_trials, confirm_min_not_detected)

    screening = None
    warnings = []
    if mode == "assessment" and eye == "not_recorded":
        # Not a SPEC rule (eye did not exist in SPEC's original model); a direct
        # implementation of the user's 2026-12-08 instruction: never guess an eye, and
        # never compute a per-eye screening result keyed to an eye we do not know.
        warnings.append("screening not computed: Session.eye is not recorded for this session")
    elif mode == "assessment" and (confirm_min_not_detected is None or screening_thresholds is None):
        # Defensive: a config_snapshot from before the confirmation/screening blocks
        # existed (or a test fixture that predates them). Never crash -- degrade to no
        # screening block, same as the eye-not-recorded case above.
        warnings.append("screening not computed: confirmation/screening config missing from this session's config_snapshot")
    elif mode == "assessment":
        confirmation_statuses = [
            {"region": r["region"], "status": r["status"]} for r in confirmation_results["regions"]
        ] if confirmation_results else []
        upper_rate, valid_upper = _hemifield_rate_and_count(core["regions"], _UPPER_HEMIFIELD_REGIONS)
        lower_rate, valid_lower = _hemifield_rate_and_count(core["regions"], _LOWER_HEMIFIELD_REGIONS)

        per_eye = compute_per_eye_screening(
            quality_flag=quality_flag,
            confirmation_statuses=confirmation_statuses,
            upper_rate=upper_rate,
            lower_rate=lower_rate,
            valid_trials_upper=valid_upper,
            valid_trials_lower=valid_lower,
            overall_rate=core["overall_detection_rate"],
            thresholds=screening_thresholds,
            control_trials_shown=confirmation_results["control_trials_shown"] if confirmation_results else 0,
            control_trials_detected=confirmation_results["control_trials_detected"] if confirmation_results else 0,
        )
        screening = {
            "result": per_eye["result"],
            "reasons": per_eye["reasons"],
            "hemifield": {
                "upper_rate": _decimal_or_none(upper_rate),
                "lower_rate": _decimal_or_none(lower_rate),
                "valid_trials_upper": valid_upper,
                "valid_trials_lower": valid_lower,
            },
            "thresholds_provisional": True,
        }
    # mode == "training": no screening block at all (SPEC 19.3 -- training sessions never
    # compute any assessment statistic, screening included).

    regions_out = []
    detection_map_out = []
    for region_stats in core["regions"]:
        regions_out.append({
            "region": region_stats["region"],
            "trials": region_stats["trials"],
            "detected": region_stats["detected"],
            "missed": region_stats["missed"],
            "late": region_stats["late"],
            "not_detected_share": _decimal_or_none(region_stats["not_detected_share"]),
            "detection_rate": _decimal_or_none(region_stats["detection_rate"]),
            "mean_rt_ms": region_stats["mean_rt_ms"],
            "band": region_stats["band"],
        })
    for entry in core["detection_map"]:
        detection_map_out.append({
            "region": entry["region"],
            "value": _decimal_or_none(entry["value"]),
            "band": entry["band"],
        })

    return {
        "schema_version": SCHEMA_VERSION,
        "analysis_version": ANALYSIS_VERSION,
        "config_version": provenance.get("config_version"),
        "generated_at": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
        "session_id": session_id,
        "patient_id": patient_id,
        "mode": mode,
        "eye": eye,
        "platform": platform,
        "quality_flag": quality_flag,
        "quality": quality_section,
        "provenance": provenance,
        "total_trials": core["total_trials"],
        "valid_trials": core["valid_trials"],
        "detected_trials": core["detected_trials"],
        "missed_trials": core["missed_trials"],
        "late_trials": core["late_trials"],
        "invalid_trials": core["invalid_trials"],
        "overall_detection_rate": _decimal_or_none(core["overall_detection_rate"]),
        "mean_rt_ms": core["mean_rt_ms"],
        "median_rt_ms": core["median_rt_ms"],
        "regions": regions_out,
        "detection_map": detection_map_out,
        "missed_pattern": core["missed_pattern"],
        "confirmation_results": confirmation_results,
        "screening": screening,
        "comparison": comparison,
        "warnings": warnings,
    }


def recompute_quality_flag(
    total_trials: int,
    invalid_trials: int,
    early_exit: bool,
    focus_losses: int,
    stray_presses: int,
    long_holds: int,
    max_invalid_ratio: Decimal,
    max_focus_losses: int,
    max_stray_presses: int,
    max_long_holds: int,
) -> str:
    inputs = QualityInputs(
        total_trials=total_trials,
        invalid_trials=invalid_trials,
        early_exit=early_exit,
        focus_losses=focus_losses,
        stray_presses=stray_presses,
        long_holds=long_holds,
    )
    return compute_quality_flag(inputs, max_invalid_ratio, max_focus_losses, max_stray_presses, max_long_holds)
