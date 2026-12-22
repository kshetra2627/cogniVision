# HUMAN_CHECKS Part B item 6 — System Check tick renders as a caret (2026-12-22)

## What changed

Found the exact cause of "the two boxes show '^' arrows": `ProceduralUiTextures.
BuildCheckmarkIcon`'s three vertices had the middle one (the stroke "elbow") as the
HIGHEST point, not the lowest -- `Texture2D.SetPixel`'s y=0-at-bottom convention (matched
by how this texture is displayed, with no separate flip) meant the two strokes rose then
fell, drawing a caret, not a checkmark. Fixed the vertex coordinates so the middle vertex
is the lowest point (short stroke descends, long stroke rises -- a real "✓").

The two confirmation checkboxes (seated, eye-patched) were already laid out one per line
(`AddInteractiveCheckRow`'s own row-stacking) -- nothing needed changing there; the broken
icon shape was the only real defect.

## How to test manually

- Open System Check, tick both confirmation checkboxes: confirm each shows a real
  checkmark shape, not a caret/arrow, and the two checks remain clearly on their own lines.

## Test results

- `bash tools/run_editmode.sh` — 407/407 passed (new `CheckmarkIconTests` measures the
  rendered texture's own shape, not just the input vertex values).
- `bash tools/run_playmode.sh` — 60/60 passed, unaffected.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
- Regression-proofed: temporarily restored the old (broken) vertex coordinates, confirmed
  the new test failed; restored the fix, confirmed 407/407 again.

## Open questions

None.
