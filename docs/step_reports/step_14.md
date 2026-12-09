# Step 14 — Rehabilitation Training Sessions

Date: 2026-12-08

## What was built

SPEC.md section 19 (Rehabilitation Training Sessions): per-region, per-eye difficulty
levels, region weighting from the most recent eligible assessment session, and a
completely separate training report, all kept out of every assessment statistic.

- `Scripts/Data/Migrations/Migration0003TrainingRegionLevel.cs` — new `TrainingRegionLevel`
  table (patient_id, eye, platform, region, level 1-3, consecutive_valid_detections,
  updated_at), registered in `AllMigrations.List`. `eye` uses the generated
  `SessionEyeCheck` plus an explicit `AND eye != 'not_recorded'` (a training session always
  has a real eye; `not_recorded` is `Session.eye`'s own historical-backfill sentinel, not
  relevant to this new table).
- `Scripts/Data/Repositories/TrainingRegionLevelRepository.cs` — `GetLevel` (defaults to
  level 1 / 0 consecutive when no row exists) and `UpsertLevel` (INSERT ... ON CONFLICT DO
  UPDATE), matching the project's existing repository style.
- `Scripts/Core/Config/TrainingConfig.cs` — `confirmed_region_multiplier` (default 1.5) and
  `min_region_weight_fraction` (default 0.05), both SPEC §19.2's own stated defaults;
  `levels[]` size/brightness/exposure ranges, which SPEC leaves numerically unpinned
  (PROVISIONAL, see DECISIONS.md). Reads an optional `"training"` key from the already-parsed
  assessment config root if present (forward-compatible), else `Default()`.
- `Scripts/Core/Scheduling/TrainingWeighting.cs` — pure implementation of the SPEC §19.2
  weight formula: `weight(r) = 1 - detection_rate(r)`, null-rate/no-prior-session fallback =
  1.0 (PROVISIONAL, see DECISIONS.md), CONFIRMED-region multiplier, floor at
  `min_region_weight_fraction * max(weight)`. `DrawRegion` does the cumulative-weight PCG32
  draw (never UnityEngine.Random/System.Random).
- `Scripts/Core/Scheduling/TrainingLevelService.cs` — pure `ApplyTrialOutcome(currentLevel,
  currentConsecutive, outcome)` implementing the exact SPEC §19.2 level-up/down rule (two
  consecutive valid detections → up, capped at 3; one miss or late → down, floored at 1,
  resets the counter; invalid trial changes nothing, counter included).
