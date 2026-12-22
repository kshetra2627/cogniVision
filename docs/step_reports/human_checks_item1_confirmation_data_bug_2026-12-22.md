# HUMAN_CHECKS item 1 (confirmation/control data bug) + item 3 (Report: Failed diagnosis) (2026-12-22)

## What changed

**Item 1 root cause:** confirmation/control targets ARE rendered at the right brightness and
position, and responses in that phase ARE classified correctly -- both use the exact same
code path as the main phase. The real bug was SPEC §18.2 step 5's required transition
message ("A few more targets.") never being shown: `PatientFlowController` already had the
screen built (`ShowConfirmationPhaseStart()`/`HideConfirmationPhaseStart()`), but nothing in
`ProductionSessionController` ever called either, so confirmation/control trials started with
zero warning right after what looked like the end of the session.

Fixed:
- `SessionEngine.cs`: new `Phase.ConfirmationTransition` (a real pause -- the trial clock does
  not advance until the dwell elapses), two new events (`ConfirmationPhaseStarting` /
  `ConfirmationPhaseEnded`), new `Config.ConfirmationTransitionDisplayMs`.
- `ProductionSessionController.cs`: wires both events to show/hide the screen and explicitly
  re-show the Fixation crosshair (a second bug caught in the same fix: `HideConfirmationPhaseStart()`
  never fires `StateChanged`, so Fixation would otherwise stay hidden for the rest of the
  session).
- `assessment_laptop.json` / its schema: new optional `confirmation.transition_display_ms`
  (default 2500 ms, PROVISIONAL -- SPEC names no duration).

**Item 3:** `SessionAnalysisService`'s diagnostic `ErrorMessage` was never logged anywhere.
`ClinicianAppController.cs` already called `CvLog.Info(LogMessageId.SessionAnalysisFailed)`,
but at `Info` level (silently dropped in release builds, SPEC §17.6) and with zero
parameters. Fixed to `CvLog.Warn` with `SessionId` and a sanitized `Reason`. This makes the
*next* failure diagnosable from `app.log`; it does not by itself prove today's failure is
fixed.

**Test infrastructure fix (found while writing the required test):**
`ProductionSessionController` hardcoded `IsApplicationFocusedOverride = null` in the engine
config, silently defeating the existing `DebugIsApplicationFocusedOverride` test hook for
anything downstream of `SessionEngine` -- in batch-mode PlayMode, `KeyboardResponseInput`'s
own `Application.isFocused` gate discarded every simulated key press, with zero error. Fixed
by threading the override through (still `null` in real production).

## How to test manually

- Run a real session where a region is deliberately left unanswered in the main phase (at
  least `confirmation.trigger_min_not_detected`, default 2, missed valid trials). Confirm "A
  few more targets." appears once, then confirmation/control trials present normally, and the
  fixation crosshair is visible throughout.
- After a forced analysis failure (e.g. a bad `analysis.script_path`), check
  `<data_dir>/logs/app.log` for a `SessionAnalysisFailed` line with a `Reason=...` and
  `SessionId=...`.

## Test results

- New PlayMode test
  `ProductionPatientFlowRealInteractionTests.RealProductionSession_RespondsToEveryConfirmationAndControlTarget_AllCountedDetected`:
  deliberately flags one region, responds to every main/confirmation/control target through
  the real `ProductionSessionController.Build()` path, asserts all are `detected = true` with
  the right `phase`, asserts the transition screen was shown, asserts the per-trial log
  includes confirmation/control rows. Confirmed failing before the `IsApplicationFocusedOverride`
  fix (0 detected anywhere -- diagnostic logged via `Debug.Log` during investigation), passing
  after.
- `bash tools/run_editmode.sh` -- 409/409.
- `bash tools/run_playmode.sh` -- 61/61.
- `python -m pytest analysis/tests` -- 131/131 (unchanged, no Python touched this item).
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` -- both clean.

## Open questions

Whether item 1's fix fully explains the user's real reported session, or whether a real
analysis/rendering issue remains, is not yet confirmed against the user's own build -- the
user should retest and, if the problem recurs, send the new `app.log` `Reason` text (item 3's
fix) for the next diagnosis step.
