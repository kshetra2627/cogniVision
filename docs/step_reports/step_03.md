# Step 3 — Assessment Core (pure C#)

Date: 2026-11-21 (session resumed after a gap; Step 2 was already committed and verified
clean at the start of this step)

## What was built

- **`Scripts/Core/Random/IRandom.cs` / `Pcg32.cs`** + **`analysis/cv_analysis/pcg32.py`**:
  O'Neill's PCG32 with arbitrary independent streams (seed, streamId), `NextUInt`,
  `NextDouble`, `UniformFloat`, unbiased `UniformInt` (rejection sampling), Fisher-Yates
  `Shuffle`. Implemented identically in C# and Python; cross-language agreement proven by
  `testdata/pcg32_vectors.json` (generated from the Python side; the C# EditMode test reads
  the same file and reproduces every vector).
- **`Scripts/Core/Random/SceneSeed.cs`** + **`analysis/cv_analysis/scene_seed.py`**: SPEC
  §3.4's `scene_seed` derivation (SHA-256 of `"<random_seed>|scene|<galaxy_id>"`, first 8
  bytes as big-endian uint64, masked). Cross-checked against an independent `openssl dgst
  -sha256` computation (not just self-consistency) before trusting it.
- **`Scripts/Core/Scheduling/RegionAllocator.cs`** + mirror in `scheduler.py`: §6.2 region
  count allocation (equal distribution, extras assigned via a PRNG-shuffled tie-break) and
  §6.3 order-building with run-repair (swap-based, up to 100 reshuffle attempts, throws if
  still impossible).
- **`Scripts/Core/Scheduling/StimulusSequenceGenerator.cs`** + mirror: §6.4's fixed draw
  order (angle, eccentricity, size, brightness, exposure_ms, ITI, asteroid_id), locked and
  documented in `DECISIONS.md` per the spec's own instruction.
- **`Tests/Fixtures/scheduler_test_config.json`**: the one JSON test fixture (SPEC §0.3),
  read by both `SchedulerTests.cs` and `test_scheduler.py` (Python reads the same file —
  no duplicated values).

## Exact test commands and results

```
"...\Unity.exe" ... -runTests -testPlatform EditMode ...
  → 80/80 passed, 0 failed (69 from Steps 0-2 + 5 Pcg32Tests + 1 Pcg32ParityTests
    + 5 SchedulerTests)

"...\Unity.exe" ... -runTests -testPlatform PlayMode ...
  → 3/5 passed, 0 failed, 2 skipped (same pre-existing Unity package "unstable" skips)

analysis/.venv/Scripts/python.exe -m pytest -v   (run from analysis/)
  → 56/56 passed (added: 6 test_pcg32.py + 5 test_scheduler.py)

python tools/generate.py --check   → no drift
python tools/check_hardcoding.py   → passed, 0 findings (2 documented allow-literal
  exceptions carried over from Step 2, unchanged)
```

## Determinism / stream-independence / scheduler proof points

- Same `(seed, stream)` → byte-identical PCG32 output over 100 draws.
- Different stream IDs with the same numeric seed → different sequences; heavy consumption
  of stream 2 never perturbs stream 1's output for the same seed (verified directly).
- 50-trial region allocation → every region gets 6 or 7 trials (sum = 50), confirmed across
  a fixed seed; no run longer than `max_consecutive_same_region` (2) across 50 different
  seeds, each producing a full 50-trial ordering.
- Full stimulus sequence is bit-for-bit reproducible for the same seed; every value (angle,
  eccentricity, size, brightness, exposure, ITI) stays inside its configured range across a
  full sequence.
- `scene_seed` differs for different `galaxy_id` with the same `random_seed`, and — by
  construction, since neither `RegionAllocator` nor `StimulusSequenceGenerator` take a
  galaxy parameter at all — changing galaxy can never change stream-1 values (SPEC §6.1).

## A real bug caught and fixed along the way

`SchedulerTests.cs` initially failed to compile: `Is.InRange(0.0, 360.0).Using(Comparer
<double>.Default)` is ambiguous between two NUnit `RangeConstraint.Using` overloads. The
`.Using(...)` call was unnecessary in the first place (plain `Is.InRange` is sufficient for
`double`); removed it rather than working around the ambiguity.

## What I did NOT test

- Behavior when `max_consecutive_same_region` or the trial count makes run-repair
  genuinely impossible (the "reject the config" path) — not exercised; would need a
  deliberately pathological fixture (e.g. `trial_count=8` with only 2 distinct regions
  allowed) to trigger, and SPEC doesn't require this edge case to be hit, only handled.
- Performance of `RegionAllocator.BuildOrderedList`'s repair loop at scale — not a concern
  at `trial_count=50`, not benchmarked.
- Galaxy catalog loading/validation (SPEC §3.4's `galaxy_catalog.json` schema and
  "every galaxy × rocket skin must pass §11.5/§11.6/§11.8" startup validation) — that's
  content that doesn't exist until step 9 (Lunar Frontier); only the `scene_seed`
  derivation formula itself (which doesn't need a catalog) was built now.

## Manual checks

None for this step — all new logic is pure C#/Python, verified by EditMode/pytest.

Committing and continuing autonomously to Step 4.
