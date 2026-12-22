# HUMAN_CHECKS Part B item 13 — screenshot harness fixation fix (2026-12-22)

## What changed

While re-rendering patient screens for the reference comparison (Part B item 13),
`docs/screenshots/step_12/patient_mission_complete.png` still showed the fixation crosshair
overlapping "You flew past 54 asteroids." -- the exact bug the user already reported and that
`ProductionSessionController.cs` already fixes in the real app. The real app hides
`_environment.Fixation` immediately after building the environment, then keeps it in sync via
a `StateChanged` subscription. `Step12ScreenshotCapture.cs`'s standalone `PatientFlowController`
did neither, so every patient-menu screenshot this harness produces (not just Mission
Complete) showed the crosshair that production correctly hides.

Fixed `Step12ScreenshotCapture.cs` to mirror both of production's steps:
- hide `environment.Fixation` immediately after `environment.Build(...)`, before
  `flow.Build(...)` fires its first (otherwise unsubscribed) `StateChanged(Welcome)`;
- subscribe to `flow.StateChanged` the same way production does, for parity if a Countdown
  screenshot is ever added to this harness.

Added `Assert.IsFalse(environment.Fixation.gameObject.activeSelf, ...)` on both the Welcome
and Mission Complete captures so this can't silently regress again.

## How to test manually

- Open `docs/screenshots/step_12/patient_mission_complete.png` and confirm no crosshair icon
  overlaps "You flew past 54 asteroids."
- Open `docs/screenshots/step_12/patient_welcome.png` and confirm no crosshair icon overlaps
  the title text either.

## Test results

- Regression-proofed: temporarily removed the post-build `SetActive(false)` hide, reran
  `bash tools/run_playmode.sh` -- `CapturePatientFlowScreens` failed immediately on
  `Assert.IsFalse(... "Fixation must be hidden on the Welcome screen.")`, confirming the test
  actually catches the bug. Restored the fix.
- `bash tools/run_playmode.sh` -- 60/60 passed.
- `bash tools/run_editmode.sh` -- 409/409 passed.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` -- both clean.
- Visually re-inspected the regenerated `patient_mission_complete.png`: the crosshair is gone;
  a faint background glow dot remains behind the text, which is unrelated decorative
  dressing, not the fixation reticle, and does not read as a UI overlap.

## Open questions

None.
