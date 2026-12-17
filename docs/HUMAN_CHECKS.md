# CogniVision — Human checks

Things that only a person can verify — Claude Code cannot run these itself (they need real
human judgement, a second Windows account/machine, or a monitor to actually look at), **and,
as of 2026-12-14, a permanent rule forbids Claude Code from launching the app's GUI or
controlling the screen at all** (CLAUDE.md — launching and driving the real built app during
testing visibly took over the user's actual in-use screen). Every click-through below is now
exclusively a human check, not something that was ever automated away.

Each item: what to open, what to do, what should happen.

## Part A — Full click-through on this machine (do this first)

Uses the real build at `Builds\Windows\CogniVision.exe` (build it yourself if it doesn't
exist — see `docs/DEMO_GUIDE.md`). This is the first time any of this has actually been run
end to end through the real app — treat every step as genuinely unverified until you do it.

1. **First launch → First-time setup (SPEC §17.4).** Double-click the exe. You should see
   "First-time setup" with admin username / password / confirm-password fields and a
   "Create admin account" button (no existing install, so no Login screen yet). Type a
   username and a password (typed twice, matching), click the button.
   - **Pass:** a recovery key is shown once, in plain text, with an instruction to copy it
     down and a field to retype it to confirm.
   - Copy the recovery key down somewhere safe, retype it exactly, confirm.
   - **Pass:** you land on Home, logged in as that admin.
2. **Logout → Login (SPEC §17.5).** From Home, choose Logout. You should land back on a
   Login screen (not First-time setup — the app now has a keystore and a database).
   - Log in with the username/password you created. **Pass:** you're back on Home.
   - Try an obviously wrong password once or twice. **Pass:** a generic error message, no
     hint whether the username or password was wrong.
3. **Add a person (SPEC §13.4 Home).** From Home, choose "New patient". **Pass:** a new
   pseudonymous patient code appears in the list (no name/age/DOB field exists anywhere in
   this screen or any other — confirm you were never asked for one). Open that patient's
   Patient detail screen.
4. **Right-eye assessment session.** From Patient detail, "Start session" → mode
   *assessment*, eye *right*. On System Check: physically cover/patch your **left** eye (or
   just note which eye the screen says is under test), confirm every check shows OK (DB
   unlocked, config valid/approved, galaxy catalog, consent recorded, analysis availability —
   the last one is a warning only, not a blocker, if `analysis/.venv` isn't set up on this
   machine). Continue into the live session.
   - **Pass:** the Lunar Frontier cockpit/starfield/Moon scene renders (not a blank/black
     screen); a fixation cross is visible; asteroid targets appear periodically; pressing
     Space when a target is visible registers a response (some visual/audio acknowledgement);
     the session runs to completion on its own (countdown, trials, no crash).
   - Try **not** pressing Space at all for a few trials, and try pressing Space when nothing
     is shown (a "stray press") — both should be handled without the app breaking (SPEC
     §7.1/§18.2 — missed trials are just missed, not errors; a stray press is logged, not
     scored as a hit).
   - Try pressing **Esc** mid-session. **Pass:** a password-entry overlay appears and the
     session visibly pauses; re-entering the admin password resumes exactly where it left off
     (SPEC §7.5).
5. **Left-eye assessment session.** Repeat step 4 for the **left** eye (patch/cover the
   right). **Pass:** same as above, and the System Check screen's "eye under test" label
   actually changed to left this time.
6. **Confirmation retest (SPEC §18.2).** This triggers automatically if a region is flagged
   during the main session (not something you choose) — if your first two sessions didn't
   trigger one, deliberately miss several targets in the same screen region on a third
   session to try to trigger it. **Pass:** after the main set of trials, a few extra trials
   run for the flagged region before the session actually ends (the app doesn't tell you this
   is happening differently, but Results will show a confirmation outcome for that region).
7. **View results (SPEC §13.4 / §18.5).** From Patient detail, "View results" on a completed
   session. **Pass:** Results Dashboard shows per-region detection, the screening result card
   says one of "further tests recommended" / "no further tests indicated" / "repeat the
   test" — **never** a percentage, a probability, or the word "diagnosis". Open Session
   Quality too — **Pass:** focus losses, stray presses, long holds and the overall quality
   flag are shown plainly.
8. **Export (SPEC §17.7).** From Settings, type the patient's code into the Export section's
   patient-code field (exports every session that patient has), a destination folder, and
   either an export password (twice) for encrypted export, or (admin only) the typed
   "EXPORT PLAINTEXT" confirmation for plaintext export. **Pass:** a `.cvx` file is produced; running
   `python analysis/tools/decrypt_export.py --export <file> --out <folder>` (from
   `analysis/.venv`) prompts for the password and extracts readable CSVs/reports.
9. **Training session (SPEC §19).** Start session → mode *training* instead of assessment.
   **Pass:** the session runs the same way visually, but completes without any confirmation
   phase, and its own Training Report (not a screening report — no screening result, no
   detection-rate percentage) is reachable afterward.
10. **Logout → close the app → reopen it.** Logout, close `CogniVision.exe` entirely
    (not just minimize), relaunch it. **Pass:** you land on Login (not First-time setup
    again); logging back in shows the same patient and every session you just ran, still
    there.

Report back which of the 10 passed, and the exact text of anything that looked wrong — don't
just say "it mostly worked."

## Part B — Visual / feel checks (already available, unchanged from earlier steps)

### Step 9 (Lunar Frontier environment)
- Open `PreviewLunarFrontierLiveSession.unity` in the Editor, set the **Game view to exactly
  1920x1080** (a red banner appears if it isn't — that banner is itself one of the things to
  check: resize the Game view and confirm the banner disappears at 1920x1080 or at your
  screen's native resolution).
- Press Play. Confirm: the cockpit frame is dark with visibly rounded corners and a lighter
  bevel edge, not a flat grey square. The starfield is dense near the frame opening and
  calmer in the centre, with gentle forward drift. The Moon looks like a real lunar surface
  (dark patches + craters), small and dim, and the blue fixation cross/ring stays clearly
  visible against it. When an asteroid target appears, it looks like a rock (irregular edge,
  craters), not a smooth grey blob or a flat square.
- Compare side by side with `docs/ui_reference/cognivision_reference.png`. You don't need to
  match it exactly (see `docs/step_reports/step_09.md`'s comparison table for which
  differences are deliberate, SPEC-required choices) — just confirm nothing looks broken or
  accidentally different from what that table claims.

### Timing / keyboard feel
Does the response window feel fair at default timing; does the countdown before each session
feel too slow/fast; does a deliberate "stray press" (pressing when nothing is shown) get
rejected the way it should. (Exercised for real in Part A step 4 above.)

## Part C — Checks needing a second Windows account or a second laptop (SPEC §22.1/§17.7)

Exact steps, no engineering judgement needed — just follow them. Do these once Part A has
fully passed on this machine.

### C1. Clean install on a second Windows account (the cheaper option — doesn't need a
second physical machine)

1. On this same laptop, create a second Windows user account (Settings → Accounts → Family &
   other users → Add account), or use one you already have.
2. Copy the entire `Builds\Windows\` folder (not just the `.exe` — it needs `CogniVision_Data\`
   etc. alongside it) to somewhere that second account can read, e.g.
   `C:\Users\<second account>\Desktop\CogniVision\`.
3. Log into that second Windows account. Launch `CogniVision.exe` from there.
   - **Pass:** this is a genuinely clean install from that account's point of view — you see
     First-time setup again (SPEC §17.4), not the first account's Login screen. Its data
     folder is separate: `%AppData%\LocalLow\CogniVision Team\CogniVision\` under the
     **second** account's profile, not shared with the first account's.
4. Create an admin account, add a patient, run one full assessment session (right or left
   eye, doesn't matter which) exactly as in Part A steps 1–4.
   - **Pass:** same as Part A — session runs, results are viewable.
5. **Backup, from the first account's install:** switch back to your normal account, open
   the original install, Settings → Create backup. Note the backup folder's full path (it's
   named `cognivision_backup_<timestamp>\`).
6. **Restore, into the second account's install:** copy that backup folder somewhere the
   second account can read it (a shared folder, a USB drive, or anywhere both accounts have
   access). Log into the second account, open its copy of the app, choose Restore, point it
   at the copied backup folder, type the confirmation phrase it asks for, and unlock it with
   the first admin account's password or the recovery key you wrote down in Part A step 1.
   - **Pass:** the second account's install now shows the first account's patient(s) and
     session(s) — the data genuinely moved across accounts (SPEC §17.7: "This works on the
     same account, another account, or a new machine").
   - **Pass:** the restored install opens and works exactly like the original — view results,
     start a new session, everything functions.

### C2. Clean install on a second physical Windows laptop (do this instead of C1, or as well,
if a second laptop is available — SPEC's checklist explicitly accepts either)

Same steps as C1, except step 2 copies the `Builds\Windows\` folder to the second laptop (a
USB drive or shared network folder works) instead of a second account on the same machine,
and steps 5–6 move the backup folder between the two physical machines the same way. Same
pass criteria as C1.

### C3. Force-quit during a restore (crash-recovery proof, SPEC §17.7 — do this on either
machine, after C1 or C2 has already succeeded once)

1. Start a Restore again (any backup folder — reuse the one from C1/C2, or make a fresh one).
2. While the restore is actually running (between typing the confirmation phrase and seeing
   the success message — this is a brief window; you may need to try this once to see how
   long it takes on your machine, then time your force-quit for the next attempt), kill the
   app from Task Manager (End Task), or hold the power button if nothing else works.
3. Relaunch the app.
   - **Pass:** the app starts cleanly, with no crash of its own and no corrupted/stuck state.
     It should land in exactly one of two states — either the restore finished and your data
     is the restored data, or the restore was rolled back and your data is exactly what it
     was before you started the restore. It must never show a mixture (e.g. half the patients
     from before, half from the restored backup), and it must never simply fail to start.
   - Check which of the two states you're in (does the restored patient show up, or not) and
     report that, plus whether the app told you anything about what happened on startup.

Report back pass/fail for each of C1, C2 (if attempted), and C3, with any error message text
verbatim.

---
*This file is updated in the same commit as any step that adds a human-only check — see
`CLAUDE.md`'s PROJECT_GUIDE.md rule, applied the same way here.*
