"""SPEC.md section 10: Session Quality. Unity computes quality_flag at session end; Python
recomputes it; they must agree (golden fixtures, section 23.1). Mirrored in
QualityFlagCalculator.cs.
"""
from decimal import Decimal
from typing import NamedTuple


class QualityInputs(NamedTuple):
    total_trials: int
    invalid_trials: int
    early_exit: bool
    focus_losses: int
    stray_presses: int
    long_holds: int


def compute_quality_flag(
    inputs: QualityInputs,
    max_invalid_ratio: Decimal,
    max_focus_losses: int,
    max_stray_presses: int,
    max_long_holds: int,
) -> str:
    """Strict '>' rule, SPEC 10. "INVALID" / "WARNING" / "OK"."""
    if inputs.total_trials == 0 or inputs.early_exit:
        return "invalid"

    invalid_ratio = Decimal(inputs.invalid_trials) / Decimal(inputs.total_trials)
    if invalid_ratio > max_invalid_ratio:
        return "invalid"

    if (
        inputs.focus_losses > max_focus_losses
        or inputs.stray_presses > max_stray_presses
        or inputs.long_holds > max_long_holds
    ):
        return "warning"

    return "ok"
