# HUMAN_CHECKS Part A — countdown, asteroid count, patient flow, analysis env (2026-12-20)

## What changed

The user's report was from the real built `.exe` on commit `f1374ac` (the last build actually
rebuilt before this session's standing "no rebuild while testing" rule took effect) --
several of these bugs were already fixed in source (commit `59d2108` onward) but never
proven in the real build, and one is a genuinely new finding from investigating the
"screens are skipped" report.

1. **Countdown "GET READY"/"0" never disappeared, over the fixation area during every
   trial.** Already fixed in source (`59d2108`): `PatientFlowController.UpdateCountdown`
   now hides the overlay and guards against re-firing. **New in this session: the countdown
   still briefly displayed "0" before hiding**, violating SPEC 13.3's exact "three-second
   countdown 3 -> 2 -> 1" (never 0). Fixed: the overlay now hides and gameplay starts the
   instant the count would reach 0, instead of displaying 0 first.
2. **"Mission Complete says 'You flew past 0 asteroids' although targets appeared and I
   responded."** `ProductionSessionController.OnEngineCompleted` passed a hardcoded 0
   unconditionally. Scenery Director (Step 11) has been writing a real GameplayEvent row
   (`scenery_asteroid`/`passed`) for every completed pass since it was built; this was
   simply never read back. Now counts real completed passes for the session from the
   database, the same query `ClinicianAppController`'s own Session Quality screen already
   uses for "Scenery asteroids shown".
3. **"A rock appeared on top of GET READY before the trials."** Confirmed to be the same
   downstream symptom as #1 (gameplay/Scenery Director had genuinely already started under
   the stuck overlay) -- resolved by #1, no separate code path; reconfirmed by the new
   end-to-end test below, which proves scenery never renders during Countdown.
4. **Results/report failure.** `analysis/.venv` is already set up (confirmed:
   `analysis/.venv/Scripts/python.exe --version` runs; `python -m pytest analysis` via that
   same venv python passes 128/128) and documented in `docs/DEMO_GUIDE.md`'s "Setting up the
   analysis environment" section (already written `59d2108`). The C# live-counts fallback
   (`LiveResultsFallback.cs`) and "every session has a View results button regardless of
   report_status" (`PatientDetailController`) were also already fixed `59d2108`. Nothing
   further needed this item; confirmed, not re-touched.
5. **White-on-white text fields.** Already fixed `59d2108`
   (`ClinicianScrollScreen.AddTextField`'s dark translucent fill + a persistent label above
   every field). Confirmed via this session's own `docs/screenshots/ui_redesign/*.png`
   (Settings, Patient detail, Home, Start session all show clearly legible fields). Not
   re-touched.
6. **"Only the Mission Briefing screen appears in the real app -- Welcome, How to play and
   Calibration are skipped."** The actual root cause, found by building the real end-to-end
   test this item explicitly asked for: `KeyboardResponseInput`'s `_wasDown` field defaulted
   to `false` regardless of the response key's real physical state at construction time. In
   the real app, the clinician may still be physically holding the response key down from
   System Check's own response-key confirmation at the exact moment START SESSION's click
   handler constructs `PatientFlowController`'s own brand-new listener; the very next input
   event that merely reports the key as still down (an OS auto-repeat, or any unrelated
   keyboard state resync) then reads as a fresh rising edge on that new instance, silently
   advancing the patient flow one extra screen before anyone could see it -- explaining why
   only the screen the clinician happened to stop pressing on (Mission Briefing) was ever
   actually seen. Fixed: a new listener now reads the key's real current state at
   construction time, so it agrees with reality from its very first event.

   **A second, related bug found and fixed while building this fix:** `has_seen_tutorial`
   used to be marked true the instant `ProductionSessionController.Build()` returned, before
   the patient had even reached Instructions -- an aborted or crashed session before that
   point would still wrongly skip Instructions on the patient's next real session. Now
   marked only when the patient actually leaves Instructions for Calibration (new
   `PatientFlowController.InstructionsCompleted`/`ProductionSessionController
   .InstructionsCompleted` events).

## How to test manually

- Start a real assessment or training session. Watch the countdown: it must show 3, 2, 1
  and then vanish -- never show 0, never linger, nothing (no rock, no asteroid) visible
  behind or on top of it.
- Complete a session during which at least one scenery asteroid visibly drifts past between
  trials; Mission Complete's "You flew past N asteroids" must show the real count, not 0.
- Start a session fresh (new patient, or one that has never completed Instructions): Welcome
  ("SPACE ESCAPE"), Galaxy Selection, Mission Briefing, Instructions ("How to play"), and
  Calibration must all actually appear, each needing its own Space press or click, before
  Countdown.

## Test results

- New `KeyboardResponseInputTests.ConstructedWhileKeyAlreadyDown_DoesNotFireOnNextStillDownEvent`
  -- regression-proofed (temporarily reverted the `_wasDown` fix, confirmed it fails;
  restored, confirmed it passes).
- New `PatientFlowControllerTests.Countdown_RaisesGameplayShouldStart_AfterRealSeconds`
  assertion that the countdown number is never `"0"` at any sampled frame -- regression-
  proofed the same way.
- New `ProductionPatientFlowRealInteractionTests.RealProductionSession_
  WalksEveryPatientScreenInOrder_ThenCompletesWithRealCounts` -- drives the real
  `ProductionSessionController.Build()` (the exact method the real Main scene's
  `ClinicianAppController.BeginProductionSession` calls) through Welcome -> Galaxy Selection
  -> Mission Briefing -> Instructions -> Calibration -> Countdown -> a real trial -> Mission
  Complete, with real simulated Space presses and real elapsed time, against a 1-trial
  fast-timing copy of the real `assessment_laptop.json` (pre-seeded into a temp
  `<data_dir>/config/`, self-healed/approved by SPEC 17.8's own documented first-run path --
  not a separate test-only config file). Asserts every screen appears in order, the
  countdown overlay is gone before the trial engine starts, and Mission Complete shows a
  real (non-hardcoded) asteroid count. Regression-proofed the asteroid-count fix the same
  way (temporarily reverted to a hardcoded 0, confirmed the test fails; restored, confirmed
  it passes).
- `bash tools/run_editmode.sh` -- 388/388 passed.
- `bash tools/run_playmode.sh` -- 59/59 passed (53 before this session's Part A work; 6 new:
  1 KeyboardResponseInput case, 1 new assertion in an existing Countdown test, 1 new
  end-to-end integration test, plus the 3 already-reported from Part B's screenshot batch).
- `python -m pytest analysis` (via `analysis/.venv/Scripts/python.exe`) -- 128/128 passed.
- `python tools/generate.py --check` -- no drift.
- `python tools/check_hardcoding.py` -- passed, no hardcoded literals found.

## Open questions

None. Every item in the user's Part A list is either fixed-and-proven in this session, or
confirmed already fixed from the prior session and re-verified rather than silently assumed.
