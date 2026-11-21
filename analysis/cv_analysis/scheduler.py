"""SPEC.md sections 6.2 (region allocation), 6.3 (order + run repair), 6.4 (fixed draw
order). Mirrored exactly in
unity/CogniVision/Assets/CogniVision/Scripts/Core/Scheduling/{RegionAllocator,
StimulusSequenceGenerator}.cs.
"""
from __future__ import annotations

from dataclasses import dataclass

from cv_analysis import units as u
from cv_analysis.pcg32 import Pcg32

REGION_CENTER_DEG = {
    "UL": u.REGION_CENTER_UL, "U": u.REGION_CENTER_U, "UR": u.REGION_CENTER_UR, "R": u.REGION_CENTER_R,
    "BR": u.REGION_CENTER_BR, "B": u.REGION_CENTER_B, "BL": u.REGION_CENTER_BL, "L": u.REGION_CENTER_L,
}


def allocate_counts(trial_count: int, canonical_regions: list[str], rng: Pcg32) -> dict[str, int]:
    """SPEC 6.2."""
    base_count = trial_count // len(canonical_regions)
    extra = trial_count % len(canonical_regions)

    counts = {r: base_count for r in canonical_regions}

    shuffled = list(canonical_regions)
    rng.shuffle(shuffled)
    for i in range(extra):
        counts[shuffled[i]] += 1

    return counts


def _run_length_at(items: list[str], idx: int) -> int:
    v = items[idx]
    start = idx
    while start > 0 and items[start - 1] == v:
        start -= 1
    end = idx
    while end < len(items) - 1 and items[end + 1] == v:
        end += 1
    return end - start + 1


def _try_repair(items: list[str], max_consecutive: int) -> bool:
    for i in range(len(items)):
        if _run_length_at(items, i) <= max_consecutive:
            continue
        fixed_here = False
        for j in range(i + 1, len(items)):
            if items[j] == items[i]:
                continue
            items[i], items[j] = items[j], items[i]
            if _run_length_at(items, i) <= max_consecutive and _run_length_at(items, j) <= max_consecutive:
                fixed_here = True
                break
            items[i], items[j] = items[j], items[i]  # revert
        if not fixed_here:
            return False
    return True


def build_ordered_list(
    counts: dict[str, int], canonical_regions: list[str], rng: Pcg32,
    max_consecutive_same_region: int, max_reshuffle_attempts: int,
) -> list[str]:
    """SPEC 6.3."""
    items: list[str] = []
    for r in canonical_regions:
        items.extend([r] * counts[r])

    rng.shuffle(items)

    for _ in range(max_reshuffle_attempts):
        if _try_repair(items, max_consecutive_same_region):
            return items
        rng.shuffle(items)

    raise RuntimeError(
        f"Could not satisfy max_consecutive_same_region={max_consecutive_same_region} "
        f"after {max_reshuffle_attempts} attempts."
    )


@dataclass(frozen=True)
class TrialStimulus:
    region: str
    angle_deg: float
    eccentricity_deg: float
    size_deg: float
    brightness: float
    exposure_ms: int
    inter_trial_interval_ms: int
    asteroid_id: str


def _normalize_360(angle_deg: float) -> float:
    a = angle_deg % u.FULL_TURN_DEG
    if a < 0:
        a += u.FULL_TURN_DEG
    return a


def generate_stimulus_sequence(
    ordered_regions: list[str], stream1: Pcg32,
    eccentricity_range_deg: tuple[float, float], size_range_deg: tuple[float, float],
    brightness_range: tuple[float, float], exposure_ms_range: tuple[int, int],
    inter_trial_interval_ms_range: tuple[int, int], angular_jitter_deg: float,
) -> list[TrialStimulus]:
    """SPEC 6.4: fixed draw order, per trial: angle, eccentricity, size, brightness,
    exposure_ms, inter_trial_interval_ms, asteroid_id."""
    result: list[TrialStimulus] = []

    for region in ordered_regions:
        center = REGION_CENTER_DEG[region]
        angle = stream1.uniform_float(center - angular_jitter_deg, center + angular_jitter_deg)
        angle = _normalize_360(angle)

        eccentricity = stream1.uniform_float(*eccentricity_range_deg)
        size = stream1.uniform_float(*size_range_deg)
        brightness = stream1.uniform_float(*brightness_range)
        exposure_ms = stream1.uniform_int(*exposure_ms_range)
        iti = stream1.uniform_int(*inter_trial_interval_ms_range)

        asteroid_index = stream1.uniform_int(1, u.TARGET_ASTEROID_VARIANT_COUNT)
        asteroid_id = f"asteroid_{asteroid_index:02d}"

        result.append(TrialStimulus(region, angle, eccentricity, size, brightness, exposure_ms, iti, asteroid_id))

    return result
