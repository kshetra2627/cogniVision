# HUMAN_CHECKS Part B item 4 — per-trial log (2026-12-21)

## What changed

Added a "Per-trial log" section to the Results Dashboard: one line per trial, showing its
1-based trial number, region, detected/not detected, reaction time (or "no response"), and
phase (main/confirmation/control).

- New `TrialRepository.ListForTrialLog` reads `Trial` rows directly, ordered by `trial_id`
  (the report JSON never carried a per-trial list).
- New `ResultsDashboardViewModel.TrialLogEntry` + `Model.TrialLog` (populated by the
  caller, `ClinicianAppController.BuildTrialLog`, not by the pure view-model's own
  `Build()`, matching the existing `VisitCard` null-until-populated pattern).
- `ResultsDashboardController.AddTrialLog` renders it as plain composed rows, shown
  regardless of whether Python analysis succeeded (same "read live" principle as the
  screening-card fallback).

## How to test manually

- Open any completed assessment session's Results Dashboard: confirm a "Per-trial log"
  section near the bottom lists every trial with its region, detected/not detected,
  reaction time, and phase, in the order the trials actually ran.
- Open a session whose report failed (or one with confirmation trials): confirm the log
  still shows, including confirmation/control-phase trials correctly labeled.

## Test results

- `bash tools/run_editmode.sh` — 402/402 passed (1 new test,
  `ListForTrialLog_ReturnsEveryTrialInOrder_WithCorrectFields`).
- `bash tools/run_playmode.sh` — 60/60 passed.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
- Regression-proofed: temporarily hardcoded the phase field to "main", confirmed the new
  test failed (it specifically checks a confirmation-phase trial keeps its real phase);
  restored, confirmed 402/402 again.

## Open questions

None.
