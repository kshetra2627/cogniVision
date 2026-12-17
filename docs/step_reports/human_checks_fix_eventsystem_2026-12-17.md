# HUMAN_CHECKS blocking bug fix: no EventSystem anywhere + window-mode/visual fixes

Not a numbered SPEC §22 step. A bug reported from `docs/HUMAN_CHECKS.md` Part A step 1 on the
real built app, fixed first per the standing priority rule (supersedes the current build
order while open).

## What changed

1. **Root cause: no `.unity` scene in this project ever contained an `EventSystem`.**
   `CogniButton`/`TMP_InputField` both depend on one (plus `InputSystemUIInputModule`, SPEC
   2.2) to route any click or keystroke at all. New `EventSystemSetup.EnsureExists()`,
   called once at the top of `ClinicianAppController.Start()` (covers every screen for the
   app's whole lifetime -- nothing here ever loads a second scene) and
   `PreviewPatientFlowBootstrap.Start()` (the Step 12 dev preview scene).
2. **New regression test, `ClinicianShellRealInteractionTests.cs`**, loading the real
   `Main.unity` scene and proving a field can be selected via the real `EventSystem` and
   typed into via `TMP_InputField.ProcessEvent` (the real path `OnUpdateSelected` uses, which
   reads Unity's legacy `Event` queue, not the new Input System's text-event API). Verified
   failing before the fix and passing after by temporarily disabling `EnsureExists()`.
3. **PROVISIONAL: the app now launches in an ordinary resizable window, not full screen**
   (`WindowModeSetup.cs`, new Editor tool). SPEC names no window mode; full-screen-with-no-
   chrome was part of the same "can't exit the app" report.
4. **Clinician-screen visual fixes**, same bug report ("looks unfinished... full-width white
   boxes... two-tone stripe button"):
   - `CogniButton` gained an optional `flat` parameter skipping its puffy highlight/shadow
     overlay (a patient-screen-only look per CLAUDE.md); clinician-screen callers now pass it.
   - `ClinicianScrollScreen.AddTextField` gained a visible border (existing text-secondary
     token at low alpha, not a new color).
   - `ClinicianScrollScreen`'s Content is now a fixed, centered 1100px width instead of
     spanning the full viewport -- the real cause of "full-width," and itself a "flat minimal
     bento grid" (CLAUDE.md) violation.
   - New screenshot test, `ClinicianShellVisualFixScreenshotCapture.cs` -- the first real
     screenshot ever taken of `FirstRunSetupController`.

5. **Follow-up, same day: the live session itself now runs full screen, clinician screens
   stay windowed.** The windowed-by-default fix above was right for the clinician shell but
   wrong for the actual assessment/training session (targets are placed by visual angle
   across the whole screen, SPEC 5.1 -- a small/resizable window could cut off outer targets
   and lets other windows distract the patient). `ProductionSessionController` now switches
   to full screen in `Build()` and back to windowed right before `Completed`/`Aborted` fires,
   through a new `IWindowModeController` seam (`WindowMode` field, test-only override, same
   pattern as every other `IClock`/`IResponseInput`-style abstraction here). New test,
   `ProductionSessionControllerWindowModeTests.cs`, proves both transitions with a real
   `ProductionSessionController` (real temp DB, real patient, real shipped config) and a fake
   `IWindowModeController` -- confirmed failing before the fix, passing after.

Full reasoning for every PROVISIONAL point and the exact low-level Input System findings:
`docs/DECISIONS.md` 2026-12-17 (two entries, same date).

## How to test manually

Automated only (CLAUDE.md forbids launching/driving the app's GUI). A full interactive
click-through confirming the fix feels right in the real built app is the next human check
in `docs/HUMAN_CHECKS.md` Part A.

## Test results

- EditMode (full suite): 375/375, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 50/50, 0 failed, 0 skipped. Both new
  regression tests (EventSystem, window-mode) independently confirmed failing before their
  respective fix and passing after.
- pytest: 128/128, 0 failed, 0 skipped (untouched by this fix; re-run for completeness).
- `tools/check_hardcoding.py`: passes.
- `tools/generate.py --check`: no drift.
- Windows Player build: rebuilt after the user finished testing the previous build and gave
  the go-ahead -- see the build's own log for the result.

## What I did NOT test

The actual compiled `.exe`'s runtime behavior (forbidden by CLAUDE.md's no-GUI-automation
rule). Both fixes are proven through EditMode/PlayMode tests and a real screenshot only; the
user's own click-through on the rebuilt `.exe` is the next real-world proof.

## Open questions

- No screenshot taken yet of every other clinician screen (Login, Home, Patient detail,
  Results Dashboard with the new width, Session Quality, Training Report) with the new
  content-width/button/field styling -- only First-time setup (the literally reported
  screen) and a re-check that Step 13's existing screenshots still render correctly inside
  the narrower container. Worth a fuller visual pass once the user confirms this direction
  is right.
- The System Check fallback guard the user offered (block start if the window is smaller
  than the display profile needs) was not built -- the full window-mode switch made it
  unnecessary.
