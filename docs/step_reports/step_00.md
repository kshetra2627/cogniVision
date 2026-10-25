# Step 0 — Foundation

Date: 2026-10-24 / 2026-10-25

## What was built

**Repository organization (pre-Step-0, done first per your instructions):**
- `/docs/SPEC.md` (moved from root), `/docs/ui_reference/cognivision_reference.png`
- `/CLAUDE.md` (exact text of SPEC Appendix A)
- `/.gitignore` for Unity + Python, with explicit `*.db`, `*.db-wal`, `*.db-shm`,
  `keystore.dat`, `*.cvx`, `*.cvd` exclusions
- Git repo initialized, first commit "Spec v2.10 and UI reference"

**Unity project:**
- `unity/CogniVision/` — Unity **6000.3.27f1** project, **Universal 3D** template (URP),
  **Linear** color space. Created through Unity Hub's GUI after the Unity CLI's headless
  `projects create` hung on the same step three times in a row (see `DECISIONS.md`).
- Full `Scripts/` folder + Assembly Definition layout per SPEC §0.2: `Core`, `Input`,
  `Trials` (asmdef name `CogniVision.Assessment`), `Adventure`, `Data`, `Security`,
  `Analysis`, `Scene`, `Scene/Galaxy`, `UI/Child`, `UI/Clinician`, plus `Generated`. Each
  folder has its own `.asmdef` and one `AssemblyMarker.cs` placeholder class so the assembly
  compiles to something non-trivial.
- Assessment/Adventure separation is wired at the asmdef level: `CogniVision.Core`,
  `.Input`, `.Assessment`, `.Data`, `.Security`, `.Analysis` have **no** reference to
  `CogniVision.Adventure` anywhere in their `references` arrays. `CogniVision.Adventure` and
  `CogniVision.Scene.Galaxy` reference `CogniVision.Assessment`/`.Scene`, never the reverse.
- `Tests/EditMode/CogniVision.Tests.EditMode.asmdef` and
  `Tests/PlayMode/CogniVision.Tests.PlayMode.asmdef`, referencing `UnityEngine.TestRunner` /
  `UnityEditor.TestRunner` and the production assemblies.
- `Tests/EditMode/AsmdefSeparationTests.cs`: four NUnit tests that reflect on the compiled
  `CogniVision.Core`, `.Input`, `.Assessment` and `.Data` assemblies and assert none of them
  lists `CogniVision.Adventure` in `Assembly.GetReferencedAssemblies()` — the automated proof
  that the separation rule holds, not just that the asmdef files look right. **Confirmed
  passing in a real batch-mode run — see Test Results below.**
- `Content/Galaxies/`, `Content/Rockets/`, `Content/Asteroids/Target/`,
  `Content/Asteroids/Scenery/` — empty folders per §0.2, populated from Step 9 onward.

**Config, schema and generated files (requested explicitly in your Step 0 instructions):**
- `Assets/StreamingAssets/CogniVision/config/schema_enums.json` — every enum from SPEC §4
  (region in canonical `UL,U,UR,R,BR,B,BL,L` order, session/trial/event/audit enums), plus
  its JSON Schema.
- `Assets/StreamingAssets/CogniVision/strings/en.json` — `app.title` and
  `bootstrap.config_load_error` only, as you specified, plus its JSON Schema.
- `Assets/StreamingAssets/CogniVision/config/design_tokens.json` — the SPEC §14.3 color/
  radius tokens and the §14.2 `spatial_ui.*` block, marked **provisional** in `DECISIONS.md`
  per your confirmation (SPEC gives no numeric defaults; real tuning happens at Step 11+).
  Plus its JSON Schema.
- `tools/generate.py` — generates `Scripts/Generated/SchemaEnums.cs`,
  `Scripts/Generated/StringKeys.cs`, `analysis/cv_analysis/generated/schema_enums.py` and
  `Scripts/Data/Generated/enum_checks.sql` from the two source JSON files above. Deterministic
  output, `--check` mode for the drift test. All four generated files are committed.
- `tools/check_hardcoding.py` — scans `Scripts/` (C#) and `analysis/` (Python, excluding
  `.venv`) for numeric literals, hex colors, key names, absolute paths and UI-text
  assignments outside the allowed exceptions.

**Python analysis package:**
- `analysis/requirements.txt` pinned: `sqlcipher3==0.6.4`, `matplotlib==3.9.2`,
  `cryptography==43.0.3`, `pytest==8.3.3`, `jsonschema==4.23.0` — all verified to have
  working Windows/cp313 wheels before pinning.
