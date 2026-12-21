# HUMAN_CHECKS Part B item 3 — direction-bar count labels (2026-12-21)

## What changed

`ResultsDashboardController.AddDirectionBars` now shows a "Direction-wise performance"
section heading (SPEC 13.4's own name for this section, previously missing entirely) and a
one-line "Counts at right: missed / late" explainer directly under it, so the compact
per-bar "5/0" count is explained once instead of left to guess at on every row. New string
keys `dashboard.direction_bars_title`/`dashboard.direction_bars_count_explainer`.

## How to test manually

- Open a completed assessment's Results Dashboard: confirm "Direction-wise performance"
  appears above the bars, with "Counts at right: missed / late" directly underneath.

## Test results

- `bash tools/run_editmode.sh` — 401/401 passed.
- `bash tools/run_playmode.sh` — 60/60 passed; regenerated screenshot confirms the heading
  and explainer render correctly above the bars.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.

## Open questions

None.
