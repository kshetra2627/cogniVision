# HUMAN_CHECKS Part A — analysis path, engagement-floor screening rule, fixation overlap (2026-12-21)

## What changed

1. **Analysis fails in the built Player (item 1a).** `ProductionSessionController` now
   resolves `analysis.python_path`/`script_path` to absolute paths via new
   `AnalysisPathResolver.ResolveAbsolutePath(Application.dataPath, ...)`, instead of passing
   the config's relative string straight through to `Process.Start` with no
   `WorkingDirectory` set (which silently depended on an unguaranteed process cwd).
   `AnalysisProcessLauncher.Run` now also catches any launch failure gracefully (returns
   `ExitCode = -1` instead of throwing) and sets an explicit `WorkingDirectory`.
2. **Screening card always shows, computed in C# when Python fails (item 1b).**
   `LiveResultsFallback.BuildModel` now computes a real screening card from live Trial rows
   (`ReportStatistics.ComputeConfirmationResults`/`ComputePerEyeScreening`), with a
   `ScreeningCard.Note` disclosing "Detailed report unavailable...". Fixed a related latent
   bug found while wiring this: the fallback was feeding confirmation/control trials into
   the main-phase statistics engine (missing `phase` in `TrialRepository.ListForLiveStats`).
3. **PROVISIONAL reliability rule (item 2).** Near-zero overall detection rate
   (`<= screening.<platform>.min_engagement_rate`, default 0.05) or every control trial
   missed now forces `REPEAT_TEST`, in both `screening.py` and `ReportStatistics.
   ComputePerEyeScreening`, with new golden-fixture cases.
4. **Stat tiles / screening cards unreadable (item 6).** Dark translucent tile fill
   replaces the previous light `band-none` fill under white text.
5. **Fixation crosshair overlaps Mission Complete's text.** `PatientFlowController` gained
   a `StateChanged` event; `ProductionSessionController` shows the environment's Fixation
   only while `CurrentState == Countdown`.
6. **"MISSION COMPLETE." loses its full stop**, per explicit instruction.

## How to test manually

- Complete a real assessment session in a real build; confirm Results shows a screening
  result card (not "Report: Failed" with nothing else) even if analysis somehow still fails.
- Run a session pressing nothing at all; confirm the screening result is "The result is not
  reliable enough. Please repeat the test," not a clinically-loaded result.
- Watch Mission Complete; confirm no crosshair over the "You flew past N asteroids" text,
  and the heading reads "MISSION COMPLETE" with no trailing period.
- Open Results Dashboard; confirm stat tiles and the screening card are clearly readable
  (dark tile, white text).

## Test results

- `bash tools/run_editmode.sh` — 393/393 passed.
- `bash tools/run_playmode.sh` — 60/60 passed, including a new end-to-end test
  (`ProductionPatientFlowRealInteractionTests`) that drives the real
  `ProductionSessionController.Build()` through every patient screen to a real trial
  completion and a real `analyze.py` subprocess call, with `Environment.CurrentDirectory`
  deliberately pointed away from the repo to prove the path-resolution fix.
- `python -m pytest analysis` — 131/131 passed (3 new golden-fixture cases).
- `python tools/check_hardcoding.py` — passed.
- `python tools/generate.py --check` — no drift.
- Every fix in this report was regression-proofed: temporarily disabled, confirmed the
  relevant test failed, restored, confirmed it passed again.
- Not yet tested: a real Windows build (deferred per standing instruction not to touch
  `Builds/` until the user says "done testing").

## Open questions

The `min_engagement_rate` PROVISIONAL threshold (0.05) needs review by the project's
faculty guides or an eye doctor before any real screening use, same as every other
`screening.<platform>.*` threshold (SPEC 18.5's own existing caveat) -- flagged, not
resolved, since it is a clinical judgment call, not an engineering one.

Still outstanding from this round's HUMAN_CHECKS report, not yet addressed: item 3
(scenery confusion -- stray presses at scenery, two targets visible at once), item 4
(brightness -- Moon/scenery luminance in the built Player), and Part B items 5-13 (visual
field map redesign, direction-bar labels, per-trial log, discarded-session "View results"
gating, System Check tick, continued UI redesign, full screenshot re-render).
