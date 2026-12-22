# HUMAN_CHECKS Part B item 7 (start) — richer background dressing (2026-12-22)

## What changed

`BackgroundDressing`'s two distant planets were colored almost exactly neutral grey
(`(0.55, 0.58, 0.68)` and `(0.6, 0.5, 0.45)`) despite the class's own doc comment claiming
distinct tints -- fixed to a blue ice-giant hue and a warm rust-orange hue. The nebula wash
is now two overlapping color layers (blue + teal) instead of one flat tint. Object count
stays exactly as sparse as before (`scenery_complexity: "low"`, SPEC 2.5/22, governs count
and frequency, never color). Both colors avoid purple (CLAUDE.md "no purple gradients").

Brightness constants were raised modestly, then dialed back once the real measured
luminance margin was checked (`docs/luminance_report.md`): p99 moved from 0.068 (baseline)
to 0.090, still well under the 0.200 limit, with real margin kept deliberately rather than
maximized.

**Moon and cockpit are deliberately untouched in this pass** -- both sit inside SPEC's
actually-measured regions (destination body §11.5, cockpit §11.6), and this session is
already separately investigating a reported brightness issue in this same scene (item 4,
pending the user's real in-trial screenshot). Recoloring either before that measurement
lands would risk compounding, not isolating, whatever item 4 turns out to be.

## How to test manually

- Run a real session on Lunar Frontier: confirm the two distant background planets read as
  clearly colored (blue, rust-orange), not grey dots, and the nebula wash shows a
  green/blue color gradient, not a flat single-color haze.

## Test results

- `bash tools/run_editmode.sh` — 408/408 passed (new `BackgroundDressingTests` measures
  real HSV saturation on both planets).
- `bash tools/run_playmode.sh` — 60/60 passed, including the destination-body/scenery
  luminance tests, unaffected (this class sits outside their measured region).
- `docs/luminance_report.md` p99 linear Y: 0.090 (limit 0.200) -- PASS, real margin kept.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
- Regression-proofed: temporarily reverted both planet colors to their old near-grey
  values, confirmed the new saturation test failed; restored, confirmed 408/408 again.

## Open questions

Item 7 ("continue the UI redesign") is only partially addressed by this pass -- the Moon
and cockpit's own "grey" complaints are intentionally deferred until the item-4 brightness
measurement lands, to avoid two unverified rendering changes landing in the same scene at
once.
