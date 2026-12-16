# CogniVision: Space Escape

A Windows desktop app that runs a glaucoma **screening** session with a patient, presented as a
space-themed game. It gives a screening result — further tests recommended / no further tests
indicated / repeat the test — **it is a screening aid only, never a diagnosis**. Only an eye
doctor diagnoses glaucoma, after any further tests this screening recommends.

No patient data is ever stored in this repository. Everything the app records — the
pseudonymous patient code, session data, the encrypted database, the keystore — lives only on
the machine running the app (see **Data and privacy** below), never in git.

The full rulebook is [`docs/SPEC.md`](docs/SPEC.md) — read the relevant section before
changing anything. [`docs/PROJECT_GUIDE.md`](docs/PROJECT_GUIDE.md) is the best starting point
for a new contributor: what's built, where things live, and how to run and check things
yourself.

## What's here

- `unity/CogniVision/` — the Unity project (the actual app)
- `analysis/` — the Python side (`analyze.py`, the statistics/report-building code, its own
  test suite)
- `docs/` — the spec, decisions log, progress log, step reports, screenshots
- `tools/` — the no-hardcoding checker and generated-file sync tool

## Exact versions

- **Unity 6000.3.27f1** (URP, Linear color space) — install via Unity Hub; the project will
  not open correctly on a different version.
- **Python 3.13**, with `analysis/requirements.txt` installed into a virtual environment at
  `analysis/.venv`:
  ```
  cd analysis
  python -m venv .venv
  .venv\Scripts\pip install -r requirements.txt   # Windows
  # .venv/bin/pip install -r requirements.txt     # macOS/Linux
  ```

## Opening the project

In Unity Hub: **Add** → **Add project from disk** → select the `unity/CogniVision/` folder
(not the repo root). Open it with Unity 6000.3.27f1. Let Unity finish importing before
touching anything — the first import can take a few minutes.

There is no scene wired for interactive Play-mode browsing of the real clinician app by
design (see `docs/DECISIONS.md` 2026-12-14) — `Assets/CogniVision/Scenes/Main.unity` is the
real entry point, built and run as a standalone Player (see **Building** below), not pressed
Play on directly, since the real app needs its own real data folder lifecycle.

## Running the test suites

Every change should leave all three suites green (0 failed, 0 skipped):

- **EditMode** (fast, no rendering): Unity Editor → Window → General → Test Runner → EditMode
  tab → Run All. Or headless:
  ```
  <Unity.exe> -batchmode -nographics -projectPath unity\CogniVision -runTests -testPlatform EditMode -testResults editmode.xml -logFile editmode.log
  ```
- **PlayMode** (real rendering — do **not** pass `-nographics`, or rendering-dependent tests
  fail for an unrelated reason):
  ```
  <Unity.exe> -batchmode -projectPath unity\CogniVision -runTests -testPlatform PlayMode -testResults playmode.xml -logFile playmode.log
  ```
- **Python**: from `analysis/`, with the venv active: `pytest -q`
- **No-hardcoding check**: from the repo root, with the venv active:
  `python tools/check_hardcoding.py`

## Building

A Release-configuration Windows build is produced by an Editor menu command (also runnable
headless), not File → Build Settings directly:

```
<Unity.exe> -batchmode -nographics -quit -projectPath unity\CogniVision -executeMethod CogniVision.Editor.WindowsBuildScript.BuildWindows64
```

Output: `Builds\Windows\CogniVision.exe` (gitignored — build it yourself, don't expect it in
the repo; copy the whole `Builds\Windows\` folder, not just the `.exe`, if you move it).
Double-click it to run.

## Where the docs are

- [`docs/PROJECT_GUIDE.md`](docs/PROJECT_GUIDE.md) — start here: what's built, where things
  live, how to run and check things yourself
- [`docs/DEMO_GUIDE.md`](docs/DEMO_GUIDE.md) — what the current build can honestly show, and
  how to show it
- [`docs/HUMAN_CHECKS.md`](docs/HUMAN_CHECKS.md) — the full click-through checklist that
  needs a real person, not automation

## Data and privacy

Everything the app stores lives in `%AppData%\LocalLow\CogniVision Team\CogniVision\` on the
machine running it — an encrypted local database, a DPAPI-protected keystore, and an audit
log. Nothing is sent over a network; the app is fully offline by design (every
telemetry/analytics channel is explicitly disabled and covered by a test, see
`docs/DECISIONS.md` 2026-12-14). No patient names, ages, or dates of birth are ever stored —
only a pseudonymous patient code.

## Current status

See [`docs/PROGRESS.md`](docs/PROGRESS.md) for exactly what's built, what's in progress, and
the build order. [`docs/DECISIONS.md`](docs/DECISIONS.md) records every real design choice and
bug found, with reasons, in date order.
