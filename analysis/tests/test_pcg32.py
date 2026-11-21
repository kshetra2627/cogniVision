"""SPEC.md section 22 Step 3 exit criteria: determinism and stream-independence. Also
reproduces testdata/pcg32_vectors.json (which this file's seed data generated), proving the
fixture matches on rerun; the Unity-side EditMode test reads the same fixture for
cross-language parity."""
import json
from pathlib import Path

import pytest

from cv_analysis.pcg32 import Pcg32

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
VECTORS_PATH = REPO_ROOT / "testdata" / "pcg32_vectors.json"


def test_same_seed_and_stream_produces_identical_sequence():
    a = Pcg32(42, 1)
    b = Pcg32(42, 1)
    for _ in range(100):
        assert a.next_uint() == b.next_uint()


def test_different_streams_same_seed_produce_different_sequences():
    stream1 = Pcg32(42, 1)
    stream2 = Pcg32(42, 2)
    seq1 = [stream1.next_uint() for _ in range(20)]
    seq2 = [stream2.next_uint() for _ in range(20)]
    assert seq1 != seq2


def test_reading_from_one_stream_never_affects_another():
    stream1_a = Pcg32(7, 1)
    stream2 = Pcg32(7, 2)
    for _ in range(1000):
        stream2.next_uint()
    stream1_b = Pcg32(7, 1)
    for _ in range(50):
        assert stream1_a.next_uint() == stream1_b.next_uint()


def test_uniform_int_stays_within_range_and_covers_both_ends():
    rng = Pcg32(1, 1)
    saw_min = saw_max = False
    for _ in range(2000):
        v = rng.uniform_int(5, 10)
        assert 5 <= v <= 10
        if v == 5:
            saw_min = True
        if v == 10:
            saw_max = True
    assert saw_min and saw_max


def test_shuffle_is_deterministic_for_same_seed():
    list_a = [1, 2, 3, 4, 5, 6, 7, 8]
    list_b = [1, 2, 3, 4, 5, 6, 7, 8]
    Pcg32(99, 1).shuffle(list_a)
    Pcg32(99, 1).shuffle(list_b)
    assert list_a == list_b


def test_reproduces_cross_language_parity_vectors():
    vectors = json.loads(VECTORS_PATH.read_text(encoding="utf-8"))["vectors"]
    for v in vectors:
        rng = Pcg32(v["seed"], v["stream"])
        outputs = [rng.next_uint() for _ in range(10)]
        assert outputs == v["first_10_uint"]