- `analysis/.venv/` created with `python` (3.13.17, **not** `python3`, which is a dead
  Microsoft Store alias stub on this machine) and all requirements installed successfully.
  Excluded in `.gitignore`.
- `analysis/cv_analysis/__init__.py`, `analysis/tests/__init__.py`,
  `analysis/tests/test_generated_files_drift.py` (two tests: generator has no drift,
  hardcoding check passes), `analysis/pytest.ini`.

**Docs:**
- `docs/DECISIONS.md` — every unspecified choice made so far, with section references.
- `docs/asset_licenses.md` and eight how-to/reference doc stubs (title only, as agreed).
- `docs/step_reports/` (this file).

**Project relocation (mid-Step-0, forced by an environment problem — full diagnosis in
`DECISIONS.md`):** the project originally lived under
`%USERPROFILE%\OneDrive\Desktop\CogniVision`. Unity's package resolver hung/ran at
extreme CPU there repeatedly. Root cause, confirmed from `upm.log`: `resolve-packages`
either never got a response, or got an `ECONNRESET` from `packages.unity.com` and then
either succeeded on retry or spiralled, depending on how much OneDrive sync / background
process contention was active at the time. **The project now lives at `C:\Dev\CogniVision`,
outside any cloud-synced folder** — both for performance (Unity's Library/Temp churn fights
real-time cloud sync for file locks) and for SPEC compliance (§17's "patient data stays on
this laptop only" threat model is undermined by a project root inside an active cloud-sync
target). This is now a standing rule, recorded in `DECISIONS.md`.

## Exact versions

| Tool | Version | How confirmed |
|---|---|---|
| Unity Editor | **6000.3.27f1** | `ProjectSettings/ProjectVersion.txt`; `unity editors -i` |
| Unity render pipeline | URP (Universal 3D template) | `GraphicsSettings.asset` → `m_CustomRenderPipeline` set to a URP pipeline asset |
| Unity color space | Linear | `ProjectSettings.asset` → `m_ActiveColorSpace: 1` |
| Unity license | Personal, active | `unity license status --json` → `"active": true`, `"product": "Unity Personal"`; also confirmed live in the batch-mode log (`License group: Product: Unity Personal, Type: Assigned, Expiration: Unlimited`) |
| Windows Build Support (incl. IL2CPP) | present | `Editor\Data\PlaybackEngines\windowsstandalonesupport` and `Editor\Data\il2cpp` both exist on disk |
| Input System package | 1.20.1 | `Packages/manifest.json`; confirmed compiling cleanly in the batch-mode run |
| TextMeshPro | **not independently verified** — see What I did NOT test | — |
| Python | 3.13.17 | `python --version` (the real interpreter at `AppData\Local\Programs\Python\Python313`) |
| pip | 26.2.2 | `python -m pip --version` |
| Git | 2.56.0.windows.1 | `git --version` |
| Unity Hub | 3.22.4 (traditional installer, not the MSIX/winget build) | installed via official `UnityHubSetup-x64.exe /S` |
| Unity CLI | 1.0.0-beta.14 | `unity --version` (used for editor install only; NOT used for the final working test command — see below) |
| SQLCipher / `sqlcipher3` | **not yet proven** — Step 1's job | `sqlcipher3==0.6.4` installed in the venv; opening an actual encrypted DB not yet attempted |

## Exact test commands run and results

**Python side:**
```
python tools/generate.py --check
  → "generate.py: no drift, all generated files match their sources." (exit 0)

python tools/check_hardcoding.py
  → "check_hardcoding.py: passed, no hardcoded literals found." (exit 0)

analysis/.venv/Scripts/python.exe -m pytest -v   (run from analysis/)
  → 2 passed in 1.32s
    tests/test_generated_files_drift.py::test_generate_py_has_no_drift PASSED
    tests/test_generated_files_drift.py::test_check_hardcoding_passes PASSED
```
All three re-run and re-confirmed passing at the new `C:\Dev\CogniVision` location after the
move.

**Unity EditMode tests — CONFIRMED PASSING, via the exact command you specified:**
```
"C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Dev\CogniVision\unity\CogniVision" -runTests -testPlatform EditMode -testResults "C:\Dev\CogniVision\unity\CogniVision\test-results-editmode.xml" -logFile "C:\Dev\CogniVision\unity\CogniVision\batchmode-editmode.log"
```
(No `-quit` — Unity terminates on its own once `-runTests` finishes.)

