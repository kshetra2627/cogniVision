# CogniVision — Progress

**If resuming a new session:** read `/CLAUDE.md`, `/docs/SPEC.md`, `/docs/DECISIONS.md`,
this file, and the latest `docs/step_reports/step_NN.md`, then continue from "Current step"
below. **CONTINUOUS MODE is active as of 2026-12-08 (user instruction, supersedes MANUAL
MODE): build every remaining step in order, without waiting for per-step approval.**

## HANDOFF NOTE (2026-12-24, final this session) — read this first in a new session

**Fixed HUMAN_CHECKS items 1 and 3, committed at `6040a5c`.** Item 1 (confirmation/control
phase showing 0% detected despite a normal 58% main-phase rate): root cause was SPEC §18.2
step 5's required transition screen ("A few more targets.") never being wired up --
`PatientFlowController.ShowConfirmationPhaseStart()`/`HideConfirmationPhaseStart()` existed
but nothing ever called them, so trials resumed with zero warning right after what looked
like the end of the session. Fixed in `SessionEngine.cs` (new `Phase.ConfirmationTransition`
+ two new events) and `ProductionSessionController.cs`, proven by a new real-production-flow
PlayMode test that responds to every confirmation/control target and asserts all are
detected. Found and fixed a real test-infrastructure gap along the way:
`IsApplicationFocusedOverride` was hardcoded null in production engine-config construction,
silently defeating the existing `DebugIsApplicationFocusedOverride` test hook for anything
downstream of the session engine (every simulated key press was discarded with zero error).
Item 3 (Report: Failed undiagnosable): `outcome.ErrorMessage` is now logged via `CvLog` so a
future analysis failure is readable from `app.log`. Full suite confirmed green after these
fixes: EditMode 409/409, PlayMode 61/61, pytest 131/131, hardcoding/generate clean.

