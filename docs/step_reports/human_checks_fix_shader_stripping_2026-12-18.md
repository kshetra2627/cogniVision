# HUMAN_CHECKS blocking bug fix: live session blank in the real built player

Not a numbered SPEC §22 step. A bug reported from `docs/HUMAN_CHECKS.md` Part A on build
`f47eeb0`, fixed first per the standing priority rule, superseding the Part 2-5 UI redesign
work that was already in progress when this landed (resumed after, same commit since both
touch the same files -- see `docs/DECISIONS.md`'s second 2026-12-18 entry for that work).

## What changed

1. **Root cause: both of CogniVision's custom shaders were stripped from every Windows
   build.** `CogniVision/SolidUnlit` and `CogniVision/FixedUnlit` are looked up everywhere
   in this project only by `Shader.Find(string)` at runtime (`CockpitInterior`,
   `BackgroundDressing`, `DestinationBodyMoon`, `FixationTarget`,
   `TargetAsteroidPlaceholder`, `StarfieldController`, `SceneryDirector`) -- nothing
   statically references either shader, so Unity's build-time stripping had no way to know
   they were needed. `Shader.Find` always succeeds in the Editor regardless, which is why
   this was invisible to every test and every manual check until a real build was actually
   driven through a full session. New `AlwaysIncludedShadersSetup.cs` adds both to Project
   Settings > Graphics > Always Included Shaders, idempotently, automatically, at the start
   of every `WindowsBuildScript.BuildWindows64` run.
2. **The missing full-screen switch was the same bug, not a second one.** The exception
   aborted `ProductionSessionController.Build()` before it ever reached its
   `WindowMode.SetFullScreen()` call near the end.
3. **New regression test, `AlwaysIncludedShadersTests.cs` (EditMode).** Asserts both shaders
   are actually present in `GraphicsSettings.asset`, and that re-running the setup step
   twice never duplicates an entry. Deliberately NOT a PlayMode scene test: this bug class
   is invisible to the Editor's own test runner, and nothing can click through a real built
   `.exe` from outside it without violating CLAUDE.md's no-GUI-automation rule.
4. **Second real bug, found in the same Player.log:** `ToggleGroup` disallows multiple
   instances per GameObject, so Start Session's second `AddComponent<ToggleGroup>()` call
   (for mode) silently returned the eye group's own instance -- Left/Right and Assessment/
   Training were actually one shared exclusivity group. Fixed: each group now lives on its
   own dedicated child GameObject.

Full reasoning: `docs/DECISIONS.md` 2026-12-18 (third entry, same date).

## How to test manually

Automated only (CLAUDE.md forbids launching/driving the app's GUI). The user's own
click-through on the rebuilt `.exe`, through to Countdown/first trial, is the real-world
proof this fix actually works end to end in the shipped build.

## Test results

- EditMode (full suite): 377/377, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 53/53, 0 failed, 0 skipped --
  `DemoBackupScenesHealthCheck.cs` (both demo-backup scenes still run a full real session
  correctly) and `SystemCheckRealInteractionTests.cs` both re-confirmed green.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- `tools/generate.py --check`: no drift.
- Windows Player build: rebuilt with `tools/run_build.sh`, `result=Succeeded
  totalErrors=0 totalWarnings=0`. Confirmed both shader GUIDs are present in
  `ProjectSettings/GraphicsSettings.asset` as part of this exact build.

## What I did NOT test

The actual compiled `.exe`'s runtime behavior (forbidden by CLAUDE.md's no-GUI-automation
rule) -- specifically, whether the environment visually renders correctly and the window
actually goes full screen in the real shipped build. The fix is proven at the project-
configuration level (the shaders are now guaranteed to compile into the build) and via
every automated suite; the user's own click-through is the next and only way to see the
real rendered result.

## Open questions

Confirmed to the user in the same turn this was found: `PreviewLunarFrontierLiveSession.unity`
and `Step08LiveSession.unity` (`DemoBackupScenesHealthCheck.cs`) still run full real sessions
correctly in the Editor, re-verified as part of this fix's own full-suite run.
