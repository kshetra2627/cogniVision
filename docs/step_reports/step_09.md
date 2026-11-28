# Step 9 — Lunar Frontier Environment

Date: 2026-11-28

## What was built

**Real environment content** (`Scripts/Scene/`, `Scripts/Scene/Galaxy/`), replacing Step 7/8's
plain background:

- `CockpitInterior.cs` — SPEC §14.1's "window frame, side struts, low dashboard with softly
  glowing (non-flashing, static) panels", built procedurally (box geometry) from the display
  profile's own `cockpit_window.{left,right,up,down}_deg` angles, with real `BoxCollider`s so
  SPEC §11.6's PlayMode raycast test exercises real geometry, not a stand-in.
- `StarfieldController.cs` — SPEC §5.3's forward-motion starfield: small cubes on a seeded,
  deterministic layout, each streaming outward from the fixed camera along its own radial
  direction (the camera itself never moves, per §2.1), brightness capped at
  `scene_limits.forward_motion.star_streak_max_brightness`.
- `DestinationBodyMoon.cs` — the Moon, a procedurally-built sphere sized and positioned from
  `scene_limits.destination_body` (SPEC §11.5), dead ahead at eccentricity 0.
- `TargetAsteroidMeshLibrary.cs` — the real six-shape target asteroid set (`asteroid_01`..
  `asteroid_06`, SPEC §14.1), seeded per-vertex-displaced icospheres, replacing the single
  placeholder sphere `TargetAsteroidPlaceholder` used through Steps 7-8.
  `TargetAsteroidPlaceholder` now also renders on `SceneLayers.FixationLayer` (the same
  always-on-top overlay camera `FixationTarget` already used) rather than relying solely on
  the target shader's own ZTest-Always trick, now that real opaque cockpit geometry exists
  in the same camera for the first time (SPEC §5.2: target "rendered in front of the cockpit
  window and behind nothing").
- `LunarFrontierEnvironmentBuilder.cs` — composes all of the above plus the Step 7/8 camera
  and fixation wiring into one real scene, the same way `LiveSessionController.BuildScene()`
  already composes Step 8's live session.
- `GalaxyCatalog.cs` + `galaxy_catalog.json` + its JSON Schema — SPEC §3.4's catalog, with
  exactly the one galaxy Step 9 calls for: `lunar_frontier` (order 1, default unlock), its
  `mission_01`, and the `scout` rocket skin it unlocks.
- `Step09SceneBootstrap.cs` + `Step09LunarFrontier.unity` — open this scene and press Play to
  see the real environment (not gated behind `UNITY_INCLUDE_TESTS`: unlike Step 8's
  `LiveSessionController`, this is real environment-building code later steps' real game flow
  will also use).
- `LuminanceMeasurement.cs` — SPEC §11.8's exact measurement method (linear half-float
  `RenderTexture`, `AsyncGPUReadback`, `Y = 0.2126R + 0.7152G + 0.0722B`, mean and
  99th-percentile over the assessment-field annulus), used by the PlayMode test that writes
  `docs/luminance_report.md`.

## A real bug found and fixed (not papered over)

