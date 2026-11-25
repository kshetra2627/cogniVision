# Step 7 — Scene Proof

Date: 2026-11-25

## What was built

**`Scripts/Scene/` (new `CogniVision.Scene` assembly content):**
- `GameplayCameraSetup`: sets the gameplay camera's vertical FOV directly from the display
  profile (SPEC §11.3 `2*atan((height_cm/2)/viewing_distance_cm)`), physical aspect ratio,
  near/far clip planes, disables URP post-processing and antialiasing (§11.8), and clears to
  the real `design_tokens.json` `bg-deep-space.from` color (no galaxy art exists yet --
  Step 9/10).
- `SceneLayers` / `FixationOverlayCameraSetup`: the mechanism that makes the fixation target
  always render on top (§14.1), using URP's own camera stack (see "What went wrong" below).
- `FixationTarget`: procedurally builds the glowing core + crosshair + ring from
  `design_tokens.json`'s new `fixation` block and `accent-blue.glow`, sized in degrees via
  `VisualAngle.BoundingDiameterM` so it stays proportionate to `render_distance_m`.
- `TargetAsteroidPlaceholder`: places one target per §5.1 G1-G7 (direction, position, bounding
  diameter) and scales its color by `brightness`, using the same fixed-unlit shader as the
  fixation -- a flat-colored sphere standing in for the real asset pipeline (6 realistic
  rocky asteroids), which SPEC's own build order assigns to Steps 9/10, not this one.
- `ProceduralMeshes` / `DesignTokensLoader`: shared mesh-building and design-token-reading
  helpers (disc, cross, ring; hex color parsing).
- `Shaders/CvFixedUnlit.shader`: the one shader `target_appearance.target_lighting` and the
  fixation both use -- ignores scene lights, fog, and post-processing by construction (it has
  no lighting inputs at all).

## What was deferred, and why

Per SPEC's own build order (§22), the asset pipeline (6 realistic rocky asteroid models,
cockpit geometry, starfield/forward motion, destination bodies) belongs to Steps 9 and 10,
not Step 7's "scene proof." This step proves the placement/FOV/luminance math and the
always-on-top mechanism work, using a placeholder sphere and a plain background, exactly as
Step 8's own exit criteria describe ("plain background, no galaxy art yet").

## Requirement checklist (SPEC §22 Step 7)

| Requirement | Proof |
|---|---|
| Base scene, full-screen camera from the display profile | `GameplayCameraSetup`, exercised by every test below |
| Camera FOV test | `CameraFov_MatchesDisplayProfileFormula` |
| One target rendered per §5.1 (G1-G7) | `TargetAsteroidPlaceholder` + `TargetPlacement_RendersWithinOnePixelOfPredictedScreenPosition` |
| Rendering placement test (within 1 px) | `TargetPlacement_RendersWithinOnePixelOfPredictedScreenPosition` (4 angle/eccentricity cases, real GPU render, centroid-based pixel detection) |
| `FixationTarget` component | `FixationTarget.cs`, always on top: `FixationTarget_AlwaysRendersOnTop_EvenInFrontOfAnOpaqueOccluder` |
| Post-processing disabled on the gameplay camera (§11.8) | `CameraSetup_DisablesPostProcessing` |
| Target luminance consistency / ignores scene lighting (§5.2) | `TargetLuminance_ScalesWithBrightness_AndIgnoresSceneLighting` (a bright directional light is added and must not change the rendered pixel) |
| Visual screenshot + reference comparison (new rule) | `docs/screenshots/step_07/gameplay_scene_proof.png`, compared below |
| Not yet proven | Real target/cockpit/starfield assets (Steps 9-10); the fixation/target's exact angular sizing against a *finished* reference galaxy (no galaxy exists yet) |

## Full suite counts

