"""SPEC.md section 16.2: Assessment Report numeric core (rates, mean/median reaction time,
per-region stats, detection map, missed pattern). [v2.6] numeric rules: exact decimal
arithmetic, rounded with round-half-to-even; missing values are null, never 0/NaN/"".
Mirrored in ReportStatistics.cs so C# and Python produce byte-identical JSON from the same
golden fixture (section 23.1).
"""
from decimal import Decimal, ROUND_HALF_EVEN
from typing import List, Optional, TypedDict

from cv_analysis.bands import assign_band

CANONICAL_REGIONS = ["UL", "U", "UR", "R", "BR", "B", "BL", "L"]


class TrialRow(TypedDict):
    region: str
    trial_validity: str  # 'valid' / 'invalid'
    response_validity: str  # 'valid' / 'late' / 'none'
    detected: bool
    reaction_time_ms: Optional[int]


def round_half_even(value: Decimal, places: int) -> Decimal:
    quantum = Decimal(1).scaleb(-places)
    return value.quantize(quantum, rounding=ROUND_HALF_EVEN)


def round_rate(value: Decimal) -> Decimal:
    return round_half_even(value, 4)  # allow-literal: SPEC 16.2 exact "rounded to 4 decimal places"


def _rate(numerator: int, denominator: int) -> Optional[Decimal]:
    if denominator == 0:
        return None
    return round_rate(Decimal(numerator) / Decimal(denominator))


def _mean_rt(values: List[int]) -> Optional[int]:
    if not values:
        return None
    total = sum(Decimal(v) for v in values)
    mean = total / Decimal(len(values))
    return int(round_half_even(mean, 0))


def _median_rt(values: List[int]) -> Optional[int]:
    if not values:
        return None
    ordered = sorted(values)
    n = len(ordered)
    mid = n // 2
    if n % 2 == 1:
        median = Decimal(ordered[mid])
    else:
        median = (Decimal(ordered[mid - 1]) + Decimal(ordered[mid])) / Decimal(2)
    return int(round_half_even(median, 0))


class RegionStats(TypedDict):
    region: str
    trials: int
    detected: int
    missed: int
    late: int
    not_detected_share: Optional[float]
    detection_rate: Optional[float]
    mean_rt_ms: Optional[int]
    band: str


class ReportCore(TypedDict):
    total_trials: int
    valid_trials: int
    detected_trials: int
    missed_trials: int
    late_trials: int
    invalid_trials: int
    overall_detection_rate: Optional[float]
    mean_rt_ms: Optional[int]
    median_rt_ms: Optional[int]
    regions: List[RegionStats]
    detection_map: List[dict]
    missed_pattern: dict


def compute_report_core(trials: List[TrialRow], bands_higher_min: Decimal, bands_mixed_min: Decimal) -> ReportCore:
    total = len(trials)
    invalid = [t for t in trials if t["trial_validity"] == "invalid"]
    valid = [t for t in trials if t["trial_validity"] == "valid"]
    detected = [t for t in valid if t["detected"]]
    missed = [t for t in valid if t["response_validity"] == "none"]
    late = [t for t in valid if t["response_validity"] == "late"]

    overall_rate = _rate(len(detected), total - len(invalid))
    detected_rts = [t["reaction_time_ms"] for t in detected if t["reaction_time_ms"] is not None]
    mean_rt = _mean_rt(detected_rts)
    median_rt = _median_rt(detected_rts)

    regions: List[RegionStats] = []
    detection_map: List[dict] = []
    not_detected_by_region = {}
    total_not_detected = 0

    for region in CANONICAL_REGIONS:
        region_valid = [t for t in valid if t["region"] == region]
        region_detected = [t for t in region_valid if t["detected"]]
        region_missed = [t for t in region_valid if t["response_validity"] == "none"]
        region_late = [t for t in region_valid if t["response_validity"] == "late"]
        region_not_detected = len(region_missed) + len(region_late)
        not_detected_by_region[region] = region_not_detected
        total_not_detected += region_not_detected

        rate = _rate(len(region_detected), len(region_valid))
        region_rts = [t["reaction_time_ms"] for t in region_detected if t["reaction_time_ms"] is not None]
        region_mean_rt = _mean_rt(region_rts)
        band = assign_band(rate, bands_higher_min, bands_mixed_min)

        regions.append(RegionStats(
            region=region,
            trials=len(region_valid),
            detected=len(region_detected),
            missed=len(region_missed),
            late=len(region_late),
            not_detected_share=None,  # filled in below once total_not_detected is known
            detection_rate=rate,
            mean_rt_ms=region_mean_rt,
            band=band,
        ))
        detection_map.append({"region": region, "value": rate, "band": band})

    top_regions = []
    max_share = -1
    for region_stats in regions:
        region = region_stats["region"]
        not_detected = not_detected_by_region[region]
        share = _rate(not_detected, total_not_detected) if total_not_detected > 0 else None
        region_stats["not_detected_share"] = share

    if total_not_detected > 0:
        max_not_detected = max(not_detected_by_region.values())
        top_regions = [r for r in CANONICAL_REGIONS if not_detected_by_region[r] == max_not_detected]

    return ReportCore(
        total_trials=total,
        valid_trials=len(valid),
        detected_trials=len(detected),
        missed_trials=len(missed),
        late_trials=len(late),
        invalid_trials=len(invalid),
        overall_detection_rate=overall_rate,
        mean_rt_ms=mean_rt,
        median_rt_ms=median_rt,
        regions=regions,
        detection_map=detection_map,
        missed_pattern={"total_not_detected": total_not_detected, "top_regions": top_regions},
    )
