# CogniVision — working rules for Claude Code
- **This project lives only at `C:\Dev\CogniVision`.** The Bash tool's shell can reset its
  working directory to an unrelated OneDrive folder between calls — always `cd /c/Dev/CogniVision`
  (or the PowerShell equivalent) at the start of every command; never assume the previous
  command's directory carried over.
- **Never launch the app's GUI or control the user's screen.** No mouse, keyboard, window or
  screenshot automation of any kind — no `SendKeys`, `SetForegroundWindow`, `ShowWindow`,
  `MoveWindow`, `CopyFromScreen`/desktop screenshots, simulated clicks, or simulated typing
  against a running build. (2026-12-14: launching `CogniVision.exe` and driving its window to
  verify the Windows build visibly took over the user's real, in-use screen while they were
  present, including surfacing their own lock/shutdown screen — this is their real machine, not
  an isolated sandbox.) Verify a built Player only through logs, files, and automated test
  suites (Player.log, the app's own audit log, EditMode/PlayMode/pytest, release-cleanliness
  checks). A full interactive click-through of the real app is always a human check — write it
  into `docs/HUMAN_CHECKS.md` as exact steps, never perform it.
- **Work only inside `C:\Dev\CogniVision`.** Never read, list, search, copy, or open anything
  outside the project folder — not the Desktop, Documents, Downloads, Pictures, OneDrive,
  browser data, saved passwords, email, or other installed apps. The only exceptions: the Unity
  Editor and Python installs needed to build/test, and the app's own per-user data folder
  (`%AppData%\LocalLow\DefaultCompany\CogniVision\`, Unity's standard location for this
  product) — and even that only ever to read logs or verify a build artifact, never to browse
  further afield, and always named to the user first before touching it.
- The spec is /docs/SPEC.md (v2.13, software-only). Read the relevant section before each change.
- CogniVision is a glaucoma **screening** test, like the visual field screening done at eye-testing centres, made more engaging as a space game. It gives a screening result (further tests recommended / no further tests indicated / repeat the test, SPEC §18.5) — never a diagnosis, never a probability or percentage chance of glaucoma. Only an eye doctor diagnoses glaucoma, after any further tests this screening recommends.
- Users are adults screened or monitored for glaucoma at eye-care centres or clinics, not children, always with a clinician or trained operator. All patient-facing text is calm, respectful and adult (SPEC §13.2) — no childish address, no "Space Explorer"-style exclamations.
- The laptop version is step one; **the final intended product is a VR headset version** (SPEC opening, §22, Appendix C.2) — build everything VR-ready, but do NOT build any VR code (Appendix C: Bluetooth, VR, head tracking) until told which headset model has arrived; only keep IResponseInput / IHeadTracker so it can be added later.
- Every session tests one eye at a time (SPEC §18.1); System Check requires confirming the other eye is patched. Never combine two eyes' statistics except through the explicit between-eye/visit screening rule (SPEC §18.5).
- UI visual target: /docs/ui_reference/. The spec wins where they conflict (SPEC §13.6).
- Build strictly in the order of SPEC §22 (v2.12 renumbering — see the mapping note at the top of §22; v2.13 adds no further renumbering). One step per session. Stop after each step and report:
  what changed, how to test manually, test results, open questions.
- Small, single-file increments. Each change must compile and be testable.
- Pure C# logic with injected IClock / IResponseInput / IRandom / ITrialStore; MonoBehaviours are thin.
- Two systems: Assessment and Adventure. Assessment never references Adventure (asmdef-enforced).
- Galaxies are richer, not harder. Galaxy/mission/rocket never change any stimulus parameter.
- Targets: one fixed asset set + fixed lighting in every galaxy. Galaxy asteroid styles are scenery only.
- Every galaxy and skin must pass the destination, cockpit and background-luminance checks (SPEC §11.5, §11.6, §11.8) or it is hidden.
- Missions complete by presenting all trials, never by detection performance.
- Scenery and mission events only between trials (or intro/outro); streams 2–4 only; GameplaySession/GameplayEvent/PlayerProgress never used for statistics.
- Galaxy content comes from galaxy_catalog.json; no galaxy-specific code branches.
- Assessment-phase difficulty is never adaptive (SPEC §21). Region weighting and per-region difficulty levels exist only inside rehabilitation training sessions (SPEC §19) and never feed back into the assessment.
- A same-session confirmation retest (SPEC §18.2-§18.4) adds trials in flagged regions after the main phase; main-phase statistics always use main-phase trials only, so sessions stay comparable. The screening result (SPEC §18.5) is computed from main-phase statistics plus confirmation results, never from training sessions, never from `Patient.follow_up_outcome`.
- The screening thresholds (`screening.<platform>.*`) are provisional, not clinically validated — every screening result says so (SPEC §20). Never silently tighten, loosen, or otherwise second-guess them; flag anything uncertain and ask.
- `Patient.follow_up_outcome` (SPEC §4, §17.1) is a clinician-entered record for a **future** model, gated on separate research consent. The running app never computes it, never reads it back into any screening result, and never shows it anywhere except that one field.
- No hardcoding (SPEC §0.3): numbers, keys, text, colors, paths and game content come from config, catalog, profile, string table or design_tokens.json. Only SecurityConstants.cs and UnitConstants.cs are fixed in code. tools/check_hardcoding.py must pass.
- Every admin-only action goes through the Authorization service (SPEC §17.5), never UI hiding alone.
- Never UnityEngine.Random / System.Random for stimuli or scenery; use PCG32.
- Never log or write patient codes, keys, passwords or report contents in plaintext anywhere.
- Never weaken encryption or swap libraries silently; stop and ask.
- Unity 6.3 LTS, exact patch pinned in Step 0. One build step per session; stop and wait for review before the next.
- SQLCipher key = raw 32-byte key via PRAGMA key "x'<hex>'" (SPEC §4.1), never a connection-string password.
- Crypto is exactly SPEC §17.3 (CV-AE1) and must pass testdata/crypto_vectors.json in C# and Python. Never improvise crypto details.
- Timing is exactly SPEC §7: one clock, integer ms, half-open active window, phase-scoped debounce.
- Never invent trial outcomes; uncommitted trials after a crash are simply absent (SPEC §16.4).
- Step 1 is a go/no-go dependency spike. If SQLCipher or sqlcipher3 fails, stop and report.
- Record every unspecified choice in /docs/DECISIONS.md.
- Canonical region order: UL, U, UR, R, BR, B, BL, L, everywhere.
- Never claim training restores, repairs, improves or protects vision, or slows glaucoma (SPEC §19.1, §20). The only permitted training disclaimer: "Rehabilitation exercises. Effect on vision has not been established."
- The four fixed screening sentences (SPEC §20) are the only place "glaucoma" appears outside the About/disclaimer and training-disclaimer text. They are copied verbatim, never edited, abbreviated or paraphrased — and never shown on a patient screen.
- Polish rules (SPEC §14.6): no purple UI gradients, no pill buttons, no emoji, no em dashes in user-visible text, no fake data or placeholder text, no vague or hype copy, no AI-generated images, no cursor or scroll gimmicks, every button wired with success and error messages.
- Never claim something works without running it. Report exactly what was tested, how, and what was not tested. If unsure, say so and ask.
- Art direction (SPEC §14.2): patient menus = spatial-style glass panels in the cockpit; gameplay = minimal, no UI in the assessment field; clinician screens = flat minimal bento grid.
- Run EditMode tests and pytest before reporting a step as done.
- `docs/PROJECT_GUIDE.md` is a required exit criterion of every step, in the same commit: update its progress table, its "Completed steps" section, and anything else that changed (new tools, new folders, new glossary terms). Never leave it describing an older state than the commit it ships with.
