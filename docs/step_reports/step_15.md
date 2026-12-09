# Step 15 — Data management: export, backup, restore, deletion

SPEC.md §22 Step 15 row; §17.5 (accounts/authorization), §17.6 (data handling rules), §17.7
(export, backup/restore, deletion, retention).

## What changed

**Merged from a background specialist sub-session** (`line2-step15-14`, checked and
completed on master per `docs/DECISIONS.md` "Step 15 finished"): the bulk of this step's
real, tested implementation.

- `ExportService` — encrypted export (`CVX1` blob, SPEC 17.3), plaintext export (admin only,
  typed `EXPORT PLAINTEXT` confirmation, cloud-sync folder refusal via
  `CloudSyncFolderDetector`), both audited with counts only, never patient codes/paths.
  `CsvTableExporter` builds the five CSVs; `ExportService.BuildExportZipBytes` assembles the
  whole ZIP in memory (SPEC 17.6: nothing staged in a temp folder).
- `BackupService` — copies the encrypted database plus a portable (non-DPAPI) keystore,
  verifies the copy opens with the key and fails without it, before reporting success.
- `RestoreService` + `RestoreMarker` + `StartupRecovery` — the full SPEC §17.7 crash-safe
  restore protocol: a marker file outside the data folder, five named steps (`started` →
  `moved_aside` → `copied` → `rekeyed` → `verified`), and startup-time recovery that finishes
  or rolls back a restore interrupted at any step, landing in exactly one of two states
  (fully restored or fully original), never a mixture.
- `DeletionService` — one-transaction patient-history and single-session deletion
  (cascading, no orphans), `secure_delete`/`wal_checkpoint(TRUNCATE)` best-effort page
  cleanup.
- `RetentionService` — lists patients with no session in `retention.review_after_days`, and
  `DaysSinceLastBackup` for the "Last backup: N days ago" reminder.
- `AccountManagementService` — create/disable accounts (never the last active admin),
  password change (re-wraps the master key, key itself unchanged), `AuthorizationGate`
  enforcing the full SPEC §17.5 permission matrix.
- `~37` real file-I/O EditMode tests (`DataManagementTests.cs`) — genuine temp directories
  and a genuine temp encrypted database throughout, including restarting mid-restore by
  writing the marker at each step and simulating the crash, exactly as SPEC's own "force-quit
  after each step and restart" test calls for.

**Finished on master this step** (gaps found by checking the merge against SPEC §17.7
directly, not assumed complete because the merge had no conflicts — see `DECISIONS.md`
"Step 15 finished" for the full reasoning on each):

1. **`analysis/tools/decrypt_export.py`** — did not exist. SPEC names it as the tool that
   decrypts a `.cvx` export; built it (parses the CV-AE1 header for salt/iterations rather
   than assuming today's constants, prompts for the password interactively via `getpass`,
   extracts the ZIP to `--out`). 5 new pytest tests.
2. **The visit-level screening field in exports.** Explicitly deferred by the merged code's
   own doc comment (the shared `ComputeVisitScreening` function it must call didn't exist in
   that worktree yet — it is this session's own Step 13). Wired in now via a new
   `CogniVision.Session`-layer class, `ExportVisitScreeningAugmenter` (not inside
   `ExportService` itself — `CogniVision.Data` cannot reference `CogniVision.Analysis`
   without creating a circular assembly reference). 4 new EditMode tests.
3. **`export.disclaimer` wired to the real string table** (Line 2 left this as a documented
   placeholder constant, since the key did not exist in `strings/en.json` at the time; this
   session's own Step 13 work added it).
4. **`docs/export_howto.md`, `docs/deletion_howto.md`, `docs/backup_restore_howto.md`** —
   still Step-0 title-only stubs; filled in for real, matching exactly what the merged code
   does (the restore marker's named steps, what deletion guarantees vs. does not, the
   plaintext-export warning sequence).

## What I found

No bugs this step beyond the hardcoding-checker catching two missing `allow-literal`
comments on new SELECT column-ordinal reads in `ExportVisitScreeningAugmenter.cs` (fixed
immediately, same `// allow-literal: SELECT column ordinal` convention used everywhere else
in the codebase).

## Deliberately not built (tracked, not silent)

- **No clinician UI reaches any of this yet.** There is still no Login/Home/Settings/Results
  Dashboard "Export" button wiring — the same clinician-desktop-shell gap already flagged in
  Step 13's report. These services are a complete, real, fully tested backend layer; the
  button wiring is deferred to whichever step builds that shell.
- Session Comparison, mentioned alongside retention in SPEC §13.4, is unrelated to Step 15
  and not built (it is explicitly optional, SPEC §19).

## How to test manually

There is no UI to click through (see above). The manually-verifiable pieces:

1. Run the EditMode suite — `DataManagementTests.cs` and
   `ExportVisitScreeningAugmenterTests.cs` are a working, inspectable specification of every
   export/backup/restore/deletion/retention/account rule, against real temp files and a real
   temp encrypted database.
2. `python analysis/tools/decrypt_export.py --export <a .cvx file> --out <a folder>` against
   any `.cvx` a test produces (or a real one, once the UI exists) prompts for the password
   and extracts the real CSV/report contents, or fails with the one generic error message on
   a wrong password.

## Test results

- EditMode (full suite): 303/303, 0 failed, 0 skipped (37 from the merge +
  `ExportVisitScreeningAugmenterTests.cs`'s 4 new this step).
- PlayMode (full suite, run without `-nographics`): 42/42, 0 failed, 0 skipped (unchanged —
  this step added no PlayMode/rendering surface).
- pytest: 128/128, 0 failed, 0 skipped (5 new: `test_decrypt_export.py`).
- `tools/check_hardcoding.py`: passes.
- Generator drift: none.
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

- Same open question as Step 13: where does the clinician desktop shell (Login, Home,
  Patient detail, Settings) belong in the build order? Step 15's services, like Step 13's
  dashboard, have no screen to be triggered from yet.
