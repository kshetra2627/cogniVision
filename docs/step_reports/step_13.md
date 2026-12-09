# Step 13 — Full analysis + Results Dashboard

SPEC.md §22 Step 13 row; §13.4 (Desktop Results Dashboard, Training Report, Mission Summary
card, Session Quality); §18.4-18.5 (confirmation results, per-eye/visit screening); §14.2
(flat/bento clinician UI).

## What changed

**Analysis plumbing** (merged earlier from a background specialist sub-session working in
parallel, `line3-step20-13`, reconciled into master per `DECISIONS.md` 2026-12-09 "Step 13
merge"): `ReportStatistics.ComputeVisitScreening` (the real SPEC §18.5 between-eye check +
visit-level combination, mirrored exactly by `cv_analysis/screening.py`'s
`compute_visit_screening`), and three pure, engine-agnostic view-models —
`ResultsDashboardViewModel`, `SessionQualityViewModel`, `TrainingReportViewModel`
(`Scripts/Analysis/Dashboard/`). These already had test coverage for the underlying maths
(`ConfirmationAndScreeningStatisticsTests.cs`, `test_screening.py`) but, by their own doc
comments, none of the actual Unity UI existed yet.

**Built this step:**
- `MissionSummaryViewModel` (`Scripts/Analysis/Dashboard/`) — a small, new, pure passthrough
  view-model for the Mission Summary card's own data (galaxy, mission status, rocket skin,
  unlocks, scenery asteroids/mission events shown), which no existing view-model covered.
- `ClinicianScrollScreen` (`Scripts/Session/UI/`) — shared scaffolding for a long,
  scrollable clinician screen: a world-space canvas (same `RenderMode.WorldSpace` +
  pixels-per-meter convention as `SpatialPanel`, for a proven-working screenshot path) with
  a `ScrollRect` + `VerticalLayoutGroup` + `ContentSizeFitter` content column, plus row/card/
  bar-row/button helpers and `AddFixedSizeCenteredContainer` for the one element (the
  detection map) that must not stretch to the column's full width.
- `ResultsDashboardController` — renders a `ResultsDashboardViewModel.Model`: eye badge,
  three status badges (Mission/Quality/Report, never merged into one label, §13.4), the
  laptop-limitation sentence, screening card(s) (this-eye always, visit-level when a fellow
  eye exists within the visit window), trial-statistics rows, 8 direction bars (bar color =
  band, missed/late counts), an 8-wedge radial detection map (new procedural SDF wedge/ring
  textures in `ProceduralUiTextures`, reusing the Step 9/12 convention), the missed-response-
  pattern sentence, a confirmation-results table (shown only when at least one region was
  flagged), Export/Retry buttons (real events, not yet wired to anything — export is Step 15
  scope), the provenance line, and the persistent footer disclaimer.
- `SessionQualityController` — renders a `SessionQualityViewModel.Model`: head movement ("not
  measured"), early exit, invalid trials (with reasons), stray presses (total/scenery/mission
  event), focus losses, low-frame-rate trials, scenery asteroids shown, galaxy, quality flag.
- `TrainingReportController` — renders a `TrainingReportViewModel.Model`: per-region
  trials/detected, level changes (region/old level/new level/reason), the fixed
  rehabilitation disclaimer, and the same Mission Summary card as the Results Dashboard. No
  bands, no detection map, no screening card (§19.3).
- ~25 new `strings/en.json` keys (`dashboard.*`, `session_quality.*`,
  `training_report.level_change_sentence`) for every label on these screens — no hardcoded
  English text, same rule as every other screen.

**Scoped to these three screens only.** SPEC §13.4's full table also lists Login, Home,
Patient detail, Confirm code and Settings — the rest of the clinician desktop shell. None of
that exists on this branch (confirmed by search: no Login/Home scene), and
`PROJECT_GUIDE.md`'s own step breakdown scopes Step 13 narrowly to "the real clinician-facing
Results Dashboard, session quality screen, and the Mission Summary game-progress card." Built
standalone, independently testable/screenshot-able controllers (same precedent as Step 12's
`PreviewPatientFlow` scene), not wired into a Login/Home navigation flow that is not assigned
to any step yet. See `DECISIONS.md` 2026-12-09 for the full reasoning.

## What I found (bugs caught by looking at real screenshots, not just passing tests)

1. **`Mask` silently clips everything when the capture RenderTexture has no usable stencil
   attachment.** The first screenshot attempt rendered completely blank except the camera's
   own clear color; a plain `Image` placed directly on the same canvas (outside the masked
   `ScrollRect` viewport) rendered perfectly, isolating the bug to the mask itself. Switched
   the viewport from `Mask` to `RectMask2D` (clips geometry directly, no stencil-buffer
   dependency, and Unity's own recommended choice for a rectangular `ScrollRect` viewport).
2. **The detection map rendered many times its intended 340x340 size, overflowing the
   frame.** `Content`'s `VerticalLayoutGroup` has `childForceExpandWidth = true` so ordinary
   rows stretch to the column's full width; this also force-stretched the fixed-size
   detection-map container, since `childForceExpandWidth` overrides a child's own preferred/
   fixed size. Fixed with the standard nested-layout-group technique
   (`AddFixedSizeCenteredContainer`): a `HorizontalLayoutGroup` with
   `childForceExpandWidth = false` carves out one fixed-size, centered child inside an
   otherwise force-expanding column.

Full story and exact fixes: `DECISIONS.md` 2026-12-09.

## Deliberately not built (tracked, not silent)

- Export and Retry buttons exist and fire real events (`ExportRequested`/`RetryRequested`)
  but do nothing yet — the actual export (§17.7) is Step 15 scope.
- Session Comparison (§13.4, marked *optional* in SPEC) is not built.
- Login/Home/Patient detail/Confirm code/Settings (the rest of the clinician desktop shell) —
  see "Scoped to these three screens only" above.
- The detection map's soft-shading/legend styling is simpler than the reference image's
  smooth blended heatmap — already an explicit, SPEC-sanctioned deviation (§13.6: "8 discrete
  band-colored wedges with soft shading" is the spec'd build, not the smooth heatmap).

## Screenshots

Captured at 1920x1080 (`docs/screenshots/step_13/`): `results_dashboard.png`,
`session_quality.png`, `training_report.png`, built from representative sample data (not a
real session) to exercise every row type at once (screening card, all three badges, all
eight direction bars across all three bands, a CONFIRMED region, invalid trials with a
reason, level changes, unlocks).

## How to test manually

There is no scene wiring these screens into a real session yet (see "Scoped to these three
screens only"). `Step13ScreenshotCapture.cs` (PlayMode) builds each controller directly from
sample data and captures it — the same pattern used to produce the screenshots above.

## Test results

- EditMode (full suite): 229/229, 0 failed, 0 skipped (8 new: `DashboardViewModelTests.cs`).
- PlayMode (full suite, **without** `-nographics` per the 2026-11-25 rendering rule): 42/42,
  0 failed, 0 skipped (3 new: `Step13ScreenshotCapture.cs`).
- pytest: 122/122, 0 failed, 0 skipped (unchanged this step).
- `tools/check_hardcoding.py`: passes.
- Generator drift: expected `StringKeys.cs` growth only (new string keys), confirmed via
  `tools/generate.py --check`.
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

- Where does the rest of the clinician desktop shell (Login, Home, Patient detail, Settings)
  belong in the build order? It is not currently assigned to any step in `PROJECT_GUIDE.md`'s
  breakdown, but SPEC §13.4 lists it, and the Windows-build end-to-end test later in
  Milestone A will need *some* way to reach these screens from a running app.
