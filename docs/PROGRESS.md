# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. **CONTINUOUS MODE is active as of 2026-12-08 (user instruction, supersedes MANUAL
MODE): build every remaining step in order, without waiting for per-step approval. Deadline:
complete product by evening of 2026-12-09, final check/demo on 2026-12-10. See the "Build
order (reordered 2026-12-08)" section below for the actual step sequence — it is NOT the
plain SPEC §22 numeric order.**

**PARALLEL EXECUTION, status as of 2026-12-09 09:33** (started 2026-12-08, user-approved,
three git worktrees, each with its own imported Unity project + Python venv, branched from
master @ `37045d9`). **Real deadline clarified: 2026-12-10, not 2026-12-09 14:00** (that was
only an internal target) — plenty of runway, no more racing the clock.
- `C:\Dev\CogniVision` (main checkout), branch `line1-step12` — Step 12 (patient screens).
  Driven directly by this session. In progress.
- `C:\Dev\CogniVision-line2`, branch `line2-step15-14` — Step 15 then Step 14.
  **Commit `581f6d1` is a WIP CHECKPOINT ONLY, NOT A FINISHED STEP** — compiles clean (0
  errors) but full suites were never run on it; it was committed because a shared-account
  rate limit paused the background subagent mid-task (resets 2026-12-09 20:40). Do not
  report Step 15/14 as done from this commit alone.
- `C:\Dev\CogniVision-line3`, branch `line3-step20-13` — Step 20-partial then Step 13.
  **Latest commit is a WIP CHECKPOINT ONLY, NOT A FINISHED STEP**, same reason (same rate
  limit, same reset time). Step 20-partial's language/legal content was reported 16/16
  passed by the subagent before it stopped, but this has not been independently re-verified
  by the orchestrating session, and no full-suite run has happened on this checkpoint either.
- **Revised plan (user instruction, 2026-12-09 09:33):** Line 1 finishes Step 12 completely
  (full suites green) and merges to master. Line 1 then personally takes over Step 13: merge
  Line 3's checkpoint into master first (full suites green after that merge, never red),
  reconcile the two independently-built StringTable loaders into one (Line 1's
  `CogniVision.Core.Config.StringTable` vs Line 3's own copy — delete the duplicate and its
  tests, keep one), then finish Step 13 on master directly. After Step 13: Step 15, then
  Step 14, using Line 2's checkpoint the same way (merge first, full suites green, then
  finish on master). Lines 2 and 3 (as separate background subagents) stay paused until
  20:40; at 20:40, resume only whichever of Step 15/14/20-partial Line 1 has not already
  taken over, and no more lines than the rate limit allows.
- **Demo-readiness rule (new, 2026-12-09):** at every merge to master, master must launch and
  run one full session end to end with whatever exists so far (CLAUDE.md/DECISIONS.md
  updated accordingly). `docs/DEMO_GUIDE.md` is kept current with exactly what can honestly
  be shown right now, so a real demo exists on 2026-12-10 even if Milestone A's full scope
  is not finished.
- **Coordination rules (must be followed by whoever resumes any line):** a GPU/rendering
  mutex at `C:\CogniVisionGPULock` (a plain directory, created via `mkdir` as an atomic
  lock before any Unity run that renders real pixels, removed right after) — only one line
  may render at a time, because concurrent batch-mode Unity instances fighting over one GPU
  reproduces a real, already-seen failure (`RenderTexture.Create failed`, a null graphics
  device) that looks exactly like a real bug. EditMode and non-rendering PlayMode runs need
  no lock. `schema_enums.json`, `strings/en.json`, `design_tokens.json`,
  `assessment_laptop*.json`/schemas, and everything under `Scripts/Generated/`/
  `cv_analysis/generated/` are owned by this (Line 1/orchestrating) session only. Each line
  merges into master only after master's own full suites pass (0 failed/0 skipped)
  post-merge, one line at a time, never merging red.
- See `docs/DECISIONS.md` 2026-12-08/2026-12-09 for the numeric justification and the rate-
  limit/deadline-correction history.

