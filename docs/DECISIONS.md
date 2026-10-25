# CogniVision — Decisions Log

Every choice SPEC.md does not settle, recorded here with date, section, decision and reason.

## 2026-10-25 — Step 0 (continued)

**§0.2 / §17 Project location must be outside any cloud-synced folder.** The project
originally lived at `%USERPROFILE%\OneDrive\Desktop\CogniVision`. Unity's package
resolver (`UnityPackageManager.exe`) repeatedly hung or ran at extreme sustained CPU
(observed up to ~9,200 CPU-seconds over ~25+ minutes on one `resolve-packages` call) while
the project sat under active OneDrive sync, with free system RAM as low as 2.2 GB. Diagnosis
from `%LOCALAPPDATA%\Unity\Editor\upm.log`: a `project:resolve-packages` request was sent
and never answered; `Editor.log` consistently stopped at `Application.AssetDatabase Initial
Refresh Start` with no crash signature. When the folder was moved to `C:\Dev\CogniVision`
(copied, verified byte-identical via `du -sh`, git history/status confirmed identical, then
the OneDrive copy was deleted), the per-machine `OneDrive.Sync.Service` and `FileCoAuth.exe`
processes were found still holding file handles on the directory tree even after the
per-user `OneDrive.exe` tray process had been quit — both had to be stopped before any move
or delete of files under the old path would succeed.

**Decision: the project root must never live inside a OneDrive-, Dropbox-, or any other
cloud-sync-monitored folder**, for two independent reasons: (1) **performance** — Unity's
Library/Temp churn (thousands of small file writes per second during import/compile) fights
with real-time cloud sync for file locks and causes exactly this class of hang; (2) **SPEC
compliance** — SPEC §17 ("Private by default... No patient data ever exists in a plaintext
file unless...") and the threat model in §17.2 assume patient data stays on this one laptop
only; a project folder living under an active cloud-sync root risks the encrypted DB (or,
worse, any future debug/temp file containing unencrypted intermediate data) being uploaded
off the machine, which SPEC never sanctions. Canonical project location from this point
on: **`C:\Dev\CogniVision`**.

**Result after the move:** resolve-packages succeeded in 70 seconds on the first run at the
new location (one transient `ECONNRESET` from `packages.unity.com`, then a retry succeeded —
confirming the earlier multi-thousand-CPU-second hangs were environment contention, not a
genuinely unreachable registry). EditMode batch-mode tests then ran to completion.

**§0.1.9 Bug found and fixed: `AssemblyMarker` accessibility.** The first real compile
(previously never reached) surfaced four `CS0122` errors: `'AssemblyMarker' is inaccessible
due to its protection level`. Every per-assembly `AssemblyMarker.cs` placeholder (added in
Step 0 so each asmdef compiles to something non-trivial) was declared `internal`, but
`Tests/EditMode/AsmdefSeparationTests.cs` lives in a different assembly
(`CogniVision.Tests.EditMode`) and reflects on `typeof(CogniVision.Core.AssemblyMarker)` etc.
— `internal` types aren't visible across assemblies without `InternalsVisibleTo`. Fixed by
changing all eleven `AssemblyMarker` classes from `internal static class` to `public static
class` (simplest fix for a throwaway marker with no reason to hide it). Confirmed working:
EditMode batch run now passes 4/4 tests.

**Working batch-mode EditMode test command** (direct Editor invocation, not through Hub or
the `unity` CLI wrapper):
```
"C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Dev\CogniVision\unity\CogniVision" -runTests -testPlatform EditMode -testResults "C:\Dev\CogniVision\unity\CogniVision\test-results-editmode.xml" -logFile "C:\Dev\CogniVision\unity\CogniVision\batchmode-editmode.log"
```
No `-quit` needed — Unity terminates on its own once `-runTests` finishes writing the
results file. Took about 6-7 minutes end-to-end on a cold `Library/` (most of it spent
importing/compiling all 57 packages for the first time at the new location); a second run
with a warm `Library/` and resolved-package cache completed in under 2 minutes.

**Known residual issue:** the original OneDrive copy of this repo
(`%USERPROFILE%\OneDrive\Desktop\CogniVision`) could not be deleted — "device or
resource busy" persisted even after stopping OneDrive, `OneDrive.Sync.Service` and
`FileCoAuth.exe`, almost certainly because the active Claude Code session itself is rooted
at that path. The user needs to delete it manually once this session ends and the lock is
released.

## 2026-10-24 — Step 0

**§2.2 Unity version.** Unity **6000.3.27f1** (newest 6.3 LTS patch available at install
time) installed by the user through Unity Hub's GUI (my own unattended CLI install attempt
was slow/stalled extracting into `Program Files` and was stopped by the user, who then
installed it manually and activated a Personal license). Verified via `unity editors -i`
(location `C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe`), on-disk presence
of `Editor\Data\PlaybackEngines\windowsstandalonesupport` and `Editor\Data\il2cpp` (Windows
Build Support + IL2CPP both present even though the beta Unity CLI's `--list-modules`
reports an empty list — a CLI bug, not a missing module), and `unity license status`
(Unity Personal, active, assigned).

