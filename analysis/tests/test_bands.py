"""SPEC.md section 14.4: display bands."""
from decimal import Decimal

from cv_analysis.bands import assign_band

HIGHER_MIN = Decimal("0.8")
MIXED_MIN = Decimal("0.6")


def test_none_when_no_rate():
    assert assign_band(None, HIGHER_MIN, MIXED_MIN) == "none"


def test_higher_at_and_above_threshold():
    assert assign_band(Decimal("0.8"), HIGHER_MIN, MIXED_MIN) == "higher"
    assert assign_band(Decimal("1.0"), HIGHER_MIN, MIXED_MIN) == "higher"


def test_mixed_between_thresholds():
    assert assign_band(Decimal("0.6"), HIGHER_MIN, MIXED_MIN) == "mixed"
    assert assign_band(Decimal("0.79"), HIGHER_MIN, MIXED_MIN) == "mixed"


def test_lower_below_mixed_threshold():
    assert assign_band(Decimal("0.59"), HIGHER_MIN, MIXED_MIN) == "lower"
    assert assign_band(Decimal("0.0"), HIGHER_MIN, MIXED_MIN) == "lower"