## Status: CONTINUOUS MODE, building toward Milestone A (real deadline 2026-12-10;
2026-12-09 14:00 was only an internal target, corrected by the user 2026-12-09 09:33).
New quality rules active as of 2026-11-24 (see "Active quality rules" below) — zero skipped
tests, visual reference matching from Step 7 on, and independent-reviewer milestones
(originally after Steps 8/11/13/16/18 — **after the SPEC v2.12 renumbering (2026-11-27, see
DECISIONS.md), these are now after Steps 8/12/13/15/18/20**; the old-to-new step mapping is
in SPEC §22's header note). These milestones are now reached in the reordered sequence below
(e.g. the "after Step 15" review happens once Step 15 is built, regardless of calendar
order). **The quality-rule-5 STOP before building any patient-facing screen or consent
wording to confirm the user population is resolved: adults suspected of or diagnosed with
glaucoma, not children (SPEC v2.12, 2026-11-27).**

## Build order (reordered 2026-12-08 — see DECISIONS.md for why)
User-directed reorder: ship a complete, demo-ready product by the deadline rather than
following SPEC §22's plain numeric order. Nothing is dropped or lowered in quality — only
the order changes. Where a later step's feature is needed earlier (e.g. Galaxy Selection
before progression exists), it is built correctly for one galaxy so the later step extends
it without rewriting.

**Milestone A — complete, demo-ready product (target 2026-12-09 14:00):**
1. Step 10 — per-eye sessions, adult consent, confirmation retest, screening rules
2. Step 12 — patient-facing screens (one galaxy: Lunar Frontier only)
3. Step 13 — full analysis, Results Dashboard, Session Quality, screening result card
4. Step 15 — export, backup, restore, deletion, retention, account management
5. Step 14 — rehabilitation training sessions
6. Step 20 (partial) — privacy policy/terms screens, app icon, splash off, tutorial, §20
   language test, asset licences complete (rest of Step 20 deferred to Milestone B)
7. Windows standalone build (gitignored `Builds/`), full end-to-end session test, and
   `docs/DEMO_GUIDE.md`

**Milestone B — after A, same quality bar, in this order:**
8. Step 16 — mission progression and unlocks
9. Step 11 — Scenery Director (background asteroids)
10. Step 18 — the 3 other galaxies, one at a time, each independently validated against
    §11.5/§11.6/§11.8 and committed before the next starts
11. Step 17 — rocket skins
12. Step 19 — session comparison (optional per SPEC)
13. Rest of Step 20, and the full §22.1 release checklist item by item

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
6. **(2026-12-08)** `docs/PROJECT_GUIDE.md` is a required exit criterion of every step, in
   the same commit as the rest of that step's work: update its progress table, its
   "Completed steps" section, and anything else that changed (new tools, new folders, new
   glossary terms, newly-answered open questions). See `CLAUDE.md`.

## Current step
Step 10 complete (see below). **CONTINUOUS MODE active — building Step 12 next** (patient-
facing screens, one galaxy), second item of Milestone A. No stop between steps; status
posted every 2 steps and immediately if Milestone A is at risk.

**Step 10: DONE (2026-12-08).** Built in 4 parts given its size (SPEC §22's Step 10 row
touches schema, scheduler, trial engine, analysis/screening-rule, consent code and System
Check) — all parts now complete, full suites green together:
- **Part 1/4:** schema/data layer — `Migration0002` (Session.eye with a `not_recorded`
  sentinel for pre-migration rows, never guessed as left/right; Trial.phase; Patient consent
  rename; research-consent/follow_up_outcome with the cross-column CHECK), `schema_enums.json`
  additions, `PatientRepository`/`SessionRepository`/`TrialRepository` updates, `confirmation`/
  `screening.laptop_display` config blocks + JSON Schema, `config_snapshot` now carries `eye`.
- **Part 2/4:** `ConfirmationScheduler` (SPEC §18.2 flagging/capping/prioritization,
  continuing PRNG stream 1, reusing `RegionAllocator`), `SessionRunner`/`LiveSessionController`
  confirmation-phase integration (extra trials logged with the right `Trial.phase`,
  `planned_trial_count` finalized once).
