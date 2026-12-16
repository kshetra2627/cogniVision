# Step 11 — Scenery Director

SPEC.md §5.3 (procedural scenery, forward motion), §6.1 (PRNG streams 2/3), §22 Step 11 row
("procedural scenery (rocky, cratered), streams 2-4, pooling, preload before Countdown,
GameplayEvent logging").

**Amended 2026-12-15, before Step 19 started:** user review caught two real gaps the original
version of this report did not surface — scenery was never actually scaled by
`scenery_asteroids.max_brightness` (only checked at config-validation level, never applied to
what rendered), and scenery was placed inside the assessment field annulus instead of outside
it (SPEC §2.3/§11.8). Both fixed, with new tests (a real-rendering brightness comparison and a
spatial-placement check); full reasoning in `docs/DECISIONS.md` 2026-12-15 "Step 11 fix".
360/360 EditMode, 47/47 PlayMode, 128/128 pytest, all 0 failed/0 skipped after the fix.

## What changed

- **`SceneryAsteroidMeshLibrary`** (`Scripts/Scene/`): the real scenery asteroid library SPEC
  §5.3 calls for — 5 categories (rocky, cratered, icy, volcanic, metallic) × 6 deterministic
  procedural models (30 meshes total), generalizing `TargetAsteroidMeshLibrary`'s seeded
  radial-displacement pattern with a category-specific displacement amount and flat tint, so
  scenery reads as visually distinct from targets (§5.3 rule 4) at a glance.
- **`SceneryDirector`** (`Scripts/Session/`): the real scheduler. Two independent PCG32 streams
  (2 = timing/motion, 3 = appearance, both seeded from `scene_seed`, never stream 1 — §6.1),
  object pooling (pool built once in the constructor, before the first trial starts), and the
  three scheduling rules: a pass may start only during `InterTrial` (never a trial or pause),
  only if it would complete at least `clear_before_onset_ms` before the next trial's
  already-known onset, and respecting `max_concurrent`/`min_gap_between_ms`. Every completed
  pass writes one `GameplayEvent` (`scenery_asteroid`, `passed`, `event_ref` = category); a
  pass aborted mid-flight (defensive `OnTrialStarted()` cleanup, which should never actually
  fire given the scheduling guarantee above, but guarantees the invariant regardless) is
  discarded, never logged.
- **`GameplaySessionRepository`** (new): `GameplayEvent.gameplay_session_id` is a mandatory,
  non-null foreign key, but nothing ever created a `GameplaySession` row before this step (Step
  16, mission progression, is where that table's real meaning lives). Rather than half-build
  Step 16 or leave scenery logging broken, this creates exactly the one real row per assessment
  session that the foreign key needs — the single galaxy ("lunar_frontier"), the single rocket
  skin ("scout"), `chosen_by = "clinician"` (no patient-facing picker exists yet) — explicitly
  scoped to what Step 11 needs, not mission/unlock logic itself (see its own doc comment).
  Also finally gives `SceneSeed.Derive` (written in Step 3/4-era groundwork, never actually
  called by any runtime code until now) a real caller.
- **`AssessmentConfigRules`** gained the two SPEC §3.3 scenery cross-field validation rules:
  `IsSceneryPassDurationValid` (`pass_duration_ms + clear_before_onset_ms` must fit inside
  `inter_trial_interval_ms[1]`) and `IsDecorativeBrightnessValid` (star streak/destination
  body/scenery brightness must all stay strictly below `brightness_range[0]`).
- **`GalaxyCatalogRules.FindDanglingReferences`** now also checks every galaxy's
  `scenery_asteroid_categories` against the real asset library — explicitly deferred since
  Step 9 ("Scenery Director is Step 11... deliberately not existence-checked until those steps
  build something to check against"), now closed.
- Wired into `SessionEngine`/`ProductionSessionController`/`LiveSessionController`: real
  `scene_limits.scenery_asteroids` config values, the chosen galaxy's categories, and the new
  `GalaxyId`/`RandomSeed`/`MissionId`/`RocketSkinId`/`CatalogVersion`/`AssetLibraryVersion`/
  `ProcgenAlgorithmVersion` Config fields feed both the `GameplaySession` row and the director.

## What I found

`SceneryAsteroidMeshLibrary`/`SceneryDirector`'s own build surfaced the `GameplaySession`
foreign-key gap above — not a bug in prior work, just a dependency Step 11 needed that only
Step 16 was originally going to build. Scoped narrowly rather than reaching ahead into Step
16's actual mission/unlock logic.

## Deliberately not built

- Mission events (§5.5) — a separate SPEC feature sharing scenery's timing rules but gated
  behind missions existing (Step 16), not scenery itself. Config already reserves
  `mission_events` but nothing reads it yet.
- Stream 4 ("cosmetic presentation... intro/outro variation, mission-event selection") — SPEC
  §6.1 lists it alongside streams 2/3 but its actual consumers (intro/outro sequences, mission
  events) are Step 16/Step 5.5 scope, not Step 11's own scenery passes. Not drawn from yet;
  tracked for whichever step builds intro/outro variation.
- Scenery for the 3 galaxies that don't exist yet (Step 18) — the library already supports all
  5 categories so those galaxies need no further asset work, only their own catalog entries.

## How to test manually

No clinician-visible UI (scenery is purely an in-session visual, not a screen). Run the live
session smoke test: `PreviewLunarFrontierLiveSession.unity` in Play mode, watch for small
rocky/cratered asteroids drifting past in the periphery between trials, never during an
active trial's exposure/response window.

## Test results

- EditMode (full suite): 359/359, 0 failed, 0 skipped (21 new: `SceneryDirectorTests` ×7,
  `SceneryAsteroidMeshLibraryTests` ×7, `ConfigLoaderTests` scenery-rule additions ×6,
  `GalaxyCatalogTests` category-check additions ×2... exact count per the suite).
- PlayMode (full suite, run without `-nographics`): 46/46, 0 failed, 0 skipped (1 new:
  `SceneryDirectorLiveTests` — proves, through a real live session with a dedicated
  scenery-friendly fast-timing config, both that scenery never renders during an active trial
  and that a real pass actually completes and logs a `GameplayEvent`, not a trivially-green
  "never triggers" test).
- pytest: 128/128, 0 failed, 0 skipped (no Python-side change this step).
- `tools/check_hardcoding.py`: passes.

## Requirement checklist

| SPEC requirement | Proof |
|---|---|
| §5.3 scenery asteroid library, ≥6 models × 5 categories | `SceneryAsteroidMeshLibraryTests` |
| §5.3 rule 1: only during inter-trial delay, never a trial/pause | `SceneryDirectorLiveTests` (live) + `SceneryDirectorTests` (unit) |
| §5.3 rule 2: must clear before next onset | `SceneryDirectorTests.NeverStartsAPassThatWouldNotClearBeforeTheNextOnset` |
| §5.3 rule 3: max_concurrent / min_gap_between_ms | `SceneryDirectorTests.RespectsMaxConcurrent*` / `RespectsMinGapBetweenMs*` |
| §5.3 rule 5: never reads stream 1 | By construction — `SceneryDirector` only ever receives streams 2/3 |
| §5.3 rule 6: one GameplayEvent per completed pass | `SceneryDirectorTests.StartsAndCompletesAPassThatFits*` + live test |
| §5.3 performance: pooling, preload before Countdown | Pool built in `SceneryDirector`'s own constructor, called from `SessionEngine`'s constructor, before `StartTrial()` |
| §3.3 scenery config cross-field validation | `ConfigLoaderTests` scenery-rule additions |
| §3.4 catalog scenery-category existence check | `GalaxyCatalogTests` category-check additions |

## Open questions for the mentor

None blocking. Mission events (§5.5) and stream 4 stay unbuilt until Step 16 gives them
something real to attach to — flagged above, not silent.