| Suite | Result |
|---|---|
| Unity EditMode | 155/155 passed, 0 failed, 0 skipped |
| Unity PlayMode | 7/7 passed, 0 failed, 0 skipped (real GPU rendering, not `-nographics` -- see below) |
| pytest (analysis/) | 56/56 passed |
| `tools/check_hardcoding.py` | passed, 0 findings (new allow-literal exceptions documented in the diff: Unity layer index, built-in render-queue constants, mesh-index offsets, pixel-search-window constant in test code) |
| `tools/generate.py --check` | no drift |
| Language/copy test | not applicable this step -- no user-visible text exists yet (first UI strings arrive with the child screens, Steps 11+) |

## A real `-nographics` discovery (process-level, affects every future rendering step)

`-nographics` disables the real GPU device. The first PlayMode run of this step's new
rendering tests used it (as every prior step had, since none of them rendered anything) and
every pixel-reading test came back with the exact same uniform placeholder color regardless
of what was in the scene -- a silent fake, not a crash. **From now on, any PlayMode run
containing a rendering test must omit `-nographics`.** Full detail in `DECISIONS.md`.

## Three attempts at "always drawn on top" (SPEC §14.1)

1. A single camera with `ZTest Always` + high render queue -- looked right under the fake
   `-nographics` renders, failed under real rendering (occluder won).
2. Two cameras, manually calling `mainCam.Render(); overlayCam.Render();` with the overlay's
   `clearFlags = Depth` -- passed a narrowly-written test, but the full screenshot proved it
   silently erased the base camera's entire render (background, target) and replaced it with
   Unity's own default camera color, because Unity 6's Render Graph does not reliably
   composite two independent `Camera.Render()` calls to the same RenderTexture.
3. **URP's actual camera-stack mechanism** (overlay camera added to the base camera's
   `cameraStack`, only the base camera's `Render()` called) -- this is the shipped, correct
   version. Full root-cause narrative in `DECISIONS.md`, including the real production bug
   found along the way (`GetUniversalAdditionalCameraData()` resetting `clearFlags` to
   `Skybox` as a side effect) and the test-quality bug (checking one exact pixel for a
   several-pixel-wide shape).

## Visual comparison against `docs/ui_reference/cognivision_reference.png`

Compared `docs/screenshots/step_07/gameplay_scene_proof.png` against the reference's
"Gameplay (example view)" panel.

| Reference shows | This screenshot | Why (rule) |
|---|---|---|
| Cockpit frame, window struts | None | Deferred to Step 9 (`cockpit_01_laptop`); SPEC §22 build order |
| Starfield, forward motion, planets | Plain near-black background | Deferred to Steps 9-10 (Lunar Frontier environment, Scenery Director); §22 |
| Several target-like asteroids at once | One target | **SPEC §13.6 explicit deviation**: "Several target-like asteroids at once → Build: One target at a time... Each target is one controlled trial" |
| Realistic rocky asteroid texture | Flat placeholder sphere | Real asset pipeline deferred to Steps 9-10; this is a geometry/rendering proxy only (documented in `TargetAsteroidPlaceholder.cs`) |
| Soft glow/bloom halo around the fixation marker | Crisp edges, no glow | **SPEC §11.8 explicit rule**: "the gameplay camera has no post-processing: no bloom... Menus... may use post-processing on a different camera... disabled during the trial loop" -- bloom is forbidden in the assessment field by design, not missing by oversight |

Checked against §14.6: no purple gradients (navy/blue only), no pill buttons (none present),
no emoji, no em dashes, no placeholder text (no text at all yet), contrast between the
fixation/target and the background is clearly readable, nothing clipped.

## What I did NOT test

- The actual child-facing scene flow (Countdown, trial loop wiring) -- that is Step 8's
  vertical slice.
- Real target/cockpit art, starfield, destination body (Steps 9-10's own exit criteria).
- Multiple simultaneous rocket skins or galaxies against the cockpit/luminance checks
  (nothing to check yet -- no cockpit or galaxy exists).
- Whether the camera-stack approach holds up once a cockpit model and starfield are also in
  the scene (reasonable to expect yes, since it is URP's own documented mechanism, but not
  proven until Step 9).

## Manual checks

None required this step (everything here is proven by automated PlayMode tests with real
GPU rendering).
