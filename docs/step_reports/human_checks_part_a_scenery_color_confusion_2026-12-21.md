# HUMAN_CHECKS Part A item 3 — scenery/target color confusion (2026-12-21)

## What changed

Root-caused "23 of 49 stray presses were at scenery asteroids, I sometimes saw two rocks
at once" to color, not timing: Lunar Frontier's scenery categories (`["rocky",
"cratered"]`) used base colors that were within a few hundredths of the target's own fixed
"warm grey-brown" color, violating SPEC 5.2's "scenery is cool/dark-toned for that galaxy"
rule. The existing `SceneryDirectorLiveTests` test already proves scenery is never visible
during an active trial window (timing was never the problem).

- `SceneryAsteroidMeshLibrary.cs`: recolored every warm-toned category ("rocky",
  "cratered", "volcanic") to be clearly cool or dark-toned, distinct from the target's
  fixed color. "icy" and "metallic" were already compliant, unchanged.
- New `SceneryAsteroidMeshLibraryTests.EveryCategory_BaseColorIsClearlyDistinctFromTargetColor`
  measures real RGB distance from `TargetAsteroidPlaceholder.BaseColor` for every category,
  so this can never again silently regress behind an unchecked doc-comment claim.

## How to test manually

- Run a real assessment session on Lunar Frontier; during inter-trial gaps, confirm
  scenery asteroids read as clearly bluish-grey/dark, not brownish like the warm target
  asteroids.

## Test results

- `bash tools/run_editmode.sh` — 398/398 passed (new distinctness test for all 5
  categories).
- `bash tools/run_playmode.sh` — 60/60 passed, including the pre-existing
  `SceneryDirectorLiveTests` (scenery never visible during an active trial) and
  `SceneryBrightnessTests` (scenery dimmer than the dimmest target) — both already proved
  the timing/brightness invariants this item's other half asked for.
- Regression-proofed: temporarily reverted "rocky" to its old color, confirmed the new
  distinctness test failed; restored, confirmed 398/398 again.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.

## Open questions

**Item 4 (brightness) is not resolved in this pass** -- flagged honestly rather than
guessed at. Existing automated luminance checks (Moon peak luminance, scenery-dimmer-than-
target, assessment-field background) all measure within SPEC 11.5/11.8 limits and pass, so
nothing in the measured, testable surface explains "the Moon is now a bright white disc
with a strong blue glow, and rocks look bright beige" in the built Player. The Moon
luminance test's own comment already documents that the cockpit dashboard's accent-blue
glow panel is brighter than the Moon by design (it sits outside the measured region) --
plausible but unconfirmed as the source of a perceived glow. No rendering/color-space
change was made blind. Needs a fresh screenshot from the next real build, or a precise
description of where the glow sits relative to the Moon on screen, before a confident,
targeted fix.
