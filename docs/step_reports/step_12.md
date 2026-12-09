# Step 12 — Patient-facing screens (one galaxy)

SPEC.md §22 Step 12 row; §13.1-13.3 (screen flow, patient screens, keyboard/mouse); §12
(System Check); §14.2 (spatial-style patient UI / flat bento-grid clinician UI); §14.5-14.6
(shared components, polish rules).

## What changed

**Shared spatial-UI foundation** (`Scripts/Scene/UI/`):
- `SpatialPanel` — world-space glass panel at `spatial_ui.panel_distance_m` in front of the
  camera: rounded corners (procedural signed-distance-field texture, 9-sliced), panel-navy
  tint at `panel_opacity`, accent-blue rim, contact shadow, idle float. Background blur
  (`panel_blur_px`) is the one sub-requirement not implemented — see DECISIONS.md.
- `CogniButton` — the one shared START/CONTINUE button (SPEC §14.5), rounded rectangle
  (never pill-shaped), puffy inner highlight/shadow.
- `ProceduralUiTextures` — runtime rounded-rect fill/ring masks (original, procedural, never
  an imported image — §14.1's asset-origin rule).
- `WcagContrast` — exact WCAG 2.x formulas, verified against a known reference ratio
  (black-on-white = 21:1) and the project's own panel-navy/white pairing (really ≥ 4.5:1).

**`StringTable`** (`Scripts/Core/Config/`) — the first code to actually read `strings/en.json`
values at runtime (everything before this only generated key-name constants). ~30 new string
keys added (`patient.*`, `clinician.system_check.*`, `brief.lunar`).

**`PatientFlowController`** (`Scripts/Session/UI/`, namespace `CogniVision.Session.UI` to
avoid a circular asmdef reference through `Scene.Galaxy`) — all ten patient screens: Welcome,
Galaxy Selection, Mission Briefing, Instructions, Calibration, Countdown, Paused,
Confirmation-phase-start, Mission Complete, Mission Ended Early. Real string-table content,
real keyboard navigation via `KeyboardResponseInput` (the same proven event-based mechanism
as the real gameplay response key, not frame-polling — see "What I found" below), config-
driven key names, `has_seen_tutorial` branching.

**`SystemCheckController`** — the clinician-facing Pre-Session System Check gate (SPEC §12):
flat/bento clinician art direction, renders caller-supplied data checks (display/DB/config/
catalog/consent/analysis — computed by already-existing Step 2/5/6/9 checkers, not
re-implemented here), two live interactive clinician ticks (seated, eye-patch), a live
"press SPACE once" response-key test, Start gated on every required item (a warning-only
check never blocks Start by itself).

**Preview scenes** (dev-only, `#if UNITY_INCLUDE_TESTS`, same pattern as Step 9's preview):
`PreviewPatientFlow.unity` — the real screen flow inside the real Lunar Frontier environment.

## What I found (bugs caught by looking at real screenshots, not just passing tests)

1. **Screen GameObjects leaked across tests.** `CreateScreen` never parented screens under
   the controller, so a test's teardown never destroyed them; later screenshots showed
   several screens' text all bled together. Fixed by parenting every screen under the
   controller and removing an unnecessary forced-reparent in `SpatialPanel.Build`.
2. **Wrong `Transform.Find` paths** (`"Content/X"` instead of the real
   `"PanelCanvas/PanelContent/X"`) caused `NullReferenceException` in `ShowMissionComplete`
   and the screenshot capture the moment they ran.

Full story and the exact fixes: `DECISIONS.md` 2026-12-09.

## Deliberately deferred (tracked, not silent — DECISIONS.md "Step 12")

- The hand-off from these screens to a **production** (non-test-gated) live session engine
  — `LiveSessionController` stays test-gated with its own embedded dev key; connecting the
  real trial engine to these real screens is separate work that must land before the
  Milestone A "Windows build + one full end-to-end session" item.
- `SpatialPanel`'s background blur.
- Instructions' three steps are text-only (no icon asset pipeline exists yet).
- Galaxy-card arc layout renders correctly for the general case but only ever shows one
  centered card, because the catalog has one galaxy until Step 16/18.
- A minor, non-blocking layout gap: some buttons visually extend slightly past their panel's
  rounded bottom edge (still fully visible/clickable).

## Screenshots vs. reference

Captured at 1920x1080 (`docs/screenshots/step_12/`): `patient_welcome.png`,
`patient_galaxy_selection.png`, `patient_mission_briefing.png`, `patient_calibration.png`,
`patient_mission_complete.png`.

| Reference shows | This build | Rule |
|---|---|---|
| Flat overlay menus | Spatial-style world-space glass panels | §14.2 / §13.6 (ready for the future headset) |
| Pill-shaped START button | Rounded rectangle | §14.6 (no pill buttons) |
| "Space Explorer"-style address | Calm adult copy ("Mission complete.", "Well done.") | §13.2 adult tone |
| Several targets/busy scene behind menus | Calm, mostly-empty cockpit interior behind panels | §11.8 (brightness caps still apply behind UI) |
| (n/a — no equivalent) | Fixation cross visible behind every patient screen, not only Calibration | A side effect of the Step 9 environment's always-on-top fixation overlay camera, not a Step 12 design choice; §13.2's screen table only requires the fixation marker on Calibration. Left as-is (harmless, doesn't violate any rule) rather than special-cased per screen, given the schedule. |

## How to test manually

Open `PreviewPatientFlow.unity`, Game view at 1920x1080 (a red banner appears otherwise),
Play. Space advances Welcome → Galaxy Selection → Mission Briefing → Instructions →
Calibration (Space arms the "Ready." success state, auto-advances to Countdown after
`calibration.success_display_ms`) → Countdown (auto-advances after `countdown_seconds`).

## Test results

- EditMode (full suite): 207/207, 0 failed, 0 skipped.
- PlayMode (full suite, **without** `-nographics` per the 2026-11-25 rendering rule): 39/39,
  0 failed, 0 skipped.
- pytest: 95/95, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- Generator drift: none.
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), same SQLCipher/OS as
  prior steps (unchanged this step).

## Open questions for the mentor

None new this step beyond what's already in `PROJECT_GUIDE.md`.
