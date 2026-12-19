# HUMAN_CHECKS Part A fix: countdown stuck, report failed with no fallback, invisible text

Not a numbered SPEC §22 step. Bugs reported from a real full right-eye assessment run on
the built player (after the shader-stripping fix), fixed first per the standing priority
rule and the user's explicit "PART A: FIX FIRST" instruction, before Part B's remaining UI
redesign work.

## What changed

1. **Countdown overlay never hid itself; re-fired every frame forever.**
   `PatientFlowController.UpdateCountdown()` never called `HideAll()` and never guarded
   against re-invoking `GameplayShouldStart` once the countdown reached zero. Fixed with a
   `_gameplayStartInvoked` guard, reset whenever a countdown (first or clinician-pause
   resume) restarts.
2. **"A rock appeared on top of GET READY"** was the same bug's downstream symptom, not a
   separate defect: gameplay (and Scenery Director) had genuinely already started
   underneath the stuck overlay. Fixed by fix #1; no separate code path exists for scenery
   timing relative to Countdown.
3. **"Report failed", sessions unopenable.** Fixed the actual root cause
   (`analysis.python_path`/`script_path` pointed at a bare `python` PATH lookup and a
   wrong relative depth, now pointing at this repo's real `analysis/.venv`), added the
   SPEC §16.3/§16.4-required C# live-counts fallback (`LiveResultsFallback.cs`) for when
   analysis genuinely cannot run, and made every session's "View results" button exist
   regardless of `report_status` (`PatientDetailController`).
4. **White-on-white text fields.** `ClinicianScrollScreen.AddTextField`'s background kept
   its pre-redesign `Color.white` fill while the typed text already used the new dark
   theme's white `_textPrimary`. Fixed to a dark translucent fill; also added a persistent
   label above every field (the placeholder text, rendered as a row before the field).

Full reasoning for every piece: `docs/DECISIONS.md` 2026-12-19. Analysis environment setup
and the exact config path convention: `docs/DEMO_GUIDE.md`'s new "Setting up the analysis
environment" section -- including the important caveat that this fix does not retroactively
reach an existing install's already-approved config.

## How to test manually

Automated only (CLAUDE.md forbids launching/driving the app's GUI). The user's own
click-through on a rebuilt `.exe` is the real-world proof; a rebuild was deliberately held
back while the user was still testing the previous build (their own explicit instruction).

## Test results

- EditMode (full suite): 379/379, 0 failed, 0 skipped. New: `LiveResultsFallbackTests.cs`
  (2 tests), confirming real trial-row counts with no `report_json` involved.
- PlayMode (full suite, run without `-nographics`): 53/53, 0 failed, 0 skipped.
  `PatientFlowControllerTests.Countdown_RaisesGameplayShouldStart_AfterRealSeconds` gained a
  new assertion (Countdown screen inactive once gameplay starts); confirmed failing (52/53)
  with the countdown fix temporarily disabled, passing (53/53) restored.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- `tools/generate.py --check`: no drift.
- Windows Player build: **not rebuilt** -- the user was actively testing the previous build
  and explicitly asked that `tools/run_build.sh`/`Builds/` not be touched until they say
  they are done. This commit is code-only; rebuild happens once they give the go-ahead.

## What I did NOT test

The actual compiled `.exe`'s runtime behavior (forbidden by CLAUDE.md's no-GUI-automation
rule, and no rebuild has happened yet regardless). Every fix here is proven through
EditMode/PlayMode tests only; the user's own click-through on the next build is the real
proof, exactly as it was for the previous two blocking-bug fixes.

## Open questions

- The analysis-path fix does not reach this machine's EXISTING installed data folder
  (already-approved old config) -- the user needs to choose fresh-install vs. manual
  re-approval themselves; see DEMO_GUIDE.md.
- Part B of the user's report (Settings redesign/Restore/Accounts, Patient detail's Reassign
  button, System Check's tick-mark rendering, Home's unfinished-session card and pluralization,
  the rest of the UI redesign, and the required screenshot comparison) is still outstanding,
  to be done next per the user's own stated order.