**§22 Step 0 project creation method.** The `unity` CLI's headless batch-mode project
creation (`unity projects create ... --template 3d`) hung at the identical point
(`Application.AssetDatabase Initial Refresh Start`, zero CPU/log progress for minutes) on
three separate attempts, including with OneDrive sync paused. The user created the project
instead through Unity Hub's normal GUI (New Project → **Universal 3D** template →
6000.3.27f1 → name `CogniVision`), which completed normally. Hub's GUI defaults to its own
project-storage location rather than a path inside this repo, so the finished project
(`Assets/`, `Packages/`, `ProjectSettings/`, `UserSettings/`, `.vscode/`) was moved into
`unity/CogniVision/` after creation; `Library/`, `Temp/` and `Logs/` were left behind
(regenerable, already `.gitignore`d). Confirmed in `ProjectSettings/ProjectVersion.txt`
(`6000.3.27f1`), `ProjectSettings.asset` (`m_ActiveColorSpace: 1` = Linear), and
`GraphicsSettings.asset` (`m_CustomRenderPipeline` set to a URP asset). For any future step
that needs to create or recreate a Unity project from a template, use Unity Hub's GUI
directly rather than the CLI's headless `projects create`, unless this is retested against
a newer Unity CLI release.

**§2.2 Unity Hub distribution.** The `winget`/Microsoft Store build of Unity Hub (3.22.4,
MSIX package) has no usable CLI: `Unity Hub.exe -- --headless ...` fails inside the MSIX
sandbox with a Node module-resolution error, and the Hub CLI itself is deprecated since Hub
3.18.0 per Unity's own docs. Installed the traditional Unity Hub 3.22.4 `.exe` installer
instead (`UnityHubSetup-x64.exe /S`, official Unity CDN) for GUI/licensing use, and the new
standalone **Unity CLI** (`winget install Unity.CLI`, currently 1.0.0-beta.14) for all
scripted editor installs and automation. This is a dependency change outside the spec's
original NuGetForUnity/Hub-CLI assumption, noted here rather than in SPEC.md itself since it
does not change any assessment behavior.

**§2.2 / §2.4 SQLCipher route (chosen now, proven in Step 1).** Use
**`Microsoft.Data.Sqlite.Core`** (not the plain `Microsoft.Data.Sqlite` package, which pulls
in `SQLitePCLRaw.bundle_e_sqlite3`, an unencrypted SQLite build) together with
**`SQLitePCLRaw.bundle_e_sqlcipher`** registered as the raw provider. Only one SQLite native
library may be present in the Unity project at a time; if both `.bundle_e_sqlite3` and
`.bundle_e_sqlcipher` end up referenced (e.g. transitively through another package), that is
a build-blocking error to fix before Step 1 is considered done, not something to silently
tolerate. The key is passed with `PRAGMA key = "x'<64 hex chars>'"` exactly per SPEC §4.1;
the `Password=` connection-string option is never used (it runs its own KDF and would not
match the raw key Python receives).

**§2.2 Python SQLCipher package.** SPEC.md allows `sqlcipher3` or `sqlcipher3-binary` "where
wheels exist". Checked on this machine (Python 3.13.17, Windows x64, `pip 26.2.2`):
`sqlcipher3-binary` has **no** published wheel at all (`pip install --dry-run
sqlcipher3-binary` → "Could not find a version that satisfies the requirement ... from
versions: none"). Plain `sqlcipher3` **does** ship a `cp313-win_amd64` wheel
(`sqlcipher3==0.6.4`). Decision: use `sqlcipher3==0.6.4`, pinned in
`analysis/requirements.txt`. To be proven end-to-end (opens a Unity-created encrypted DB
with the key on stdin) in Step 1.

**§0.2 doc skeleton stubs.** `docs/fov_formula.md`, `docs/timestamp_limitation.md`,
`docs/head_orientation.md`, `docs/security.md`, `docs/display_setup.md`,
`docs/export_howto.md`, `docs/deletion_howto.md`, `docs/backup_restore_howto.md` are created
in Step 0 as title-only stubs (developer docs, not user-visible text, so no "coming soon"
placeholder-text conflict with §14.6). Each is filled in by the step that produces its real
content (§2 geometry → fov_formula.md, §5 security → security.md, etc.).

**§14.2/§14.3 `spatial_ui.*` numeric defaults — PROVISIONAL.** SPEC.md names these design
tokens (`panel_distance_m`, `panel_curve_deg`, `card_arc_radius_m`, `card_spacing_deg`,
`focus_push_m`, `focus_scale`, `idle_float_amplitude_m`, `idle_float_period_s`,
`panel_radius_px`, `panel_opacity`, `panel_blur_px`, `transition_ms`) but never gives
numeric defaults anywhere in the document. Chose starting values (see
`config/design_tokens.json`) consistent with the stated ranges (`panel_radius_px` 14-18,
`panel_opacity` 0.80-0.85) and the reference image's proportions. **Confirmed provisional by
the user (2026-10-25): every value in this block is a placeholder, not a settled choice, and
must be re-tuned by eye in the step that actually builds the spatial panels (Step 11+).**

**§4.1 folder layout.** `<app_root>` = `Application.persistentDataPath`,
`<data_dir>` = `<app_root>/data/`. Exact resolved paths to be recorded once the Unity
project exists and this is exercised (Step 6).

**§0.3 `check_hardcoding.py` scan scope.** The spec excludes `Tests/`, `analysis/tests/`,
fixture files, `Generated/` and the two constants files, but does not mention the Python
virtual environment. Added `.venv` and `__pycache__` to the excluded directory names: without
this, the checker scans vendored third-party packages (matplotlib, numpy, etc.) installed
into `analysis/.venv`, which is not project code and was never meant to be scanned.

**Unity splash screen / "Made with Unity".** SPEC §14.6 says disabling the splash screen is
"allowed for all Unity 6 licence tiers" — confirmed true for 6000.3.27f1 Personal via
Player Settings → Splash Screen → uncheck "Show Splash Screen" (no Pro requirement in Unity
6.x, unlike pre-2018 versions). To be set and verified once the project exists.
