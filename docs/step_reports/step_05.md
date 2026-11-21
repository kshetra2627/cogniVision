# Step 5 — Security Core

Date: 2026-11-21

## What was built

**`Scripts/Security/` (all pure C#, no engine references):**
- `DpapiProtector`: real P/Invoke wrapper around Windows `crypt32.dll`
  (`CryptProtectData`/`CryptUnprotectData`, current-user scope, zeroes and frees its
  unmanaged buffers). **Tested with an actual Windows API round-trip, not mocked.**
- `RecoveryKey`: generation (cryptographic RNG → 30 chars from Crockford's Base32 → 6
  groups of 5, hyphenated) and the exact SPEC §17.3 normalization rule (uppercase, strip
  spaces/hyphens, require exactly 30 valid characters).
- `KeystoreModel` (`KeystoreData`, `AccountEntry`, `RecoveryEntry`, `BufferedFailure`) +
  JSON (de)serialization via the `JsonValue` tree from Step 2 (which gained a `Serialize()`
  method this step, since it only had a parser before).
- `KeystoreService`: first-run setup (generates MK, wraps it with the admin's password via
  CV-AE1, generates and separately wraps a recovery key), login (unwraps the MK, checks
  lockout, burns equivalent PBKDF2 work for unknown usernames so timing doesn't leak which
  usernames exist), lockout with doubling (`300s → 600s → 1200s → ... → capped at 3600s`)
  and clock-rollback protection (`max(now, last_seen_utc_ms)`), recovery-key use.
- `Authorization`: the SPEC §17.5 permission-matrix table, exactly as stated, plus "cannot
  disable the last active admin."
- `IdleLockTracker`: locks clinician screens after `idle_lock_minutes`, never during a
  running child session.
- Two small additions to existing files: `CryptoCvAe1.WrapMkWithPassword`/
  `UnwrapMkWithPassword` (convenience wrappers reusing Step 1's CV-AE1 engine) and
  `JsonValue.Serialize()` (Step 2's JSON parser gained a matching serializer).

## What was deferred, and why

SPEC §22 Step 5 says "minimal UI" for first-run setup/login — no UI screens exist yet (that
comes with the later clinician-screen steps). Audit-logging every allowed/refused action
needs the `AuditEvent` database table, which doesn't exist until Step 6 builds the
persistence layer; the buffered-pre-unlock-failures mechanism is modeled and capped now
(`MaxBufferedLoginFailures`, `dropped_count`) but has nothing to flush into yet. Account
creation/disable *screens*, password-change *screens*, and the DPAPI re-protection step of
backup/restore are also out of scope here — those are Steps 6 and 13.

## Exact test commands and results

```
"...\Unity.exe" ... -runTests -testPlatform EditMode ...
  → 122/122 passed, 0 failed (105 from Steps 0-4 + 17 SecurityTests, including a real
    Windows crypt32.dll DPAPI round-trip)

"...\Unity.exe" ... -runTests -testPlatform PlayMode ...
  → 3/5 passed, 0 failed, 2 skipped (same pre-existing Unity package "unstable" skips)

analysis/.venv/Scripts/python.exe -m pytest -q   (run from analysis/)
  → 56/56 passed (unchanged — Step 5 is Unity-side only; no Python counterpart needed yet)

python tools/generate.py --check   → no drift
python tools/check_hardcoding.py   → passed, 0 findings (3 documented allow-literal
  exceptions: hex radix 16 in FromHex, and the 2 JSON \uXXXX cases carried over)
```

## A real checker bug found and fixed

`check_hardcoding.py` didn't strip trailing `//`/`#` comments before scanning a code line
for literals, so a comment like `// SPEC 17.3` on the same line as real code got its "17.3"
flagged, and the existing `// allow-literal: ...` comments on Step 2's JSON-escape lines got
double-counted. Fixed by stripping everything after an unquoted comment marker before
running the literal regexes, while still checking the *original* line for the
`allow-literal:` marker (since that marker is usually itself inside the stripped comment).
Full detail in `DECISIONS.md`.

## What I did NOT test

- Account creation/disable, password-change flows (no UI, no `Authorization`-enforced
  screens to exercise them against yet — the enforcement logic itself is tested directly).
- `AuditEvent` writes for any security action (table doesn't exist until Step 6).
- The DPAPI *failure* mode SPEC §23.3 wants ("keystore.dat cannot be decrypted by another
  Windows user") — would need a second Windows user account to actually test; documented as
  a manual check below rather than skipped silently.
- Backup/restore's DPAPI re-protection-for-a-different-account step (Step 13 territory —
  the "portable keystore" concept from SPEC §17.7 doesn't exist yet).
- Buffered-failure flushing to `AuditEvent` (nothing to flush into yet, per above).
- PBKDF2 timing precisely (SPEC §23.5 wants "rejection returns in under 50ms" for bad
  iteration counts — that's CV-AE1's job, already covered in Step 1; this step's dummy-work
  PBKDF2 call for unknown usernames was not benchmarked against the real-account path's
  timing to confirm they're genuinely indistinguishable, just implemented to do equivalent
  work).

## Manual checks

- **DPAPI cross-user isolation** (SPEC §23.3: "`keystore.dat` cannot be decrypted by
  another Windows user"): create a second Windows user account on this machine, copy a
  DPAPI-protected blob produced by `DpapiProtector.Protect` under your account, and confirm
  `CryptUnprotectData` fails under the other account. Not done here — needs a second real
  Windows account, which I don't have authorization to create unilaterally.

Committing and continuing autonomously to Step 6.
