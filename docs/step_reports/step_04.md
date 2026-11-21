# Step 4 — Trial State Machine (classification/timing core)

Date: 2026-11-21

## What was built

**Timing primitives** (`Scripts/Core/Timing/`):
- `IClock` + `FakeClock` (SPEC §7.1: "Tests use a FakeClock advanced manually").
- `SessionTimeline`: `t_ms(x) = floor((x - mono0) * 1000)` and `epoch_ms = epoch0 + t_ms`,
  exactly per SPEC §7.1, with a test proving the floor/truncation rule (never rounds).

**Classification core** (`Scripts/Trials/`, `CogniVision.Assessment` assembly, pure C#):
- `TrialClassifier`: SPEC §7.3's window table (`exposure_only` valid/late/stray boundaries,
  `full_timeout_window`'s single valid window) and §8's classification rules
  (`IsDetected`, `IsValidTrial`). Pure function over already-computed integer-ms values —
  no clock reads of its own.
- `KeyEventFilter`: SPEC §7.4's phase-scoped debounce and the held-key rule. The held-key
  rule ("a held key never counts for a later trial") falls out by construction: the filter
  is only ever given genuine key-down edge transitions, so a key held continuously across
  a phase change produces no new event at all — no special-case code needed, demonstrated
  directly in `KeyEventFilterTests`.
- `HoldTracker`: SPEC §7.4's `key_held_long` rule — fires once, at the moment the
  (pause-time-excluded) hold reaches `long_hold_ms`, not at release.

**Input layer** (`Scripts/Input/`, now engine-aware — see `DECISIONS.md`):
- `IResponseInput` + `KeyboardResponseInput` (real, using the Input System's edge-triggered
  `performed` callback — the same mechanism Step 1's `InputTimingTests` proved doesn't
  double-fire on OS auto-repeat).
- `IClinicianControls` + `KeyboardClinicianControls` (separate path, per SPEC §7.5 — Esc
  never reaches the trial engine).
- `IHeadTracker` + `NoHeadTracker` (always null, camera fixed, per SPEC §2.3/§2.5).
- `RealtimeClock` (`IClock` wrapping `Time.realtimeSinceStartupAsDouble`).

## What was deferred, and why

A live, MonoBehaviour-driven trial loop that calls this logic every `Update()`, detects
focus loss/display changes, and writes real `Trial`/`SessionEvent` rows is **not** built yet.
SPEC's own build order puts "Scene proof" (step 7) and the "end-to-end vertical slice"
(step 8) after this step specifically because they need a running scene and a persistence
layer to wire into. Building that live loop now, with nothing real to connect it to, would
mean either untestable glue code or a throwaway stand-in that gets rewritten anyway. The
classification *math* — the part SPEC §23.2/§23.5's tables actually check — is complete and
tested now; wiring it into a live loop happens in steps 7-8 as the spec's own order implies.

## Exact test commands and results

```
"...\Unity.exe" ... -runTests -testPlatform EditMode ...
  → 105/105 passed, 0 failed (80 from Steps 0-3 + 4 SessionTimelineTests + 12
    TrialClassifierTests + 6 KeyEventFilterTests + 4 HoldTrackerTests)

"...\Unity.exe" ... -runTests -testPlatform PlayMode ...
  → 3/5 passed, 0 failed, 2 skipped (same pre-existing Unity package "unstable" skips)

analysis/.venv/Scripts/python.exe -m pytest -q   (run from analysis/)
  → 56/56 passed (unchanged from Step 3 — Step 4 is Unity-side only; SPEC §7/§8 are
    live-input/timing concerns with no Python counterpart)

python tools/generate.py --check   → no drift
python tools/check_hardcoding.py   → passed, 0 findings (2 documented allow-literal
  exceptions carried over, unchanged)
```

## Coverage against SPEC §23.2 / §23.5's required test tables

Directly covered by `TrialClassifierTests`: press during exposure, 100ms/200ms/201ms after
offset, no press, press at `on-1` and `on+T` (both treated as outside-window, which the
future live loop will route as stray presses to the surrounding phase), press at `on+1999`
when it falls in the late window, invalid-trial-with-valid-looking-press (detected always
false), `full_timeout_window` at 1.9s and near `on+T` (no late window). Covered by
`KeyEventFilterTests`: debounce within a phase, debounce never crossing phases, held key
across a phase boundary never registering, release-then-press-again being eligible, two
presses farther apart than debounce both being "eligible" at the filter layer (the
first-response-only rule is the future live loop's job, documented as such). Covered by
`HoldTrackerTests`: exactly-once firing at threshold, firing while still held (not at
release), paused duration excluded from the hold length, release resetting the timer.

**Not yet covered** (because they need the live loop deferred above): stray-press
`SessionEvent` logging itself, `clinician_pause`/`focus_lost`/`display_changed` trial
invalidation, resume-countdown behavior, and any row requiring an actual running session
(e.g. "Press while paused", "Resolution change during a trial"). These are §23.2/§23.5 rows
that inherently require the live state machine and will be tested when steps 7-8 build it.

## What I did NOT test

- Everything listed under "not yet covered" above.
- `KeyboardResponseInput`/`KeyboardClinicianControls` against a real running Input System
  device in a live scene (Step 1's `InputTimingTests` proved the underlying
  `QueueStateEvent`/`performed` mechanism works in this environment; these new classes
  reuse that same mechanism but have not themselves been exercised in a PlayMode test with
  simulated key presses — there is no scene to run them in yet).
- `IHeadTracker`'s contract beyond `NoHeadTracker` always returning null (trivial, no
  further behavior to test in this version).

## Manual checks

None for this step — all new logic is pure C#, verified by EditMode tests. Nothing renders
yet, so there's nothing to look at in the Editor.

Committing and continuing autonomously to Step 5.