- **Part 3/4:** `cv_analysis/confirmation.py` + `screening.py` (Python) and
  `ReportStatistics.ComputeConfirmationResults`/`ComputePerEyeScreening` (C#) — byte-for-byte
  matching reason strings, both proven against `testdata/confirmation_fixture_01.json` and
  `testdata/screening_fixture_01.json`'s `per_eye_cases` (the Step 13-scope `visit_cases`/
  between-eye combination is deliberately not implemented here). `analyze.py`/`report.py`
  wired end to end: main-phase-only core stats, `confirmation_results`, per-eye `screening`
  block, `eye = "not_recorded"` sessions skip screening entirely (never guessed).
- **Part 4/4:** `SessionRepository.EyePatchNotConfirmedException` (SPEC §12/18.1 eye-patch
  gate, structural like the consent gate since there's no stored column for a live
  checkbox), the four fixed screening sentences + the thresholds-provisional sentence added
  to `strings/en.json`.
- Two PROVISIONAL notes in `DECISIONS.md` (INCONCLUSIVE reason-string wording; control-trial
  distribution choice) — neither needs a stop, both are cosmetic/engineering choices.
- Python confirmation+screening work done directly; C# scheduler/engine/`ReportStatistics`
  work done by a background subagent in parallel (disjoint files), reviewed and verified
  before merging — one real finding from that merge: a copy-pasted command used `-nographics`
  for a PlayMode run that renders, which (per the existing 2026-11-25 DECISIONS.md rule)
  silently fakes pixel data and produced 18 false failures; re-run correctly, 33/33 real pass.
- **Full suites, run once, all green:** 193/193 EditMode, 33/33 PlayMode, 95/95 pytest,
  hardcoding clean, no generator drift.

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
- Step 9: Lunar Frontier environment — `CockpitInterior` (procedural window frame/struts/
  dashboard built from the real `cockpit_window` angles, with real `BoxCollider`s),
  `StarfieldController` (forward-motion, seeded, brightness-capped), `DestinationBodyMoon`
  (the Moon, sized/positioned from `scene_limits.destination_body`), `TargetAsteroidMeshLibrary`
  (real 6-shape target set replacing the Step 7 placeholder sphere), `GalaxyCatalog` +
  `galaxy_catalog.json` (one galaxy: `lunar_frontier`, Scout skin), `LuminanceMeasurement`
  (real SPEC §11.8 field measurement via linear `AsyncGPUReadback`, writes
  `docs/luminance_report.md`), `Step09LunarFrontier.unity` scene. Found and fixed a real bug:
  Unity auto-gamma-decodes ShaderLab `Color`-type properties in Linear color space, silently
  distorting every brightness value both target/scene shaders used — fixed by declaring
  `_Color` as `Vector` instead (full narrative in DECISIONS.md); this also corrected a Step 7
  test that had been passing only by coincidence, not because the underlying math was right.
  `docs/asset_licenses.md` started (all Step 9 assets are original/procedural, no AI-generated
  images, no unclear licenses). 176/176 EditMode, 23/23 PlayMode (real GPU rendering, real
  raycasts, real `AsyncGPUReadback`), 76/76 pytest, all 0 failed/0 skipped.
  **Visual-quality pass (2026-12-08, commit `cd94179`):** the first look was "functionally
  correct but far from the reference" — rebuilt the cockpit frame as two rounded-rectangle
  rings (dark outer + lighter bevel/highlight), shrunk `cockpit_window` so the frame is
  actually visible, replaced cube stars with varied-size/brightness spheres biased toward
  the frame's edge, added real procedural crater/lunar textures and background nebula/
  planets, and built a new preview scene (`PreviewLunarFrontierLiveSession.unity`) that runs
  the real live trial engine inside the finished environment. Found and fixed two more real
  bugs (missing UV copy on the target mesh; a wrong-axis texture-normalization attempt that
  briefly broke the §11.8 consistency test). `docs/PROJECT_GUIDE.md` created in this commit.
  176/176 EditMode, 32/32 PlayMode, 76/76 pytest, all 0 failed/0 skipped.