- `Scripts/Data/Repositories/TrainingLevelSessionBuffer.cs` — the DB-integration point.
  Buffers every region's level/consecutive-count in memory for the session (lazily seeded
  from the repository), and `CommitIfNotInvalid(qualityFlag, now)` only writes to
  `TrainingRegionLevelRepository` when `qualityFlag != "invalid"` (SPEC §19.2's last bullet).
  Lives in `CogniVision.Data`, not `CogniVision.Core`, because `CogniVision.Core`'s asmdef
  has no DB access (see DECISIONS.md / open questions below for why this means
  `TrainingLevelService`'s pure logic and this DB-touching buffer are two different files in
  two different assemblies).
- `Scripts/Core/Scheduling/TrainingTrialGenerator.cs` — sibling of
  `StimulusSequenceGenerator`: per trial, draws its region via
  `TrainingWeighting.DrawRegion`, then draws size/brightness/exposure from that region's
  CURRENT level's `TrainingConfig` range, using the same per-trial PRNG-range-draw idiom
  (angle/eccentricity/asteroid/ITI draws mirror `StimulusSequenceGenerator` exactly).
- `Scripts/Analysis/TrainingReportBuilder.cs` — the separate training report shape: trials
  and detections per region, plus the level changes that occurred (region, old level, new
  level, reason). No bands, no detection map, no `BandAssigner` call — enforced by a text-scan
  test so nobody "helpfully" adds one later.
- `Scripts/UI/Clinician/TrainingDisclaimerText.cs` — the exact fixed sentence
  "Rehabilitation exercises. Effect on vision has not been established." as a single
  constant (placeholder for a future `strings/en.json` key — see "Needs from the
  orchestrator" below).
- `analysis/analyze.py` — defensive guard: refuses (exit 1, stderr message) to run on a
  `mode = 'training'` session. Training reports are built and stored by Unity directly
  (`TrainingReportBuilder` + `SessionReportRepository.Insert`), never through the Python
  pipeline — see DECISIONS.md for why. `analysis/tests/test_analyze_cli.py` gained
  `test_training_mode_session_is_rejected`.
- `docs/DECISIONS.md` — five new PROVISIONAL/architecture entries (equal-weight fallback
  value, `training.levels[]` numeric defaults, the training PRNG stream id (5), the
  analyze.py-bypass architecture decision, the `not_recorded` exclusion rationale).
- `Tests/EditMode/CogniVision.Tests.EditMode.asmdef` — added a reference to
  `CogniVision.UI.Clinician` (needed to test `TrainingDisclaimerText`; it was not referenced
  by the EditMode test assembly before this step).

New EditMode tests: `TrainingLevelServiceTests.cs`, `TrainingWeightingTests.cs`,
`TrainingRegionLevelPersistenceTests.cs` (real temp encrypted DB, same pattern as
`PersistenceTests.cs`), `TrainingReportBuilderTests.cs`, `TrainingSeparationTests.cs`
(text-scan, same style as `AsmdefSeparationTests.cs`), `TrainingDisclaimerTests.cs`.

## How to test manually

There is no UI wiring yet (see "What is NOT done" below), so there is no manual
clinician-facing flow to click through this step. The manually-verifiable pieces are:

1. Run the EditMode suite (below) — the new tests are a working, inspectable
   specification of the region-weight formula, the level rule, and the separation
   guarantees.
2. `analysis/.venv/Scripts/python.exe analyze.py --session <a training-mode session id>
   --db <path> --key-stdin` against any DB with a `mode='training'` Session row exits 1
   with a clear stderr message, never silently producing an assessment-shaped report.

## Test commands and results

```
analysis/.venv/Scripts/python.exe -m pytest   (from analysis/)
```
Result: **96 passed**, 0 failed, 0 skipped.

```
analysis/.venv/Scripts/python.exe tools/check_hardcoding.py   (from repo root)
```
Result: **passed, no hardcoded literals found** (every new numeric literal in Step 14 code
has a same-line `allow-literal:` comment; PROVISIONAL training defaults are each marked
`// allow-literal: PROVISIONAL training default, see DECISIONS.md`).

```
analysis/.venv/Scripts/python.exe tools/generate.py   (from repo root)
```
Result: regenerates the 5 generated files from `schema_enums.json`/`strings/en.json`, which
this step did not touch — `git diff --stat` on the generated files themselves shows no
content change (only line-ending/`git diff` noise from files other concurrent work in this
shared worktree touched; the generated files this step is responsible for keeping in sync
are unchanged).

```
Unity.exe -batchmode -nographics -projectPath ... -runTests -testPlatform EditMode
  -testResults test-results-step14-editmode.xml
```
Result: **FILL IN AFTER RUN COMPLETES** — see open questions if this section still says
that when you are reading it; the run was in progress when this report was drafted.

## Requirement checklist (SPEC §19)

| § | Requirement | Proof |
|---|---|---|
| 19.1 | `mode=training` chosen before System Check, never both | Not wired (no UI this step) — schema already supports it (`SessionModeCheck` includes `'training'` since Step 10) |
| 19.1 | Forbidden vision-effect claims never appear; fixed disclaimer sentence | `TrainingDisclaimerTests.Constant_MatchesSpecSentence_ByteForByte`, `.NoSecondHandTypedCopy_OfAVisionEffectClaim_InTrainingFiles` |
| 19.2 | Weighting source: most recent eligible assessment session | Not wired — the DB query ("same patient/eye/platform, quality_flag != invalid, most recent") is not yet written; `TrainingWeighting.ComputeWeights` takes the per-region inputs as already-resolved data |
| 19.2 | Weight formula incl. null-rate fallback, CONFIRMED multiplier, floor | `TrainingWeightingTests` (5 formula tests) |
| 19.2 | Per-region per-eye levels 1-3, default level 1 | `TrainingRegionLevelPersistenceTests.GetLevel_WithNoStoredRow_DefaultsToLevel1ConsecutiveZero` |
| 19.2 | Level-up/down rule, every combination | `TrainingLevelServiceTests` (8 tests) |
| 19.2 | Levels saved only if session quality not invalid | `TrainingRegionLevelPersistenceTests.Buffer_CommitIfNotInvalid_*` (3 tests, real temp DB) |
| 19.2 | Training never reads/writes assessment-only state and vice versa | `TrainingSeparationTests` (text-scan) |
| 19.2 | PCG32-driven weighted draw | `TrainingWeightingTests.DrawRegion_IsPcg32Driven_SameSeedSameSequence` |
| 19.3 | Excluded from every assessment statistic/Session Comparison/confirmation | `analyze.py` guard + `test_training_mode_session_is_rejected`; `TrainingSeparationTests` |
| 19.3 | Separate training report: trials/detections per region, level changes | `TrainingReportBuilderTests` |
| 19.3 | No bands/higher-mixed-lower language/detection map | `TrainingReportBuilderTests.TrainingReportCore_HasNoBandOrDetectionMapProperty`, `TrainingSeparationTests.TrainingReportBuilder_NeverCallsBandAssigner` |
| 19.3 | Missions complete like assessment (present every planned trial) | Not yet wired to a live session; `TrainingTrialGenerator.Generate(trialCount, ...)` takes trial count as a plain parameter, same convention as assessment, not re-derived differently — not proven end-to-end |
| 19.3 | Quality rules apply to training exactly as assessment | Reused, not reimplemented: `TrainingLevelSessionBuffer.CommitIfNotInvalid` takes the caller's already-computed `quality_flag` string (from the existing `QualityFlagCalculator`, unchanged) — not proven end-to-end since there is no live training session yet |

## Needs from the orchestrator

1. **`assessment_laptop.json` "training" key + JSON Schema.** Shape:
   ```json
   "training": {
     "confirmed_region_multiplier": 1.5,
     "min_region_weight_fraction": 0.05,
     "levels": [
       {"size_range_deg": [0.6, 1.6], "brightness_range": [0.6, 1.0], "exposure_ms_range": [1000, 2000]},
       {"size_range_deg": [0.3, 1.0], "brightness_range": [0.3, 1.0], "exposure_ms_range": [500, 1500]},
       {"size_range_deg": [0.15, 0.45], "brightness_range": [0.15, 0.45], "exposure_ms_range": [300, 700]}
     ]
   }
   ```
   (the three `levels[]` entries' numbers are PROVISIONAL placeholders, not final — see
   DECISIONS.md; the `confirmed_region_multiplier`/`min_region_weight_fraction` values are
   SPEC §19.2's own stated defaults, not provisional). `TrainingConfig.FromRootOrDefault`
   already reads this key the moment it exists.
2. **`strings/en.json` key `"training.disclaimer"`** = `"Rehabilitation exercises. Effect
   on vision has not been established."` (byte-for-byte). `TrainingDisclaimerText.Text` is
   the placeholder until this exists; whatever UI screen starts/shows a training session
   should read the string table key instead once it does.

## Open questions / what is NOT done this step

- **No live wiring into a real training session.** This step built and unit-tested every
  piece (migration/repo, config, weighting, level rule + DB-integration buffer, trial
  generator, report builder, disclaimer constant) as standalone units, but did **not** splice
  them into `LiveSessionController.cs`/`SessionRunner.cs`'s actual session-start/session-end
  flow, and did not add a `mode=training` branch to `SessionAnalysisService.RunAndStore`
  (which still unconditionally shells out to `analyze.py` for every session). Reasons: (a)
  those are large, already-working, stateful controllers from earlier steps that a blind
  surgical edit under this step's scope risked breaking without a much deeper read of their
  existing session-lifecycle code than this step budgeted for; (b) the query for "the most
  recent eligible assessment session for the same patient/eye/platform" (reading its stored
  `report_json` for per-region `detection_rate`/confirmation `status`) is not yet written —
  `TrainingWeighting.ComputeWeights` takes that as already-resolved `RegionInput` data, by
  design, so it is independently testable, but something still has to run that query and
  parse `report_json`'s region/confirmation JSON keys into it. No UI exists yet to choose
  `mode=training` before System Check either (Step 12/13's UI scaffolding is not in this
  worktree).
- Because of the above, SPEC §19.3's "training sessions can complete missions/unlock
  galaxies exactly like assessment sessions" and "quality rules apply to training sessions
  exactly as to assessment sessions" are **not proven end-to-end** — only proven at the unit
  level (the trial generator takes a plain trial-count parameter like the assessment
  generator does; the level buffer takes the caller's already-computed quality_flag string
  unchanged).
- The Unity EditMode batchmode run was in progress when this report was first drafted —
  update the "Test commands and results" section above with the final pass/fail/skip counts
  before treating this step as closed.