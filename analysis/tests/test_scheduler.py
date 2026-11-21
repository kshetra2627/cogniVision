"""SPEC.md section 22 Step 3 exit criteria: scheduler tests. Reads the same fixture the
Unity-side SchedulerTests.cs uses (no duplicated values)."""
import json
from pathlib import Path

import pytest

from cv_analysis.pcg32 import Pcg32
from cv_analysis.scheduler import allocate_counts, build_ordered_list, generate_stimulus_sequence
from cv_analysis.scene_seed import derive as derive_scene_seed

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
FIXTURE_PATH = (
    REPO_ROOT / "unity" / "CogniVision" / "Assets" / "CogniVision" / "Tests" / "Fixtures"
    / "scheduler_test_config.json"
)
CANONICAL_REGIONS = ["UL", "U", "UR", "R", "BR", "B", "BL", "L"]


def _load_fixture():
    return json.loads(FIXTURE_PATH.read_text(encoding="utf-8"))


def test_region_allocation_50_trials_each_region_6_or_7():
    fixture = _load_fixture()
    rng = Pcg32(123, 1)
    counts = allocate_counts(fixture["trial_count"], CANONICAL_REGIONS, rng)

    assert sum(counts.values()) == fixture["trial_count"]
    for count in counts.values():
        assert 6 <= count <= 7


def test_ordered_list_no_run_exceeds_max_consecutive_across_many_seeds():
    fixture = _load_fixture()
    for seed in range(50):
        rng = Pcg32(seed, 1)
        counts = allocate_counts(fixture["trial_count"], CANONICAL_REGIONS, rng)
        ordered = build_ordered_list(
            counts, CANONICAL_REGIONS, rng,
            fixture["max_consecutive_same_region"], fixture["max_reshuffle_attempts"],
        )

        assert len(ordered) == fixture["trial_count"]
        run = 1
        for i in range(1, len(ordered)):
            run = run + 1 if ordered[i] == ordered[i - 1] else 1
            assert run <= fixture["max_consecutive_same_region"], f"seed={seed}, run of {run} at index {i}"


def _generate_full_sequence(fixture, seed):
    rng = Pcg32(seed, 1)
    counts = allocate_counts(fixture["trial_count"], CANONICAL_REGIONS, rng)
    ordered = build_ordered_list(
        counts, CANONICAL_REGIONS, rng,
        fixture["max_consecutive_same_region"], fixture["max_reshuffle_attempts"],
    )
    return generate_stimulus_sequence(
        ordered, rng,
        tuple(fixture["eccentricity_range_deg"]),
        tuple(fixture["size_range_deg"]),
        tuple(fixture["brightness_range"]),
        tuple(fixture["exposure_ms_range"]),
        tuple(fixture["inter_trial_interval_ms"]),
        fixture["angular_jitter_deg"],
    )


def test_full_sequence_same_seed_is_fully_deterministic():
    fixture = _load_fixture()
    seq_a = _generate_full_sequence(fixture, 555)
    seq_b = _generate_full_sequence(fixture, 555)
    assert seq_a == seq_b


def test_stimulus_values_stay_within_configured_ranges():
    fixture = _load_fixture()
    seq = _generate_full_sequence(fixture, 777)

    ecc_lo, ecc_hi = fixture["eccentricity_range_deg"]
    size_lo, size_hi = fixture["size_range_deg"]
    b_lo, b_hi = fixture["brightness_range"]
    exp_lo, exp_hi = fixture["exposure_ms_range"]
    iti_lo, iti_hi = fixture["inter_trial_interval_ms"]

    for t in seq:
        assert ecc_lo <= t.eccentricity_deg <= ecc_hi
        assert size_lo <= t.size_deg <= size_hi
        assert b_lo <= t.brightness <= b_hi
        assert exp_lo <= t.exposure_ms <= exp_hi
        assert iti_lo <= t.inter_trial_interval_ms <= iti_hi
        assert 0.0 <= t.angle_deg < 360.0
        assert t.asteroid_id.startswith("asteroid_0")


def test_scene_seed_differs_per_galaxy():
    random_seed = 4242
    scene_seed_a = derive_scene_seed(random_seed, "lunar_frontier")
    scene_seed_b = derive_scene_seed(random_seed, "crystal_expanse")
    assert scene_seed_a != scene_seed_b
