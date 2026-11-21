# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. Autonomous mode is active (see `docs/DECISIONS.md`, 2026-10-25 entry) — do not stop
between steps unless one of the stop conditions in that entry applies.

## Status: not stopped. Proceeding to Step 4.

## Current step
Step 3 complete, about to commit. Moving to Step 4.

## Done
- Step 0: Foundation — Unity 6.3 LTS project (6000.3.27f1, URP, Linear), asmdef layout with
  Assessment/Adventure separation proven, config/schema skeleton, `tools/generate.py` +
  `check_hardcoding.py`, Python analysis venv. Project lives at `C:\Dev\CogniVision` (moved
  out of OneDrive — see DECISIONS.md for why).
- Step 1: Dependency spike — SQLCipher-4-compatible encryption via SQLite3MC (substituted
  for the deprecated/CVE-affected SPEC-named package, user-approved), proven bidirectionally
  with Python's real `sqlcipher3`; CV-AE1 implemented independently in C# and Python against
  OpenSSL-generated vectors; Input System timing measured and confirmed to share
  `Time.realtimeSinceStartupAsDouble`'s base. SPEC.md 2.2/4.1 updated to `[v2.11]`. Committed
  `5d1addd`.
- Step 2: Config + display + geometry — hand-rolled JSON parser + schema validator (no
  engine refs, no extra package), `ConfigLoader` with clinician-facing file+key error
  messages, `assessment_laptop.json`/`laptop_display_default.json` + schemas, `VisualAngle`
  geometry (C#+Python, SPEC §5.1 G1-G7), `DisplayValidation` (FOV/cockpit-window/aspect-
  ratio/destination-body checks, numeric halves only — rendering-dependent halves deferred
  to step 9), `UnitConstants.cs`/`units.py`. 69/69 EditMode, 45/45 pytest. Committed `4426d7c`.
- Step 3: Assessment core — PCG32 (C#+Python, cross-language parity vectors in
  `testdata/pcg32_vectors.json`), `scene_seed` derivation (§3.4, cross-checked against
  independent `openssl dgst`), `RegionAllocator` (§6.2/§6.3 allocation + run-repair),
  `StimulusSequenceGenerator` (§6.4 fixed draw order, locked in DECISIONS.md), one shared
  JSON test fixture in `Tests/Fixtures/`. 80/80 EditMode, 56/56 pytest. About to commit.

## Next
Step 4 (SPEC §22): Trial state machine — `IClock`, `IResponseInput`, `KeyboardResponseInput`,
`IClinicianControls`, `IHeadTracker` + `NoHeadTracker`, phase-scoped debounce, key-repeat and
held-key rules, classification, pause/focus/display-change invalidation (§7-§8). Exit
criteria: every §23.2 timing and classification test passes with FakeClock and fake input
events.

## Open questions
None blocking. See `docs/step_reports/step_03.md` "What I did NOT test" for scope notes
that don't block progress (galaxy-catalog-dependent validation deferred to step 9, same
pattern as step 2's rendering-dependent checks).

## Known residual items
- The original OneDrive copy of this repo
  (`%USERPROFILE%\OneDrive\Desktop\CogniVision`) — user confirmed it is now empty;
  the folder itself can be deleted whenever convenient, nothing left to lose.
