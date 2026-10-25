# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. Autonomous mode is active (see `docs/DECISIONS.md`, 2026-10-25 entry) — do not stop
between steps unless one of the stop conditions in that entry applies.

## Status: not stopped. Proceeding to Step 2.

## Current step
Step 1 complete and committed (`5d1addd`). Moving to Step 2.

## Done
- Step 0: Foundation — Unity 6.3 LTS project (6000.3.27f1, URP, Linear), asmdef layout with
  Assessment/Adventure separation proven, config/schema skeleton, `tools/generate.py` +
  `check_hardcoding.py`, Python analysis venv. Project lives at `C:\Dev\CogniVision` (moved
  out of OneDrive — see DECISIONS.md for why). Committed `d597823`→ Step 0 work in later
  commit.
- Step 1: Dependency spike — SQLCipher-4-compatible encryption via SQLite3MC (substituted
  for the deprecated/CVE-affected SPEC-named package, user-approved), proven bidirectionally
  with Python's real `sqlcipher3`; CV-AE1 implemented independently in C# and Python against
  OpenSSL-generated vectors; Input System timing measured and confirmed to share
  `Time.realtimeSinceStartupAsDouble`'s base. SPEC.md 2.2/4.1 updated to `[v2.11]`. Committed
  `5d1addd`.

## Next
Step 2 (SPEC §22): Config + display + geometry — load and schema-validate the config,
display profile and design tokens; `VisualAngle` geometry (§5.1); FOV, cockpit-window and
destination checks (§11.3–11.6). Exit criteria: geometry unit tests; the five §11.4 test
profiles give the expected results and messages.

## Open questions
None blocking. See `docs/step_reports/step_01.md` "What I did NOT test" for scope notes
that don't block progress.

## Known residual items
- The original OneDrive copy of this repo
  (`%USERPROFILE%\OneDrive\Desktop\CogniVision`) could not be deleted during the
  session that moved it (locked by the then-active Claude Code session). User to delete
  manually if not already done.
