# HUMAN_CHECKS blocking bug fix: System Check click-through completely broken

Not a numbered SPEC §22 step. A bug reported from `docs/HUMAN_CHECKS.md` Part A on build
`c90e691`, fixed first per the standing priority rule and the user's explicit instruction to
fix and rebuild before starting any of the rest of that report.

## What changed

1. **Root cause 1 (the actual blocking bug): `SystemCheckController` never had a
   `GraphicRaycaster`.** It builds its own `ScreenSpaceOverlay` canvas from scratch instead
   of reusing `ClinicianScrollScreen` (which always adds one), so no click on that whole
   screen was ever routed anywhere -- not the confirmation toggles, not START SESSION.
   Fixed: `canvasObject.AddComponent<GraphicRaycaster>();`.
2. **Root cause 2: no `Toggle` in the codebase ever assigned `Toggle.graphic`** (the
   checkmark Unity shows/hides based on `isOn`), so clicking a toggle changed its value but
   never showed a tick. Fixed in both places a `Toggle` is built
   (`ClinicianScrollScreen.AddToggleRow`, `SystemCheckController.AddInteractiveCheckRow`): a
   new inset checkmark child `Image`, assigned to `toggle.graphic`.
3. **Root cause 3 (found fixing #2): `AddToggleRow`'s `HorizontalLayoutGroup` left
   `childForceExpandWidth` at Unity's default `true`**, stretching the 24px checkbox into
   the reported "long white bar" on Start Session's eye/mode radios (`preferredWidth` was
   silently overridden). Fixed: `childForceExpandWidth = false`.
4. **Found while fixing #1: `CogniButton` implements `IPointerClickHandler` directly, not
   `Selectable`**, so `SystemCheckController`'s `CanvasGroup.interactable` gate on the START
   button never actually blocked a click. START's click handler now re-checks
   `AllRequiredChecksPass()` directly before invoking `StartSessionRequested`.
5. **Proactive fix, same bug class: `SpatialPanel` (every patient-facing screen) was also
   missing a `GraphicRaycaster`.** Not yet reported -- patient screens primarily advance via
   keyboard SPACE (`KeyboardResponseInput`, which bypasses EventSystem the same way the
   System Check response-key probe does), but a real mouse click on any patient-facing
   `CogniButton` would hit the identical bug. Fixed the same way.
6. **New test, `SystemCheckRealInteractionTests.cs`.** Drives the real `Main.unity` scene
   from Login through Home, Patient detail, Start Session
   and System Check to START SESSION actually starting a real session with the chosen
   eye/mode. Two new test-only hooks, same pattern as every other `Debug*Override`:
   `ClinicianAppController.DebugIsApplicationFocusedOverride` (propagated to each
   `SystemCheckController` it builds) and `ProductionSessionController.Eye`/`.Mode`
   (plain observable properties).

Full reasoning, including why the test uses `CountRaycastHits`/`ClickViaEventHandler`
instead of one single fully-simulated low-level mouse click (found to be flaky across
several sequential screen transitions in one PlayMode coroutine): `docs/DECISIONS.md`
2026-12-18.

## How to test manually

Automated only (CLAUDE.md forbids launching/driving the app's GUI). The user's own
click-through on the rebuilt `.exe` is the real-world proof.

## Test results

- EditMode (full suite): 375/375, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 51/51, 0 failed, 0 skipped. Confirmed the
  new `SystemCheckRealInteractionTests.cs` fails (50/51) with the `GraphicRaycaster` fix
  temporarily disabled, and passes (51/51) restored -- a real regression guard, not a
  false-positive pass.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- `tools/generate.py --check`: no drift.
- Windows Player build: rebuilt with `tools/run_build.sh` after this fix, before reporting
  back to the user -- see the build's own log for the result.

## What I did NOT test

The actual compiled `.exe`'s runtime behavior (forbidden by CLAUDE.md's no-GUI-automation
rule). The fix is proven through EditMode/PlayMode tests only; the user's own click-through
is the next real-world proof, and is exactly what reported this bug in the first place.

## Open questions / explicitly deferred

Per the user's own instructions, this commit is scoped to the blocking bug only. Still
outstanding, in the order the user gave:
- Part 2 (functional findings): System Check Back/Cancel, a blocked START's visual/message
  state, the SPACE-test's visual prominence, em dashes in "mode — eye" text (and everywhere
  else), Patient detail's delete/typed-code layout and admin gating, Home's patient-list
  styling.
- Part 3: full UI redesign to match `docs/ui_reference/cognivision_reference.png` (dark
  deep-space theme, patient-flow screens, clinician Performance Summary layout).
- Part 4: off-screen 1920x1080 screenshots of every redesigned screen for side-by-side
  comparison.
- Step 16 (mission progression) remains stashed (`git stash list`), paused for this
  priority change.
