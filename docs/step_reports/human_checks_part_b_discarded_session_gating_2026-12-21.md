# HUMAN_CHECKS Part B item 5 — discarded-session gating (2026-12-21)

## What changed

`PatientDetailController`'s session list now only shows "View results" for sessions with
`session_status = "complete"`. Every other status (`running`, `incomplete`, `discarded`)
shows a real status sentence instead of a button that would have nothing meaningful to
open.

## How to test manually

- Start a session, then force-quit the app before it finishes; on Home, mark it
  "incomplete" or "discard" it. Open the patient's detail screen: confirm that session now
  shows a status sentence ("Marked incomplete. No results to show." / "Discarded. No
  results to show."), not a "View results" button.
- A session still mid-flight (status "running", e.g. visible from a crash before any
  recovery action) shows "Session in progress. No results yet."
- A normally completed session still shows "View results" as before.

## Test results

- `bash tools/run_editmode.sh` — 406/406 passed (3 new tests: complete-status shows the
  button; running/incomplete/discarded each hide it and show their own status sentence).
- `bash tools/run_playmode.sh` — 60/60 passed.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
- Regression-proofed: temporarily forced the button to always render regardless of status,
  confirmed all three non-complete-status tests failed; restored, confirmed 406/406 again.

## Open questions

None.
