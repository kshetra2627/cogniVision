# Independent Review — After Step 8

Reviewer: independent subagent (did not write any of this code). Scope: SPEC.md compliance,
`tools/check_hardcoding.py` adequacy, security correctness, test quality, and visual match
for Steps 0-8, per the project's standing quality process (PROGRESS.md "Active quality
rules" #3).

Read in full before reviewing code: CLAUDE.md, SPEC.md (all sections), DECISIONS.md,
PROGRESS.md, step reports 00-08, the UI reference image, and the Step 7/Step 8 screenshots.

Overall impression: this is unusually disciplined work. The two real bugs described in
DECISIONS.md (PBKDF2 performance, `InputAction.performed` not firing) are genuinely fixed,
not papered over — I verified the fixes directly (see below), not just the narrative. I
found one real, if low-impact, hardcoding/security hygiene issue and a handful of smaller
items. Nothing here is a blocker; most are worth a one-line fix or an explicit acknowledgment
before Step 9 proceeds.

---

## Findings (most severe first)

### 1. Medium — Hardcoded 64-hex-char key literal in shipped code, undetected by `check_hardcoding.py`
**Where:** `Scripts/Session/LiveSessionController.cs:54`
```csharp
[SerializeField] private string _testKeyHex = "2d8f4a6c1e3b5907af2c4e6b8d0f2a4c6e8b0d2f4a6c8e0b2d4f6a8c0e2b4d6f";
```
This field, and the `LiveSessionController` class that uses it to open a real
SQLCipher-encrypted database (`EncryptedConnection.Open(_dbPath, _testKeyHex, isWriter:
true)`), is **not** gated behind `#if UNITY_INCLUDE_TESTS` — only the small block of
`Debug*` accessor members at the bottom of the file is. That means the class itself, and
this literal key, compile into a real Release player build if the `Step08LiveSession` scene
or this script ships (it is explicitly documented as a disposable Step-8 dev/debug
controller, not final UI, but nothing currently prevents it from being included in a later
build unless someone remembers to delete it).

Two separate problems:
- **It is a hardcoded key value in source**, which is exactly the category of thing
  SPEC §0.3 and CLAUDE.md ("never log or write... keys... in plaintext anywhere") are
  trying to prevent, even though in this specific case it only ever unlocks a throwaway
  per-run DB that is deleted in `OnDestroy()`, never real patient data.
- **`tools/check_hardcoding.py` does not catch it.** Its numeric-literal regex
  (`NUMERIC_LITERAL_RE`) only matches digit runs bounded by non-word characters; every digit
  in a 64-character hex string is adjacent to a letter (`\w`), so no digit run is ever
  isolated and the whole literal is invisible to the scanner. The hex-color regex only
  matches 6-hex-digit strings prefixed with `#`. So a hardcoded secret-shaped string literal
  of arbitrary length currently has no way to be flagged by the checker at all. This is a
  real gap in the tool, not just in this one file — the same blind spot would hide a real
  accidentally-committed key in any future file.

**Confidence:** High (read the code and the regex directly; confirmed the literal produces
no checker output).
**Recommendation:** Gate the whole `LiveSessionController` class behind
`#if UNITY_INCLUDE_TESTS` (or move it entirely into the test assembly, since nothing about it
is reusable production code), and add a check to `check_hardcoding.py` for long hex-looking
string literals (e.g. `"[0-9a-fA-F]{32,}"`) as a new finding category, independent of the
numeric-literal regex.

### 2. Low — `LiveSessionController` bypasses config-driven analysis paths
**Where:** `Scripts/Session/LiveSessionController.cs:481-487`
```csharp
string pythonExe = Path.Combine(repoRoot, "analysis", ".venv", "Scripts", "python.exe");
string analyzeScript = Path.Combine(repoRoot, "analysis", "analyze.py");
```
SPEC §2.4/§3.1 says Python executable and script paths come from
`analysis.python_path`/`analysis.script_path` in the config (and the config is loaded by
this very method). This dev controller ignores those config values and hardcodes a venv
path instead. Low severity because this is explicitly a disposable Step-8 scene, not shipped
UI, and the real `SessionAnalysisService`/`AnalysisProcessLauncher` plumbing it calls into is
correctly config-path-agnostic (takes the paths as parameters). But if this controller or
its pattern is ever copied forward, the config-driven path would silently stop being
honored. Worth a one-line note or fix before this file is deleted/replaced.
**Confidence:** High.

