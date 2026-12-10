# Step 14 — Rehabilitation training sessions

SPEC.md §22 Step 14 row; §19 (region weighting, per-region levels, training report, mission
completion/quality parity with assessment).

## What changed

**Merged from a background specialist sub-session** (`line2-step15-14`, the same checkpoint
Step 15 was built on): every standalone SPEC §19.2/19.3 piece, already unit-tested —
`TrainingWeighting` (region weight formula), `TrainingLevelService` (the per-region
level-up/down rule) + `TrainingLevelSessionBuffer` (its DB-integration/commit-if-not-invalid
point), `TrainingTrialGenerator` (per-trial weighted region + level-range draw),
`TrainingReportBuilder` (the separate training-report shape), `TrainingConfig`,
`TrainingRegionLevelRepository` + `Migration0003TrainingRegionLevel`, and `analyze.py`'s
defensive guard against ever being invoked on a `mode = training` session. Its own draft
report explicitly flagged three things as not done: the "most recent eligible assessment
session" DB query, a real `training` config key, and any live wiring at all.

**Finished this step:**

- **The real `training` key**, in all four `assessment_laptop*.json` files and their JSON
  Schema, with exactly the already-documented PROVISIONAL defaults
  (`confirmed_region_multiplier` 1.5, `min_region_weight_fraction` 0.05, three `levels[]`
  ranges). `TrainingConfig.FromRootOrDefault` needed no code change — it was already
  forward-compatible with this key.
- **`TrainingWeightingSource.FindRegionInputs`** (`Scripts/Data/Repositories/`) — the real DB
  query `TrainingWeighting.ComputeWeights` was designed around: most recent same
  patient/eye/platform assessment session with `quality_flag != invalid`, reads its
  `report_json` into the `RegionInput` shape the pure weighting function expects.
- **Live wiring into `LiveSessionController`** (the only "live" session driver that exists —
  still test-gated, no production controller exists yet, same gap as Steps 12/13/15): a new
  `DebugModeOverride` field switches it into a training-mode branch that draws each trial's
  region+parameters one at a time (never pre-generated, since each draw must see the
  region's current level after this session's own prior outcomes), feeds every outcome to
  the level buffer, never schedules a confirmation phase, and at session end builds+stores
  the training report directly (new `TrainingSessionReportService`, `Scripts/Analysis/`) —
  never shelling out to `analyze.py`.
- **`TrainingReportBuilder.BuildReportJson`** — the actual JSON serialization of a training
  report (no `screening` block at all, SPEC 19.3), stored the same way an assessment
  report is (`SessionReportRepository.Insert` + `SessionRepository.SetReportStatus("ok")`).

## What I found

No bugs. The one real design question (how to keep the adaptive per-trial level draw
correct without pre-generating the whole session's trial list upfront, the way the
assessment path does) was resolved by generating training trials lazily, one at a time, in
`StartTrial()` itself, right before each trial starts.

## Deliberately not built (tracked, not silent)

- **No production (non-test-gated) session controller, no clinician UI to choose `mode =
  training` before System Check.** Same gap flagged in every recent step's report. This step
  proves the Step 19 logic works end to end through the live-but-test-gated controller; it
  does not make training reachable from a running app.
- `TrainingReportViewModel`/`TrainingReportController` (Step 13) are not wired to read a
  real stored training report yet — `TrainingReportBuilder.BuildReportJson`'s field names
  were chosen to match what that wiring will need, but the wiring itself is future work for
  whichever step builds the clinician shell.

## How to test manually

There is no UI to click through (see above). `LiveSessionControllerTrainingTests.cs`
(PlayMode) is the closest thing to a manual walkthrough: it drives a real training session
with simulated Space presses exactly as Step 8/10's assessment tests do, just with
`DebugModeOverride = "training"` set first.

## Test results

- EditMode (full suite): 308/308, 0 failed, 0 skipped (5 new:
  `TrainingWeightingSourceTests.cs`).
- PlayMode (full suite, run without `-nographics`): 44/44, 0 failed, 0 skipped (2 new:
  `LiveSessionControllerTrainingTests.cs`, with real Input System events and real elapsed
  time, proving the live wiring rather than re-testing already-unit-tested pieces).
- pytest: 128/128, 0 failed, 0 skipped (unchanged — this step touched no Python).
- `tools/check_hardcoding.py`: passes.
- Generator drift: none.
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

- Same open question as Steps 12/13/15: where does the clinician desktop shell (Login,
  Home, Patient detail, Settings — including the "choose assessment or training" step SPEC
  §19.1 requires) belong in the build order? It is the one thing standing between every
  one of these steps' real, tested backend logic and an actual running clinician workflow.