- Step 10: per-eye sessions, adult consent, confirmation retest, screening-result rule.
  Schema (`Migration0002`: Session.eye with a never-guessed `not_recorded` sentinel,
  Trial.phase, patient-consent rename, research-consent/follow_up_outcome), `confirmation`/
  `screening.laptop_display` config, `ConfirmationScheduler` (SPEC §18.2), confirmation-phase
  integration in the trial engine, `confirmation_results`/`screening` report blocks in both
  Python and C# (golden-fixture-proven, including every §18.5 boundary), the eye-patch
  System Check gate, the four fixed screening sentences in `strings/en.json`. Full details
  above under "Step 10: DONE". 193/193 EditMode, 33/33 PlayMode, 95/95 pytest, all 0 failed/
  0 skipped.

## Next
**Building now, CONTINUOUS MODE, no stop.** Step 12 (SPEC §22): patient-facing screens for
one galaxy (Welcome, Galaxy Selection, Mission Briefing, Instructions, Calibration,
Countdown, Pause, Mission Complete/Ended Early, eye/mode selection, eye-patch confirmation
UI), spatial-style glass-panel art direction (§14.2), sounds. Then Step 13, 15, 14, partial
20, Windows build + demo guide (Milestone A) — see "Build order (reordered 2026-12-08)" above.

## Queued fixes (done 2026-11-27, after v2.12 was approved, before Step 9)

All four done, each in its own commit, full suites run once at the end. Full narrative in
`DECISIONS.md` (2026-11-27, "Four queued pre-Step-9 fixes").

1. ~~**Manual quicktest timing.**~~ **Done.** `assessment_laptop_quicktest.json` now uses
   real SPEC §3.1 timing (8 trials unchanged); a new `assessment_laptop_quicktest_fast.json`
   keeps the old fast values for automated PlayMode tests only, selected via a new
   `LiveSessionController.DebugConfigFileNameOverride` test hook.
2. ~~**Stray presses.**~~ **Done.** Shown on the debug results screen; new test
   `LiveSession_PressesBetweenTrials_AreCountedAsStrayAndChangeNoTrial`.
3. ~~**Per-direction results.**~~ **Done.** Shown on the debug results screen, read from the
   stored report, plus the missed-response summary sentence.
4. ~~**Lockout timing side-channel.**~~ **Done.** `KeystoreService.TryLogin`'s locked-known-
   account path now burns the same dummy PBKDF2 work as the unknown-username path; new test
   `LockedKnownAccount_BurnsDummyPbkdf2Work_NotNearInstant`.

**The user can now replay the Step08LiveSession scene** to see the real-timing quicktest
config, the stray-press count and per-direction breakdown on the results screen.

## Open questions
None blocking. See `docs/step_reports/step_08.md` "What I did NOT test" for scope notes —
Countdown/Calibration screens, clinician Esc-pause, and the real Results Dashboard are
Steps 9-13 (now 9, 10, 11, 12, 13 after renumbering) territory. Carried over from Step 6:
background writer-queue threading, emergency-file import-on-unlock, config-approval UI, and
the restore-marker crash protocol need later steps' UI/scene/backup-restore wiring. The
Step 5 DPAPI-cross-user manual check (needs a second Windows account) is still open too.
The user-population STOP (quality rule 5) is resolved — see above and `DECISIONS.md`
(2026-11-27, SPEC v2.12). Carried over from Step 9: starfield visual density is a basic,
luminance-safe placeholder (full-sphere scatter), not yet biased toward the camera's actual
view cone — a polish item, not a Step 9 exit-criterion gap (see `step_09.md`).

## Known residual items
- The original OneDrive copy of this repo
  (`%USERPROFILE%\OneDrive\Desktop\CogniVision`) — user confirmed it is now empty;
  the folder itself can be deleted whenever convenient, nothing left to lose.
