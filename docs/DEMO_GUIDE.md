# CogniVision: Space Escape — Demo Guide

What exists right now, how to run it, and exactly what has and hasn't been confirmed working
end to end. Kept current with every step that changes what can honestly be shown (per
CLAUDE.md's demo-readiness rule).

## What this build is

A Windows desktop app for a clinician to run a glaucoma *screening* session with a patient —
not a diagnosis, never a probability of glaucoma (SPEC §18.5). The build at
`Builds/Windows/CogniVision.exe` (gitignored, built from `unity/CogniVision/Assets/CogniVision/
Scenes/Main.unity`) is Release configuration: no test-gated code, no test database key, no
fast-timing test config (`ReleaseBuildCleanlinessTests.cs` proves this on every EditMode run).
It is fully offline — no analytics, crash reporting, or other telemetry leaves the machine
(`TelemetryDisabledTests.cs` proves this on every EditMode run; see `docs/DECISIONS.md`
2026-12-14 for the full list of what was turned off and why).

## How to build it yourself

1. Open the project in Unity 6000.3.27f1 (`unity/CogniVision`), or run headless:
   ```
   Unity.exe -batchmode -nographics -quit -projectPath <repo>\unity\CogniVision ^
     -executeMethod CogniVision.Editor.WindowsBuildScript.BuildWindows64
   ```
2. Output: `Builds\Windows\CogniVision.exe` (plus `CogniVision_Data\`, `UnityPlayer.dll`, etc.
   in the same folder — copy the whole folder to move the build).

## Setting up the analysis environment (needed for real Results)

SPEC §2.4: "Python executable and script paths come from config" (`analysis.python_path`,
`analysis.script_path` in `assessment_laptop.json`) — this is deliberately a per-machine
setting, not hardcoded, because a real clinic deployment chooses its own Python location.
For this repo/machine, the shipped default already points at the dedicated venv this repo
keeps at `analysis/.venv`:

1. One-time setup (already done in this repo; repeat only on a machine that doesn't have
   it yet):
   ```
   cd analysis
   python -m venv .venv
   .venv\Scripts\python.exe -m pip install -r requirements.txt
   ```
   (`sqlcipher3`/`sqlcipher3-binary`, `cryptography`, `matplotlib`, `pytest` — SPEC §2.2.)
2. `assessment_laptop.json`'s `analysis` block is `{"python_path":
   "../../analysis/.venv/Scripts/python.exe", "script_path": "../../analysis/analyze.py",
   "timeout_s": 60}` — both paths are relative to `Builds\Windows\` (where the real `.exe`'s
   own working directory is when double-clicked), two levels up to the repo root, then into
   `analysis\`. **If `analyze.py` ever fails with "file not found" instead of a real Python
   error, this is almost certainly a machine/working-directory mismatch, not a code bug** --
   confirm `analysis/.venv/Scripts/python.exe` actually exists at that relative path from
   wherever the real `.exe` is being run from.
3. **Existing installs on this machine already have the OLD config (bare `"python"`, which
   silently failed if the system PATH's own `python` lacks `sqlcipher3`/`cryptography`/
   `matplotlib`) copied into `<data_dir>/config/assessment_laptop.json` and admin-approved
   --SPEC §17.8's config-integrity system only copies the shipped default into `<data_dir>`
   when that file does not already exist there, so this fix does not retroactively reach an
   existing install.** A brand-new install (no existing `<data_dir>`) gets the fixed default
   automatically. To get the fix on an existing install: either start over with a fresh
   install (delete that Windows account/profile's `%AppData%\LocalLow\CogniVision Team\
   CogniVision\` data, or use a different Windows account per §22.1's own clean-install
   checklist), or manually edit `<data_dir>/config/assessment_laptop.json`'s `analysis`
   block to the same values above and re-approve it the next time Settings/System Check
   detects the change (the app's own config-tamper/approval flow, SPEC §17.8) -- never edit
   it and expect the app to just accept it silently.
4. Even when analysis genuinely cannot run at all (venv missing, Python crashes, or
   `[!] Analysis engine available` shows as a warning on System Check), SPEC §16.3/§16.4
   still requires the Results Dashboard to open and show live counts computed directly from
   Trial rows in C# (no Python involved) -- `LiveResultsFallback.cs`, wired into every
   session's "View results" button regardless of `report_status`. Retry re-runs the real
   Python analysis from the same button.

## How to run it

Double-click `CogniVision.exe`. First launch on a machine creates its data folder at
`%AppData%\LocalLow\CogniVision Team\CogniVision\` — a `logs\` folder (the app's own audit
log, `app.log`, per SPEC §17.6) and, once the clinician actually completes setup, a `data\`
folder (the encrypted database) and `keystore.dat` (DPAPI-protected, this Windows account
only). Nothing is created or written anywhere else on the machine, and nothing is sent over a
network — SPEC §17.3's "on this laptop only" is architectural, not just policy.

## What has been confirmed, and how

- **Automated, every run:** 371 EditMode tests, 47 PlayMode tests (real simulated keyboard
  input, real rendering), 128 pytest tests, `tools/check_hardcoding.py` — covering every
  screening/training rule, every clinician-shell screen's logic, every security/data-handling
  rule in SPEC, plus Step 11 (Scenery Director) and Step 19 (Session Comparison). These do
  not execute the actual compiled `.exe`.
- **The real built `.exe`, log/file evidence:** launched once; `Player.log` and the filesystem
  confirm it starts, creates a real graphics device, and reaches the point in
  `ClinicianAppController.Start()` that configures logging — with no `data\`/`keystore.dat`
  yet, correctly showing a brand-new install's First-run state. A single screenshot taken in
  that same session showed the First-time setup screen rendering correctly (admin
  username/password/confirm fields, "Create admin account" button).
- **Not yet confirmed by anyone:** actually creating an account, logging in, adding a patient,
  running a full session with a real keyboard, viewing results, exporting, training mode,
  logging out and reopening. A permanent rule now forbids Claude Code from driving the app's
  GUI or controlling the screen (CLAUDE.md, 2026-12-14) — launching and interacting with the
  real app visibly took over the user's actual screen during that one test. **This full
  click-through is the human check in `docs/HUMAN_CHECKS.md`** — do that walkthrough before
  calling the demo genuinely proven end to end.

## What to show in a live demo (once the human check above is done)

1. First launch → First-time setup → create the admin account → the recovery key screen (copy
   it down somewhere safe, then retype it to confirm).
2. Home → "New patient" → a pseudonymous patient code is generated (no names/DOB anywhere).
3. Patient detail → "Start session" → choose assessment/left eye → System Check (confirms the
   other eye is patched) → the live Lunar Frontier session (real cockpit/starfield/Moon/target
   asteroids, real response timing).
4. Results Dashboard → Session Quality → the screening result card (further tests
   recommended / no further tests indicated / repeat the test — never a diagnosis).
5. Settings → create a backup; About → the privacy notice and terms of use.
6. A training-mode session (Start session → training instead of assessment) to show the
   rehabilitation path and its own report (no screening block, per SPEC §23.1 parity rule).
7. Logout → relaunch the app → log back in → the same patient's history is still there.

## Known, deliberate gaps (not bugs, tracked in PROGRESS.md/PROJECT_GUIDE.md)

- Export is now wired in Settings (encrypted, and plaintext for admins). Restore/Retention-
  review still have no button yet (backend complete and tested from Step 15).
- Region Demonstration (About screen) — needs an icon pipeline, Step 20.
- "Reset game progress" (Patient detail) — needs `PlayerProgress`, Step 16 (not started yet).
- Only one galaxy (Lunar Frontier) exists; the other three are Step 18, not started yet.
- Mission progression/unlocks (Step 16) and rocket skins (Step 17) are not built yet.
  Scenery Director (Step 11) and Session Comparison (Step 19) are done — background
  asteroids appear between trials, and a side-by-side Session Comparison view is reachable
  from Session Quality.
