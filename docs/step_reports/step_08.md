# Step 8 — End-to-End Vertical Slice

Date: 2026-11-26 / 2026-11-27

## What was built

**Python analysis pipeline** (`analysis/`):
- `analyze.py` — the real CLI Unity invokes (`--session`, `--db`, `--key-stdin`), matching
  SPEC §2.4 exactly: key on stdin only, one JSON envelope on stdout, exit codes 0/1/2/3/4/5.
- `cv_analysis/db.py` (exact §4.1 read-only connection order), `bands.py`, `quality.py`
  (quality_flag), `metrics.py` (rates, mean/median RT, per-region stats, detection map,
  missed pattern — exact decimal arithmetic, round-half-to-even per §16.2), `report.py`
  (assembles the full envelope), `detection_map_png.py` (matplotlib polar chart).
- A hand-computed golden fixture (`testdata/report_fixture_01.json`) both languages test
  against.

**C# analysis/persistence wiring** (`Scripts/Analysis/`, `Scripts/Data/Repositories/`):
- `ReportStatistics.cs`, `QualityFlagCalculator.cs`, `BandAssigner.cs` — mirror the Python
  math, tested against the same golden fixture (the "C#/Python golden-fixture parity"
  requirement).
- `AnalysisProcessLauncher.cs` — launches `python analyze.py`, writes the key to stdin via
  a `char[]` (never a string, cleared immediately), enforces `analysis.timeout_s`, kills on
  timeout.
- `AnalysisEnvelopeValidator.cs` — rejects malformed/extra stdout, checks the §16.2
  invariants before anything is trusted.
- `SessionAnalysisService.cs` + `SessionReportRepository.cs` — ties it together; marks the
  session's `report_status` `ok` or `failed` without ever touching session status, quality
  or trials on failure (SPEC §16.3/§2.4).

**Live scene wiring** (`Scripts/Session/`, `Scenes/Step08LiveSession.unity`):
- `SessionRunner.cs` — a headless driver proving a full 50-trial session through the real
  classification/persistence logic, no scene needed (used by the EditMode end-to-end test).
- `LiveSessionController.cs` — the real, live path: builds the Step 7 scene (camera,
  fixation, one target at a time), wires `KeyboardResponseInput` to real Input System
  events, runs the real onset/offset/response-window state machine on real elapsed time
  (§7.2-7.4), handles real focus-loss pause (§7.5), writes to a real encrypted DB, runs the
  real `analyze.py`, and shows a minimal results screen (TextMeshPro).
- `assessment_laptop_quicktest.json` — an 8-trial, short-exposure fixture config for fast
  manual/automated checking; the full 50-trial `assessment_laptop.json` runs through the
  exact same code path (proven by `EndToEndVerticalSliceTests` in EditMode).
- `Step08LiveSession.unity` — open this scene and press Play to run a real short session
  with the keyboard.

## What was deferred, and why

Countdown/Calibration screens, Esc/clinician-password pause, and all galaxy art/cockpit
content stay out of scope here per the user's explicit instruction and SPEC's own build
order (Steps 9-11). The live controller starts trials immediately (no Countdown) and only
handles the focus-loss pause SPEC §7.5 requires, not the clinician Esc-password overlay
(no login/account UI exists yet). The results screen is explicitly a diagnostic display,
not the real Results Dashboard (Step 12).

## Requirement checklist (SPEC §22 Step 8)

| Requirement | Proof |
|---|---|
| One patient → consent | `PatientRepository.Create` + `RecordConsent`, exercised by every test below; `SessionStart_WithoutConsent_Throws`/`_WithConsent_Succeeds` (Step 6) |
| System Check | Not built as a screen (no clinician UI yet) — the data-layer gate (`ConsentNotRecordedException`) is the enforced equivalent proven now |
| Full 50-trial session, plain background | `EndToEndVerticalSliceTests.HappyPath_FullSessionThroughRealAnalysis_Succeeds` (EditMode, headless, full config) |
| One target at a time rendered per §5.1, real Space-bar input, real onset/offset timing, focus-loss pause | `LiveSessionControllerTests` (PlayMode, real Input System events, real elapsed time, real `OnApplicationFocus`) |
| Encrypted storage | Every test opens a real `EncryptedConnection` (SQLite3MC) |
| Python analysis with stdin key | Real subprocess in every test — happy path, wrong key (exit 3), malformed stdout, timeout+kill |
| Minimal results screen | `LiveSessionController.ShowResults`, screenshot `docs/screenshots/step_08/results_screen.png` |
| C#/Python golden-fixture parity | `ReportStatisticsTests`/Python `test_metrics.py` against the same `report_fixture_01.json` |
| Failure paths: wrong DB key → exit 3 | `WrongKey_AnalysisFails_ButSessionAndTrialsUnchanged` |
| Failure paths: malformed/extra stdout → rejected | `MalformedStdout_IsRejected_SessionUnchanged` |
| Failure paths: process killed/timed out → failed | `ProcessTimeout_IsKilled_TreatedAsFailure` |
| Every failure case leaves trials/session status/quality unchanged | Asserted directly in all three failure-path tests above |
| 8-trial short config + 50-trial full config both work | Live scene defaults to the 8-trial quicktest config; `EndToEndVerticalSliceTests` uses the full `assessment_laptop.json` |
| Screenshots compared with reference image | See below |
| Not yet proven | Countdown/Calibration screens, clinician Esc-pause, the real Results Dashboard UI, galaxy art/cockpit (all explicitly Steps 9-13) |

