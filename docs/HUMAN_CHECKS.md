# CogniVision — Human checks

Things that only a person can verify — Claude Code cannot run these itself (they need real
human judgement, a second Windows account/machine, or a monitor to actually look at). Do
these in batches whenever convenient; nothing here blocks continued building.

Each item: what to open, what to do, what should happen.

## Visual / feel checks (can do any time after the relevant step)

### Step 9 (Lunar Frontier environment) — already available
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

## Checks that need a second Windows account or a second machine (SPEC §22.1/§23.3)

These will be written here in full, step-by-step, as soon as the features they test exist
(Step 15 for encryption/export/backup, Step 20 for the final clean-install check). Each will
include exact menu paths and exact pass/fail criteria so no engineering judgement is needed
from you — just following the steps. None exist yet as of this writing (Step 10 in
progress); this file will be updated in the same commit as the step that makes each check
possible.

## Timing / keyboard feel checks (need a real keyboard, not automatable)

Will be added once Step 10's confirmation retest is live — specifically: does the response
window feel fair at default timing, does the countdown before each session feel too slow/
fast, does a deliberate "stray press" (pressing when nothing is shown) get rejected the way
it should.

---
*This file is updated in the same commit as any step that adds a human-only check — see
`CLAUDE.md`'s PROJECT_GUIDE.md rule, applied the same way here.*
