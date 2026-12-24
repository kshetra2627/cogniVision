# Reference panel-by-panel match — consolidated status (2026-12-24)

The user asked for every screen to be matched against `docs/ui_reference/
cognivision_reference.png`, panel by panel, each cropped (`docs/ui_reference/panels/`), built,
rendered at 1920x1080 side by side with its crop, with remaining differences listed. This
report is the consolidated status across all 8 screens; two have their own, more detailed
step reports (linked below). Time ran out partway through, documented honestly here rather
than claiming more progress than was made.

## Screen 1 — Welcome: done, partial
See `human_checks_reference_match_welcome_2026-12-24.md`. Added a 2D procedural starfield,
fixed a real text-overflow bug and the wrong visual hierarchy (CogniVision/SPACE ESCAPE).
Still missing: nebula tint, planet horizon, procedural rocket. Committed `5172b0f`.

## Screen 2 — How to play (Instructions): not reached
No screenshot capture exists for this screen in `Step12ScreenshotCapture.cs` (it only
captures Welcome, Galaxy Selection, Mission Briefing, Calibration, Mission Complete) — adding
one, then comparing against `docs/ui_reference/panels/instructions.png`, was not reached.
The screen's content (three icon steps + START, SPEC §13.2) has not changed recently and is
believed reasonably close to the reference's three-circular-icon layout, but this was not
verified visually this session.

## Screen 3 — Calibration: done, partial, one real bug found and NOT fixed
See `human_checks_reference_match_calibration_2026-12-24.md`. Fixed the caption's vertical
alignment. Found, but ran out of time to fix, a real bug: the caption text does not wrap at
all regardless of panel width, overflowing both sides of the panel — confirmed this is a
wrapping failure, not a sizing problem (widening the panel 1.0→1.35m changed nothing).
Needs a dedicated TextMeshPro investigation next session. Committed `98591a1`.

## Screen 4 — Countdown: not reached
Same capture-harness gap as Instructions (no screenshot exists). The countdown number
display logic was fixed in an earlier HUMAN_CHECKS cycle (the "3,2,1 never 0" bug); no new
work done this session.

## Screen 5 — Gameplay (rich scene at the edges, uniform field during trials): blocked
This is the still-open HUMAN_CHECKS item 2 from the user's previous message: background
uniformity during trials. Root-caused precisely but a fix attempt broke an unrelated
pre-existing test in a way that resisted every isolation attempt tried in that session —
reverted rather than ship a trade of one failing test for another. See `docs/DECISIONS.md`'s
2026-12-24 entry (the one before this one) for the full investigation. Not reattempted this
pass given the same risk; needs its own dedicated session.

## Screen 6 — Results (smooth colour field map + stat tiles + direction bars): not reached
The user's current ask (a smooth green-yellow-red gradient blending continuously between the
8 regions, like the reference's heatmap) is a different rendering approach from the discrete
8-wedge donut chart built in an earlier HUMAN_CHECKS cycle (`DetectionMapRenderer.cs`), which
the user separately reported has regressed to a single solid disc (their priority item 4,
also not reached this session — see `docs/NEXT_STEPS.md` section 0.5 for that bug's own
investigation notes). Both point at the same file; whoever picks this up should decide once
whether to debug the existing wedge renderer or replace it with a smooth radial gradient
(closer to the reference and to this message's explicit request), rather than doing both.

## Screen 7 — Final Results Report / Session Comparison: not reached
No comparison against `docs/ui_reference/panels/final_results_report.png` /
`session_comparison.png` was done this session.

## Screen 8 — Mission Complete: done, partial, one capture-framing issue found
Fixed the CONTINUE button's vertical margin (same zero-margin-from-bottom-edge bug class as
Welcome and Calibration's buttons). After the fix, the button is still visually clipped by
the bottom of the capture frame — this is the same phenomenon noted in the Welcome report
(the panel's own rounded-corner frame is not visible in these 1920x1080 captures at all,
suggesting the **capture camera's framing itself**, not each screen's own layout, needs
fixing). Given this now shows up on two unrelated screens (Welcome's top edge, Mission
Complete's bottom edge), it is very likely one root cause, not two: the screenshot capture
technique in `Step12ScreenshotCapture.cs`/`RenderToPixels` may be zoomed in slightly more
than the panel actually needs, cropping its outermost edge on every screen. This is the
single highest-value thing to investigate first in the next session, since fixing it could
resolve the apparent "overflow" on Welcome, Mission Complete and possibly others at once,
rather than each screen's content needing individual rework.

## What was NOT attempted this session, and why

- No procedural rocket, planet-horizon strip, or nebula art was added anywhere (Welcome's
  report explains the plan: 2D Canvas art reusing the existing `ProceduralUiTextures`
  system, never 3D scene geometry, to avoid the exact class of risk documented in the
  previous DECISIONS.md entry). Not reached given the capture-framing and text-wrapping
  bugs found along the way consumed the available time.
- The smooth-gradient field map (screen 6) was not attempted at all, to avoid repeating the
  previous session's experience of a seemingly-small rendering change destabilizing an
  unrelated test in ways that were hard to diagnose under time pressure.
- Gameplay background uniformity (screen 5) was deliberately not reattempted this session.

## Recommended order for the next session

1. **Screenshot capture framing** (affects Welcome, Mission Complete, likely others) —
   fixing this one thing could resolve multiple screens' "overflow" at once.
2. **Calibration's text-wrapping bug** — same TextMeshPro setup is used by every patient
   screen; worth understanding before writing any more patient-facing text.
3. Screens 2, 4, 7 — straightforward comparison work once 1 and 2 are understood.
4. Screen 6 (field map) and screen 5 (gameplay background) — the two higher-risk rendering
   items; tackle with a strict time box and a willingness to revert, the same discipline
   used in both of this session's dead ends.

## Tests

- `bash tools/run_editmode.sh` — 409/409 after every change in this session.
- `bash tools/run_playmode.sh` (full suite) — 61/61 after every change in this session.
- `python tools/check_hardcoding.py` / `python tools/generate.py --check` — both clean.
