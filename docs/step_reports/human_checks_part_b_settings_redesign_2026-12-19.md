# HUMAN_CHECKS Part B item 5 — Settings redesign (2026-12-19)

## What changed

`SettingsController.cs` was a single flat list of rows; the user reported "too long, Back
cut off" and a list of missing pieces. Re-sectioned into clear headings and filled in every
missing piece:

1. **Accounts** (admin only): existing username/password fields gained a confirm-password
   field and a "Grant admin access" checkbox (role choice); create-account now rejects a
   password mismatch before calling the service. A new "Existing accounts" list shows every
   account (username, role, disabled status) with its own Disable button.
2. **Backup & restore**: existing Create backup button unchanged. New Restore section
   (admin only): backup folder path, admin username, admin password/recovery-key field, a
   "this is a recovery key" checkbox, and a typed "RESTORE" confirmation field, wired to the
   existing `BackupRestoreSettingsViewModel.RestoreBackup` (Step 15 logic layer, previously
   unwired to any UI).
3. **Export**: the destination field is now pre-filled with a sensible default
   (`<persistentDataPath>/Exports`) and validated (non-blank) before either export button
   does anything. "Export (plaintext)" now uses the same red danger-button style as Delete.
4. **Organisation contact** (admin only, new section): four pre-filled fields (organisation,
   contact name, email, phone) and a Save button, wired to a new
   `ClinicianContactSettingsService.UpdateClinicianContact`, which rewrites
   `app_settings.json`'s `clinician_contact` object in place and reports back to
   `ClinicianAppController` so Privacy/Terms reflect the change immediately, without a
   restart.

## How to test manually

- Open Settings as an admin: confirm Accounts, Backup & restore (with Restore), Export, and
  Organisation contact sections all appear, each under its own heading.
- Open Settings as a clinician (non-admin): confirm Accounts, Restore, and Organisation
  contact are all absent; Backup and Export (encrypted only) still work.
- Create an account with "Grant admin access" checked; confirm it appears in the account
  list as Admin. Click Disable next to a non-last-admin account; confirm it is marked
  disabled.
- Type two different passwords in New password / Confirm new password; confirm Create
  account does nothing and shows a mismatch message.
- Leave the export destination field blank and click either export button; confirm a clear
  "choose a destination folder" message, not a raw exception.
- As an admin, edit the Organisation contact fields and click Save; confirm the success
  message appears, then open About > Privacy and confirm the new contact details show
  without restarting the app.

## Test results

- `python tools/generate.py` — regenerated `StringKeys.cs` from ~25 new string-table keys.
- `bash tools/run_editmode.sh` — 387/387 passed (381 before this item; 6 new tests in
  `SettingsControllerTests.cs`, 2 new tests for `ClinicianContactSettingsService` in
  `DataManagementTests.cs`).
- `bash tools/run_playmode.sh` — 53/53 passed, unaffected.
- `python -m pytest analysis` — 128/128 passed, unaffected (no Python changes this item).
- `python tools/generate.py --check` — no drift.
- `python tools/check_hardcoding.py` — passed, no hardcoded literals found.
- Regression-proofed: temporarily disabled the `ApproveConfigFile` authorization gate in
  `ClinicianContactSettingsService` — the new denial test failed as expected; restored, all
  387 pass again. Temporarily made account creation ignore the admin-access checkbox — the
  new role-choice test failed as expected; restored, all 387 pass again.
- Not yet tested: a real Windows build (deferred per standing instruction not to touch
  `Builds/` until the user says "done testing").

## Open questions

None new. `ClinicianContactSettingsService` writes directly to the StreamingAssets copy of
`app_settings.json` rather than through SPEC 17.8's `<data_dir>/config/` protected-file
system, because `app_settings.json` was never part of that system to begin with
(`ClinicianAppController.Start` reads it straight from StreamingAssets every launch) --
flagged in `docs/DECISIONS.md` in case a future step moves `app_settings.json` into the
protected-file system, which would need this service revisited.
