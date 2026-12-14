# Windows standalone build + end-to-end test (Milestone A, final item)

Not a numbered SPEC §22 step: the build/E2E/DEMO_GUIDE item that closes Milestone A, per
`docs/PROGRESS.md`'s build order.

## What changed

**The project's first actual Windows Standalone Player build.** Two real bugs surfaced that
nothing in the EditMode/PlayMode/pytest suites could have caught, because nothing had ever
actually built or run the real app before this day (full story, and the telemetry/company-name
work alongside it, in `docs/DECISIONS.md` 2026-12-14):

1. No scene anywhere referenced `ClinicianAppController` — every existing scene was a
   Step 7/8/9/12 dev/preview scene. Fixed with a new Editor tool (`MainSceneSetup.cs`) that
   creates `Assets/CogniVision/Scenes/Main.unity` and registers it as the sole build scene.
2. Three `#if UNITY_INCLUDE_TESTS` guards (`GameViewResolutionNotice.cs`,
   `PreviewLunarFrontierLiveSessionBootstrap.cs`, `PreviewPatientFlowBootstrap.cs`) closed
   their enclosing namespace's brace *before* `#endif` instead of after, so a real release
   build (which never defines that symbol) stripped the brace along with the guarded code and
   failed to compile. Fixed to match `LiveSessionController.cs`'s already-correct ordering.
   `ReleaseBuildCleanlinessTests.cs` gained a project-wide test for this exact pattern so it
   cannot recur silently.

A new `WindowsBuildScript.cs` (`CogniVision/Build Windows (Release)` menu item) builds a
Release-configuration (not Development Build) Standalone Windows 64-bit Player to
`<repo_root>/Builds/Windows/CogniVision.exe` (gitignored). Build result:
`result=Succeeded totalSize=107519286 totalErrors=0 totalWarnings=0`.

**Company Name / Product Name, and every telemetry channel, addressed before any real clinic
data could exist** (user-directed, full list in DECISIONS.md): Company Name changed from
Unity's default "DefaultCompany" to "CogniVision Team" (PROVISIONAL), so the per-user data
folder is `%AppData%\LocalLow\CogniVision Team\CogniVision\`, not a folder literally named
"DefaultCompany". Unity Analytics, Insights/Engine Diagnostics, Cloud Diagnostics crash
reporting, Ads, Purchasing, Performance Reporting, the Editor's own "submit analytics" flag,
and the project's linked Unity Cloud project/organization id were all turned off/unlinked. A
new `TelemetryDisabledTests.cs` scans the actual committed Project Settings files every
EditMode run and fails if any of them is switched back on.

## What I verified, and how

**Through automated test suites (full coverage, every run):** EditMode (338/338, including the
2 new release-cleanliness assertions and the 2 new telemetry assertions), PlayMode (45/45, run
without `-nographics`), pytest (128/128), `tools/check_hardcoding.py` (passes). These exercise
every screen controller and the production session path's logic, but not the actual compiled
Player binary.

**Through the real built `CogniVision.exe` (log/file evidence, not GUI interaction):** launched
once, briefly, before the no-GUI-automation rule below took effect. Confirmed from
`Player.log` and the filesystem, not from watching the screen: the process started, loaded all
assemblies, created a real Direct3D 11 device, and ran past `ClinicianAppController.Start()`
far enough to create its `logs/` directory (proof `CvLog.Configure` ran, which happens after
loading `app_settings.json`/`strings/en.json`/`design_tokens.json` from StreamingAssets and
before any screen is shown) — with **no** `data/` folder or `keystore.dat` created yet, exactly
the expected state for a brand-new install sitting at First-run. A single screenshot taken in
that same brief window (before the rule) showed the First-time setup screen rendering
correctly: admin username/password/confirm-password fields and a "Create admin account"
button, styled per `docs/ui_reference/`. No text was typed and no button was clicked — the
account-creation flow itself was never exercised.

**This is where automated verification stops.** A permanent rule (`CLAUDE.md`, 2026-12-14)
now forbids launching the app's GUI or controlling the screen at all (no `SendKeys`,
`SetForegroundWindow`, `ShowWindow`, `MoveWindow`, desktop screenshots, simulated input) —
launching and driving the real app visibly took over the user's actual in-use screen during
that one test, including surfacing their own lock/shutdown screen. Every remaining step of a
real session — logging in, adding a patient, running a session with a real keyboard, viewing
results, exporting, logging out, reopening the app — is a human check from here on, written up
in full in `docs/HUMAN_CHECKS.md`.

## Deliberately not built

Nothing new. This item is build/verification infrastructure, not a feature.

## Test results

- EditMode (full suite): 338/338, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 45/45, 0 failed, 0 skipped.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- Windows Player build: `result=Succeeded totalSize=107519286 totalErrors=0 totalWarnings=0`.
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

None new. See `docs/HUMAN_CHECKS.md` for the full list of checks that now require a human at
the keyboard, and the end of `docs/PROGRESS.md`'s latest status note for Milestone B hour
estimates pending the mentor's answer on an extension.