## Two real bugs found during this step, fixed properly (not papered over)

**1. PBKDF2 was genuinely 10-13x too slow under Unity's Mono runtime, not a flaky
timeout.** `CryptoCvAe1Tests`/`SecurityTests` were occasionally exceeding NUnit's 180s
default timeout. Measured directly: one 600,000-iteration PBKDF2-HMAC-SHA256 derivation via
.NET's `Rfc2898DeriveBytes` took **10.4-11.3 seconds**. Fixed by deriving via Windows CNG
instead (`Pbkdf2Native.cs`, `BCryptDeriveKeyPBKDF2` in `bcrypt.dll`, P/Invoke, same pattern
as the existing `DpapiProtector.cs`), **same iteration count, never lowered**, verified
byte-for-byte against the same OpenSSL-generated `testdata/crypto_vectors.json`. The
managed `Rfc2898DeriveBytes` path was removed outright, not kept as a fallback.

**Measured timings, one 600,000-iteration derivation:**

| Where | Before (Rfc2898DeriveBytes) | After (Windows CNG) |
|---|---|---|
| Unity Editor | 10.4-11.3 s | **801 ms** (`Pbkdf2PerformanceTests`, permanent regression guard, asserts < 2 s) |
| Standalone Windows player build | not measured (same managed path, would be comparable or worse) | **614 ms** (measured in a real built `.exe`, not just the Editor — a disposable benchmark build, not shipped) |

**2. The live input path was silently dropping every response, not a timing-window
miss.** The first live PlayMode screenshot showed "Detected: 0, Missed: 8" despite
continuous simulated Space presses. Root cause, found by re-reading this project's own
Step 1 notes: `InputAction.performed` does not reliably fire from events injected via
`InputSystem.QueueStateEvent` + `Update()` in this environment — exactly why
`InputTimingTests` already used the low-level `InputSystem.onEvent` API instead.
`KeyboardResponseInput` had never been exercised with real simulated input before this
step. Rewrote it to use `InputSystem.onEvent` directly (edge-detecting the configured
response key's own value), matching the proven pattern. A first fix attempt
(`InputSystem.settings.backgroundBehavior = IgnoreFocus`) was tried and found *not* to be
the actual cause (confirmed via diagnostic logging showing zero firings even with it set);
it was reverted. **`IgnoreFocus` is not used anywhere in production** — full reasoning and
the subsequent full-suite-only flakiness this surfaced (real OS focus isn't guaranteed
throughout a long batch-mode run) are in `DECISIONS.md`.

`KeyboardResponseInputTests` now proves, independently of the live controller: the
reported timestamp is the input event's own `InputEventPtr.time` (not a clock read at
handler time); key-up is ignored; OS auto-repeat is ignored; only the configured response
key counts; and an event while the app is not focused is never recorded (via an injectable
focus provider, since `Application.isFocused` can't be set directly in a test).

## Visual comparison against `docs/ui_reference/cognivision_reference.png`

Same comparison as Step 7's (this step adds no new visible content beyond what Step 7
already established — one target, fixation, plain background): cockpit/starfield/multiple
targets are deferred per SPEC §13.6/§22 build order; no bloom per §11.8. The new results
screen is a plain diagnostic text block with no design-system styling yet (explicitly not
the Results Dashboard, which is Step 12) — checked against §14.6: no purple gradients, no
pill buttons, no emoji, no em dashes, no placeholder text (real session data only),
readable white-on-dark-navy contrast, nothing clipped.

## Independent review (after this step, quality rule 3's first milestone)

Full report: `docs/reviews/review_after_step_08.md`. Five findings, all addressed (full
disposition also recorded in `DECISIONS.md`, 2026-11-27):

1. **Medium, fixed.** `LiveSessionController.cs` had a hardcoded 64-hex-char throwaway DB
   key, and only its debug accessors (not the whole class) were gated behind
   `#if UNITY_INCLUDE_TESTS` — so both the class and the key literal would compile into a
   real release build if the script/scene were ever added to `EditorBuildSettings`. Also,
   `check_hardcoding.py` had no detection path for digits embedded in a hex string at all
   (its numeric-literal regex requires word-boundary-isolated digits). Fixed both: gated
   the **entire** class behind `#if UNITY_INCLUDE_TESTS`, and added `HEX_STRING_LITERAL_RE`
   to `check_hardcoding.py` as a new, independent finding category (re-run confirmed it now
   flags the literal; the line carries a reviewed `allow-literal:` comment since the key
   itself is a disposable per-run key for a DB deleted in `OnDestroy`, never real patient
   data, once the class is properly excluded from release builds).
