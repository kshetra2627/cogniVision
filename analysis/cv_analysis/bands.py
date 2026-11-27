"""SPEC.md section 14.4: display bands (not medical thresholds). One shared function
(mirrored in C# BandAssigner.cs), boundaries read from the config `bands` block."""
from decimal import Decimal
from typing import Optional


def assign_band(rate: Optional[Decimal], higher_min: Decimal, mixed_min: Decimal) -> str:
    """rate is None (no valid trials) -> "none". Otherwise "higher" / "mixed" / "lower"."""
    if rate is None:
        return "none"
    if rate >= higher_min:
        return "higher"
    if rate >= mixed_min:
        return "mixed"
    return "lower"