This took two attempts:
1. **First run** (fresh `Library/`, cold package resolve): reached a real C# compile error —
   `CS0122: 'AssemblyMarker' is inaccessible due to its protection level` in
   `AsmdefSeparationTests.cs`, four instances (one per marker type referenced). Root cause: I
   had declared every `AssemblyMarker` class `internal`, but the test assembly is a different
   assembly and can't see `internal` types across assembly boundaries without
   `InternalsVisibleTo`. **Fixed** by changing all eleven `AssemblyMarker` classes from
   `internal static class` to `public static class` (full detail in `DECISIONS.md`).
2. **Second run** (same command, warm cache): completed cleanly.

**`test-results-editmode.xml`:**
```
result="Passed" total="4" passed="4" failed="0" inconclusive="0" skipped="0"
```
All four tests passed:
- `AsmdefSeparationTests.Assessment_DoesNotReferenceAdventure` — Passed
- `AsmdefSeparationTests.Core_DoesNotReferenceAdventure` — Passed
- `AsmdefSeparationTests.Data_DoesNotReferenceAdventure` — Passed
- `AsmdefSeparationTests.Input_DoesNotReferenceAdventure` — Passed

`batchmode-editmode.log` scanned for `error CS` and exceptions: zero real compile errors or
exceptions (the only "Exception" string matches are benign — package `ValidationExceptions
.json` file names and an internal Unity method literally named `EmitExceptionAsError`, not an
actual thrown exception). The Unity process exited cleanly on its own after writing results;
confirmed via `Get-Process` immediately after, with nothing left running.

**Note on tooling reliability:** the task-notification system reported "completed" for the
batch-mode launch commands on two occasions when the underlying `Unity.exe` process was, in
fact, still running (confirmed directly via `Get-Process`). I did not trust those
notifications and instead verified actual process state and log/results-file content
directly before concluding anything, both times.

## Hardcoding check result

**Passed**, 0 findings, 0 allowed exceptions.

## Root cause, diagnosis and fix for the Unity hang (full detail)

See `DECISIONS.md` ("§0.2 / §17 Project location must be outside any cloud-synced folder"
and the entries below it) for the complete diagnosis: `upm.log` showed `resolve-packages`
either never answered or hit `ECONNRESET` against `packages.unity.com`; free RAM was as low
as 2.2 GB with OneDrive's per-machine `OneDrive.Sync.Service` and `FileCoAuth.exe` still
running and holding file handles even after the user-facing `OneDrive.exe` was quit; Windows
Defender real-time protection was confirmed OFF (ruled out as a cause); no proxy, no
Unity-specific outbound firewall block, ample disk space. Fix: move the project to
`C:\Dev\CogniVision` (outside any cloud sync), fully quit Unity Hub, OneDrive, and the
OneDrive sync/file-coauthoring services before launching Unity.

## What I did NOT test

- SQLCipher in Unity (no DB code exists yet — that's Step 1).
- `sqlcipher3` actually opening an encrypted database (package installs and imports fine in
  the venv; reading a real encrypted DB is Step 1's dependency spike).
- TextMeshPro. Unity 6's `com.unity.ugui@2.0.0` is supposed to fold TextMeshPro in without a
  separate package; `Packages/manifest.json` doesn't list it separately and nothing in the
  batch-mode log complained about a missing TMP package, but no script actually uses the
  `TMPro` namespace yet, so this isn't a real compile-time proof. Will confirm in whichever
  step first renders text.
- PlayMode tests — none exist yet (empty suite, matching the Step 0 exit criterion).
- Build size, cold-start time, texture compression — not applicable yet, no content exists.
- Any of the §23 acceptance tests — none of that logic exists yet.

## Known residual item (not blocking, needs your action when convenient)

The original OneDrive copy of this repo
(`%USERPROFILE%\OneDrive\Desktop\CogniVision`) could not be deleted — "device or
resource busy" even after stopping OneDrive and its background services — almost certainly
because this Claude Code session itself is rooted there. Please delete that folder manually
once this session ends (closing the IDE/session should release the lock). The canonical,
up-to-date copy is `C:\Dev\CogniVision`; the OneDrive one is a stale duplicate frozen at the
point of the copy.

Stopping here per SPEC §22 ("one step per work session"). Step 0 exit criteria are now
genuinely met: Unity compiles cleanly, the asmdef separation test suite passes 4/4,
`tools/generate.py` drift check passes, `tools/check_hardcoding.py` passes. Waiting for your
review before Step 1 (the SQLCipher/`sqlcipher3` go/no-go dependency spike).
