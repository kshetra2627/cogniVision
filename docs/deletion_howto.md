# How To: Deletion

SPEC.md section 17.7. Deletion is admin-only.

## Deleting a patient's whole history

1. From the patient's detail screen, choose Delete.
2. Type the patient's code exactly to confirm. A mismatched code cancels the action and
   deletes nothing.
3. The patient record, every session, trial, session event, gameplay session, gameplay
   event, and stored report for that patient are removed together in one database
   transaction — either all of it is gone, or (on any failure) none of it is.

## Deleting a single session

1. From the patient's session list, choose Delete on the one session.
2. That session's trials, session events, gameplay session, gameplay events and stored
   report are removed in one transaction. The patient record and their other sessions are
   untouched. Any galaxy/rocket-skin unlock already earned through that session is kept —
   only its link back to the session that earned it is cleared.

## What deletion actually guarantees

- **Guaranteed:** once deleted, the app can no longer show, analyse, or export that data,
  and it is excluded from every new backup you make afterward.
- **Best effort:** the database runs with `secure_delete = ON`, so freed pages are
  overwritten rather than just marked free, and the app folds and empties the
  write-ahead log (`PRAGMA wal_checkpoint(TRUNCATE)`) after every deletion.
- **Not guaranteed — read this before relying on deletion for a legal/compliance
  requirement:** copies of the deleted data can still exist in:
  - **Backup folders you made before deleting.** The app cannot reach into old
    `cognivision_backup_<timestamp>/` folders and remove data from them — you must delete
    those folders yourself, or create a fresh backup after deleting and remove the old ones.
  - **Windows File History or System Restore points**, if either is enabled on this
    laptop — the app has no control over those.
  - **Unused blocks on the SSD** that the drive has not yet reused for something else — this
    is normal SSD behavior, not something any desktop application can force.

  All of these leftovers, if they exist, are copies of the **encrypted** database file — they
  are not readable without the master key, so they are not a plaintext leak, but they are
  not erased either. This app does not claim forensic-grade erasure.

## If you need to be sure old backups are gone too

Find and delete any `cognivision_backup_<timestamp>/` folder you no longer need, the normal
way (Windows Explorer, then empty the Recycle Bin). The app does not track where your
backups are, so it cannot do this for you.

## Audit trail

Every deletion is recorded in the audit log (pseudonymous patient code and the action only —
never session content). Audit rows themselves are never deleted; there is no "edit audit
log" feature anywhere in the app.