**Unity's ShaderLab `Color`-type properties are auto-converted from sRGB to linear**, which
silently distorted every `brightness` value both `CvFixedUnlit.shader` (targets, fixation)
and the new `CvSolidUnlit.shader` (Moon, cockpit, starfield) were asked to render. Found by
SPEC §11.8's own target-consistency test (`TargetConsistency_MeanLinearLuminance_...`), which
requires an exact linear relationship ("mean linear Y must equal brightness ×
normalized_albedo_Y within 1%") — the measured value matched an sRGB decode of the expected
value almost exactly (0.1222 computed vs. 0.1234 measured), confirming the cause.
**Fixed at the source**: both shaders' `_Color` property changed from ShaderLab type `Color`
to `Vector`, which carries no implicit color-space conversion. This also fixed Step 7's older
`TargetLuminance_ScalesWithBrightness_AndIgnoresSceneLighting` test, which had been passing
only because it read back through a second, independent gamma-encoding step (`TextureFormat.
RGB24`) that happened to land its ratio check inside a generous tolerance — not because the
underlying brightness math was actually correct. That test now reads back in linear space
directly and asserts the true 2.0 ratio, not a coincidentally-close one. Full narrative in
`DECISIONS.md`.

## Requirement checklist (SPEC §22 Step 9)

| Requirement | Proof |
|---|---|
| Shared cockpit interior with clear window | `CockpitInterior.cs`, built from the real `cockpit_window` angles; §11.6 numeric check (`DestinationBody_NumericCheck...` covers the shared math) |
| Forward-motion starfield | `StarfieldController.cs`; visible in `docs/screenshots/step_09/lunar_frontier_gameplay.png` (two stars are in frame at the captured moment — see "What I did not test") |
| Moon (destination body) | `DestinationBodyMoon.cs`; §11.5 numeric check (`DestinationBody_NumericCheck_PassesWithRealConfig`) and measured peak luminance (`DestinationBody_MeasuredPeakLuminance_DoesNotExceedMaxBrightness`) both pass |
| Fixed target set | `TargetAsteroidMeshLibrary.cs`, 6 distinct deterministic shapes (`TargetAsteroidMeshLibraryTests`) |
| Scout skin | `galaxy_catalog.json`'s one rocket skin, unlocked by `lunar_frontier` (`GalaxyCatalogTests`) |
| Catalog with one galaxy | `galaxy_catalog.json` validated against its schema, exactly one galaxy (`GalaxyCatalogTests`) |
| §11.5 pass | `DestinationBody_NumericCheck_PassesWithRealConfig`, `DestinationBody_MeasuredPeakLuminance_DoesNotExceedMaxBrightness` |
| §11.6 pass, incl. raycast | `CockpitRaycast_NoRayToAnyRegionGridPointHitsCockpitGeometry` — real `Physics.Raycast` against real `BoxCollider`s, over every region's centre/jitter-edge/min/max-eccentricity/largest-target-rim candidates |
| §11.8 pass | `AssessmentFieldLuminance_WithinToleranceOfReference_AndReportWritten` (writes `docs/luminance_report.md`: mean 0.0028, p99 0.0028, limit 0.2000, PASS) and `TargetConsistency_MeanLinearLuminance_MatchesBrightnessTimesAlbedo` |
| Not yet proven | Scenery Director integration (Step 11), rocket skin exterior visuals / Galaxy Selection / Mission Briefing screens (Steps 12/15), additional galaxies (Step 16) |

## Visual comparison against `docs/ui_reference/cognivision_reference.png`

- **Cockpit frame near-invisible in the screenshot**: the laptop display profile's actual
  camera FOV (≈19.0° horizontal half-angle, ≈11.0° vertical) is only about 0.5° wider than
  the configured `cockpit_window` clear-window angles (18.5°/10.5°). The frame's inner edge
  must sit exactly at the clear-window boundary (the same boundary the §11.6 raycast test
  checks against), so only the ~0.5°-wide sliver between that boundary and the true frustum
  edge is ever visible — a handful of edge pixels at 1920×1080, not a thick border. This
  matches SPEC §14.1's own description of `cockpit_01_laptop` as **"a thin rim around the
  screen edges"** exactly; it is not a difference from the reference, it is the laptop
  profile's real geometry. The frame's correct position is proven by the passing raycast
  test, not by visibility in a screenshot.
- **Starfield is sparse in the captured frame** (two stars visible): 140 stars scattered
  across the full sphere around the camera, with only a roughly 22°×19° visible frustum,
  means only ~1-2 are in view at any instant — this is a known, honest simplification (noted
  below), not a SPEC requirement violation; §5.3's only Step-9-relevant rule ("streams gently
  outward... never exceeds star_streak_max_brightness") is satisfied either way.
- Everything else matches Step 7/8's existing, already-reviewed differences from the
  reference (one target at a time, no spatial UI panels in the assessment field, no "visual
  field map" wording) — no new deviations introduced.

## Full suite counts

| Suite | Result |
|---|---|
| Unity EditMode | 176/176 passed, 0 failed, 0 skipped |
| Unity PlayMode | 23/23 passed, 0 failed, 0 skipped (real GPU rendering, real raycasts, real `AsyncGPUReadback`) |
| pytest (analysis/) | 76/76 passed, 0 failed, 0 skipped |
| `tools/check_hardcoding.py` | passed, 0 findings (44 reviewed `allow-literal` exceptions) |
| `tools/generate.py --check` | no drift |

## What I did not test

- The starfield's visual density/distribution is a basic, honest placeholder (full-sphere
  scatter, not biased toward the camera's actual view cone) — deliberately conservative so it
  cannot contaminate the §11.8 luminance budget, at the cost of looking sparse in a single
  frame. A denser, frustum-biased distribution is a polish item for a later step, not
  required by any Step 9 exit criterion.
- Scenery Director integration (actually spawning scenery asteroids between trials) is
  explicitly Step 11's job per the build order; `scenery_asteroid_categories` exist in the
  catalog as data only, not yet wired to anything.
- Rocket skin exterior visuals (Scout's actual 3D model, engine glow, completion animation)
  are Step 15's job; Step 9 only needs the skin to exist in the catalog and pass the
  cockpit raycast test, which a skin with no additional decal geometry does trivially.
- `GalaxyCatalog`'s full SPEC §3.4 startup validation ("every referenced environment,
  destination body, scenery category, mission, intro/outro sequence, mission event, rocket
  exterior and animation must exist") is checked only for the fields with a real asset
  pipeline today (the galaxy's own id, its mission and rocket-skin references, via
  `GalaxyCatalogRules.FindDanglingReferences`). Mission events, scenery categories and
  intro/outro sequences have no real asset system yet (Steps 11/16) and are not
  existence-checked until those steps build something to check against.
- No manual check of the real Editor scene was done by me (Unity stays closed per
  instructions); see "Manual checks" below.

## Manual checks for you

1. Open `Step09LunarFrontier.unity` and press Play. You should see: the Moon centered ahead
   (overlapping the fixation crosshair, both dead ahead), a thin dark cockpit rim at the very
   edges of the screen (subtle — see "Visual comparison" above for why), and a faint,
   slow-drifting starfield.
2. Look at `docs/screenshots/step_09/lunar_frontier_gameplay.png` and
   `docs/luminance_report.md` for what the automated tests actually captured/measured.
3. If you want to see a target: this scene doesn't run trials (no Countdown/trial engine
   wiring yet, Step 8's `LiveSessionController` still owns that) — it is purely the
   environment Step 9 was scoped to build.

## Process note

Followed the fast inner-loop workflow (compile-only + `-testFilter` while debugging; full
EditMode/PlayMode/pytest/hardcoding/drift suites run once at the end, after the shader fix
above was verified not to regress anything).