**Item 2 (background uniformity during trials) was investigated thoroughly but NOT fixed or
committed this session** -- root cause found precisely (two real bugs in
`BackgroundDressing.BuildNebulaWash`'s position/size math), a fix was written and confirmed
against a new uniformity test, but it broke an unrelated pre-existing test
(`Step09VisualQualityRenderTests.TargetSilhouette_IsNotASquare_*`) in a way that resisted
every isolation attempt tried this session. Reverted rather than ship a trade of one failing
test for another. Full detail, including everything already ruled out, is in
`docs/DECISIONS.md`'s 2026-12-24 entry and `docs/NEXT_STEPS.md` section 0 -- read both before
attempting this again. Items 4 (detection map regressed to one disc), 5 (quality can say OK
when screening says repeat-the-test) and 6 (clinician layout compaction) from the same
priority message were not reached at all; each has its own section in `docs/NEXT_STEPS.md`
section 0.5 with file references and a concrete plan.

**`docs/screenshots/human/trial_brightness.png` (an earlier item 4, the real in-trial
brightness measurement) still never arrived.** If it appears in a future session, measure it
first (Moon, glow, background, target pixel values per SPEC §11.8) before doing anything else
with Moon/cockpit colors — see `docs/NEXT_STEPS.md` section 0 for the exact instruction.

**User's Claude plan is at or past its deadline — this is the final handoff.**
`docs/NEXT_STEPS.md` lists every unfinished item -- the four items above, the rest of the UI
redesign, Step 16, Step 18 (x3 galaxies), Step 17, rest of Step 20, the §22.1 release
checklist, the Part C second-computer checks, VR (Appendix C.1-C.3) -- each with SPEC
sections, files involved, how to test it, and known PROVISIONAL decisions for the mentor.
Read that file first in the next session, after this one and `docs/DECISIONS.md`. Never push;
the user pushes.

## HANDOFF NOTE (2026-12-21, later) — read this first in a new session

**Rebuilt successfully at commit `1a87bf8`** (`WindowsBuildScript: result=Succeeded
totalErrors=0 totalWarnings=0`), covering every Part A fix below (analysis path
resolution, engagement-floor screening rule, screening card always showing, stat-tile
contrast, fixation overlap, "MISSION COMPLETE" period, scenery color confusion). User
confirmed rebuilds are now allowed going forward (no longer gated behind "done testing").

**Item 4 (brightness) stays open on a specific, narrow plan:** once the user saves a real
in-trial screenshot to `docs/screenshots/human/trial_brightness.png`, measure actual pixel
values there (Moon, the blue glow near center, background, target) and report whether the
Moon/glow are dimmer than the target and whether the glow reduces target contrast near
fixation — fix only if that measurement shows a real problem. Do not guess at a rendering
fix without it.

**PART B item 1 (visual field map) done 2026-12-21, committed:** fixed pixelation (angular
antialiasing + higher-resolution baked texture), added region-code + percentage labels per
wedge, added a fixation cross in the center donut hole, and color swatches on the legend.
Full detail: `docs/step_reports/human_checks_part_b_detection_map_redesign_2026-12-21.md`.
Suites: 401/401 EditMode (3 new tests), 60/60 PlayMode, no drift, hardcoding clean.

**PART B item 2 (screening card/stat tiles) done 2026-12-21, committed:** found one more
surface with the same low-contrast bug (`SessionComparisonController`'s own session cards),
fixed it the same way, and grepped every remaining `bandColors.None` use to confirm no
other surface still has it as a text-card background.

**PART B item 3 (direction-bar labels) done 2026-12-21, committed:** added the
"Direction-wise performance" section heading (previously missing entirely) and a one-line
"Counts at right: missed / late" explainer, rather than spelling out every row (which would
not fit the existing narrow count column).

**PART B item 4 (per-trial log) done 2026-12-21, committed:** new "Per-trial log" section
on the Results Dashboard, reading directly from Trial rows (the report JSON never carried
per-trial data), shown regardless of whether analysis succeeded. Full detail:
`docs/step_reports/human_checks_part_b_per_trial_log_2026-12-21.md`. Suites: 402/402
EditMode (1 new test), 60/60 PlayMode, no drift, hardcoding clean.

**PART B item 5 (discarded-session gating) done 2026-12-21, committed:** "View results"
only shows for `session_status = "complete"`; running/incomplete/discarded sessions show a
real status sentence instead. Full detail: `docs/step_reports/
human_checks_part_b_discarded_session_gating_2026-12-21.md`. Suites: 406/406 EditMode
(3 new tests), 60/60 PlayMode, no drift, hardcoding clean.

**PART B item 6 (System Check tick) done 2026-12-22, committed:** found the exact cause --
`BuildCheckmarkIcon`'s middle vertex was the highest point, not the lowest, drawing a caret
instead of a checkmark (the two rows were already one-per-line). Full detail:
`docs/step_reports/human_checks_part_b_system_check_tick_2026-12-22.md`. Suites: 407/407
EditMode (1 new test measuring the rendered shape itself), 60/60 PlayMode, no drift,
hardcoding clean.

**PART B item 7 (continued UI redesign) started 2026-12-22, committed:** `BackgroundDressing`'s
two distant planets were near-grey despite the class's own doc comment claiming distinct
tints -- recolored to a blue ice-giant hue and a warm rust-orange hue; nebula wash is now
two overlapping color layers instead of one flat tint. Object count unchanged (SPEC 2.5
`scenery_complexity` governs count, not color). Moon/cockpit deliberately left untouched
until the item-4 brightness measurement lands (both sit inside SPEC's measured regions).
Full detail: `docs/step_reports/human_checks_part_b_background_dressing_2026-12-22.md`.
Suites: 408/408 EditMode (new saturation test), 60/60 PlayMode, luminance p99 0.090 (limit
0.200, real margin kept), no drift, hardcoding clean.

**PART B item 7 (continued, clinician cards/bars) done 2026-12-22, committed:**
`ClinicianScrollScreen.AddCard` (every stat tile, screening card, Session Comparison cards)
and `AddBarRow` (direction-wise performance bars) now use rounded corners + a glow rim,
matching the reference image's panel style more closely. Caught and fixed a real layout
bug before committing (the rim rendered as its own row instead of overlaying the card) --
found by actually looking at the regenerated screenshot. Full detail: `docs/step_reports/
human_checks_part_b_clinician_card_polish_2026-12-22.md`. Suites: 409/409 EditMode (new
layout-correctness test), 60/60 PlayMode, no drift, hardcoding clean.

**Next: PART B, in this explicit order (the user's Pro plan ends 2026-12-23 — finish each
item completely before starting the next, commit after each, so whatever is done is
complete even if time runs out):** ~~visual field map redesign~~ (done) → ~~screening
card/stat tiles~~ (done) → ~~direction-bar labels~~ (done) → ~~per-trial log~~ (done) →
~~discarded-session gating~~ (done) → ~~System Check tick~~ (done) → continued UI redesign
(in progress: background dressing done, clinician card/bar polish done, Moon/cockpit
pending item 4) → final 1920x1080 screenshot re-render + comparison.

## HANDOFF NOTE (2026-12-21) — read this first in a new session

**User tested build 06b8dc4 (the rebuild from the 2026-12-20 Part A fixes below) and
confirmed those fixes worked** ("the full flow ran, Mission Complete shows a real count,
Results open, and the counts add up correctly"), then reported a fresh, larger PART A/PART B
list focused on reliability, judgement and design rather than raw crashes. **Standing rule
unchanged: do not run `tools/run_build.sh` or touch `Builds/` until the user says they are
testing** -- currently mid-way through this round's fixes, not yet rebuilt.

**PART A fixes done 2026-12-21 (this session), committed, not yet rebuilt:**
1. **Analysis fails in the built Player** -- root cause: `ProductionSessionController`
   passed `analysis.python_path`/`script_path` straight through to `Process.Start` with no
   `WorkingDirectory`, so resolution silently depended on the Player process's own current
   directory, never guaranteed to be the exe's folder. Fixed with new
   `AnalysisPathResolver.ResolveAbsolutePath(Application.dataPath, ...)`; `AnalysisProcessLauncher.
   Run` also now catches a launch failure gracefully instead of throwing uncaught.
2. **Screening card now always shows, computed in C# when Python fails** --
   `LiveResultsFallback.BuildModel` computes a real screening card from live Trial rows with
   a "Detailed report unavailable" note (supersedes the 2026-12-19 decision that deliberately
   left this out). Fixed a related latent bug: the fallback was mixing confirmation/control
   trials into main-phase statistics (`phase` was missing from its own query).
3. **PROVISIONAL reliability rule**: near-zero overall detection rate or every control
   trial missed now forces REPEAT_TEST (SPEC 18.5 had no rule for this), in both
   `screening.py` and `ReportStatistics.ComputePerEyeScreening`, with new golden-fixture
   cases. New `screening.<platform>.min_engagement_rate` config threshold (PROVISIONAL
   default 0.05) -- **needs review by the project's faculty guides or an eye doctor before
   any real screening use.**
4. Stat tiles / screening cards had genuinely low-contrast white-on-light-grey text --
   fixed with a dark tile fill.
5. The environment's Fixation crosshair overlapped Mission Complete's text (and every other
   patient-menu screen) -- now hidden except during Countdown/gameplay
   (`PatientFlowController.StateChanged` event, no polling lag).
6. "MISSION COMPLETE." loses its full stop, per explicit instruction.

Full detail: `docs/step_reports/human_checks_part_a_analysis_reliability_fixation_2026-12-21.md`.
Suites: 393/393 EditMode, 60/60 PlayMode (new end-to-end production-path test with a real
`analyze.py` subprocess call), 131/131 pytest, no drift, hardcoding clean. Every fix
regression-proofed (temporarily disabled, confirmed the test failed, restored).

**Item 3 (scenery confusion) also done, 2026-12-21 (same session):** root cause was color,
not timing -- the existing `SceneryDirectorLiveTests` already proves scenery is never
visible during an active trial window. Lunar Frontier's "rocky"/"cratered" scenery colors
were within a few hundredths of the target's own fixed warm color (SPEC 5.2 "scenery is
cool/dark-toned" was violated); recolored every warm-toned category and added a
quantitative color-distance test so a comment can never again stand in for an actual
check. Full detail: `docs/step_reports/human_checks_part_a_scenery_color_confusion_2026-12-21.md`.

**Still outstanding from this round:** item 4 (brightness -- flagged open, not guessed at:
existing automated luminance checks all pass, and nothing found explains "the Moon is now
a bright white disc with a strong blue glow" in the built Player specifically -- needs a
fresh screenshot or a precise description of where the glow sits before a confident fix),
and PART B items 5-13 (visual field map redesign to match the reference image,
direction-bar "missed/late" labels, per-trial log on Results, discarded-session "View
results" gating, System Check tick-mark arrows, continued procedural UI redesign on both
patient and clinician screens, full 1920x1080 screenshot re-render + comparison). After
Part B: full suite + rebuild + commit (once the user says "done testing") + resume Step 16
+ a fresh estimate.

## HANDOFF NOTE (2026-12-20) — read this first in a new session

**User finished testing the pre-Part-B build and reported a fresh Part A list (rebuilds are
now authorized again).** Several items were already fixed in source from 2026-12-19 onward
but never proven in a real rebuild (every fix since `f1374ac` was source-only, per the
standing no-rebuild-while-testing rule) -- this round re-verified those and found two real
new bugs while investigating "only Mission Briefing appears" (the user's most concerning
report, since it implied the previous countdown fix might not actually have worked).

**PART A fixes, done 2026-12-20 (this session):**
1. Countdown still displayed "0" for a full second before hiding (SPEC 13.3 is exactly
   "3, 2, 1", never 0) -- fixed (`PatientFlowController.UpdateCountdown`).
2. **Root cause of "only Mission Briefing appears, Welcome/Instructions/Calibration
   skipped": `KeyboardResponseInput`'s `_wasDown` defaulted to `false` regardless of the
   response key's real physical state at construction time** -- if the clinician is still
   physically holding the key down from System Check's own confirmation at the exact moment
   `PatientFlowController`'s brand-new listener is constructed, the next input event reporting
   the key as still down reads as a fresh press, silently skipping a screen. Fixed by reading
   the key's real state at construction. New end-to-end
   `ProductionPatientFlowRealInteractionTests.cs` drives the real
   `ProductionSessionController.Build()` through every patient screen to a real trial
   completion -- closing the exact gap ("every screen must be reachable in the real app, with
   a test proving it") that let this ship unnoticed.
3. Secondary fix found en route: `has_seen_tutorial` was marked true the instant `Build()`
   returned, not when the patient actually finished Instructions -- fixed with a new
   `InstructionsCompleted` event.
4. Asteroid count ("You flew past 0 asteroids") was hardcoded 0 -- now counts real completed
   Scenery Director passes from the database.
5. Analysis env, live-counts fallback, clickable sessions, white-text fields -- all already
   fixed 2026-12-19, reconfirmed working, not re-touched.

Full detail: `docs/step_reports/human_checks_part_a_countdown_asteroids_patientflow_2026-12-20.md`.
Suites: 388/388 EditMode, 59/59 PlayMode (6 new), 128/128 pytest, no drift, hardcoding clean.
Committed as `1244a2b`. **Rebuilt successfully 2026-12-20 20:38 IST** (`tools/run_build.sh`:
0 errors, 0 warnings, `CogniVision.Session.dll`/`CogniVision.Input.dll` etc. all freshly
compiled with today's fixes) -- this is the first real rebuild since `f1374ac`; every commit
from `59d2108` through `1244a2b` is now actually in the shipped Player, not source-only.
**Next: PART B** (Patient flow screen-order test already covers item 6; item 7 full-stop +
flat START button; item 8 UI redesign continuation now explicitly allowed to use procedural
art fully, including richer planets/nebula/rocket, on patient AND clinician screens; item 9
re-render every screen incl. patient flow + comparison; update CLAUDE.md's art direction per
the user's own instruction), then full suite + rebuild + commit + resume Step 16 + a fresh
estimate.

## HANDOFF NOTE (2026-12-19) — read this first in a new session

**Demo is TODAY (19 December).** Latest round: user ran a full real right-eye assessment on
the built player and reported 4 more bugs (PART A, fixed, committed, NOT rebuilt -- see
below) plus a long PART B list (Settings redesign, Patient detail Reassign button, System
Check's tick rendering, Home's unfinished-session card, the rest of the UI redesign,
screenshot comparison) still outstanding. **Standing rule unchanged: do not run
`tools/run_build.sh` or touch `Builds/` while the user says they are testing** -- the
previous "fix first then rebuild immediately" instruction was explicitly superseded by a
more specific "do NOT touch Builds/ until I say done testing" in the same message; code
fixes are committed, the rebuild itself waits for the user's go-ahead.

**PART A fixes, done 2026-12-19 (this session), committed, not yet rebuilt:**
1. Countdown overlay ("GET READY 0") never hid itself and kept re-firing
   `GameplayShouldStart` every frame forever -- fixed with a guard + `HideAll()`
   (`PatientFlowController.UpdateCountdown`).
2. The reported "rock over GET READY" was the SAME bug's symptom (gameplay had already
   started underneath the stuck overlay) -- resolved by fix #1, no separate code path.
3. "Report failed", sessions unopenable -- fixed the real `analysis.python_path`/
   `script_path` config values (were `"python"`/one `..` short, now point at this repo's
   real `analysis/.venv`), added the SPEC-required C# live-counts fallback
   (`LiveResultsFallback.cs`) for whenever analysis genuinely can't run, and made every
   session's "View results" button exist regardless of `report_status`
   (`PatientDetailController`). **Does not retroactively fix an existing install's
   already-approved config** -- see `docs/DEMO_GUIDE.md`'s new analysis-setup section.
4. White-on-white text fields (stale `Color.white` fill from before the dark-theme
   redesign) -- fixed, plus a persistent label above every field.

Full detail: `docs/DECISIONS.md` 2026-12-19, `docs/step_reports/
human_checks_fix_countdown_report_fields_2026-12-19.md`. Full suite green: 379/379
EditMode, 53/53 PlayMode, 128/128 pytest, hardcoding clean, no drift. Two of the four fixes
have their own new regression test, both confirmed failing-before/passing-after.

**PART B progress, done 2026-12-19 (this session), committed, not yet rebuilt:**
- System Check's tick-mark rendering fixed -- `ProceduralUiTextures.BuildCheckmarkIcon()` draws
  a real two-stroke tick (SDF-based, no imported art); `SystemCheckController`'s checkmark
  `Image` now uses it instead of a plain filled square. `ClinicianScrollScreen.AddToggleRow`'s
  checkmark (Start Session's Left/Right, Assessment/Training radio pairs) now uses a filled-disc
  sprite instead, since those are radio choices, not checkboxes.
- Home's unfinished-session card now shows patient code and date (`SessionRepository`'s
  `RunningSessionRow` gained `StartedAt`), and "1 sessions" now correctly reads "1 session"
  (new `home.session_count_singular` string key, chosen when `SessionCount == 1`).
- Patient Detail's Reassign fields are now hidden behind a "Reassign session" button, mirroring
  Delete's existing two-step reveal pattern (new `_reassignRevealed` field, new
  `patient_detail.reassign_session_button`/`reassign_prompt`/`reassign_cancel_button` string
  keys).

Full detail: `docs/step_reports/human_checks_part_b_system_check_home_reassign_2026-12-19.md`.
Suites re-run after each fix: 379/379 EditMode, 53/53 PlayMode, hardcoding clean.

**Settings fully redesigned, done 2026-12-19 (this session), committed, not yet rebuilt:**
sectioned into Accounts/Backup & restore/Export/Organisation contact (admin)/About; Restore
wired to the existing Step 15 `BackupRestoreSettingsViewModel`; account creation gained a
confirm-password field and an admin-access checkbox; a new account list shows every account
with its own Disable button; Export's destination field is pre-filled and validated;
"Export (plaintext)" now uses the red danger-button style; a new Organisation contact
section lets an admin edit the clinician-contact fields shown on Privacy/Terms, writing back
to `app_settings.json` live (new `ClinicianContactSettingsService`). Full detail:
`docs/step_reports/human_checks_part_b_settings_redesign_2026-12-19.md`. Suites: 387/387
EditMode (6 new UI tests + 2 new service tests), 53/53 PlayMode, 128/128 pytest, no drift,
hardcoding clean.

**No "- -" placeholders, done 2026-12-19 (this session), committed, not yet rebuilt:**
found and fixed the literal cause (`PatientDetailController`'s null `QualityFlag` fallback
landing next to the row's own `" - "` separator) plus two more bare-dash fallbacks
(`SessionComparisonController`, `ClinicianAppController.ShowSessionQuality`) replaced with
real words/sentences. Full detail:
`docs/step_reports/human_checks_part_b_no_double_dash_placeholders_2026-12-19.md`. Suites:
388/388 EditMode (1 new regression test), 53/53 PlayMode, no drift, hardcoding clean.

**UI redesign screenshot batch + comparison, done 2026-12-19 (this session), committed, not
yet rebuilt:** new `UiRedesignScreenshotCapture.cs` (PlayMode) captures Home/Patient detail/
Settings/Start session at 1920x1080 into `docs/screenshots/ui_redesign/`, confirming this
session's fixes render correctly. Compared all clinician + patient-flow screens against
`docs/ui_reference/cognivision_reference.png`: **clinician screens and the Results Dashboard
already match their own correct art-direction target** (CLAUDE.md 14.2's "flat minimal
bento grid" vs the reference's illustrated look, which is the patient-screen target, not
the clinician one). **Patient-facing flow screens (Welcome/Instructions/Calibration/
Countdown) still show a real gap** -- plain dark cards vs. the reference's richer scene --
and closing it properly means building a richer *procedural* scene (CLAUDE.md 14.6 forbids
copying the reference's painted-illustration style directly), which is a sizeable follow-on
design task, not completed this session. Full detail:
`docs/step_reports/human_checks_part_b_ui_redesign_screenshots_2026-12-19.md`. Suites:
57/57 PlayMode (4 new screenshot captures), no drift, hardcoding clean.

**PART B status: items 5, 6, 7, 8 fully done; item 9 (patient-flow visual redesign) flagged
as a remaining, separate task; item 10 (screenshots + comparison) done for the screens this
session touched.** Next: full suite + rebuild + commit (once the user says "done testing")
+ resume Step 16 (restore its stash) + a fresh 20-December estimate.

## HANDOFF NOTE (2026-12-18, later)

**PRIORITY CHANGE (2026-12-18): user demos the app 19 December. Step 16 is STASHED**
(`git stash list` -> "Step 16 WIP: mission unlock service, PlayerProgress, reset-progress
service"), not committed to master, paused mid-build. Current priority order: HUMAN_CHECKS
bugs from each build → full UI redesign to match `docs/ui_reference/
cognivision_reference.png` → full suite green + rebuild + commit → resume Step 16 (restore
the stash). **Do not run `tools/run_build.sh` or touch `Builds/` while the user says they
are actively testing** -- wait for them to say they're done (same standing rule as before);
the user explicitly asked for an immediate rebuild for the blocking bug below, so that one
rebuild was an explicit exception, not a standing change to this rule.

**BLOCKING bug #3, fixed (2026-12-18, later same day):** the real built `.exe` (build
`f47eeb0`) showed only a blank navy screen after START SESSION -- no starfield, no Moon/
cockpit/fixation/targets, and never went full screen. Root cause, from Player.log's own
stack trace: both of this project's custom shaders (`CogniVision/SolidUnlit`,
`CogniVision/FixedUnlit`) are looked up everywhere only via `Shader.Find(string)`, so
Unity's build-time stripping removed both from every Windows build -- invisible to the
Editor (where `Shader.Find` always succeeds) and to every test until a real build was
actually driven through a session. Fixed: both added to Project Settings > Graphics >
Always Included Shaders, automatically, every build
(`AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders`, called from
`WindowsBuildScript.BuildWindows64`). New EditMode regression test,
`AlwaysIncludedShadersTests.cs`. Also fixed, found in the same Player.log: Start Session's
eye/mode `ToggleGroup`s were silently sharing one instance (`ToggleGroup` disallows more
than one per GameObject). Full detail: `docs/DECISIONS.md` 2026-12-18 (third entry),
`docs/step_reports/human_checks_fix_shader_stripping_2026-12-18.md`. Rebuilt immediately
per the user's explicit request; confirmed both shader GUIDs are in the shipped build's
`GraphicsSettings.asset`. Full suite green: 377/377 EditMode, 53/53 PlayMode, 128/128
pytest, hardcoding clean, no drift.

**UI redesign in progress (Parts 2-5 of the user's request), interrupted by the blocking
bug above, resumed after:** dark deep-space theme now applied to every clinician screen
(15 controllers swapped to `LoadPanelNavyColors`/`LoadTextPrimaryDarkColor`, new
`ProceduralUiTextures.BuildStarfieldBackground()` background + glowing-rim card via
`ClinicianScrollScreen`); Part 2 functional findings (System Check Back button, visibly-
disabled START with a reason, em-dash removal, Patient detail's separated "Danger zone"
Delete flow, Home's real three-column patient list) are done. **Still outstanding:**
patient-flow tagline/"How to play" drawn icons, a visual stat-tile row for the Results
Dashboard (the circular 8-segment visual-field map + legend Part 3 asked for was already
built in Step 13 and only needed the theme swap, not rebuilding), Part 4's off-screen
1920x1080 screenshots and step-report comparison, then Part 5's final full-suite
re-confirmation + rebuild + commit + resume Step 16. See `docs/DECISIONS.md`'s second
2026-12-18 entry for the full list and the SPEC §14.2 deviation this redesign represents
(flagged to the user, not yet independently re-confirmed by them).

**BLOCKING bug #2, fixed (2026-12-18):** System Check's click-through was completely
broken on build `c90e691` (blank white confirmation toggles, no tick, START SESSION did
nothing with no message) -- two causes: `SystemCheckController`'s own canvas never had a
`GraphicRaycaster` (so no click on that whole screen ever reached anything), and no `Toggle`
in the codebase ever assigned `Toggle.graphic` (so a click changed the value but never
showed a tick); `AddToggleRow`'s layout group also stretched the checkbox into a "long white
bar". Also found and fixed: `SystemCheckController`'s START gate used
`CanvasGroup.interactable`, which `CogniButton` (not a `Selectable`) never actually
respects -- START's click handler now re-checks the gate directly. Proactively fixed the
same missing-`GraphicRaycaster` bug on `SpatialPanel` (every patient-facing screen) too,
not yet reported. New test `SystemCheckRealInteractionTests.cs`, confirmed failing before
the fix (50/51) and passing after (51/51). Full detail: `docs/DECISIONS.md` 2026-12-18,
`docs/step_reports/human_checks_fix_system_check_2026-12-18.md`. **Still to do from the
user's same report, in order:** Part 2 (functional findings -- System Check Back/Cancel, a
visibly-disabled START with a reason, em dashes, Patient detail/Home layout), Part 3 (full
dark-theme UI redesign matching the reference image), Part 4 (off-screen 1920x1080
screenshots of every redesigned screen in `docs/screenshots/ui_redesign/`), then rebuild +
commit + resume Step 16.

## HANDOFF NOTE (2026-12-17)

**BLOCKING HUMAN_CHECKS bug, fixed (2026-12-17):** real built app's First-time setup screen
was completely unusable (no cursor, typing did nothing) -- root cause was that no `.unity`
scene in the whole project ever contained an `EventSystem`, so no click or keystroke was ever
routed anywhere. Fixed (`EventSystemSetup.EnsureExists()`), plus a window-mode PROVISIONAL
fix (app now launches windowed, not full screen) and clinician-screen visual fixes (flat
buttons, bordered fields, contained bento-width content) from the same bug report.
**Follow-up same day:** the live assessment/training session itself now switches to full
screen (targets are placed by visual angle across the whole screen, SPEC 5.1 -- a small
window could cut off outer targets), back to windowed when it ends; clinician screens stay
windowed throughout (`ProductionSessionController` + new `IWindowModeController`). Full
detail: `docs/DECISIONS.md` 2026-12-17 (two entries), `docs/step_reports/
human_checks_fix_eventsystem_2026-12-17.md`. Both fixes proven with a real regression test
each (confirmed failing before, passing after). The user finished testing the previous build
and gave the go-ahead to rebuild. Full suite green: 375/375 EditMode, 50/50 PlayMode,
128/128 pytest, hardcoding clean, no drift.

## HANDOFF NOTE (2026-12-16, ~19:55 IST) — read this first in a new session

**EXTENSION GRANTED — the 16 December 10 AM cut-off is superseded. New final deadline:
20 December (user instruction, 2026-12-16 evening).** Milestone B resumes. Full detail:
`docs/DECISIONS.md` 2026-12-16 "Extension to 20 December, new build order, autonomous mode".

**Fresh Windows build + full-suite run — DONE (2026-12-16, this handoff).** Ran the full
suite cold before touching anything: 371/371 EditMode, 47/47 PlayMode (without
`-nographics`), 128/128 pytest, hardcoding clean, no generator drift — all green, no bugs
found. Found and fixed one trivial, pre-existing build warning while rebuilding (not a
HUMAN_CHECKS bug report, a compiler warning caught in the build log): `PatientFlowController.
BuildText` used the obsolete `TMP_Text.enableWordWrapping` setter (`CS0618`); replaced with
the non-obsolete `textWrappingMode = TextWrappingModes.Normal`, same default behavior. Full
suite re-confirmed green after the fix, Windows Release build re-run clean:
`result=Succeeded totalErrors=0 totalWarnings=0`. See `docs/step_reports/
windows_build_refresh_2026-12-16.md`.

**New standing rules from this handoff (also recorded in DECISIONS.md):**
1. **Autonomous mode:** while the user is away, never stop to ask a question. Choose the
   safest option, record it in `DECISIONS.md` as PROVISIONAL, and continue. Stop only for
   something that would weaken security or delete data.
2. **Galaxy pipeline reuse (Step 18):** build the first new galaxy so its environment
   pipeline, validation and luminance-measurement tooling are reusable by galaxies 2 and 3;
   each galaxy still gets its own full §11.5/§11.6/§11.8 validation pass and its own commit
   before the next one starts — reuse of tooling, never reuse of an unvalidated result.
3. **New build order (supersedes the old Milestone B order):** HUMAN_CHECKS bug fixes (still
   standing top priority) + wire the Export/Backup buttons in Settings → Step 16 → one new
   galaxy (Step 18, galaxy 1) → rest of Step 20 + the full §22.1 checklist → galaxy 2 →
   galaxy 3 → Step 17. Same exit criteria every step, each fully finished before the next
   starts, nothing half-built; anything not reached by 20 December stays "Not started", no
   stub code.
4. **Daily status:** every morning, a status covering what's done, any PROVISIONAL decisions
   made overnight that need review, and whether 20 December is still realistic.

**What is left to do, in this new order:**
1. **Standing priority, still in force:** a bug the user reports from `docs/HUMAN_CHECKS.md`
   Part A (the real built app) is fixed first, with a reproducing test, before anything else.
   **One such bug landed and was fixed 2026-12-17** — see the handoff note above.
2. ~~Wire the Export/Backup buttons in Settings~~ **Done 2026-12-17** (Export wired; Backup
   was already wired).
3. Step 16 — mission progression (unlocks, galaxy selection).
4. Step 18, one galaxy (pick one of Crystal Expanse/Ember Nebula/Horizon Reach), building the
   reusable pipeline per rule 2 above.
5. Rest of Step 20 (remaining polish) + the full §22.1 release checklist.
6. Step 18, galaxy 2.
7. Step 18, galaxy 3.
8. Step 17 — rocket skins.

**Standing rules that remain in force for all future work (also in `CLAUDE.md`):**
- **Never** perform GUI/screen/mouse/keyboard automation on the user's machine (no
  SendKeys/SetForegroundWindow/ShowWindow/MoveWindow/screenshots, no launching or driving
  the app's own window). Verify only via log/file evidence and the automated suites; full
  interactive click-through is always the user's own task (`docs/HUMAN_CHECKS.md`).
- Work **only** inside `C:\Dev\CogniVision` — never read/list/search/copy/open anything
  outside it, except the Unity/Python installs and the app's own data folder (named to the
  user first). Note: the harness's own "Primary working directory" sometimes shows as the
  old OneDrive path at session start regardless — always use absolute `C:\Dev\CogniVision\...`
  paths and ignore that field.
- **Never run `git push`.** Commit locally as usual; the user pushes themselves (already
  pushed once, 2026-12-16, to `https://github.com/kshetra2627/cogniVision`). Git identity for
  this repo is `kshetra2627 <kshetragnat@gmail.com>`; commit attribution trailers
  (`Co-Authored-By`) are disabled in `.claude/settings.json`.
- Leftover test-run artifacts (e.g. `testdata/protected_config_loader/`, regenerated each
  PlayMode/EditMode run) are harmless clutter from this agent's own test runs — safe to
  `rm -rf` before committing; they are not tracked and not meant to be.
- Every step still needs, in the same commit: a `docs/step_reports/step_NN.md`, a
  `docs/DECISIONS.md` entry for anything SPEC doesn't settle, `docs/PROGRESS.md` and
  `docs/PROJECT_GUIDE.md` updates (progress table + "Completed steps" + anything else that
  changed), full suites green (0 failed, 0 skipped) before committing.

**DEADLINE, latest (2026-12-16 evening, supersedes every earlier deadline note below):
final deadline 20 December. The 16 December 10 AM cut-off was reached and Milestone B
briefly stopped after Step 19 (per the user's own ahead-of-time fallback instruction — see
DECISIONS.md 2026-12-16 "Cut-off decision") — the user then granted an extension to 20
December the same evening and set a new order (DECISIONS.md 2026-12-16 "Extension to 20
December, new build order, autonomous mode").** Schedule:
- **Milestone A** (Steps 12→13→15→14→13b→20-partial→Windows build+E2E+DEMO_GUIDE):
  **DONE 2026-12-14.**
- **Milestone B, part 1 (user-set order, 2026-12-15):** Step 11 → Step 19 — **DONE
  2026-12-15/16**, then the 16 December cut-off stopped work before Step 16 could start.
- **Milestone B, part 2 (new user-set order, 2026-12-16, extension to 20 December):**
  HUMAN_CHECKS bugs (still top priority) + wire Export/Backup buttons → Step 16 → one new
  galaxy (Step 18) → rest of Step 20 + full §22.1 checklist → galaxy 2 → galaxy 3 → Step 17.
  Each fully finished (same exit criteria) before the next starts, nothing half-built.
  Whatever is not reached by 20 December stays "Not started" here, with no stubs in the code.
- **PRIORITY RULE (still in force):** a bug reported from `docs/HUMAN_CHECKS.md` Part A (the
  real built app) supersedes everything else below it — fixed first, with a reproducing test.
- **AUTONOMOUS MODE (2026-12-16):** while the user is away, never stop to ask a question;
  choose the safest option, record it in `DECISIONS.md` as PROVISIONAL, and continue. Stop
  only for something that would weaken security or delete data. A daily morning status
  (done/PROVISIONAL items to review/20-December realism) is given regardless of whether the
  user is present to read it immediately.

**EXECUTION MODE: back to ONE line (single checkout), as of 2026-12-09.** The brief
3-line parallel-worktree experiment (2026-12-08/09) is over — the new deadline removes the
time pressure that motivated it. Do NOT resume Line 2 or Line 3 as background subagents.
- `C:\Dev\CogniVision-line3` (branch `line3-step20-13`) was merged into master and finished
  as Step 13 (2026-12-09, see "Current step" below); its worktree is now removed. The
  StringTable reconciliation it needed is done: kept Line 3's `CogniVision.Core.Strings.StringTable`
  (more capable, needed for the Step 20 language scanner), deleted this session's own
  duplicate + its tests (`DECISIONS.md` 2026-12-09, "Step 13 merge").
- `C:\Dev\CogniVision-line2` (branch `line2-step15-14`) was merged into master and Step 15
  finished on top of it (2026-12-10, see "Current step" below); its worktree is now removed.
  The same checkpoint also built and unit-tested every standalone Step 14 (training) piece,
  but did not wire any of it into a live session — that remains Step 14, next.
- The GPU/rendering mutex (`C:\CogniVisionGPULock`) is no longer needed with one line
  running — nothing currently holds or creates it (confirmed absent 2026-12-09); no cleanup
  action was required.
- **Demo-readiness rule (still in force):** at every merge to master, master must launch and
  run one full session end to end with whatever exists so far; `docs/DEMO_GUIDE.md` stays
  current with exactly what can honestly be shown right now.
- See `docs/DECISIONS.md` for the full history: the parallel-execution decision
  (2026-12-08), the first deadline correction and rate-limit pause (2026-12-09 09:33), and
  this second deadline change (2026-12-09, mid-morning).

## Status: CONTINUOUS MODE, single line, autonomous (final deadline 20 December; see the
DEADLINE note above for the full Milestone A/B/checklist schedule).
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
User-directed reorder: ship a complete, demo-ready product early rather than following SPEC
§22's plain numeric order. Nothing is dropped or lowered in quality — only the order
changes. Where a later step's feature is needed earlier (e.g. Galaxy Selection before
progression exists), it is built correctly for one galaxy so the later step extends it
without rewriting.

**Milestone A — complete, demo-ready product (target evening 2026-12-11; STOP for
HUMAN_CHECKS at the end, see DEADLINE note above):**
1. Step 10 — per-eye sessions, adult consent, confirmation retest, screening rules
2. Step 12 — patient-facing screens (one galaxy: Lunar Frontier only)
3. Step 13 — full analysis, Results Dashboard, Session Quality, screening result card
4. Step 15 — export, backup, restore, deletion, retention, account management
5. Step 14 — rehabilitation training sessions
6. Step 13b — clinician shell (Login/Home/Patient detail/Settings/Start-session/System
   Check gate/About) and a production (non-test-gated) session controller
7. Step 20 (partial) — privacy policy/terms screens, app icon, splash off, tutorial, §20
   language test, asset licences complete (rest of Step 20 deferred to Milestone B)
8. Windows standalone build (gitignored `Builds/`), full end-to-end session test, and
   `docs/DEMO_GUIDE.md`

**Milestone B, part 1 — user-set order (2026-12-15), each step fully finished before the
next, (old) final cut-off 16 December 10 AM:**
8. Step 11 — Scenery Director (background asteroids) — **DONE 2026-12-15**
9. Step 19 — session comparison (optional per SPEC) — **DONE 2026-12-16**
10. Step 16 — mission progression and unlocks — **cut-off reached before this could start,
    see DECISIONS.md 2026-12-16 "Cut-off decision"**

**Milestone B, part 2 — extension granted to 20 December, new user-set order (2026-12-16
evening, DECISIONS.md "Extension to 20 December, new build order, autonomous mode"):**
11. Fresh Windows build + full-suite run (the cut-off's own final item) — **DONE 2026-12-16**
12. HUMAN_CHECKS bug fixes (standing top priority, as they're reported) + wire the
    Export/Backup buttons in Settings
13. Step 16 — mission progression and unlocks
14. One galaxy from Step 18 (Crystal Expanse, Ember Nebula or Horizon Reach — pick one),
    building its environment/validation/luminance pipeline reusably for galaxies 2 and 3
15. Rest of Step 20 (remaining polish) + the full §22.1 release checklist
16. Step 18, galaxy 2 (reusing the pipeline from item 14, full §11.5/§11.6/§11.8 validation
    of its own)
17. Step 18, galaxy 3 (same)
18. Step 17 — rocket skins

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
**EXTENSION GRANTED, 2026-12-16 evening — new deadline 20 December.** The 16 December 10 AM
cut-off was reached and briefly stopped Milestone B after Step 19 (same evening the user
extended the deadline and set a new order — see DECISIONS.md "Extension to 20 December, new
build order, autonomous mode"). The cut-off's own final item — a fresh Windows build and a
final full-suite run — is **DONE 2026-12-16** (`docs/step_reports/
windows_build_refresh_2026-12-16.md`): 371/371 EditMode, 47/47 PlayMode, 128/128 pytest,
hardcoding clean, no drift, Windows build `result=Succeeded totalErrors=0 totalWarnings=0`.

**Next up, per the new order:** wire the Export/Backup buttons in Settings, then Step 16,
then Step 18 (one galaxy, building a reusable pipeline), then the rest of Step 20 + the full
§22.1 checklist, then galaxies 2 and 3, then Step 17. Autonomous mode is in force (see the
HANDOFF NOTE above) — no stopping to ask unless something would weaken security or delete
data; a daily morning status is given regardless.

**MILESTONE A COMPLETE (2026-12-14). MILESTONE B STARTED (2026-12-15), without waiting for
the mentor's extension answer, per explicit user instruction.** Order: Step 11 → Step 19 →
Step 16 → one galaxy from Step 18 → Step 17, each fully finished before the next starts.
**Standing priority rule:** a bug the user reports from `docs/HUMAN_CHECKS.md` Part A (the
real built app) is fixed first, with a reproducing test, before any further Milestone B work.
Final cut-off 16 December 10 AM; after that, only a final full-suite run, a fresh Windows
build, and DEMO_GUIDE.md/PROJECT_GUIDE.md updates.

**Step 19 — Session Comparison: DONE (2026-12-16, Milestone B 2/5, last item before the
cut-off).** Full detail `docs/step_reports/step_19.md`. Wired Session Quality (Step 13) into
the real app for the first time — it had a screen and an aggregator but nothing had ever
constructed it or queried the database for it, found while building this step's own entry
point. Added the real eligibility query (`SessionComparisonRepository`: same patient/eye/
platform/config, valid quality, assessment-only, most-recent-first) and a two-stage
Session Comparison screen reusing the Results Dashboard's own view-model and a newly
extracted shared `DetectionMapRenderer` — no new statistics computed anywhere in this step.
Caught and fixed a real `'focus_loss'` vs. schema `'focus_lost'` enum-string bug via its own
new test (a real SQLite CHECK-constraint failure, not a silent wrong answer). 371/371
EditMode, 47/47 PlayMode, 128/128 pytest, `check_hardcoding.py` clean, all 0 failed/0
skipped.

**Step 11 — Scenery Director: DONE (2026-12-15, Milestone B 1/5).** Full detail
`docs/step_reports/step_11.md`. The real scenery asteroid library (5 categories × 6
deterministic procedural models), a real `SceneryDirector` (PCG32 streams 2/3 from
`scene_seed`, object pooling, the three §5.3 scheduling rules, `GameplayEvent` logging),
and the two SPEC §3.3 scenery config cross-field validation rules. Found a real dependency
gap while wiring `GameplayEvent` logging: its `gameplay_session_id` foreign key needs a real
`GameplaySession` row, which nothing had ever created (that table's real meaning is Step
16 scope) — added a minimal `GameplaySessionRepository`, scoped strictly to what this step
needs (see DECISIONS.md 2026-12-15 for the full reasoning on not reaching ahead into Step
16's actual logic). Also gave the long-dormant `SceneSeed.Derive` (written early, never
called) its first real caller. A dedicated PlayMode test, run through a real live session
with a scenery-friendly fast-timing config, proves both that scenery never renders during an
active trial and that a real pass actually completes and logs an event — not a trivially-
green "never triggers" test. 359/359 EditMode, 46/46 PlayMode, 128/128 pytest, all 0 failed/0
skipped.

**Step 11 fix (2026-12-15, before Step 19 started):** user review caught two real gaps —
scenery was never actually scaled by `scenery_asteroids.max_brightness` (checked only at
config-validation level, never applied to the rendered color), and scenery was placed inside
the assessment field annulus instead of outside it (SPEC §2.3/§11.8). Both fixed; a new
real-rendering PlayMode brightness-comparison test and an EditMode spatial-placement test now
cover both rules. Full reasoning: `docs/DECISIONS.md` 2026-12-15 "Step 11 fix". 360/360
EditMode, 47/47 PlayMode, 128/128 pytest, all 0 failed/0 skipped.

**Windows standalone build + E2E: DONE (2026-12-14).** The project's first actual Player
build found two real bugs nothing in the test suites could catch: no scene anywhere
referenced `ClinicianAppController` (fixed: new `Main.unity` scene + `MainSceneSetup.cs`), and
three dev-preview scripts' `#if UNITY_INCLUDE_TESTS` guard closed the enclosing namespace's
brace before `#endif` instead of after, so a real release build stripped it away and failed
to compile (fixed; `ReleaseBuildCleanlinessTests.cs` gained a project-wide check for this
exact pattern). A new `WindowsBuildScript.cs` builds Release config to
`Builds\Windows\CogniVision.exe` (`result=Succeeded totalSize=107519286 totalErrors=0
totalWarnings=0`). Company Name changed to "CogniVision Team" (PROVISIONAL, from Unity's
default "DefaultCompany") and every telemetry/analytics/crash-reporting channel turned off
(`TelemetryDisabledTests.cs` enforces this every run) so the app is fully offline — full list
in `DECISIONS.md` 2026-12-14. **A permanent rule (CLAUDE.md, 2026-12-14) now forbids Claude
Code from launching the app's GUI or controlling the screen at all** — a brief smoke-launch
during this testing visibly took over the user's real, in-use screen (surfacing their own
lock/power screen), which the user caught and flagged immediately. Verification from here on
is log/file evidence and the automated suites only; the full interactive click-through moved
entirely into `docs/HUMAN_CHECKS.md` Part A, plus a new Part C for the §22.1 second-account/
second-laptop checks (clean install, backup, restore across accounts/machines, force-quit-
during-restore crash recovery). 338/338 EditMode, 45/45 PlayMode, 128/128 pytest, all 0
failed/0 skipped. Full step report: `docs/step_reports/windows_build_e2e.md`.

**Partial Step 20: DONE (2026-12-14).** Privacy notice / terms of use screens (reusing
Line 3's already-merged legal text and `LegalNoticeContent`, reachable from Login and
Settings → About), a procedurally generated app icon (reusing the fixation-target motif and
exact `design_tokens.json` colors, applied via a one-off Editor tool), splash screen off,
the tutorial Instructions screen now actually reachable in a real session (see the Step 13b
follow-up entry below — it previously could never run at all), the §20 language test
re-confirmed clean, and `asset_licenses.md` updated. 336/336 EditMode, 45/45 PlayMode,
128/128 pytest, all 0 failed/0 skipped. Full step report:
`docs/step_reports/step_20_partial.md`.

**SCHEDULE RISK (2026-12-14, flagged immediately per the rule above):** today is
2026-12-14. Milestone A's own target was evening 2026-12-11 (3 days ago) and Milestone A is
still not closed out (partial Step 20 + Windows build/E2E/DEMO_GUIDE remain). The original
Milestone B target (evening 2026-12-14) is today, with none of Milestone B started. Two days
remain before the final 2026-12-16 deadline. The session gap (paused 2026-12-10, resumed
2026-12-14) also surfaced a real bug while finishing Step 13b's own verification: the
production session controller was skipping the entire patient-facing flow and the Esc pause
overlay (see `DECISIONS.md` 2026-12-14) -- now fixed, but it shows Step 13b was not as fully
closed-out as its own report claimed. Proceeding with partial Step 20 now per the user's
explicit "continue to build" instruction; Milestone B's full scope (Steps 16/11/18x3/17/19 +
rest of 20 + the full §22.1 checklist) cannot realistically fit in the 2 days remaining after
Milestone A closes, and will need either a deadline extension or an explicit scope cut once
Milestone A is done -- flagging now rather than waiting until Milestone A finishes.

**MILESTONE B HOUR ESTIMATES (2026-12-14, for the mentor conversation about an extension).**
Rough continuous-build-session hours (this agent working steadily, including its own full
test suites and step reports each time) — not wall-clock calendar time, and not a promise;
based on how long comparable steps actually took earlier in this project (e.g. Step 9's one
galaxy, Step 13b's full clinician shell):

| Item | Estimate | Notes |
|---|---|---|
| Step 11 — Scenery Director | 3-5 hours | Small/medium: background asteroids + a timing-window-exclusion test. |
| Step 19 — Session Comparison *(optional)* | 4-6 hours | Moderate: a new side-by-side screen reusing existing report view-models. |
| Step 16 — Mission progression (unlocks, galaxy selection) | 6-9 hours | Moderate-large: a new `PlayerProgress` system, unlock rules, a real galaxy-selection screen. |
| Step 18 — one additional galaxy (pick one of Crystal Expanse/Ember Nebula/Horizon Reach) | 8-12 hours | Large: a full new visual environment to the same bar as Lunar Frontier (cockpit, background, targets, brightness-consistency check, screenshots). Step 9 (the first galaxy) took a comparable multi-session effort. |
| Step 17 — Rocket skins | 3-5 hours | Small: a cosmetic skin-swap system on top of groundwork the above steps complete. |
| **No-extension plan total (above 5 items)** | **~24-37 hours** | The order the user set if no extension: 11 → 19 → 16 → one galaxy (18) → 17, each fully finished before the next starts. |
| *If extension granted:* remaining 2 galaxies (Step 18) | ~8-12 hours each | Same bar as the first galaxy above. |
| *If extension granted:* rest of Step 20 + full §22.1 checklist | 6-10 hours | Manual pass over every screen/resolution/scaling factor is real human time, not just agent time — see `docs/HUMAN_CHECKS.md`. |

**§22.1 checks needing a second Windows account or a second laptop** — exact, step-by-step
instructions for the user are in `docs/HUMAN_CHECKS.md` Part C: C1 (clean install on a second
Windows account on this same machine — the cheaper option, no second physical laptop needed),
C2 (the same, on an actual second laptop, if one is available), and C3 (force-quitting the
app mid-restore to prove the crash-recovery protocol lands in exactly one of two clean
states, never a mixture).

**Updated Milestone A estimate (2026-12-10, after Step 13b):** on pace for the evening
2026-12-11 target. Step 13b was the largest remaining unknown (full clinician shell plus a
production session controller, inserted ahead of schedule at the user's direction); with it
done, only partial Step 20 (privacy/terms screens, app icon, splash, tutorial, §20 language
test, asset licences) and the Windows build + end-to-end test + DEMO_GUIDE remain before the
Milestone A stop.

**Step 13b: DONE (2026-12-10).** Clinician shell (First-run, Login, Home, Patient detail,
Start session, System Check gate, Results/reports, Settings, About, Logout, inactivity
auto-lock) and a production (non-test-gated) session controller sharing its trial-engine
core with the test-only `LiveSessionController` through a new `SessionEngine` class. Plus
three required security fixes: exception messages no longer embed patient codes/session-
id pairs/usernames/passwords/keys anywhere in `Scripts/`; `CvLog` now enforces SPEC §17.6's
message-catalog/parameter-allowlist rule at compile time instead of trusting callers, with
`tools/check_hardcoding.py` failing on any `Debug.Log*` call outside it; `idle_lock_minutes`
given schema bounds. Found and fixed, while building the required
"release build contains no `_fast.json` config" test, that the fast-timing test configs
actually shipped in StreamingAssets (packaged into every build regardless of `#if` guards)
— relocated them to a genuinely Player-build-excluded test-data folder. 336/336 EditMode,
45/45 PlayMode (run without `-nographics`), 128/128 pytest, all 0 failed/0 skipped. Full
step report: `docs/step_reports/step_13b.md`; full reasoning for every PROVISIONAL point and
security fix: `docs/DECISIONS.md` 2026-12-10 "Step 13b".

**Step 14: DONE (2026-12-10).** Line 2's merged checkpoint already built and unit-tested
every standalone SPEC §19 piece (region weighting, per-region levels, trial generator,
training report builder, the `analyze.py` training-mode guard) but left three things
explicitly undone. Finished all three: the real `training` config key (all four
`assessment_laptop*.json` files + schema, exactly the already-documented PROVISIONAL
defaults); `TrainingWeightingSource.FindRegionInputs`, the real "most recent eligible
assessment session" DB query `TrainingWeighting.ComputeWeights` was always designed to need;
and live wiring into `LiveSessionController` (the only "live" session driver that exists —
still test-gated, no production controller exists yet) via a new `DebugModeOverride` field.
Training trials are drawn one at a time, right before each starts (never pre-generated),
since each draw must see the region's current level after this session's own prior
outcomes — a real architectural difference from the assessment path's pre-built stimulus
list. At session end, a new `TrainingSessionReportService` builds and stores the training
report directly, never shelling out to `analyze.py`. 2 new PlayMode tests prove this live,
with real simulated key presses: a training session completes, schedules no confirmation
phase, stores a report with no `screening` block, and — real end-to-end proof, not just unit
coverage — detecting every trial levels up at least one repeated region. 308/308 EditMode,
44/44 PlayMode (run without `-nographics`), 128/128 pytest, all 0 failed/0 skipped. Full step
report: `docs/step_reports/step_14.md`.

**Known gap, same as Steps 12/13/15:** still no production session controller and no
clinician UI to choose `mode = training` before System Check — this wiring proves the logic
works end to end, not that training is reachable from a running app.

**Step 15: DONE (2026-12-10).** Line 2's merged checkpoint already
provided a complete, real, heavily-tested (37 tests, genuine temp files/DB) data-management
backend: `ExportService`, `BackupService`, `RestoreService` (+ the full crash-safe
marker-based restore protocol, SPEC §17.7), `DeletionService`, `RetentionService`,
`AccountManagementService`. Checked it against SPEC §17.7 directly rather than assuming the
merge was complete because it had no conflicts, and finished four real gaps:
`analysis/tools/decrypt_export.py` (named by SPEC, did not exist at all); the visit-level
screening field in exports (explicitly deferred by the merged code's own comment, pending
this session's own Step 13 `ComputeVisitScreening` landing — wired in via a new
`CogniVision.Session`-layer `ExportVisitScreeningAugmenter`, since `CogniVision.Data` cannot
reference `CogniVision.Analysis` without a circular reference); `export.disclaimer` wired to
the real string table; and the three export/deletion/backup-restore "howto" docs, still
Step-0 title stubs, filled in for real. 303/303 EditMode, 42/42 PlayMode (run without
`-nographics`), 128/128 pytest, all 0 failed/0 skipped. Full step report:
`docs/step_reports/step_15.md`. Line 2's worktree (`C:\Dev\CogniVision-line2`) removed now
that its work is fully merged.

**Known gap flagged, not yet scheduled:** neither Step 13's dashboard nor Step 15's data
services are reachable from a running clinician UI — there is still no Login/Home/Settings
shell, and it is not currently assigned to any step in `PROJECT_GUIDE.md`'s breakdown. See
`docs/DECISIONS.md` for both steps' entries.

**Step 13: DONE (2026-12-09).** Line 3's merged checkpoint already provided the real
analysis plumbing (`ReportStatistics.ComputeVisitScreening`, the three Dashboard
view-models) but, by its own doc comments, none of the actual Unity UI existed yet. Built
`ResultsDashboardController`, `SessionQualityController`, `TrainingReportController` (+ a new
`MissionSummaryViewModel`/Mission Summary card), sharing a new `ClinicianScrollScreen`
scaffold (ScrollRect + VerticalLayoutGroup + ContentSizeFitter, since the Results Dashboard
has an unbounded number of rows). **PROVISIONAL scope note:** SPEC §13.4's full screen table
also includes Login/Home/Patient detail/Settings — the rest of the clinician desktop shell,
which does not exist on this branch and is not assigned to any step in `PROJECT_GUIDE.md`'s
breakdown; built these three screens standalone and screenshot-testable (same precedent as
Step 12's preview scene), not wired into a navigation flow that does not exist yet. **Two
real bugs found via screenshots, not inferred from passing tests** (full story in
`DECISIONS.md` 2026-12-09): a `Mask` component silently clipped all UI to nothing because the
screenshot test's RenderTexture has no usable stencil buffer (switched to `RectMask2D`,
which has no such dependency); the detection map (8-wedge radial chart) rendered many times
its intended size because the parent layout group's `childForceExpandWidth` overrode its
fixed size (fixed with a nested layout group). Deliberately not built, tracked not silently
skipped: Export/Retry buttons fire real events but do nothing yet (export is Step 15 scope);
Session Comparison (marked optional in SPEC). 229/229 EditMode, 42/42 PlayMode (run without
`-nographics`), all 0 failed/0 skipped. Full step report: `docs/step_reports/step_13.md`.
Line 3's worktree (`C:\Dev\CogniVision-line3`) removed now that its work is fully merged.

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
- Step 12: patient-facing screens for one galaxy. `SpatialPanel`/`CogniButton`/
  `WcagContrast`/`ProceduralUiTextures` (world-space glass panels, SPEC §14.2), `StringTable`
  (first runtime reader of `strings/en.json`), `PatientFlowController` (all ten patient
  screens), `SystemCheckController` (clinician System Check gate, §12). Two real bugs found
  via screenshots, not inferred from passing tests (full story in `DECISIONS.md`
  2026-12-09): screens leaking across tests (GameObjects never parented, so a test's
  teardown never destroyed them, bleeding into later screenshots); wrong `Transform.Find`
  paths throwing `NullReferenceException`. Deliberately deferred, tracked in DECISIONS.md:
  `SpatialPanel`'s background blur, icon-free text-only Instructions, the production
  (non-test-gated) live-session hand-off, a minor button-overflow layout gap. 207/207
  EditMode, 39/39 PlayMode (run without `-nographics`, since it renders), 95/95 pytest, all
  0 failed/0 skipped. Full step report: `docs/step_reports/step_12.md`.

## Next
**Building now, CONTINUOUS MODE, no stop.** Partial Step 20 (release-critical polish:
privacy/terms screens, app icon, splash off, tutorial, language test, licences), then Windows
standalone build + one full end-to-end test + `docs/DEMO_GUIDE.md` — the final Milestone A
item. See "Build order (reordered 2026-12-08)" above. At the end of Milestone A: STOP and
give the user the `docs/HUMAN_CHECKS.md` list, per the user's own instruction, before
Milestone B starts.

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
