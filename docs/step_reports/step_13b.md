# Step 13b — Clinician shell and production session controller

Not a numbered SPEC §22 step on its own: a user-directed insertion ("the clinician shell
and a production session controller are required for Milestone A... build them as 'Step
13b' before the remaining Step 20 items"). Closes the gap every prior step report (13, 14,
15) flagged — "there is still no Login/Home/Settings/Results Dashboard... clinician
desktop shell" — and the fact that every live session so far only ever ran through the
test-gated `LiveSessionController`, never a real, shippable driver.

SPEC.md §13.1 (app flow), §13.4 (every clinician screen), §14.6 (visual rules), §17.3–§17.8
(keystore, accounts/authorization, data handling, export/backup/restore, retention, config
integrity), §7.5 (clinician pause), §12 (System Check), §4.1 (data_dir layout), §19
(training mode).

## Gap audit (done first, as required)

Went through SPEC.md section by section against the codebase. Unbuilt/unassigned items
found and where each landed:

| Gap | Assigned to |
|---|---|
| No clinician UI at all (Login/Home/Patient detail/Settings/Start-session/System-Check-as-gate/About) | **Step 13b** (this step) |
| No production session controller (every live session was test-gated `LiveSessionController`) | **Step 13b** |
| No real keystore persistence to disk (`KeystoreFileStore` never existed) | **Step 13b** |
| `ProtectedConfigLoader` never wired to a real `<data_dir>`/StreamingAssets pair (SPEC §17.8) | **Step 13b** |
| Exception messages leaking patient codes (`SessionReassignmentService.TypedCodeMismatchException` and others) | **Step 13b** (security fix, see below) |
| `CvLog`/§17.6 message catalog + parameter allowlist not enforced at compile time | **Step 13b** |
| `idle_lock_minutes` named in SPEC but no schema bounds, no tracker wired to a real app loop | **Step 13b** |
| Region Demonstration (About screen) | Step 20 (needs an icon asset pipeline that doesn't exist yet — DECISIONS.md "Step 12") |
| "Reset game progress" (Patient detail) | Step 16 (needs `PlayerProgress`, doesn't exist until then) |
| Export/Retention-review buttons in Settings | Deferred within Step 13b scope (backend exists from Step 15; button wiring is UI polish, not required for Milestone A's end-to-end demo) — tracked below, not silent |
| Session Comparison | Step 19 (SPEC marks it optional) |
| The 3 remaining galaxies, Scenery Director, rocket skins, mission progression | Already correctly assigned to Milestone B in PROJECT_GUIDE.md |

No other unassigned gaps found.

## What changed

### Clinician shell (`CogniVision.Session.UI`)

`ClinicianAppController` is the single top-level MonoBehaviour that owns the flow and
swaps screens (SPEC §13.1): `App start → (First-run | Login) → Home → Patient detail →
Start session → System Check → live session → Results → back to Home`, plus `Settings`
and `About` reachable from Home, and `Logout` returning to Login. Esc opens the password
overlay and pauses the running session immediately at any point in the patient flow (SPEC
§7.5) via `KeyboardClinicianControls` (rewritten this session from `InputAction.performed`
to the same low-level `InputSystem.onEvent` rising-edge pattern `KeyboardResponseInput`
already uses — `InputAction.performed` does not reliably fire from simulated events in
batch-mode PlayMode tests; this is the same bug class found for `KeyboardResponseInput` in
Step 1/8, now found again here since this controller was built in Step 4 but never
live-tested until this session).

- **First-run** (`FirstRunSetupController`, SPEC §17.4): create first admin (password
  typed twice), generate the master key, show the recovery key once, require it retyped
  correctly before creating the DB and auditing `account_create`. Two in-place stages on
  one `ClinicianScrollScreen` (`ClearContent`/rebuild), since this wizard never needs to go
  back to stage 1.
- **Login** (`LoginController`, SPEC §17.5): calls `KeystoreService.TryLogin`/
  `UseRecoveryKey` (generic error message, lockout, dummy PBKDF2 work on unknown accounts —
  all pre-existing). Doubles as the idle-lock re-entry screen; the caller passes the same
  already-loaded `KeystoreData` either way.
- **Home** (`HomeController`, SPEC §13.4): pseudonymous patient-code list only — no names,
  no age, no DOB anywhere in this screen or any other clinician screen — session count and
  last-session date per patient (`PatientRepository.ListSummaries`, new this step), "New
  patient" (records consent immediately, SPEC's adult-consent requirement), select a
  patient to open Patient detail.
- **Patient detail** (`PatientDetailController`, SPEC §13.4): code, created date, consent
  status, session list (`SessionRepository.ListForPatient`, new this step) with per-session
  "Start session"/"View results", Reassign (typed target-code confirmation via the new
  `SessionReassignmentService`), Delete patient history (typed confirmation via the
  pre-existing `DeletionService`). "Reset game progress" is left out for real, not hidden
  behind a dead button (needs `PlayerProgress`, Step 16).
- **Start session** (`StartSessionController`, SPEC §13.4/§13.1): choose mode
  (assessment/training) and eye (left/right); feeds System Check what to show at the top.
- **System Check gate** (`SystemCheckController`, pre-existing from Step 4, now actually
  used as the real pre-session gate): DB unlocked, config valid, config approved, galaxy
  catalog present, consent recorded for this patient (blocks continuing if not), analysis
  availability (warning-only, not blocking — a screening session can still run and be
  analyzed later). The eye-patch confirmation line lives here too (SPEC §12), matching
  whichever eye Start-session chose.
- **Results and reports**: reuses the existing `ResultsDashboardController`/
  `SessionQualityController`/`TrainingReportController` (Step 13), now reachable for real
  from Patient detail's "View results" instead of only being screenshot-testable in
  isolation.
- **Settings** (`SettingsController`, admin-gated account section, SPEC §13.4/§17.5):
  create account, change own password (`AccountManagementService` — re-wraps the master
  key, key itself never changes), create backup (`BackupService`). Export, restore and
  retention-review already have complete, tested backend services from Step 15 but no
  button here yet — tracked below as deliberately not built this step, not silently
  skipped.
- **About** (`AboutController`, SPEC §13.4): version and disclaimer. Region Demonstration
  deferred to Step 20 (needs an icon pipeline that doesn't exist).
- **Logout**: zeroes the in-memory master key, disposes the DB connection, returns to
  Login. Audited as `LogoutSucceeded` (new `CvLog` catalog id — see security section;
  originally reused `LoginSucceeded` as a placeholder, fixed before commit).
- **Inactivity auto-lock** (SPEC names `idle_lock_minutes`): `IdleLockTracker` (pre-existing
  logic, newly wired into `ClinicianAppController.Update()`/`OnGUI()`, the latter catching
  raw mouse/key activity even when no control has UI focus) returns to Login whenever idle
  past the configured minutes — **except while a session is actually running**, per SPEC's
  "a running child session is never interrupted."
- **Audit log entries for every action above** — `CvLog` (new catalog ids:
  `AccountCreated`, `PasswordChanged`, `BackupCreated`/`Failed`, `PatientDeleted`,
  `SessionDeleted`, `SessionReassigned`, `LoginSucceeded`/`Failed`/`LockedOut`,
  `RecoveryKeyUsed`, `IdleLockEngaged`/`Unlocked`, `LogoutSucceeded`, etc. — see CvLog.cs).

UI follows the reference image and §14.6 throughout — `ClinicianScrollScreen` (extended
this step with `ClearContent`, `AddTextField`, `AddToggleRow`) is the same scaffold Step 13
already proved screenshot-matches the reference (panel-light cards, `RectMask2D` scroll,
no purple gradients, no pill buttons, no emoji).

### Production session controller (`CogniVision.Session`)

**`SessionEngine`** (new, `IDisposable`, not test-gated) is the extracted shared
trial-engine core: every trial-by-trial mechanic (phases, trial start/tick/write/close/
advance, confirmation-phase scheduling, training-mode lazy trial draws, quality
calculation, final report build) that `LiveSessionController` used to own directly. Driven
by the owner's own `Update()`/`OnApplicationFocus()`/`OnDestroy()`. This is the "do not
copy and paste it" requirement: both controllers below hold one `SessionEngine` each and
differ only in what they supply to its `Config`.

**`ProductionSessionController`** (new, NOT gated behind `#if UNITY_INCLUDE_TESTS` — it
must compile into every build, release included) is the real driver: loads the config
through `ProtectedConfigLoader` (below), builds the real `LunarFrontierEnvironmentBuilder`,
uses the already-logged-in clinician's real unwrapped master key and the real, already-open
`<data_dir>` connection and writer queue, an already-selected real patient/eye/mode.
`LiveSessionController` stays test-only (`#if UNITY_INCLUDE_TESTS`, its own disposable
throwaway DB and fixed dev key, used only by dev/test scenes).

**`ProtectedConfigLoader`** (new) is the first real caller of the pre-existing
`ConfigIntegrityService` (hash/compare logic only, never had a file-system caller before
now): on first use it copies a shipped StreamingAssets file into `<data_dir>/<relative
path>` and auto-approves it; every later use re-hashes and throws `ConfigIntegrityException`
on tamper (SPEC §17.8, "Files in StreamingAssets are never read after setup").

**`KeystoreFileStore`** (new) is real DPAPI-protected, atomically-written (`File.Replace`/
`File.Move`) persistence of the keystore to `<app_root>/keystore.dat` — the piece that made
First-run/Login real rather than in-memory-only.

**Fast-timing test configs relocated out of StreamingAssets.** While building the release-
cleanliness test below, found that `assessment_laptop_quicktest_fast.json`/
`_fast_confirmation.json` (test-only, DECISIONS.md 2026-11-27) lived in
`StreamingAssets/CogniVision/config/`, which Unity packages verbatim into every build
regardless of `#if` guards — so "no `_fast.json` config in a release build" was not actually
true before this fix. Moved both files to
`Tests/PlayMode/TestData/config/` (not Resources, not StreamingAssets, so never packaged
into a Player build at all) and added `LiveSessionController.DebugConfigDirectoryOverride`
(test-only, same null-safety pattern as the existing `DebugConfigFileNameOverride`) so the
9 existing call sites across `LiveSessionControllerTests.cs`/
`LiveSessionControllerTrainingTests.cs`/`Step08ScreenshotCapture.cs` can still load them.

**`ReleaseBuildCleanlinessTests.cs`** (new, required by the user explicitly): proves (1)
`LiveSessionController.cs` is entirely wrapped in `#if UNITY_INCLUDE_TESTS`/`#endif` with no
executable code outside the guard, (2) the test DB key literal appears nowhere in
production scripts outside that one gated file, (3) `ProductionSessionController.cs`
contains no real `#if UNITY_INCLUDE_TESTS` directive and no reference to a `_fast.json`
config name outside its own doc comment, (4) `StreamingAssets/.../config/` ships no file
matching `*_fast*.json`.

## Security fixes (required before this step could be committed)

1. **No patient codes/session-id-pairs/usernames/passwords/keys in exception messages.**
   Grepped every exception in `Scripts/` for embedded identifying data.
   `SessionReassignmentException.TypedCodeMismatchException` (`SessionReassignmentService`)
   put the correct target code in its `.Message`, defeating the point of typed
   confirmation and risking a log leak — changed to the fixed message "Typed code does not
   match." Checked and fixed every other exception the same way across `Scripts/`.
   `ExceptionMessageSecurityTests.cs` triggers each one and asserts the message contains no
   patient code.
2. **`CvLog` enforces SPEC §17.6 at compile time instead of trusting callers.** Message ids
   are a closed `LogMessageId` enum (29 entries after this step's `LogoutSucceeded`
   addition) — there is no overload accepting a free-form string, so a caller cannot embed
   anything. Parameter keys are a closed `LogParamKey` allowlist (`SessionId`,
   `OperationId`, `Step`, `Count`, `DurationMs`, `ErrorCode`, `Outcome`, `Role`, `Action`,
   `QualityFlag`, `Reason`, `Mode`, `Eye`, `Platform`) with no `PatientCode`/`Username`/
   `Password`/`KeyHex` member possible. Release builds suppress Debug/Info regardless of
   configured level. `tools/check_hardcoding.py` gained a rule failing on any
   `Debug.Log*` call outside `CvLog.cs` (tests/Editor excepted) — every pre-existing
   `UnityEngine.Debug.Log*` call in production scripts was routed through `CvLog` first.
   `app.log` rotates at a PROVISIONAL 10 MB single-backup cap (SPEC states no size limit for
   this file; see DECISIONS.md).
3. **`idle_lock_minutes`** added to `app_settings.json` (value `15`, PROVISIONAL) and its
   schema with PROVISIONAL `minimum: 1, maximum: 120` bounds (SPEC names the setting, gives
   no number).
4. **Shell cwd reset** — `CLAUDE.md` now states the project lives only at
   `C:\Dev\CogniVision`; every Bash call in this and future sessions starts with
   `cd /c/Dev/CogniVision`.

## What I found

- `InputAction.performed` not firing reliably under simulated batch-mode PlayMode input —
  the same bug class as `KeyboardResponseInput` (Step 1/8), found again in
  `KeyboardClinicianControls` (built in Step 4, never live-tested until this session).
  Fixed with the same `InputSystem.onEvent` rising-edge pattern.
- The `_fast.json` StreamingAssets-shipping issue above (found while writing
  `ReleaseBuildCleanlinessTests.cs`, not assumed fixed by the existing doc comment that
  claimed it already was).
- `check_hardcoding.py` caught 13 real missing `allow-literal` annotations on this step's
  new code (UI error-text assignments from already-fixed exception messages, SPEC-citation
  numeric literals, SELECT column ordinals) — all fixed with the same conventions used
  throughout the rest of the codebase.
- `Logout` reused the `LoginSucceeded` message id as a placeholder (own code, caught before
  commit) — added a real `LogoutSucceeded` catalog id instead of leaving it PROVISIONAL.

## Deliberately not built (tracked, not silent)

- **Export/Restore/Retention-review buttons in Settings.** Step 15 built complete, tested
  backend services for all three; only the button wiring is missing. Not required for
  Milestone A's end-to-end demo (clinician can still export/back up via the services
  directly, as Step 15's report already noted); deferred to Step 20 polish.
- **Region Demonstration** (About screen) — Step 20, needs an icon asset pipeline.
- **Reset game progress** (Patient detail) — Step 16, needs `PlayerProgress`.
- **Per-row session picker for Reassign** — reassigns the most recent session only; a
  per-row picker is UI polish, not a SPEC requirement.

## PROVISIONAL decisions (see DECISIONS.md for the full list)

- `idle_lock_minutes` default (15) and schema bounds (1–120).
- `app.log` 10 MB single-backup rotation cap.
- `NoApprovedVersionYet` on a config file that already exists on disk self-heals by
  auto-approving (no SPEC guidance for this exact edge case).

## Test results

- EditMode (full suite): 336/336, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 45/45, 0 failed, 0 skipped.
- pytest: 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes (after fixing 13 missing annotations, listed above).
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

None blocking. Export/Restore/Retention-review button wiring in Settings is the one
remaining clinician-shell gap, tracked above and deferred to Step 20 polish rather than
blocking Milestone A.
