"""SPEC.md section 16: builds the full Assessment Report envelope from DB rows already
read by analyze.py. Pure function of its inputs so it is unit-testable without a database.
"""
import datetime
from decimal import Decimal
from typing import List, Optional

from cv_analysis.metrics import compute_report_core, TrialRow
from cv_analysis.quality import compute_quality_flag, QualityInputs

SCHEMA_VERSION = "2.1"  # allow-literal: SPEC 16.2 example envelope; bumped only with a spec-approved change
ANALYSIS_VERSION = "1.0"


def _decimal_or_none(value: Optional[Decimal]) -> Optional[float]:
    """JSON has no Decimal type; convert at the very last step, after all rounding is
    already done in exact decimal arithmetic (SPEC 16.2 numeric rules)."""
    return float(value) if value is not None else None


def build_report(
    session_id: str,
    patient_id: str,
    mode: str,
    platform: str,
    quality_flag: str,
    trials: List[TrialRow],
    bands_higher_min: Decimal,
    bands_mixed_min: Decimal,
    quality_section: dict,
    provenance: dict,
    comparison: Optional[dict] = None,
) -> dict:
    core = compute_report_core(trials, bands_higher_min, bands_mixed_min)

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
        "comparison": comparison,
        "warnings": [],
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
