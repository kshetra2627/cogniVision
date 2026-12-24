# Reference panel-by-panel match — screen 3: Calibration (2026-12-24)

## Reference crop
`docs/ui_reference/panels/calibration.png`.

## What changed

- The caption ("Sit back, look at the centre, and press SPACE when you're ready" — SPEC
  §13.2's exact required text, not changed) was bottom-aligned with zero margin from the
  panel's own bottom edge, so it rendered mostly below the panel in the 1920x1080 capture.
  Changed to a centred band with real margin top and bottom.
- Widened the panel (1.0 → 1.35 m) to give the long caption more room.

## Remaining difference — found, not fixed

The caption still overflows **horizontally** past both panel edges: it renders as one long
line regardless of the panel's width, which should force a wrap. Confirmed this is not a
sizing problem — widening the panel from 1.0 m to 1.35 m made no visible difference to where
the text starts/ends, which only makes sense if `TextMeshProUGUI`'s word-wrapping is not
actually engaging for this text object, not that it lacks room. `AddText` (in
`PatientFlowController.cs`) sets `tmp.textWrappingMode = TextWrappingModes.Normal` already,
the same as every other patient-facing text this project draws — none of the others are long
enough to have exposed this before, since this is the single longest required string in the
patient flow (SPEC §13.2's exact calibration caption). The font size cannot simply be
shrunk to force a fit: `_bodyFontPx` comes from `DesignTokensLoader.LoadPatientMinFontSizes`,
a SPEC §14.3 **minimum** legible size, not a target to shrink below.

This needs a dedicated investigation into TextMeshPro's wrapping behavior under this
project's world-space Canvas setup (1000 px/metre scale) — out of time this session. Until
fixed, the fixation target and overall layout match the reference; the caption text does not.

## Side-by-side

Reference crop: `docs/ui_reference/panels/calibration.png`.
Current render: `docs/screenshots/step_12/patient_calibration.png`.

## Tests

- `bash tools/run_editmode.sh` — 409/409.
- `bash tools/run_playmode.sh` (full suite) — 61/61.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
