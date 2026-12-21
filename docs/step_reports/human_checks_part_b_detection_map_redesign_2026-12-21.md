# HUMAN_CHECKS Part B item 1 — detection map redesign (2026-12-21)

## What changed

Redrew the Results Dashboard / Session Comparison detection-map widget to address
"pixelated, no direction labels, no percentages, a black hole in the centre":

1. `ProceduralUiTextures.BuildDonutWedgeFill`/`BuildDonutWedgeOuterRing` now anti-alias the
   angular wedge edges (previously hard-edged, deliberately, per the old doc comment) and
   bake at a higher resolution (256px vs. the shared 64px) specifically for this widget.
2. `DetectionMapRenderer.Draw` now places a region-code label (UL, U, UR...) just outside
   each wedge and a detection-percentage label inside it, and fills the donut's center hole
   with the same procedural crosshair icon Instructions already uses, instead of leaving it
   empty.
3. `ResultsDashboardController.AddLegendRow` now shows a small color swatch next to each of
   the four band labels, instead of plain text with no color shown.

## How to test manually

- Open a completed assessment's Results Dashboard: confirm the detection map wheel reads
  as smooth (not jagged) at its real size, each of the 8 wedges has a region-code label
  just outside it and a percentage inside it, a small crosshair sits in the center, and the
  legend below shows four colored swatches next to their labels.
- Open Session Comparison: confirm both mini detection maps show the same labels/crosshair
  at their smaller size.

## Test results

- `bash tools/run_editmode.sh` — 401/401 passed (3 new `DetectionMapRendererTests`).
- `bash tools/run_playmode.sh` — 60/60 passed; regenerated `docs/screenshots/step_13/
  results_dashboard.png` visually confirms labels, percentages and the center crosshair
  render (the wheel itself extends past the 1080px capture frame at this screen's real
  content height, same as before this change -- a capture-height limitation, not a new
  regression).
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
- Regression-proofed: temporarily removed the label/crosshair calls, confirmed both new
  tests failed; restored, confirmed 401/401 again.

## Open questions

None.
