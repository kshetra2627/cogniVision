# Windows build refresh + final full-suite run (16 December cut-off's own final item)

Not a numbered SPEC §22 step. Per the 16 December 10 AM cut-off's own instructions (see
`docs/DECISIONS.md` 2026-12-16 "Cut-off decision"): HUMAN_CHECKS bug fixes first (none were
reported before this ran), then a fresh Windows build, a final full-suite run, and
DEMO_GUIDE.md/PROJECT_GUIDE.md updates. The user granted an extension to 20 December the
same evening this landed — see `docs/DECISIONS.md` 2026-12-16 "Extension to 20 December, new
build order, autonomous mode" — so this is a checkpoint, not the project's actual final
build.

## What changed

1. Ran the full suite cold, with no code changes, to confirm master (Step 19's commit) is
   still fully working two days later.
2. While rebuilding the Windows Release player, the build log reported one compiler warning
   that had gone unnoticed before (`totalWarnings=1`): `PatientFlowController.BuildText`
   (`unity/CogniVision/Assets/CogniVision/Scripts/Session/UI/PatientFlowController.cs:389`)
   set `TMP_Text.enableWordWrapping`, obsolete in this TextMeshPro version (`CS0618`) in
   favor of `textWrappingMode`. Fixed: `tmp.textWrappingMode = TextWrappingModes.Normal;` —
   same default wrapping behavior, zero risk, one line. Not a HUMAN_CHECKS bug report; caught
   in the build log while verifying, fixed because it's the kind of loose end a "final" build
   shouldn't carry.
3. Re-ran the full suite after the fix (still green), rebuilt the Windows player again.

## How to test manually

Same as every prior build: `Builds\Windows\CogniVision.exe` is a Release-configuration
build with no test-gated code (`ReleaseBuildCleanlinessTests.cs` proves this every EditMode
run) and no telemetry (`TelemetryDisabledTests.cs`). A full interactive click-through is a
human check — `docs/HUMAN_CHECKS.md` Part A — per the no-GUI-automation rule in `CLAUDE.md`.

## Test results

- EditMode (full suite, before the fix): 371/371, 0 failed, 0 skipped.
- EditMode (full suite, after the fix): 371/371, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`, before the fix): 47/47, 0 failed, 0
  skipped.
- PlayMode (full suite, after the fix): 47/47, 0 failed, 0 skipped.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes (re-run after the fix too).
- `tools/generate.py --check`: no drift.
- Windows Player build, first attempt (before the fix):
  `result=Succeeded totalSize=107544072 totalErrors=0 totalWarnings=1
  outputPath=C:/dev/CogniVision/Builds/Windows/CogniVision.exe`.
- Windows Player build, second attempt (after the fix):
  `result=Succeeded totalSize=107544072 totalErrors=0 totalWarnings=0
  outputPath=C:/dev/CogniVision/Builds/Windows/CogniVision.exe`.
- Unity 6000.3.27f1, `analysis/.venv` Python, unchanged.

## What I did NOT test

The actual compiled `.exe`'s runtime behavior — launching and interacting with it is
forbidden by `CLAUDE.md`'s no-GUI-automation rule (2026-12-14). Everything beyond
"the build compiles clean and every automated suite passes" is `docs/HUMAN_CHECKS.md`'s job.

## Open questions

None new. See `docs/HUMAN_CHECKS.md` for outstanding human-only checks and
`docs/PROGRESS.md`'s current handoff note for the new 20-December build order.
