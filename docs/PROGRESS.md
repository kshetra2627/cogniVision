# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. Autonomous mode is active (see `docs/DECISIONS.md`, 2026-10-25 entry) — do not stop
between steps unless one of the stop conditions in that entry applies.

## Status: not stopped. Proceeding to Step 7. New quality rules active as of 2026-11-24
(see "Active quality rules" below) — zero skipped tests, visual reference matching from
Step 7 on, independent-reviewer milestones after Steps 8/11/13/16/18, and a hard STOP before
Step 11 to confirm the user population (children vs. adults with glaucoma) before building
any child-facing screen or consent wording.

## Active quality rules (2026-11-24, additive to CLAUDE.md/SPEC.md — see DECISIONS.md)
1. No skipped/ignored tests accepted from Step 7 on; every step report shows 0 failed and
   0 skipped or explains and stops.
2. From Step 7 on, any step that adds/changes something visible: capture real Unity
   screenshots (1920x1080) to `docs/screenshots/step_NN/`, compare against
   `docs/ui_reference/cognivision_reference.png` (layout/colour/type/glow/spacing/mood),
   list every difference and fix unless SPEC §13.6/§14.6 deliberately requires the
   difference, and check against §14.6 (no purple gradients, no pill buttons, no emoji, no
   em dashes, no placeholder text, readable contrast, no clipped text).
3. After Steps 8, 11, 13, 16, 18: an independent reviewer subagent (didn't write the code)
   checks SPEC compliance, hardcoding, security, test quality and visual match against
   SPEC.md/CLAUDE.md/the reference image/screenshots/code. Findings saved to
   `docs/reviews/review_after_step_NN.md`; valid findings fixed and checks re-run;
   disagreements recorded with reasons.
4. Every step report includes a requirement checklist (SPEC requirement → test/screenshot
   proving it, or "not yet proven"), plus full-suite counts (EditMode/PlayMode/pytest/
   hardcoding/drift/language test).
5. STOP before starting Step 11 to ask the user to confirm the user population.

## Current step
Step 7 complete, committing now. Moving to Step 8 (end-to-end vertical slice), after which
the first independent-reviewer milestone fires (quality rule 3).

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

## Next
Step 8 (SPEC §22): End-to-end vertical slice — one patient → consent → System Check → full
50-trial session with plain background (no galaxy art yet) → encrypted storage → Python
analysis with stdin key → minimal results screen. Exit criteria: happy-path end-to-end test,
C#/Python golden-fixture parity, and the §2.7 failure paths (wrong DB key, Python killed
mid-analysis, malformed stdout). This is also the point where Step 4's deferred live
Update-loop wiring (pause/focus-loss/display-change, SessionEvent logging) finally has a
scene and a data layer to attach to. **After Step 8 finishes: the first independent-reviewer
milestone (quality rule 3) — spawn a reviewer subagent that did not write this code.**

## Open questions
None blocking. See `docs/step_reports/step_07.md` "What I did NOT test" for scope notes —
real target/cockpit/starfield art and whether the camera-stack approach holds up once a
cockpit model exists are Step 9/10 territory. Carried over from Step 6: background
writer-queue threading, emergency-file import-on-unlock, config-approval UI, and the
restore-marker crash protocol need later steps' UI/scene/backup-restore wiring. The Step 5
DPAPI-cross-user manual check (needs a second Windows account) is still open too.

## Known residual items
- The original OneDrive copy of this repo
  (`%USERPROFILE%\OneDrive\Desktop\CogniVision`) — user confirmed it is now empty;
  the folder itself can be deleted whenever convenient, nothing left to lose.