### 3. Low — `#if UNITY_INCLUDE_TESTS` release-exclusion is asserted, not yet proven by an actual Release build
The debug-only members of `LiveSessionController` and the `DebugIsApplicationFocusedOverride`
field are correctly gated per Unity's documented behavior (`UNITY_INCLUDE_TESTS` is only
defined for the Editor and for Development builds with "Include Test Assemblies" checked,
never for a non-development Release build). I found no test or build log in the repo that
empirically confirms this for *this* project's actual Player Settings — it currently rests
entirely on the code comment's claim and general Unity documentation. CLAUDE.md's own rule
("never claim something works without running it") suggests this should be verified with a
real Release (non-development) standalone build at least once, ideally before Step 18's
release checklist, rather than assumed.
**Confidence:** Medium (the underlying Unity behavior is correctly described; what's missing
is this project's own empirical proof of it).

### 4. Informational — Login attempts against a locked-out account are not buffered/counted
**Where:** `Scripts/Security/KeystoreService.cs`, `TryLogin`
```csharp
if (IsLockedOut(account, nowUtcMs, keystore.LastSeenUtcMs))
{
    return new LoginResult { Success = false, GenericErrorMessage = GenericLoginError };
}
```
A login attempt while an account is already locked out returns immediately without calling
`BufferFailure` or doing the equivalent dummy PBKDF2 work. SPEC §17.5 doesn't explicitly
require buffering attempts made *during* an existing lockout (its examples are about the
5-strikes-then-lock sequence), so this is very plausibly intended and not a violation — but
it does mean repeated password guesses against a locked account are not reflected in the
audit trail at the next unlock, and the lack of a dummy-PBKDF2 burn here means locked vs.
not-locked accounts can in principle be timing-distinguished (an attacker already needs to
know the username is locked for this to be observable, so the practical risk is low given
the stated threat model, which excludes an attacker who can already time the login screen
with precision). Worth a DECISIONS.md note either confirming this is intentional or closing
the gap; not severe enough to block Step 9.
**Confidence:** Medium (plausible by design, not clearly a bug, but undocumented).

### 5. Informational — `SessionAnalysisService` failure messages echo raw Python stderr into on-screen text
**Where:** `Scripts/Analysis/SessionAnalysisService.cs:43`, surfaced in
`LiveSessionController.ShowResults`. On a failed analysis run, the clinician-facing (here:
diagnostic) text includes `result.Stderr` verbatim. By design, `analyze.py` only ever writes
non-identifying diagnostics to stderr (confirmed by reading `analyze.py`: every stderr
message is a fixed-shape error string with session id / exit reason, never patient codes or
report contents), so this is not currently a leak. But nothing enforces that invariant going
forward (no test asserts stderr content is free of specific forbidden patterns), and this
is exactly the kind of path where a future change to `analyze.py` could introduce a
plaintext leak without being caught by the existing "byte search for patient code" security
test, which as currently scoped checks on-disk files, not what gets displayed on screen.
**Confidence:** Low-medium. Not a current violation; a latent risk worth a guard test later.

---

## What I checked and found correct (stated explicitly, per instructions, so nothing is assumed)

**Security / crypto — no weakening found.**
- `CryptoCvAe1.cs`: implements CV-AE1 exactly as SPEC §17.3 describes (AES-256-CBC +
  PKCS7, HMAC-SHA256 tag over header‖IV‖ciphertext, constant-time tag comparison via
  `CryptographicOperations.FixedTimeEquals`, one generic exception/message on any failure,
  header parsing validates magic/version/salt-length/iteration-acceptance/size caps/structure
  in the order SPEC's table requires, before any key derivation). Key zeroing
  (`CryptographicOperations.ZeroMemory`) is present in the wrap/unwrap convenience methods'
  `finally` blocks.
- `Pbkdf2Native.cs`: the PBKDF2 fix is real and correctly scoped. It calls
  `BCryptDeriveKeyPBKDF2` via P/Invoke with the **same** `SecurityConstants.Pbkdf2Iterations`
  (600,000) — the iteration count was not silently lowered to fix the speed problem, which is
  exactly what CLAUDE.md/SPEC forbid. `Pbkdf2PerformanceTests.cs` is a genuine regression
  guard (asserts `< 2000 ms`, not just "didn't throw"), and the surrounding comments/
  DECISIONS.md correctly tie this back to independent OpenSSL-vector verification in
  `CryptoCvAe1Tests.cs` rather than only self-consistency between the old and new code paths.
- `DpapiProtector.cs`: real `crypt32.dll` P/Invoke (`CryptProtectData`/`CryptUnprotectData`),
  current-user scope (no explicit entropy, matching "current user" DPAPI, SPEC §17.3), zeroes
  and frees unmanaged buffers in `finally`.
- `EncryptedConnection.cs`: the Unity-side SQLite3MC pragma order
  (`cipher` → `legacy` → `legacy_page_size` → `key` → verifying `SELECT count(*)` →
  `foreign_keys` → `secure_delete` → `journal_mode=WAL` for the writer only) matches
  DECISIONS.md's documented, tested adaptation exactly, and the key is passed as
  `PRAGMA key = "x'<hex>'"` (raw key), never a connection-string password. `Pooling = false`
  is set, with a correct, tested rationale (avoids a handle surviving `Dispose()` that would
  later block backup/restore file moves).
- `analysis/cv_analysis/db.py`: Python's connection order matches SPEC exactly
  (`PRAGMA key` first → `cipher_compatibility=4` → verifying `SELECT` → `cipher_version`
  non-empty check → `foreign_keys` → `secure_delete` → `query_only=ON`). Read-only is
  correctly enforced via `query_only`.
- `AnalysisProcessLauncher.cs`: the key is written to Python's stdin from a `char[]`
  (never a `string`), the buffer is `Array.Clear`-ed in a `finally` immediately after, and it
  never appears in `ArgumentList`, environment variables, or on disk. `analyze.py` reads
  exactly one line from stdin and never writes report files to disk (confirmed: the only
  `open()` call in `analyze.py` is for `design_tokens.json`, read-only, for band colors).
  Exit codes 0/1/2/3/4/5 match SPEC §2.4 precisely.
- `AnalysisEnvelopeValidator.cs`: correctly rejects stdout with anything other than exactly
  one non-empty line (so "extra output" is rejected, not just missing fields), checks every
  mandatory report field, cross-checks `session_id` against the session actually being
  analyzed (preventing a stale/mismatched report from being silently accepted), and
  re-verifies both §16.2 invariants independently in C# rather than trusting Python's own
  internal check.
- `Authorization.cs`: the permission matrix is a byte-for-byte match of SPEC §17.5's table
  (clinician vs. admin-only action sets), including "cannot disable the last active admin."
- No `Debug.Log`/`Console.Write`/`print` calls exist anywhere under `Scripts/` (grepped the
  whole tree) — consistent with "never log... in plaintext," though note the project's own
  `CvLog` wrapper mentioned in SPEC §17.6 is correctly deferred (nothing currently logs at
  all, which is a stricter, safe starting point, not a shortfall).
- `.gitignore` excludes `*.db`, `*.db-wal`, `*.db-shm`, `keystore.dat`, `*.cvx`, `*.cvd`, and
  `[Bb]uild/`/`[Bb]uilds/` — confirmed no `Builds/` folder or leftover PBKDF2-benchmark
  bootstrap script/scene exists anywhere in the repo. The disposable benchmark build
  mentioned in the task background leaves no trace.

**`KeyboardResponseInput.cs` (the real, production implementation, not the dev controller)**
is correctly rewritten onto `InputSystem.onEvent`, exactly as DECISIONS.md describes: rising
edge only (so OS auto-repeat produces nothing), key-up ignored, only the configured
`_controlName` (built from config, never a literal `"space"` beyond an allow-literal binding
syntax), and an explicit `isApplicationFocused` gate that runs before any key check. This is
a faithful fix, not just a narrative.

**Test quality.** I read full test files, not just names, for the two claimed bug fixes:
- `Pbkdf2PerformanceTests.cs`: asserts both correctness (`dk.Length == 64`) and a real timing
  bound (`< 2000 ms`), with the actual measured value written to `TestContext` — a genuine
  regression guard, not a tautology.
- `KeyboardResponseInputTests.cs`: six focused tests with real Input System event injection
  (`InputSystem.QueueStateEvent` + `InputSystem.Update()`), each asserting a specific,
  falsifiable behavior (unfocused events never recorded, focused events are recorded, the
  reported timestamp equals the raw event's own `InputEventPtr.time` and not a separately
  read clock, key-up ignored, auto-repeat-as-still-down ignored, non-response keys ignored).
  These are not stub/mock tests — they exercise the real `UnityEngine.InputSystem` event
  pipeline.
- `LiveSessionControllerTests.cs`: a genuine end-to-end PlayMode test using real simulated
  key press/release pairs over real elapsed frames, asserting `DebugCountDetectedTrials() >
  0` — the comment explicitly notes this is the exact assertion that would have caught the
  original "every response silently dropped" bug (an assertion on trial *counters and DB
  content*, not merely "the test completed"). The focus-loss/resume test asserts
  `SessionEvent` counts and an invalidated trial, again checking real persisted state. This
  is real integration testing, not tests written to pass.
- I did not find any test in the sampled set that asserts only "no exception was thrown" or
  uses a mock in place of the real cryptographic/Input System APIs where a real one was
  available and affordable to use (the project's own stated zero-skipped-tests policy and the
  `-nographics` lesson in DECISIONS.md show real awareness of this failure mode).

**SPEC compliance / hardcoding, more broadly.** `tools/check_hardcoding.py` itself is
reasonably built (strips comments correctly including the quoted-string edge case,
value-compares numeric literals rather than text-comparing them, maintains an explicit
allow-list with printed exceptions for review) and 0.3's structural rules (generated enums,
`SecurityConstants.cs`/`UnitConstants.cs` exclusions) are followed as documented. Finding #1
above is the one gap I found in its coverage, not a design flaw in its existing checks.

**Visual match (Steps 7-8 only).** `docs/screenshots/step_07/gameplay_scene_proof.png` and
`docs/screenshots/step_08/live_gameplay.png` both show exactly what SPEC §13.6/§14.6 require
at this stage and nothing more: a plain dark `bg-deep-space`-toned background, one
accent-blue crosshair fixation target always on top, and (where applicable) a single warm
brown/grey target asteroid — no galaxy art, no cockpit geometry, no UI chrome, which is
correct since Lunar Frontier environment art is explicitly Step 9. `results_screen.png`
shows plain left-aligned white diagnostic text ("Session complete / Total trials: 8 /
Detected: 8 / ..."), explicitly documented as a Step-8-only diagnostic screen rather than the
real Results Dashboard (Step 12) — consistent with the step reports' own framing and not a
template-of-the-reference-image violation, since it is not meant to resemble the reference
yet. Nothing resembles a purple gradient, pill button, emoji, or placeholder-text violation
in either screenshot; there is also no content to check them against yet (no buttons, no
copy) so §14.6 is vacuously satisfied at this stage rather than actively verified — that
verification becomes meaningful starting Step 11 (child screens).

## Summary
No crypto weakening, no silently-lowered security parameter, no patient-data plaintext leak,
and no test-quality shortcut found. The one real, actionable issue is #1 (hardcoded key
literal invisible to the hardcoding checker) — low real-world risk given it only unlocks a
deleted throwaway DB, but worth fixing both the file (gate the whole class, not just its
debug accessors) and the checker (add a hex-literal detector) before this pattern is reused
in a later step. Items #2-#5 are minor/documentation-level and do not block proceeding to
Step 9.
