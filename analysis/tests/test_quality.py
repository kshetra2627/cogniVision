"""SPEC.md section 23.2 "Quality" acceptance scenarios and section 10 rule."""
from decimal import Decimal

from cv_analysis.quality import compute_quality_flag, QualityInputs

DEFAULTS = dict(max_invalid_ratio=Decimal("0.10"), max_focus_losses=2, max_stray_presses=20, max_long_holds=3)


def flag(**kwargs):
    inputs = QualityInputs(
        total_trials=kwargs.pop("total_trials", 50),
        invalid_trials=kwargs.pop("invalid_trials", 0),
        early_exit=kwargs.pop("early_exit", False),
        focus_losses=kwargs.pop("focus_losses", 0),
        stray_presses=kwargs.pop("stray_presses", 0),
        long_holds=kwargs.pop("long_holds", 0),
    )
    return compute_quality_flag(inputs, **DEFAULTS)


def test_zero_trials_is_invalid():
    assert flag(total_trials=0) == "invalid"


def test_early_exit_is_invalid_with_zero_invalid_trials():
    assert flag(early_exit=True, invalid_trials=0) == "invalid"


def test_invalid_ratio_over_ten_percent_is_invalid_regardless_of_other_counts():
    # 6/50 = 12% > 10%, but focus_losses/stray_presses/long_holds are all well within limits.
    assert flag(invalid_trials=6, focus_losses=0, stray_presses=0, long_holds=0) == "invalid"


def test_focus_losses_over_two_is_warning():
    assert flag(focus_losses=3) == "warning"


def test_stray_presses_over_twenty_is_warning():
    assert flag(stray_presses=21) == "warning"


def test_long_holds_over_three_is_warning():
    assert flag(long_holds=4) == "warning"


def test_everything_within_limits_is_ok():
    assert flag(invalid_trials=2, focus_losses=2, stray_presses=20, long_holds=3) == "ok"


def test_strict_greater_than_boundary():
    # Exactly at the limits must still be OK (strict '>' rule, SPEC 10).
    assert flag(invalid_trials=5, focus_losses=2, stray_presses=20, long_holds=3) == "ok"  # 5/50 = 10%, not > 10%
