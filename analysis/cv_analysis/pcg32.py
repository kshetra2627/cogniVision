"""PCG32 (O'Neill), per SPEC.md section 6.1: multiple independent streams, never shared.
Mirrored exactly in
unity/CogniVision/Assets/CogniVision/Scripts/Core/Random/Pcg32.cs -- both must give
identical output for the same (seed, stream_id), verified by parity tests.
"""
from __future__ import annotations

from cv_analysis import units as u

MASK32 = (1 << u.BITS_32) - 1
MASK64 = (1 << u.BITS_64) - 1


class Pcg32:
    def __init__(self, seed: int, stream_id: int):
        self._state = 0
        self._inc = ((stream_id << 1) | 1) & MASK64
        self._step()
        self._state = (self._state + seed) & MASK64
        self._step()

    def _step(self) -> int:
        old_state = self._state
        self._state = (old_state * u.PCG32_MULTIPLIER + self._inc) & MASK64
        xorshifted = (((old_state >> u.PCG32_XORSHIFT_FIRST_SHIFT) ^ old_state) >> u.PCG32_XORSHIFT_SECOND_SHIFT) & MASK32
        rot = (old_state >> u.PCG32_ROTATION_SHIFT) & u.PCG32_OUTPUT_BITS
        return ((xorshifted >> rot) | (xorshifted << ((-rot) & u.PCG32_OUTPUT_BITS))) & MASK32

    def next_uint(self) -> int:
        return self._step()

    def next_double(self) -> float:
        return self.next_uint() / u.TWO_TO_THE_32

    def uniform_float(self, lo: float, hi: float) -> float:
        return lo + self.next_double() * (hi - lo)

    def uniform_int(self, lo: int, hi: int) -> int:
        rng = hi - lo + 1
        threshold = (0x100000000 - rng) % rng
        while True:
            r = self.next_uint()
            if r >= threshold:
                return lo + (r % rng)

    def shuffle(self, items: list) -> None:
        for i in range(len(items) - 1, 0, -1):
            j = self.uniform_int(0, i)
            items[i], items[j] = items[j], items[i]
