# How To: Export

SPEC.md section 17.7. Export is clinician-triggered, from the Results Dashboard or
Settings (once that screen exists — see `DECISIONS.md` "Step 13"/"Step 15" for the current
state of the clinician desktop shell).

## Encrypted export (default — any clinician or admin)

1. Choose the patient(s)/session(s) to include.
2. Enter an export password twice (minimum length: `SecurityConstants.MinPasswordLength`).
3. The app writes `<timestamp>.cvx` to a folder you choose. This file is a `CVX1`-format
   encrypted blob (SPEC 17.3) — it cannot be opened by unzip tools or read by anyone without
   the export password.
4. The action is recorded in the audit log as `export_encrypted` (patient/session counts
   only — never the password, contents, or destination path).

**What's inside, once decrypted:** `sessions.csv`, `trials.csv`, `events.csv`,
`gameplay_sessions.csv`, `gameplay_events.csv`, one `reports/<session_id>.json` and
(where available) `reports/<session_id>.png` per session, and a `README.txt` carrying the
same research/screening-support disclaimer shown everywhere else in the app. Every session
report already includes that session's own screening result; when both eyes of the same
visit (same patient, within `screening.<platform>.visit_window_hours`) are included in the
same export, that session's report also carries a `visit_screening` field — the combined
visit-level result, computed the same way the Results Dashboard computes it, never
re-derived or re-worded (SPEC 18.5 "one function, every surface").

**File names never contain patient codes** — only a timestamp. The ZIP itself is assembled
entirely in memory; nothing is ever staged in a temp folder (SPEC 17.6).

## Opening an encrypted export

Use `analysis/tools/decrypt_export.py` from a terminal with the Python environment set up
(`analysis/.venv`):

```
python analysis/tools/decrypt_export.py --export path/to/1765302000000.cvx --out path/to/extracted_folder
```

It prompts for the export password (never pass it as a command-line argument — that would
be visible in your shell history and process list) and extracts the decrypted CSVs/reports
into `--out`. A wrong password or a damaged file produces the single generic message "wrong
password or damaged file" — never a partial or corrupted extraction.

## Plaintext export (admin only)

Use only when you specifically need an unencrypted copy (e.g. to hand records to another
system that cannot read `.cvx` files) and understand the risk below.

1. You will see a warning: **"This file will NOT be encrypted. Anyone who gets the file can
   read these assessment records. You are responsible for storing it safely and deleting it
   when no longer needed."**
2. Pick a destination folder. The app refuses the app's own data folder, temp folders, and
   any folder path it recognizes as cloud-synced (OneDrive, Google Drive, Dropbox). It
   cannot recognize every synced or backed-up location, so you will **always** also see:
   **"This folder may still be synced or backed up by other software."** — even when your
   chosen folder passed the automatic checks. Pick a folder you know is not synced anywhere.
3. Type `EXPORT PLAINTEXT` exactly to confirm you understand.
4. The app writes a plain `.zip` (same contents as above) directly to that folder, and never
   opens it or keeps its own copy.
5. The audit log records `export_plaintext` with counts only — never patient codes,
   contents, or the destination path.

**Your responsibility once the file exists:** this plaintext ZIP is not protected by
anything the app controls. Store it only where you control access (e.g. an encrypted USB
drive, a locked local folder) and delete it as soon as you no longer need it. Deleting the
file yourself (e.g. Windows "Delete", then empty the Recycle Bin) is the only way to remove
it — the app has no record of where you put it and cannot delete it for you.
