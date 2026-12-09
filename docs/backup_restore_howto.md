# How To: Backup and Restore

SPEC.md section 17.7.

## Creating a backup (any clinician or admin)

1. Choose Create backup. The app copies the encrypted database (a SQLCipher-supported
   method, so the copy is a valid encrypted database on its own) and writes the **portable
   keystore** — the same keystore the app uses, but without its Windows-account-specific
   DPAPI layer — into a new `cognivision_backup_<timestamp>/` folder.
2. The app immediately re-opens the copied database with the master key to confirm it is
   genuinely restorable, and confirms it fails to open without the key. This is recorded
   before you're told the backup succeeded.
3. The action is recorded in the audit log as `backup_create`.

**Why the portable keystore has no DPAPI layer:** DPAPI ties a protected file to one
Windows account on one machine. A DPAPI-protected backup could never be restored after this
laptop fails or is replaced. The portable keystore is still protected — every copy of the
master key inside it is wrapped with a password or the recovery key (PBKDF2, same scheme as
everywhere else, SPEC 17.3) — it just isn't tied to this one Windows account.

**Where to keep backup folders:** anywhere other than this laptop's own drive alone — an
external drive, a second machine, a network location your institution controls. A backup
that lives only next to the data it backs up protects against nothing.

**"Last backup: N days ago"** on the clinician Home screen is highlighted once it passes
`retention.backup_reminder_days` — a reminder, not an automatic action. The app never
creates or deletes backups on its own.

## Restoring a backup (admin only)

1. Choose Restore, select the backup folder, and type the confirmation phrase the app asks
   for.
2. Unlock the portable keystore inside that backup with an admin password or the recovery
   key from **that backup** (not necessarily this installation's current account/password —
   this is what lets you restore onto a different Windows account or a brand-new machine).
3. The app re-protects that keystore with DPAPI for the Windows account you are restoring
   on, moves the current data folder aside, copies the backup into its place, and verifies
   the result with `PRAGMA cipher_integrity_check` and `PRAGMA integrity_check`.
4. The action is recorded in the audit log as `backup_restore`.

## If the app is force-quit or crashes during a restore

This is the scenario the restore protocol is built around, not an edge case: a restore
writes a marker file, `restore_state.json`, **outside** the data folder (so it is never
accidentally moved along with the data), updated after every single step:

| Marker step | What has actually happened | What startup does next |
|---|---|---|
| `started` | Nothing was moved yet | Deletes the marker. Nothing to undo. |
| `moved_aside` | Your original data folder was renamed aside | Deletes any partial new data folder, renames your original data folder back, deletes the marker, tells you the restore was rolled back. |
| `copied` | The backup was copied into a new data folder, but the keystore has not been re-protected yet | Same rollback as above: your original data is restored, nothing from the attempted restore is kept. |
| `rekeyed` | The keystore was re-protected for this account, but final verification had not finished | Same rollback as above. |
| `verified` | The restore had already fully succeeded | Deletes the marker. Nothing to roll back — you're on the restored data. |

**You do not need to do anything yourself.** Every time the app starts, it checks for this
marker before anything else and finishes or undoes the restore automatically, landing you
in exactly one of two states: fully restored, or back to exactly how things were before you
started the restore. It is never left in a mixture of the two.

**If a rollback itself cannot complete** (for example, Windows refuses to rename a folder
because something else has it open), the app will not start normally. It will show you the
exact folder names involved — your original data folder's new temporary name, and the
partially-restored folder's name — so you (or whoever is helping you) can rename the correct
folder back by hand in Windows Explorer or a command prompt, then start the app again.
