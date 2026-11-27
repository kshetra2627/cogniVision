# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. **MANUAL MODE is active as of 2026-11-27 (user instruction, supersedes the prior
autonomous-mode default): after Step 8 is committed, do not start Step 9 or any later step
until the user explicitly says "go ahead."**

## Status: STOPPED after Step 8, per MANUAL MODE. Waiting for the user to say "go ahead"
before starting Step 9. New quality rules active as of 2026-11-24 (see "Active quality
rules" below) — zero skipped tests, visual reference matching from Step 7 on, and
independent-reviewer milestones (originally after Steps 8/11/13/16/18 — **after the SPEC
v2.12 renumbering (2026-11-27, see DECISIONS.md), these are now after Steps 8/12/13/15/18/20**;
the old-to-new step mapping is in SPEC §22's header note). **The quality-rule-5 STOP before
building any patient-facing screen or consent wording to confirm the user population is now
resolved: the user confirmed adults suspected of or diagnosed with glaucoma, not children
(SPEC v2.12, 2026-11-27) — no further stop needed before the new Step 12.**

## Active quality rules (2026-11-24, additive to CLAUDE.md/SPEC.md — see DECISIONS.md)
1. No skipped/ignored tests accepted from Step 7 on; every step report shows 0 failed and
   0 skipped or explains and stops.
2. From Step 7 on, any step that adds/changes something visible: capture real Unity
   screenshots (1920x1080) to `docs/screenshots/step_NN/`, compare against
   `docs/ui_reference/cognivision_reference.png` (layout/colour/type/glow/spacing/mood),
   list every difference and fix unless SPEC §13.6/§14.6 deliberately requires the
   difference, and check against §14.6 (no purple gradients, no pill buttons, no emoji, no
   em dashes, no placeholder text, readable contrast, no clipped text).
3. After Steps 8, 12, 13, 15, 18, 20 (renumbered 2026-11-27 from the original 8/11/13/16/18 —
   see SPEC §22's mapping note): an independent reviewer subagent (didn't write the code)
   checks SPEC compliance, hardcoding, security, test quality and visual match against
   SPEC.md/CLAUDE.md/the reference image/screenshots/code. Findings saved to
   `docs/reviews/review_after_step_NN.md`; valid findings fixed and checks re-run;
   disagreements recorded with reasons.
4. Every step report includes a requirement checklist (SPEC requirement → test/screenshot
   proving it, or "not yet proven"), plus full-suite counts (EditMode/PlayMode/pytest/
   hardcoding/drift/language test).
5. ~~STOP before starting Step 11 to ask the user to confirm the user population.~~
   **Resolved 2026-11-27 (SPEC v2.12): adults suspected of or diagnosed with glaucoma, not
   children.** No stop needed before the new Step 12 (patient-facing screens).

## Current step
Step 8 complete and committed, including the independent review (quality rule 3's first
milestone) and all fixes from its findings. **Stopped here per MANUAL MODE — do not start
Step 9 until the user says "go ahead."**

## Done
- Step 0: Foundation — Unity 6.3 LTS project (6000.3.27f1, URP, Linear), asmdef layout with
  Assessment/Adventure separation proven, config/schema skeleton, `tools/generate.py` +
  `check_hardcoding.py`, Python analysis venv. Project lives at `C:\Dev\CogniVision` (moved
  out of OneDrive — see DECISIONS.md for why).
- Step 1: Dependency spike — SQLCipher-4-compatible encryption via SQLite3MC (substituted
  for the deprecated/CVE-affected SPEC-named package, user-approved), proven bidirectionally
  with Python's real `sqlcipher3`; CV-AE1 implemented independently in C# and Python against
  OpenSSL-generated vectors; Input System timing measured and confirmed to share
  `Time.realtimeSinceStartupAsDouble`'s base. SPEC.md 2.2/4.1 updated to `[v2.11]`. Committed
  `5d1addd`.
- Step 2: Config + display + geometry — hand-rolled JSON parser + schema validator (no
  engine refs, no extra package), `ConfigLoader` with clinician-facing file+key error
  messages, `assessment_laptop.json`/`laptop_display_default.json` + schemas, `VisualAngle`
  geometry (C#+Python, SPEC §5.1 G1-G7), `DisplayValidation` (FOV/cockpit-window/aspect-
  ratio/destination-body checks, numeric halves only — rendering-dependent halves deferred
  to step 9), `UnitConstants.cs`/`units.py`. 69/69 EditMode, 45/45 pytest. Committed `4426d7c`.
- Step 3: Assessment core — PCG32 (C#+Python, cross-language parity vectors in
  `testdata/pcg32_vectors.json`), `scene_seed` derivation (§3.4, cross-checked against
  independent `openssl dgst`), `RegionAllocator` (§6.2/§6.3 allocation + run-repair),
  `StimulusSequenceGenerator` (§6.4 fixed draw order, locked in DECISIONS.md), one shared
  JSON test fixture in `Tests/Fixtures/`. 80/80 EditMode, 56/56 pytest. Committed `faacd2a`.
- Step 4: Trial state machine core — `IClock`/`FakeClock`/`SessionTimeline`,
  `TrialClassifier` (§7.3/§8 windows + classification), `KeyEventFilter` (§7.4 phase-scoped
  debounce + held-key rule), `HoldTracker` (§7.4 long-hold), real `KeyboardResponseInput`/
  `KeyboardClinicianControls`/`RealtimeClock`/`NoHeadTracker`. `CogniVision.Input` asmdef
  flipped to engine-aware. Live Update-loop wiring (pause/focus-loss/display-change,
  SessionEvent logging) explicitly deferred to steps 7-8 per SPEC's own build order — no
  scene or persistence layer exists yet to wire into. 105/105 EditMode, 56/56 pytest (Step
  4 is Unity-side only). About to commit.
- Step 5: Security core — `DpapiProtector` (real `crypt32.dll` P/Invoke, tested with an
  actual Windows API round-trip), `RecoveryKey` (Crockford's Base32, §17.3 normalization),
  `KeystoreModel`/`KeystoreService` (first-run setup, login with generic-message +
  equivalent-PBKDF2-work for unknown usernames, lockout doubling capped at 1 hour,
  clock-rollback protection, recovery-key unlock), `Authorization` (§17.5 permission
  matrix, last-active-admin protection), `IdleLockTracker`. `JsonValue` gained `Serialize()`.
  UI screens, `AuditEvent` persistence, and buffered-failure flushing explicitly deferred to
  Step 6+ (no data layer exists yet). Fixed a `check_hardcoding.py` bug (trailing-comment
  stripping). 122/122 EditMode, 3/5 PlayMode (2 pre-existing package skips, same as every
  prior step), 56/56 pytest. Committed `949d387`.
- Step 6: Encrypted persistence — full SPEC §4 schema via numbered migrations with every
  CHECK constraint's enum list generated (`GeneratedEnumChecks.cs`, new generator output),
  repositories for Patient/Session/Trial/SessionEvent/GameplayEvent/AuditEvent/
  ApprovedConfig, idempotent writer queue (`IdempotentWriter`/`WriteQueue`), crash recovery
  (mark-incomplete/discard), emergency files (CVD1 envelope), audit log (same-transaction +
  two-row file-op pattern with crash reconciliation), config integrity (hash/tamper/diff/
  approve), patient workflow + consent gating. Found and fixed a real bug via the test
  suite: `EncryptedConnection` had ADO.NET pooling enabled, racing file close against
  `File.Delete`/future backup-restore moves — fixed with `Pooling = false`. Also removed
  the `com.unity.inputsystem` `testables` manifest entry (new zero-skipped-tests rule
  surfaced 2 skipped tests that belonged to Unity's own package suite, not ours — see
  DECISIONS.md). 155/155 EditMode, 1/1 PlayMode, 56/56 pytest, all 0 failed/0 skipped.
  Committing as "Step 6: Encrypted persistence".
- Step 7: Scene proof — `GameplayCameraSetup` (FOV/aspect/clip planes from the display
  profile, post-processing disabled, clears to the real `bg-deep-space` design token),
  `FixationTarget` (procedural core+cross+ring), `TargetAsteroidPlaceholder` (placement
  proxy per §5.1 G1-G7), `CvFixedUnlit.shader`. Found and fixed three real issues via the
  test suite (full narrative in DECISIONS.md): (1) `-nographics` silently fakes PlayMode
  rendering — must be omitted for any rendering test from now on; (2) "always on top"
  needed URP's actual camera-stack mechanism, not render-queue/ZTest tricks or two manual
  `Camera.Render()` calls (the latter silently erased the base camera's render under
  Unity 6's Render Graph); (3) `GameplayCameraSetup` was resetting its own clear color as a
  side effect of enabling URP's post-processing API. 155/155 EditMode, 7/7 PlayMode
  (real GPU rendering), 56/56 pytest, all 0 failed/0 skipped. First screenshot captured and
  compared against the reference (`docs/step_reports/step_07.md`); all differences traced
  to explicit SPEC §13.6/§11.8 deviations or later-step deferrals, none are bugs.
- Step 8: End-to-end vertical slice — real Python `analyze.py` (full §16.2 report math,
  exact decimal/round-half-even, detection-map PNG), C#/Python golden-fixture parity
  (`ReportStatistics.cs`/`metrics.py` against the same fixture), `SessionAnalysisService`
  (real subprocess launch, stdin-only key, envelope validation, timeout+kill), a headless
  `SessionRunner` (full 50-trial config) AND a real live `LiveSessionController` (real
  Input System events, real onset/offset timing, real focus-loss pause, 8-trial quicktest
  config) wired into `Step08LiveSession.unity`. Found and fixed two real bugs the user
  caught by insisting on real timing data and real screenshots instead of green tests: (1)
  PBKDF2 was genuinely 10-13x too slow under Mono (10.4-11.3s per derivation) — fixed with
  Windows CNG (`Pbkdf2Native.cs`, `bcrypt.dll`), same iteration count, measured 801ms
  (Editor) / 614ms (standalone player build) after; (2) every live key press was silently
  dropped because `InputAction.performed` doesn't fire from simulated events in this
  environment (something Step 1 had already found) — fixed by rewriting
  `KeyboardResponseInput` onto the same low-level `InputSystem.onEvent` API
  `InputTimingTests` already used. `IgnoreFocus` is not used in production (full reasoning
  in DECISIONS.md). User also imported TMP Essential Resources; results screen uses real
  TextMeshPro per SPEC §2.2 (no legacy-font workaround remains). Adopted a faster
  inner-loop workflow (compile-only + `-testFilter` while debugging, full suites once at
  the end) — recorded in DECISIONS.md. 165/165 EditMode, 16/16 PlayMode, 76/76 pytest, all
  0 failed/0 skipped.

## Next
**Waiting for the user to say "go ahead" (MANUAL MODE).** Once given, Step 9 (SPEC §22):
Lunar Frontier environment — shared cockpit interior with clear window, forward-motion
starfield, Moon, fixed target set, Scout skin, catalog with one galaxy, luminance
reference. Exit criteria: §11.5, §11.6 (incl. raycast), §11.8 pass.

## Queued fixes (do after v2.12 is approved, before Step 9)

Checked against git log and current code on 2026-11-27: **none of these four are done yet.**

1. **Manual quicktest timing.** `assessment_laptop_quicktest.json` currently uses
   `exposure_ms_range: [300, 400]`, `timeout_ms: 700`, `inter_trial_interval_ms: [300, 500]`
   — fast values meant for automated tests, too fast for a person to react to manually.
   Change it to the real SPEC §3.1 timing (`exposure_ms_range: [500, 1500]`,
   `response_grace_ms: 200`, `timeout_ms: 2000`, `inter_trial_interval_ms: [800, 1500]`),
   keep 8 trials. Keep a separate fast-timing config for automated PlayMode tests only; do
   not change the real `assessment_laptop.json`.
2. **Stray presses.** `LiveSessionController` already tracks `_strayPressCount` (used in
   the quality-flag calculation) but never shows it on the Step 8 debug results screen.
   Add it to the displayed text, plus a test that presses Space between trials and just
   before an onset, asserting those presses are counted as strays and change no trial.
3. **Per-direction results.** The debug results screen only shows session-wide totals.
   Add, per direction in canonical order (UL, U, UR, R, BR, B, BL, L), from the stored
   report (not recomputed): targets shown, detected, missed, late, plus the missed-response
   summary sentence (SPEC §9/§16.2 `missed_pattern`). Temporary until the real dashboard
   step.
4. **Lockout timing side-channel.** `KeystoreService.TryLogin` — a login against an
   *already locked-out* known account (`IsLockedOut` true) returns immediately, skipping
   the dummy PBKDF2 work that the unknown-username path does. This answers faster than an
   unknown-username attempt, which can reveal that the username exists even though it is
   locked. Make the locked-known-account path burn the same dummy PBKDF2 work (matching
   SPEC §17.5's intent, even though the literal text only requires it for unknown
   usernames). Add a timing-behavior test; record the change in DECISIONS.md (supersedes
   the "accepted gap" note from the Step 8 independent review).

## Open questions
None blocking. See `docs/step_reports/step_08.md` "What I did NOT test" for scope notes —
Countdown/Calibration screens, clinician Esc-pause, and the real Results Dashboard are
Steps 9-13 (now 9, 10, 11, 12, 13 after renumbering) territory. Carried over from Step 6:
background writer-queue threading, emergency-file import-on-unlock, config-approval UI, and
the restore-marker crash protocol need later steps' UI/scene/backup-restore wiring. The
Step 5 DPAPI-cross-user manual check (needs a second Windows account) is still open too.
The user-population STOP (quality rule 5) is resolved — see above and `DECISIONS.md`
(2026-11-27, SPEC v2.12).

## Known residual items
- The original OneDrive copy of this repo
  (`%USERPROFILE%\OneDrive\Desktop\CogniVision`) — user confirmed it is now empty;
  the folder itself can be deleted whenever convenient, nothing left to lose.
