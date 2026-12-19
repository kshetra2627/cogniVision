# HUMAN_CHECKS Part B items 9/10 — UI redesign screenshot batch and comparison (2026-12-19)

## What changed

New `UiRedesignScreenshotCapture.cs` (PlayMode), same manual camera-to-RenderTexture
technique as every other screenshot test in this codebase (Step 07/08/09/12/13; see
`ClinicianScrollScreen`'s own doc comment on why `ScreenCapture`'s batchmode API can't be
used). Captures four of the screens touched by this session's HUMAN_CHECKS fixes, each at
1920x1080, into `docs/screenshots/ui_redesign/`:

- `home.png` — confirms the Home card/pluralization fix (item 8).
- `patient_detail.png` — confirms the Reassign-behind-a-button fix (item 6) and the
  "quality pending" no-double-dash fix (item 6/placeholders).
- `settings.png` — confirms the Settings sectioning/Restore/accounts-list redesign (item 5).
- `start_session.png` — confirms the earlier System Check/radio-dot fixes still render
  correctly.

`SystemCheckController` is deliberately not in this batch: it builds its own
`ScreenSpaceOverlay` canvas rather than reusing `ClinicianScrollScreen`'s dedicated
`WorldSpace` camera, and `ClinicianScrollScreen`'s own history (`DECISIONS.md` "Step 13
screenshot bug") already found that `ScreenSpaceOverlay`/`ScreenSpaceCamera` canvases render
blank under this manual capture technique. Capturing it would need a different technique --
out of scope for this pass, not silently skipped.

## Comparison against docs/ui_reference/cognivision_reference.png

**Clinician screens (Home, Patient detail, Settings, Start session) are a good match for
their own art-direction target.** CLAUDE.md section 14.2 splits art direction: patient
menus get "spatial-style glass panels," gameplay is minimal, but **clinician screens are
"flat minimal bento grid"** -- a deliberately different, plainer style than the reference
image's illustrated patient-facing panels. All four captured screens show exactly that:
dark navy cards, flat accent-blue buttons, a starfield background, clear section headings,
labelled fields with visible borders, visible radio dots and checkboxes. This is the
correct target for these screens, not a gap.

**Results Dashboard (`docs/screenshots/step_13/results_dashboard.png`, already existing from
Step 13) is a reasonably close structural match to the reference's "Performance Summary"
panel:** stat tiles (valid trials / detected / missed / detection rate), direction-wise
bars per region, and a circular detection-map wheel at the bottom, all on the same dark
starfield background. The reference's bars are smooth blue gradients and its wheel is a
smooth green-yellow-red gradient heatmap; this build's bars are flat-colored segments and
its wheel is a faceted pixel-art wedge style -- a legitimate difference, not an error:
CLAUDE.md section 14.6 forbids AI-generated images, and the reference's painted-illustration
style is exactly that kind of asset. Procedural wedges/bars are the compliant interpretation
of the same information, not a literal pixel-for-pixel copy.

**Patient-facing flow screens (Welcome, Instructions, Calibration, Countdown -- Step 12)
still show a visible gap against the reference's illustrated panels.**
`docs/screenshots/step_12/patient_welcome.png` has the right structural elements this
session already fixed (the "CogniVision" brand heading, "See - Detect - Explore" tagline,
a procedural crosshair icon, a START button) but the background is a plain dark gradient
card, not the reference's rich scene (a planet, a starfield, a small rocket illustration).
The reference's rocket/planet/nebula artwork is itself the kind of painted illustration
CLAUDE.md section 14.6 forbids reproducing directly ("no AI-generated images," "drawn icons
only") -- matching it fully means building a richer **procedural** scene (more detailed
geometric planets, layered parallax starfield, a simple procedurally-drawn rocket shape)
for these specific screens, not copying the reference's art style. That is a larger,
open-ended visual-design task on its own, not a quick fix alongside the other HUMAN_CHECKS
items in this session -- flagged here rather than left silently incomplete.

## Test results

- `bash tools/run_playmode.sh` — 57/57 passed (53 before this item; 4 new screenshot
  captures).
- `python tools/check_hardcoding.py` — passed, no hardcoded literals found.
- `python tools/generate.py --check` — no drift.
- Not yet tested: a real Windows build (deferred per standing instruction not to touch
  `Builds/` until the user says "done testing").

## Open questions

**Item 9 ("continue the UI redesign to match the reference image") is only partially
addressed.** Clinician screens and the Results Dashboard already match their own correct
art-direction target closely. The patient-facing flow screens (Welcome/Instructions/
Calibration/Countdown/Gameplay) still read as plain dark cards rather than the reference's
richer illustrated scene, and closing that gap properly (procedurally, per CLAUDE.md) is a
sizeable follow-on design task -- not completed this session. Recommend scoping it as its
own step rather than folding it into the remaining HUMAN_CHECKS cycle.