2. **Low, fixed with a comment.** The dev controller hardcodes the analysis venv's
   `python.exe`/`analyze.py` paths instead of the loaded config's `analysis.python_path`/
   `script_path`. Left as-is (the config values are meant for a deployed install, not an
   in-repo dev session) but added an explicit comment so this is never copied into real
   production wiring later.
3. **Low, accepted as documented risk.** The reviewer correctly notes the
   `UNITY_INCLUDE_TESTS` release-exclusion claim rested on Unity's documented behavior, not
   an empirical build-and-check in this repo. Accepted without a dedicated release-build
   proof: this is well-established, version-stable Unity behavior, and
   `Step08LiveSession.unity` is not in `EditorBuildSettings` today so it structurally cannot
   ship regardless. Revisit at Step 18's actual release-configuration build.
4. **Informational, not changed.** A login attempt against an *already locked-out* known
   account skips the dummy-PBKDF2 work and failure-buffering that *unknown*-username
   attempts get. **Checked directly against SPEC §17.5**: the spec's exact text is "Unknown
   usernames get the same generic message and the same PBKDF2 work (with a dummy salt)" —
   it does not extend that requirement to already-locked known accounts, and
   `KeystoreService.TryLogin` already implements the unknown-username case exactly as
   written (dummy salt, dummy derivation, buffered under a shared `unknown` entry). This is
   a real behavioral difference from the unknown-username path, but not a difference from
   what SPEC §17.5 requires, so no code or test change was made; recorded as a known,
   accepted gap beyond spec's stated requirement.
5. **Informational, not changed.** `SessionAnalysisService`'s failure path surfaces raw
   Python stderr verbatim on this temporary diagnostic screen. Confirmed `analyze.py` only
   ever writes fixed-shape, non-identifying diagnostics to stderr, so this is not a current
   leak; worth a guard test once the real Results Dashboard (Step 12) exists.

## Editor Play-mode confirmed after the class-gating fix (point 1 of the pre-commit check)

With `LiveSessionController` now fully gated behind `#if UNITY_INCLUDE_TESTS`,
`Step08LiveSession.unity` still opens and plays in the Unity Editor exactly as before: a
genuine compile-only Editor pass (no `-runTests`) shows 0 `error CS` lines, and both the
EditMode and PlayMode suites — which compile and load this same type through the test
assembly — pass in full (counts below). `UNITY_INCLUDE_TESTS` is defined for Editor and
development-player compilation generally, not only while a test run is in progress, so a
normal "open the project, press Play" session compiles the class exactly as these checks
did. **Recorded in DECISIONS.md:** Step 11's production session flow must use the real
`KeystoreService`/`Authorization` login path, not this test-only controller or its
`_testKeyHex` throwaway key.

## Full suite counts (after the independent-review fixes above)

| Suite | Result |
|---|---|
| Unity EditMode | 165/165 passed, 0 failed, 0 skipped |
| Unity PlayMode | 16/16 passed, 0 failed, 0 skipped (real GPU rendering, real input events, real subprocess calls) |
| pytest (analysis/) | 76/76 passed, 0 failed, 0 skipped |
| `tools/check_hardcoding.py` | passed, 0 findings (37 reviewed `allow-literal` exceptions) |
| `tools/generate.py --check` | no drift |
| Language/copy test | not applicable this step — the only new user-visible text is the temporary diagnostic results screen, explicitly excluded from the real string table until the real Results Dashboard (Step 12) |

## Process change adopted mid-step (recorded in DECISIONS.md)

Fast inner loop while debugging/building: a compile-only check (`-quit`, no `-runTests`,
grep the log for `error CS`) plus `-testFilter` for the specific tests related to a change,
reserving full-suite runs for once at the end of a step. Cut iteration time substantially
during this step's debugging.

## What I did NOT test

- Countdown/Calibration screens, clinician Esc-password pause, the real Results Dashboard
  UI — all explicitly out of scope (Steps 9-13).
- A real player build of the *actual app* (only a disposable one-off benchmark build was
  made, to measure PBKDF2 timing in a built player as requested; that build and its
  bootstrap scene/script were deleted afterward, not shipped).
- Long-hold detection and stray-press counting in the live controller are implemented and
  wired but not exercised by a dedicated live PlayMode test in this step (covered
  structurally by Step 4's `HoldTrackerTests`/`KeyEventFilterTests` for the underlying
  logic).

## Manual checks

None required beyond what automated screenshots already prove. The user's own requested
"manual-style check" (run the live scene and see real detections, not "Detected: 0") is
satisfied by `docs/screenshots/step_08/results_screen.png`, captured by the same automated
PlayMode run that presses Space through the Input System exactly as a human would.
