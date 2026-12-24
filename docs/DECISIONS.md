# CogniVision — Decisions Log

Every choice SPEC.md does not settle, recorded here with date, section, decision and reason.

## 2026-12-21 (later still, yet again, more) — Discarded-session gating, Part B item 5

HUMAN_CHECKS: "'View results' must not appear on discarded or incomplete sessions; show
their status instead." The 2026-12-19 fix for "sessions whose report failed had no way to
open anything" made the button appear unconditionally (`report_status`-independent), which
went too far the other way: a `running`/`incomplete`/`discarded` session (SPEC
`schema_enums.json`'s `session_status` enum) has no meaningful trial data to show at all --
`discarded` is explicitly "kept, not deleted" (`CrashRecoveryService.Discard`'s own doc
comment) but is not a session anyone should be viewing results for. The button now only
renders for `session_status = "complete"`; every other status shows a real status sentence
instead ("Session in progress. No results yet.", "Marked incomplete. No results to show.",
"Discarded. No results to show.").

## 2026-12-21 (later still, yet again) — Per-trial log, Part B item 4

HUMAN_CHECKS: "Add a per-session trial log to the results (each trial: direction, seen or
not seen, reaction time, phase), so a clinician can check how the result was reached."

`SessionReport.report_json` never carried a per-trial list at all (only aggregated region/
detection-map/confirmation stats, SPEC 16.2) -- this reads straight from `Trial` rows via a
new `TrialRepository.ListForTrialLog` (ordered by `trial_id`), the same "read live, not from
the report" pattern `LiveResultsFallback` already established, so the log shows regardless
of whether Python analysis succeeded. Populated by `ClinicianAppController` (which has the
real DB connection) after building the view-model, not by `ResultsDashboardViewModel.Build`
itself (a pure, engine-agnostic function with no DB access of its own) -- the model's new
`TrialLog` field stays null until the caller sets it, matching the existing `VisitCard`
pattern. Rendered as plain composed rows (`ResultsDashboardController.AddTrialLog`), the
same convention the confirmation table already uses, rather than a new table widget -- a
session can have up to ~75 trials (main + confirmation + control), which an already-
scrollable screen handles fine as a list.

## 2026-12-21 (later still, again) — Direction-bar count labels, Part B item 3

HUMAN_CHECKS: "Direction bars: explain '5/0', '4/1' (e.g. 'missed / late') or replace them
with clear text." Kept the compact per-bar count (SPEC 13.4's own wording: "a small
'missed / late' count" -- spelling it out per-row, e.g. "5 missed, 1 late", does not fit
the bar row's existing narrow count column without wrapping or widening every row) and
instead added a section heading ("Direction-wise performance", SPEC 13.4's own name for
this section, previously missing entirely) plus a one-line explainer directly under it
("Counts at right: missed / late") so the convention is stated once, clearly, rather than
guessed at on every row.

## 2026-12-22 (later still) — Clinician card/bar polish (Part B item 7, continued)

HUMAN_CHECKS 2026-12-20's reference-image instruction, continued for clinician screens:
`ClinicianScrollScreen.AddCard` (every stat tile, the screening card, Session Comparison's
cards) was a plain flat rectangle with square corners; `AddBarRow`'s direction-wise
performance bars were plain rectangular fills. Both now use the same rounded-rect
procedural texture already used elsewhere in this theme, and `AddCard` gained a thin
accent-colored glow rim, matching the reference image's own glowing-panel stat tiles more
closely.

**Caught before commit:** the rim child, added as a sibling of the card's existing
`VerticalLayoutGroup`-managed content, rendered as its own thin row stacked ABOVE the real
content instead of overlaying the whole card -- `VerticalLayoutGroup` overwrites every
managed child's anchors/position each layout pass unless that child opts out via
`LayoutElement.ignoreLayout = true`. Found by actually looking at the regenerated
screenshot before committing (not just trusting the compile), fixed, and now covered by
`ClinicianScrollScreenCardTests` so the exact same mistake can't silently ship again if
this is ever refactored.

## 2026-12-22 (later) — Richer procedural background dressing (Part B item 7, start)

HUMAN_CHECKS: "richer space scene with coloured planets, nebula and glow (cockpit is flat
grey, Moon a grey blob, planets grey dots)." Confirmed `scenery_complexity: "low"`
(SPEC 2.5/22) governs how many background objects/events a galaxy gets and how often, never
their color or saturation -- so this stays exactly as sparse as before (one nebula wash,
two planets), only actually colored now. `BackgroundDressing`'s two planets were
`(0.55, 0.58, 0.68)` and `(0.6, 0.5, 0.45)` -- both nearly neutral grey despite the class's
own doc comment claiming distinct tints -- now a blue ice-giant hue and a warm rust-orange
hue. The nebula wash is now two overlapping color layers (the existing accent-blue plus a
new teal layer) instead of one flat tint, reading as actual color variation. Both colors
deliberately avoid purple (CLAUDE.md "no purple gradients").

Brightness constants (`NebulaBrightness`, `PlanetBrightness`) were raised modestly (this
whole class sits outside SPEC 11.8's measured assessment-field band, confirmed by its own
doc comment, so this is a free design choice) and then dialed back from an initial pass
once `docs/luminance_report.md`'s p99 margin was checked -- still comfortably PASS (0.090
vs. the 0.200 limit) with real headroom kept deliberately, not maximized, given the
unrelated brightness complaint (item 4) already under separate investigation for this
exact scene. New `BackgroundDressingTests` measures real HSV saturation on both planets
(not just eyeballing a screenshot) so this can't silently fade back to grey.

**Moon and cockpit (the other two "grey" complaints in this item) are deliberately left
untouched in this pass**, since both are inside SPEC's measured regions (11.5 destination
body, 11.6 cockpit) -- recoloring either safely needs the item-4 brightness measurement
(already in progress, user supplying a real in-trial screenshot) to confirm headroom first,
not a second blind change into the same area this session is already being careful about.

## 2026-12-22 — System Check tick renders as a caret, not a checkmark (Part B item 6)

HUMAN_CHECKS: "System Check: the two boxes show '^' arrows. Use a proper tick, one
checkbox per line." The two confirmation rows (seated, eye-patched) were already laid out
one per line (`AddInteractiveCheckRow`'s own `ref y` row-stacking), so the only real defect
was the checkmark shape itself: `ProceduralUiTextures.BuildCheckmarkIcon`'s middle vertex
was the HIGHEST of its three points, not the lowest -- `Texture2D.SetPixel`'s own
y=0-at-bottom convention (matched by how this baked texture is displayed, with no separate
flip) meant the two strokes rose then fell, a caret ("^"), instead of falling then rising,
a checkmark ("✓"). Fixed by correcting the vertex coordinates; new
`CheckmarkIconTests.MiddleVertex_IsTheLowestPoint_NotTheHighest` measures the rendered
texture's own peak-alpha row per column (not just the input vertex values) so this can
never silently flip again.

## 2026-12-21 (later still, again) — Screening card/stat tile contrast, Part B item 2

HUMAN_CHECKS "re-check every surface" for the stat-tile contrast fix already applied to
the Results Dashboard: `SessionComparisonController`'s own "This session"/"Prior session"
cards had the exact same bug (`band-none`, a light lavender-grey, as a card fill with white
text on top) and were missed in the earlier pass. Fixed the same way (a dark translucent
tile fill). Grepped every remaining `bandColors.None` use in the codebase afterward to
confirm no other surface still has it as a text-card background (the other two uses are
legitimate: the detection map's own "no data" wedge color, and the legend swatch for "No
data" -- both are supposed to render that color, not hide text behind it).

## 2026-12-21 (later still) — Detection map redesign (Part B item 1)

HUMAN_CHECKS: "Visual field map: pixelated, no direction labels, no percentages, a black
hole in the centre. Redraw it as a clean, high-resolution circular map like the reference:
8 labelled sectors (UL, U, UR, R, BR, B, BL, L), each with its detection %, colour plus
text, the fixation cross in the centre, and a legend with colour swatches."

- **Pixelation**: `ProceduralUiTextures.BuildDonutWedgeFill`/`BuildDonutWedgeOuterRing` left
  the angular wedge edges hard (an explicit, deliberate choice at the time, per the old doc
  comment -- "the caller already leaves a small gap... which reads as the wedge boundary
  without extra antialiasing"). At the detection map's real on-screen size (340px) against
  a 64px baked texture, this read as visibly jagged. Both now anti-alias the angular edge
  too (the same smoothstep technique already used for the radial edge), and both now bake
  at a new `HighResTextureSize` (256px, used only by these two, since this is the one
  procedural widget shown large enough to need it -- every other procedural texture in the
  file stays at the shared 64px).
- **Labels and percentages**: each wedge now gets its own region-code label just outside the
  wheel and its own detection-percentage label inside it, both placed by a simple
  clockwise-from-top polar-to-Cartesian formula matching `RegionCenterAngleDeg`'s existing
  convention exactly (so a label always sits on its own wedge's centerline, no separate
  angle bookkeeping needed).
- **"Black hole in the centre"**: the donut hole never held anything. Now holds the same
  procedural crosshair icon Instructions already draws (`ProceduralUiTextures.
  BuildCrosshairIcon`), reused rather than invented, reading as the deliberate "fixation
  cross in the centre" the user asked for instead of an unexplained gap.
- **Legend color swatches**: `ResultsDashboardController.AddLegendRow` was composed plain
  text ("Higher detection / Mixed detection / Lower detection / No data") with no actual
  color shown -- a reader had no way to connect a band name to its wedge color without
  already knowing the convention. Rebuilt as four entries, each a small rounded color
  swatch plus its label.
- Both call sites (`ResultsDashboardController`, `SessionComparisonController`'s "two mini
  detection maps") updated for the new `Draw(...)` signature (adds `textPrimary`/
  `textSecondary` params for the new labels).

## 2026-12-21 (later) — Scenery/target color confusion root-caused; brightness item flagged open

HUMAN_CHECKS: "Session Quality showed 49 stray presses, 23 of them at scenery asteroids,
and I sometimes saw two rocks at once."

**Root cause found: color, not timing.** `SceneryDirectorLiveTests.
SceneryNeverAppearsDuringAnActiveTrial_AndAtLeastOnePassActuallyCompletes` already proves,
live, through the real trial loop, that scenery is never visible during an active trial
window (SPEC 5.3 rule 1) -- this test already existed and already passes, so "two rocks at
once" is not a timing/overlap bug. The real cause: Lunar Frontier's own scenery categories
are `["rocky", "cratered"]` (`galaxy_catalog.json`), and `SceneryAsteroidMeshLibrary`'s
"rocky" base color was `(0.52, 0.46, 0.40)` -- within a few hundredths of
`TargetAsteroidPlaceholder.BaseColor`'s `(0.55, 0.47, 0.38)` "warm grey-brown" (SPEC 14.1).
SPEC 5.2 explicitly requires "scenery is cool/dark-toned for that galaxy" as one of several
target/scenery distinctions that do not rely on brightness alone -- this file's own doc
comment already claimed that distinctness, but nothing had ever actually measured it.
Recolored every warm-toned scenery category ("rocky" -> cool slate-blue-grey, "cratered"
-> cooler dark slate, "volcanic" -> dark saturated near-black red, satisfying "dark-toned"
while keeping a volcanic character for a future galaxy) and added a quantitative test
(`SceneryAsteroidMeshLibraryTests.EveryCategory_BaseColorIsClearlyDistinctFromTargetColor`)
that measures real RGB distance from the target's own fixed color, so a comment can never
again stand in for an actual check.

**Item 4 (brightness) is flagged, not yet resolved.** "During trials the Moon is now a
bright white disc with a strong blue glow, and rocks look bright beige." Existing automated
checks (`LunarFrontierEnvironmentTests.DestinationBody_MeasuredPeakLuminance_
DoesNotExceedMaxBrightness`, `SceneryBrightnessTests.SceneryAtItsConfiguredMaxBrightness_
IsRenderedDimmerThanTheDimmestTarget`, and the existing `docs/luminance_report.md`
background check) all measure within SPEC 11.5/11.8 limits and pass. Notably, the Moon
luminance test's own comment already documents that the cockpit dashboard's own
accent-blue "softly glowing" panel (SPEC 14.1) is brighter than the Moon -- by design,
since the cockpit sits outside the measured assessment field and destination-body region --
which is a plausible source of a perceived "glow" near the Moon, but nothing found so far
explains a genuinely brighter-than-measured Moon or "beige" (warm-toned, not grey) rocks in
the built Player specifically. No blind rendering/color-space change was made without being
able to verify it visually -- that risks trading a real, reported bug for an unverifiable,
possibly wrong one. Needs either a fresh screenshot from a real rebuild, or the user's own
description of exactly where on screen the glow sits relative to the Moon, before a
targeted fix can be made with confidence.

## 2026-12-21 — Analysis path resolution, engagement-floor screening rule, fixation overlap

HUMAN_CHECKS report on build 06b8dc4: "every session says Report: Failed in the built app";
"a person who never responds can't be told apart from total field loss"; "the fixation
circle overlaps the text (past 67)"; "MISSION COMPLETE." should have no full stop; stat
tiles unreadable.

**1. Analysis fails in the built Player: root cause was an unresolved relative working
directory, not the venv itself.** `ProductionSessionController` passed
`analysis.python_path`/`script_path` (documented, DEMO_GUIDE.md, as relative to
`Builds/Windows/`) straight through to `Process.Start` with no `WorkingDirectory` set --
resolution silently depended on whatever directory the Player process happened to have as
its own current directory, never guaranteed to be the exe's own folder for every way a
clinician might launch it. The test-only `LiveSessionController` already built absolute
paths from `repoRoot`, which is exactly why every automated test and manual Editor check
"worked" while the shipped build did not. Fixed with new `AnalysisPathResolver.
ResolveAbsolutePath(Application.dataPath, relativeConfigPath)` -- `Application.dataPath` is
the one thing Unity always sets correctly regardless of launch method, and the same "go up
two, then the config's own relative path" arithmetic resolves correctly in both the Editor
(`.../Assets`) and a real build (`.../CogniVision_Data`), since both sit exactly two
directory levels below their respective repo/app root. `AnalysisProcessLauncher.Run` also
now catches any launch failure (a bad path used to throw straight out of `Process.Start`,
uncaught -- `SessionEngine.Complete()` has no try/catch around the call -- so
`report_status` never even reached "failed" gracefully) and sets an explicit
`WorkingDirectory` as further defense in depth. New `ProductionPatientFlowRealInteractionTests.
cs` test deliberately points `Environment.CurrentDirectory` somewhere unrelated before
driving a real `ProductionSessionController.Build()` through a full session completion,
proving analysis succeeds independent of process cwd -- "a test that runs the real analysis
launcher the way the build does."

**2. PROVISIONAL screening rule: near-zero engagement and all-control-trials-missed force
REPEAT_TEST.** SPEC 18.5 has no rule for this -- a patient who presses nothing at all
reaches quality_flag = "ok" (no invalid trials, no stray presses) and a genuine 0% overall
detection rate, which previously fell straight into rule 2(c)'s `overall_rate_min` check and
came back FURTHER_TESTS_RECOMMENDED -- a clinically-loaded result indistinguishable from
true profound field loss. Decision: `compute_per_eye_screening`/`ComputePerEyeScreening`
gain two new rule-1 (REPEAT_TEST, highest priority) checks: overall detection rate at or
below a new `screening.<platform>.min_engagement_rate` (PROVISIONAL default 0.05, same
config-driven pattern as every other threshold, schema updated, optional/backward-compatible
for older config_snapshots) and every control trial missed (control trials are drawn from
unflagged regions specifically so an attentive patient should detect them easily -- SPEC
18.2 rule 2). **These defaults need review by the project's faculty guides or an eye doctor
before any real screening use, same as every other screening.* threshold (SPEC 18.5's own
existing caveat).** New golden-fixture cases (`testdata/screening_fixture_01.json`): zero
responses, all control trials missed, and a normal session with control trials all detected
(proving the new rule does not false-positive), consumed identically by
`test_screening.py` and `ConfirmationAndScreeningStatisticsTests.cs`.

**3. The screening card now shows even when Python analysis fails (supersedes the
2026-12-19 decision that deliberately left it out).** Explicit user instruction: "the
screening result card must ALWAYS show on a completed assessment, computed in C# if Python
fails, with a note 'Detailed report unavailable'." `LiveResultsFallback.BuildModel` now
also calls `ReportStatistics.ComputeConfirmationResults`/`ComputePerEyeScreening` over live
Trial rows (same config-driven thresholds), filling `ScreeningCard.Note` with a fixed
disclosure sentence the dashboard renders in the band-lower color. While wiring this,
found and fixed a real latent bug this fallback already had: `TrialRepository.
ListForLiveStats` never selected `phase`, so the fallback fed confirmation/control trials
into `ComputeReportCore` together with main-phase trials -- SPEC 18.4 requires main-phase
statistics to use main-phase trials only. Also fixed: stat tiles and screening cards used
`band-none` (a light lavender-grey meant for "no data" map wedges) as a card fill with white
text on top -- genuinely low contrast, not just a stylistic mismatch. Both now use a dark
translucent tile fill consistent with every other faint card background in this theme.

**4. The environment's Fixation crosshair now hides for every patient-menu screen, shown
only during Countdown/gameplay.** It was built once and never hidden at all, so it sat
visible (and, at the screen's exact center, overlapping) through Welcome, Instructions,
Mission Complete, etc. SPEC 13.4's own split -- "Gameplay | ... central fixation always
visible" vs. every patient-menu screen being its own spatial-style UI -- means the fixation
crosshair is a gameplay-only element; Calibration already shows its own separate
`FixationTarget` instance for its own purpose. `PatientFlowController` gained a
`StateChanged` event, fired synchronously inside `ShowOnly` (not polled from `Update()`,
which would lag one frame behind); `ProductionSessionController` shows the environment's
Fixation only while `CurrentState == Countdown` (which, by construction, covers the actual
trial sequence too, since nothing calls `ShowOnly` again until Paused/Mission Complete).

**5. "MISSION COMPLETE." loses its full stop** -- explicit instruction, superseding the
original Step 12 string (which had always included one).

## 2026-12-20 — Part A re-report: countdown "0", asteroid count, patient-flow skip root cause

User's new HUMAN_CHECKS report was against the real built `.exe` on commit `f1374ac` --
several of these were already fixed in source from `59d2108` onward but never proven in a
real rebuild (the standing "no rebuild while testing" rule meant every fix since then was
source-only). Full detail in `docs/step_reports/
human_checks_part_a_countdown_asteroids_patientflow_2026-12-20.md`; the two new real root
causes found this session:

**Countdown still showed "0" for a full second before hiding.** The prior session's fix
(stuck-forever bug) used `remaining >= 0` to decide when to display the number, which
includes 0 itself -- SPEC 13.3 says "three-second countdown 3 -> 2 -> 1", never 0. Changed
to `remaining > 0` for display and `remaining <= 0` for the hide/start trigger, so the
overlay disappears the instant the count would reach zero rather than showing it first.

**Root cause of "only Mission Briefing appears, Welcome/Instructions/Calibration skipped":
`KeyboardResponseInput`'s `_wasDown` defaulted to `false` regardless of the key's real
physical state at construction time.** In the real app, the clinician may still be
physically holding the response key down from System Check's own confirmation at the exact
moment `BeginProductionSession`'s click handler constructs `PatientFlowController`'s own
brand-new listener. The next input event that merely reports the key as still down (an OS
auto-repeat, or any unrelated keyboard state resync) then reads as a fresh rising edge on
the new instance -- silently advancing the patient flow one extra screen before anyone could
see it. This was never caught by any existing test because `PatientFlowControllerTests.cs`
drives the controller in isolation with a freshly-added `Keyboard` device (never already
"down" at construction), and `ProductionSessionControllerWindowModeTests.cs` aborts before
Countdown. Fixed by reading the key's real current state (`Keyboard.current`) at
construction time instead of assuming `false`. New
`KeyboardResponseInputTests.ConstructedWhileKeyAlreadyDown_DoesNotFireOnNextStillDownEvent`
proves it directly; a new end-to-end `ProductionPatientFlowRealInteractionTests.cs` drives
the real `ProductionSessionController.Build()` -- the exact method the real Main scene's
`ClinicianAppController` calls -- through every patient screen in order, to a real trial
completion, closing the gap those two existing tests left (per the user's own rule: "every
screen you build must be reachable in the real app, with a test proving it").

**`ProductionSessionController` and `ClinicianAppController` both needed a new
`DebugIsApplicationFocusedOverride` hook, propagated to `PatientFlowController`.** Building
the real end-to-end test above found this gap directly: `PatientFlowController`'s own
response-key listener defaults to the real `Application.isFocused` (always false in a
batch-mode test run) and neither `ProductionSessionController` nor `ClinicianAppController`
had any way to override it, unlike `SystemCheckController`'s already-existing equivalent
hook. Same null-safety pattern as every other `Debug*Override` in this codebase: production
never sets it, so real sessions are unaffected.

**Secondary, related fix found while tracing the above: `has_seen_tutorial` was being
marked true unconditionally the instant `Build()` returned, before the patient had even
reached Instructions.** An aborted or crashed session before that point would still wrongly
skip Instructions on the patient's next real session. New
`PatientFlowController.InstructionsCompleted` / `ProductionSessionController
.InstructionsCompleted` events now mark it only once the patient actually leaves
Instructions for Calibration.

**Asteroid count ("You flew past 0 asteroids").** `ProductionSessionController
.OnEngineCompleted` passed a hardcoded 0 unconditionally, with a DECISIONS.md note (from
when Scenery Director did not exist yet) that this was "honestly zero... rather than
invented." Scenery Director (Step 11) has been writing a real completed-pass GameplayEvent
row for a while now; this was simply never read back. Fixed to count real completed passes
for the session, reusing the exact SQL `ClinicianAppController`'s own Session Quality screen
already uses for "Scenery asteroids shown" (`SELECT COUNT(*) FROM GameplayEvent WHERE
session_id = ... AND event_type = 'scenery_asteroid'`) rather than inventing a second query.

## 2026-12-19 (later still, again) — UI redesign screenshot batch; patient-flow gap flagged

HUMAN_CHECKS PART B items 9/10. New `UiRedesignScreenshotCapture.cs` captures Home, Patient
detail, Settings and Start session at 1920x1080 into `docs/screenshots/ui_redesign/`
(`SystemCheckController` excluded -- it builds its own `ScreenSpaceOverlay` canvas, and
`ClinicianScrollScreen`'s own doc comment already records that such canvases render blank
under this codebase's manual camera-to-RenderTexture screenshot technique). Full comparison
against `docs/ui_reference/cognivision_reference.png` in
`docs/step_reports/human_checks_part_b_ui_redesign_screenshots_2026-12-19.md`.

**Decision: full visual parity with the reference image is not the right bar, and is
partly impossible under this project's own rules.** CLAUDE.md section 14.2 deliberately
splits clinician screens ("flat minimal bento grid") from patient screens ("spatial-style
glass panels") -- the reference image's illustrated look is itself closest to the patient-
screen target, and clinician screens matching it closely would be a CLAUDE.md violation,
not a win. Separately, the reference's painted rocket/planet/nebula artwork is the kind of
asset section 14.6 forbids reproducing ("no AI-generated images," "drawn icons only") --
closing the remaining gap on patient-facing flow screens (Welcome/Instructions/Calibration/
Countdown) means building a richer **procedural** scene for them (more detailed geometric
planets, layered starfield, a procedurally-drawn rocket shape), not copying the reference's
art style. That is flagged as a real, open follow-on task, not silently dropped -- but it is
a sizeable standalone visual-design effort, not something to rush inside this bug-fix
session alongside everything else in HUMAN_CHECKS PART B.

## 2026-12-19 (later still) — No "- -" placeholders

HUMAN_CHECKS PART B item 6: "no '- -' placeholders anywhere." Found the literal cause --
`PatientDetailController`'s session row composes several `" - "`-separated fields in one
string, and a freshly created session's not-yet-computed `QualityFlag` fell back to a bare
`"-"`, landing right next to the line's own separator and reading as a doubled dash
("quality - - report ..."). Fixed with a real word (`patient_detail.quality_pending`,
"pending") instead of a bare-dash fallback; while auditing every other bare-dash no-data
fallback in the clinician UI, replaced two more in `SessionComparisonController`/
`ClinicianAppController.ShowSessionQuality` (a missing report, a session with no recorded
galaxy) with real sentences/words for the same reason, even though neither was literally
doubled. New `PatientDetailControllerTests.cs` asserts no rendered row ever contains the
literal substring `"- -"`.

## 2026-12-19 (later) — Settings redesign: sectioned, Restore, accounts list, editable
clinician contact

HUMAN_CHECKS PART B item 5: Settings had grown into one flat list ("too long, Back cut
off") missing several SPEC 17.5/17.7 pieces entirely (Restore, an account list with
disable, a role choice and confirm-password field on account creation, a validated export
destination, danger styling on plaintext export, and any way to edit the clinician contact
shown on Privacy/Terms). Re-sectioned `SettingsController.cs` into Accounts, Backup &
restore, Export, Organisation contact (admin only), About/Logout/Back, each under its own
`AddHeading`.

**Restore and account list/disable used existing Step 15 logic layers, UI-only work.**
`BackupRestoreSettingsViewModel.RestoreBackup` and `AccountsSettingsViewModel`/
`AccountManagementService.DisableAccount` already existed (Step 15's `SettingsViewModels.cs`)
with no UI ever wired to them -- this step only adds the fields/buttons. New account
creation's role choice is a single "Grant admin access" checkbox (SPEC 17.5's only two
roles, Clinician/Admin), not a two-option radio group -- a checkbox answers the one yes/no
question this needs without a new widget.

**Export destination: no native folder-picker, so "validated path" means a sensible
pre-filled default plus a friendly blank-path check.** Unity's standalone Player has no
built-in folder-picker dialog without a third-party plugin (not something to add mid-demo
week without the user choosing it first). `destinationField` is pre-filled with
`<persistentDataPath>/Exports`; both export buttons now check `ValidateDestination` (non-
blank) before calling the service, instead of letting a blank path reach
`Directory.CreateDirectory` and surface a raw exception.

**Clinician contact is now admin-editable, writing back to the same `app_settings.json`
ClinicianAppController already reads it from at every launch.** SPEC 14.6 says the contact
"is set in `app_settings.json`, never hardcoded" but never says it must be edit-once; the
file is **not** one of SPEC 17.8's data-dir-copied, hash-tracked protected config files
(`ClinicianAppController.Start` reads it directly from StreamingAssets every launch, unlike
`assessment_laptop.json`/`design_tokens.json` etc., which go through
`ProtectedConfigLoader`'s `<data_dir>/config/` copy) -- so no `ConfigIntegrity`
re-approval step is involved. New `ClinicianContactSettingsService.UpdateClinicianContact`
(gated through `Authorization`'s existing `ApproveConfigFile` action -- the closest named
SPEC 17.5 action to "editing a settings file"; there is no more specific one for this field
group) parses the file, replaces only the `clinician_contact` object, and rewrites it in
place, preserving every other key byte-for-byte-equivalent. The edit takes effect in the
current session immediately (`SettingsController`'s `onClinicianContactChanged` callback
updates `ClinicianAppController._clinicianContact` in memory, so a freshly opened Privacy/
Terms screen reflects it without a restart) and persists across restarts since the file on
disk is the one `Start()` reads next time.

New `ClinicianContactSettingsService` tests (admin succeeds and preserves other keys;
clinician denied) in `DataManagementTests.cs`, and a new `SettingsControllerTests.cs`
exercising the real UI: per-role section visibility, account creation honoring the chosen
role and rejecting a password mismatch, disabling a second admin through its own button,
and the contact-save round-trip actually rewriting the file. `CogniVision.Tests.EditMode`'s
`.asmdef` needed `Unity.TextMeshPro` added to its references -- the new UI test is the
first EditMode test to touch `TMP_InputField`/`TextMeshProUGUI` directly.

## 2026-12-19 — BLOCKING BUGS found by a real full right-eye assessment run

User's HUMAN_CHECKS report, build after the shader-stripping fix: "GET READY 0" never
disappeared and stayed bouncing over the fixation area for the whole session; a scenery
rock rendered on top of it during the countdown; the completed session showed "report
failed" with no way to open it; typed text in every field was invisible (white on white).

**1/2. The Countdown overlay never hid itself, and re-invoked GameplayShouldStart every
single frame forever.** `PatientFlowController.UpdateCountdown()` called
`GameplayShouldStart?.Invoke()` once `remaining < 0` but never called `HideAll()` and never
guarded against calling it again next frame (harmless only because
`ProductionSessionController` unsubscribes after the first call). The scenery "rock over
GET READY" report was this SAME bug's downstream symptom, not a second bug: gameplay (and
Scenery Director) had genuinely already started underneath the stuck overlay, which was
simply never told to get out of the way. Fixed with a `_gameplayStartInvoked` guard +
`HideAll()`; new assertion in the existing
`PatientFlowControllerTests.Countdown_RaisesGameplayShouldStart_AfterRealSeconds` test
confirms the Countdown screen GameObject is inactive once gameplay starts. Confirmed
failing (52/53) with the fix disabled, passing (53/53) restored.

**3. "Report failed", and sessions were plain text lines with no way to open anything.**
Three compounding problems, all fixed together:
   - `analysis.python_path` was `"python"` (a bare PATH lookup) and `analysis.script_path`
     was `"../analysis/analyze.py"` (one `..` short for the real working directory, which
     is `Builds\Windows\` when the shipped `.exe` is double-clicked, not the repo root) --
     SPEC §2.4's own example config literally has these exact values, meant for whatever
     dev/Editor context that example was written for, not this machine's real build. Fixed
     to `"../../analysis/.venv/Scripts/python.exe"` / `"../../analysis/analyze.py"`,
     matching this repo's layout, documented in `docs/DEMO_GUIDE.md`. **Does not reach an
     existing install's already-approved `<data_dir>/config/assessment_laptop.json`** --
     flagged to the user in DEMO_GUIDE.md, since SPEC §17.8's config-integrity system only
     copies the shipped default into a fresh `<data_dir>`, never overwrites an existing one.
   - `ClinicianAppController.ShowResultsForSession` parsed `report_json` unconditionally,
     which is `null` whenever `report_status != "ok"` -- clicking a failed session's
     non-existent "View results" button (see next point) would have thrown. SPEC §16.3/
     §16.4: "dashboard shows live counts from Trial rows" when analysis fails -- new
     `LiveResultsFallback.cs` (in `CogniVision.Session`, the same Data+Analysis-bridging
     layer `ExportVisitScreeningAugmenter`/`MissionUnlockService` already use) builds a real
     `ResultsDashboardViewModel.Model` straight from `TrialRepository.ListForLiveStats` via
     `ReportStatistics.ComputeReportCore` -- the exact same pure-C# statistics engine
     `analyze.py`'s own `metrics.py` mirrors byte-for-byte (SPEC §23.1) -- never a second,
     divergent computation. Screening result cards are deliberately left out of this
     fallback (they need the full report's own provenance, which a live-counts fallback has
     no business inventing); Report shows `Failed` with Retry instead, exactly as SPEC
     already specifies. New `LiveResultsFallbackTests.cs` proves real counts from real Trial
     rows, with no `report_json` involved at all.
   - `PatientDetailController` only ever rendered a "View results" button when
     `report_status == "ok"` -- every other session was a plain, unclickable text line.
     Fixed: the button always exists now; `ShowResultsForSession` itself branches on
     `report_status` internally.

**4. Typed text was white on a white field, in every text field on every clinician
screen.** `ClinicianScrollScreen.AddTextField`'s field background kept a hardcoded
`Color.white` fill from before the 2026-12-18 dark-theme redesign, while the typed text
inside it already used `_textPrimary` -- white, under the new theme. Fixed: the field fill
is now a dark translucent tint consistent with every other dark panel/card in the theme.
Also added, per the same report ("add a visible label above every field"): every
`AddTextField` call now renders its placeholder text as a persistent small label row above
the field, not just as the in-field placeholder hint -- no call site needed to change.

## 2026-12-18 (later) — BLOCKING BUG: live session blank in the real built player

User's HUMAN_CHECKS report on build `f47eeb0`: after START SESSION, the real built `.exe`
showed only a plain dark navy screen for 5 minutes -- no starfield, no Moon/cockpit, no
fixation cross, no targets, even after clicking/pressing SPACE. It also never switched to
full screen (title bar/taskbar stayed visible).

**Root cause, found exactly from Player.log's own stack trace:**
`ArgumentNullException: Value cannot be null. Parameter name: shader`, inside
`Material..ctor`, from `CockpitInterior.Build`'s `Shader.Find("CogniVision/SolidUnlit")`
returning null. Every piece of the Lunar Frontier environment (`CockpitInterior`,
`BackgroundDressing`, `DestinationBodyMoon`, `FixationTarget`,
`TargetAsteroidPlaceholder`, `StarfieldController`, `SceneryDirector`) looks up one of this
project's two custom shaders (`CogniVision/SolidUnlit`, `CogniVision/FixedUnlit`) by
`Shader.Find(string)` and nothing else in the project statically references either shader
(no Material asset, no prefab) -- so Unity's build-time shader stripping had no way to know
either was needed and stripped both out of the Windows build. The Editor never shows this:
`Shader.Find` always finds any project shader there regardless of stripping settings, which
is exactly why nothing in the EditMode/PlayMode suite (or three prior builds) ever caught
this before a real build was actually tried. The missing full-screen switch is the SAME
root cause, not a second bug: the exception aborts `ProductionSessionController.Build()`
partway through, before it ever reaches the `WindowMode.SetFullScreen()` call near the end.

**Fix:** both shaders added to Project Settings > Graphics > Always Included Shaders, which
guarantees Unity compiles them into every build regardless of what statically references
them -- the standard, correct fix for this well-known "Shader.Find returns null in a build"
Unity gotcha. Applied by a new `AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders()`
Editor method, called automatically at the start of every
`WindowsBuildScript.BuildWindows64` run (idempotent -- confirmed it never duplicates
entries on a second run), not a one-time hand edit that could silently regress.

**New regression test, `AlwaysIncludedShadersTests.cs` (EditMode):** asserts both shaders
are actually present in `GraphicsSettings.asset`'s `m_AlwaysIncludedShaders` list -- the
real, deterministic guard for this specific bug class, at the same project-configuration
level `ReleaseBuildCleanlinessTests.cs` already checks other build properties at.
Deliberately NOT a PlayMode test driving the real Main scene: this bug is invisible to the
Editor's own test runner (`Shader.Find` always succeeds there regardless of this setting),
and nothing can click through a real built `.exe`'s UI from outside it without violating
CLAUDE.md's no-GUI-automation rule -- a headless (`-batchmode -nographics`) run of the real
player has no way to receive simulated input at all, so there is no way to drive it through
login/Start Session from outside the process. The existing PlayMode scene tests
(`DemoBackupScenesHealthCheck.cs`, `SystemCheckRealInteractionTests.cs`) already prove the
gameplay logic itself is correct; this new test proves the one thing that actually
determines whether a real Player build renders anything at all.

**Second real bug found in the same investigation (Player.log's own warning):** `Can't add
'ToggleGroup' to StartSession because a 'ToggleGroup' is already added to the game object!`
-- `ToggleGroup` disallows multiple instances per GameObject, so the second
`gameObject.AddComponent<ToggleGroup>()` call (for mode) silently returned the SAME
instance as the eye group, meaning Left/Right and Assessment/Training were actually sharing
one exclusivity group. Fixed: each group now lives on its own dedicated child GameObject.

## 2026-12-18 (later still) — UI redesign IN PROGRESS: dark deep-space theme, PART 2 items

User's Parts 2-5 request (functional findings + full UI redesign matching
`docs/ui_reference/cognivision_reference.png`), started before the blocking bug above
interrupted it, resumed after. **PROVISIONAL, flagged to the user when the work resumed:**
Part 3 explicitly asks for clinician screens (login, home, patient detail, start session,
settings) to get the SAME dark glass-panel style patient screens already have -- this is a
direct change to CLAUDE.md's standing art-direction rule (SPEC §14.2: clinician screens =
flat light bento grid, deliberately different from patient screens' dark spatial style
today). Proceeding on the user's explicit, detailed instruction; not yet independently
re-confirmed since autonomous mode is in force and the instruction was unambiguous.

**What changed so far (committed in the same commit as the blocking-bug fix above, since
both touch the same files):**
- New `ProceduralUiTextures.BuildStarfieldBackground()`: a cached, once-built 480x270
  navy-gradient + PCG32-seeded star texture, reused as the background on every clinician
  screen (`ClinicianScrollScreen.Build`, `SystemCheckController.Build`) and the clinician-
  pause overlay, instead of a flat `panel-light` fill.
- Every clinician screen controller swapped `LoadPanelLightColors`/
  `LoadTextPrimaryLightColor` for `LoadPanelNavyColors`/`LoadTextPrimaryDarkColor` (15
  files) -- a translucent navy card with a glowing accent-blue rim (reusing
  `BuildRoundedRectRingMask`, the same rim technique `SpatialPanel` already uses) now sits
  behind each screen's content instead of a flat white background.
- Part 2 functional findings addressed: System Check now has a Back button
  (`BackRequested`, wired to return to Start Session); a blocked START SESSION visibly dims
  (`CanvasGroup.alpha`) and a status line names exactly which requirements are still unmet
  (`clinician.system_check.missing_prefix`); the SPACE-test hint is now accent-colored/bold/
  larger instead of plain secondary-gray; the "mode — eye" em dash on System Check is gone
  (`clinician.system_check.mode_eye_line`, a proper template). Patient detail's Delete
  action moved to its own "Danger zone" section at the very end (after Back), styled with a
  new `AddDangerButton` (band-lower red fill), and its typed-confirmation field now only
  appears after a first click on Delete (a Cancel button collapses it back). Home's patient
  list is now three real columns (code/session count/last session, via a new
  `AddPatientListRow`) instead of one composed "code - N sessions - date" button label, and
  Settings/Logout are now visually secondary (`AddSecondaryButton`, smaller/muted) instead
  of matching every primary action's look.
- Confirmed already built, needing only the theme swap above (no new logic): the Results
  Dashboard's circular 8-segment visual-field map with its own legend
  (`ProceduralUiTextures.BuildDonutWedgeFill`, Step 13) already matches the reference
  image's "circular visual-field map... plus a legend" -- this was not rebuilt, only
  reskinned.

**Not yet done when this entry was written (see the corresponding step report for the
current, honest state when the work is reported complete):** patient-flow screens' tagline/
"How to play" drawn icon steps, a visual "stat tile" row for the Results Dashboard's
headline numbers (still plain text rows, functionally complete), off-screen 1920x1080
screenshots for side-by-side comparison, full suite re-confirmation after the remaining
work, and the final rebuild+commit Part 5 asks for.

## 2026-12-18 — BLOCKING BUG: System Check click-through completely broken (build c90e691)

User's HUMAN_CHECKS Part A report: System Check's confirmation toggles were blank white
squares with no tick; clicking them did nothing; even after pressing SPACE (which showed
OK), START SESSION did nothing, with no message. Related: Start Session's eye/mode radios
showed as long white bars (clicking still changed the value).

**Root causes, two independent bugs, both found by tracing the exact click path:**
1. `SystemCheckController` builds its own `ScreenSpaceOverlay` canvas from scratch instead of
   reusing `ClinicianScrollScreen` (which always adds one) -- it never added a
   `GraphicRaycaster`, so EventSystem could never route a click to ANYTHING on that screen at
   all (not the toggles, not START). SPACE still worked because `KeyboardResponseInput` reads
   `InputSystem.onEvent` directly, bypassing EventSystem entirely -- this is exactly why
   "response key shows OK" already worked while START did nothing.
2. Every `Toggle` in the codebase (`ClinicianScrollScreen.AddToggleRow`,
   `SystemCheckController.AddInteractiveCheckRow`) never assigned `Toggle.graphic` (the
   checkmark Unity shows/hides based on `isOn`) -- clicking correctly changed the value, but
   nothing ever visibly reflected it. Separately, `AddToggleRow`'s `HorizontalLayoutGroup`
   left `childForceExpandWidth` at its Unity default of `true`, stretching the 24px checkbox
   into the reported "long white bar" (`preferredWidth` was silently overridden).
3. **Found while fixing #1:** `SystemCheckController`'s START button only ever set
   `CanvasGroup.interactable` as a gate -- but `CogniButton` implements
   `IPointerClickHandler` directly (not `Selectable`), so that property was never actually
   enforced; START's own click handler now re-checks `AllRequiredChecksPass()` directly.
4. Proactively fixed the same class of bug on `SpatialPanel` (patient-facing screens'
   WorldSpace canvas) too -- also missing a `GraphicRaycaster`, not yet reported because
   patient screens primarily use keyboard SPACE (`KeyboardResponseInput`, same bypass as #1),
   but a real mouse click on a patient-facing `CogniButton` would have hit the identical bug.

**New test, `SystemCheckRealInteractionTests.cs`:** drives the real Main scene from Login
through Start Session and System Check to START SESSION actually firing a real session with
the chosen eye/mode. Two real checks prove the fixes, not a single fully-simulated low-level
mouse click (found to be flaky across several sequential screen transitions within one
PlayMode coroutine, a different failure mode than the single-screen case
`ClinicianShellRealInteractionTests.cs` already solved): `CountRaycastHits` is the direct,
deterministic proof for the missing-GraphicRaycaster bug (0 hits for every control on that
canvas before the fix, never 0 after); `ClickViaEventHandler` drives the real
`IPointerClickHandler` dispatch path to prove each control's own click handling. A real
simulated SPACE keypress (`InputSystem.QueueStateEvent`, the same technique
`KeyboardResponseInputTests.cs` already relies on) proves the response-key path. Confirmed
failing before the GraphicRaycaster fix (50/51) and passing after (51/51).

**New test-only hooks, same null-safety pattern as every other `Debug*Override` in this
codebase:** `ClinicianAppController.DebugIsApplicationFocusedOverride` (static -- propagated
onto each `SystemCheckController` it builds, before that controller's own `Build()`, since
the controller is constructed deep inside a button-click call chain the test only discovers
at runtime) and `ProductionSessionController.Eye`/`.Mode` (plain read-only properties, not
test-gated -- a legitimate small piece of observable state, not just a test seam, that lets
a test confirm which eye/mode a session actually started with without opening a second
SQLCipher connection to a database file the real app's own connection still has open).

**Not yet fixed (Part 2 of the user's report, deferred to a following commit):** System
Check has no Back/Cancel; a blocked START doesn't look disabled or say what's missing; the
"press SPACE" instruction isn't visually prominent; em dashes in "mode — eye" text; Patient
detail's delete/typed-code layout; Home's patient list styling. Full UI redesign to match
`docs/ui_reference/cognivision_reference.png` is Part 3, also deferred.

## 2026-12-17 (later) — Live session now runs full screen; clinician screens stay windowed

User follow-up to the windowed-mode PROVISIONAL fix above: targets are placed by visual
angle across the whole screen (SPEC 5.1), so a small or resizable clinician-style window
during the actual assessment/training session can cut off outer targets and lets other
windows distract the patient. The earlier fix (app launches windowed, not full screen) was
right for the clinician shell but wrong for the live session itself.

**Fix:** `ProductionSessionController` now switches to full screen the moment it builds the
patient-facing environment (`Build()`, right after the patient flow is constructed) and back
to windowed the moment control returns to the clinician shell (in `Update()`, right before
`Completed`/`Aborted` fires -- after the existing post-session patient-facing dwell, so the
patient still sees Mission Complete/Ended Early full screen first). Abstracted behind a new
`IWindowModeController` interface (`RealWindowModeController` wraps `Screen.fullScreenMode`),
the same IClock/IResponseInput/IRandom-style seam this codebase always uses for real-world
state a test can't depend on -- `ProductionSessionController.WindowMode`, test-only override
pattern, production always uses the real implementation.

**New test, `ProductionSessionControllerWindowModeTests.cs`:** builds a real
`ProductionSessionController` (real temp encrypted DB + migrations, a real patient with
consent, the real shipped config via `ProtectedConfigLoader`'s own copy-on-first-use), swaps
in a fake `IWindowModeController`, and proves `SetFullScreen()` fires exactly once from
`Build()` and `SetWindowed()` fires exactly once before `Aborted`, with no call in between.
Calls `Abort()` immediately after `Build()` rather than simulating the full real-timing
patient flow/trial sequence to reach a real `Completed` -- `Abort()`'s own `_engine?.Abort()`
is null-safe, so this works even before `SessionEngine` exists (the patient hasn't reached
Countdown yet), a deliberately minimal path to the same window-mode transition without an
impractically long real-timing test. Confirmed failing before the fix and passing after
(temporarily disabled `WindowMode.SetFullScreen()`, reran: 49/50, then restored: 50/50).

**Not built:** the System Check fallback guard (block start if the window is smaller than
the display profile needs) the user offered as a fallback "if [full screen] is genuinely too
big" -- the full switch was tractable, so the fallback was not needed.

## 2026-12-17 — HUMAN_CHECKS blocking bug: no EventSystem anywhere, plus window-mode and
clinician-screen visual fixes

**BLOCKING bug reported from HUMAN_CHECKS Part A step 1 on the real built app:** on
First-time setup, clicking any text field showed no cursor and typing did nothing at all --
the app was completely unusable. Standing priority rule: fixed first, before any other work.

**Root cause, confirmed by grepping every `.unity` scene file in the project: no scene ever
contained an `EventSystem`.** `CogniButton` implements `IPointerClickHandler`/`ISubmitHandler`
and `TMP_InputField` needs real focus/selection to accept keyboard input -- both depend
entirely on `EventSystem` + a `BaseInputModule` to route clicks and keystrokes at all. A
`GraphicRaycaster` (every `Canvas` already has one) only finds *what* a click would hit;
without an `EventSystem`+module, nothing ever calls `OnPointerClick`/selects anything, so
every click and keypress was silently swallowed. This had gone uncaught through every prior
step because every existing PlayMode test exercises controllers by calling C# methods
directly or firing low-level `InputSystem.onEvent` keyboard events straight at one component
(`KeyboardResponseInput`, `KeyEventFilter`) -- never through a real `EventSystem`.

**Fix:** a new `EventSystemSetup.EnsureExists()` (`CogniVision.Session.UI`), creating an
`EventSystem` + `InputSystemUIInputModule` (SPEC 2.2: Input System Package, never the legacy
`StandaloneInputModule`) the first time one doesn't already exist. Called at the very top of
`ClinicianAppController.Start()` (the real, shipped entry point -- covers every clinician and
patient screen for the app's whole lifetime, since nothing in this project ever loads a
second scene) and at the top of `PreviewPatientFlowBootstrap.Start()` (the Step 12 dev
preview scene, for the same reason in the Editor). Deliberately NOT `DontDestroyOnLoad`: the
real app never changes scenes, and a cross-scene-persistent object would leak across PlayMode
tests the same way unparented screen GameObjects once did (see the Step 12 entry below).

**New regression test: `ClinicianShellRealInteractionTests.cs`**, loading the REAL
`Main.unity` scene (not a dev/test scene) via `SceneManager.LoadSceneAsync`, confirmed
failing before the fix and passing after (verified both ways by temporarily commenting out
the `EnsureExists()` call and re-running: 47/48 then 48/48). Building this test surfaced two
further real findings, both now documented in the test's own doc comment:
1. **This batch-mode test player's `Application.isFocused` stays false throughout, yet
   `EventSystem.isFocused` defaulted `true`** (its own `m_HasFocus` field only flips on a
   real `OnApplicationFocus(false)` callback, which this environment apparently never sends)
   -- so focus was never actually the blocker, a theory this session chased and disproved via
   direct instrumentation before finding the real cause below. A real focused window run by
   an actual person does not have any of this ambiguity.
2. **`TMP_InputField`'s real typing path (`OnUpdateSelected` -> `KeyPressed`) reads from
   Unity's legacy `Event` queue (`Event.PopEvent`), completely independent of the new Input
   System's `InputSystem.QueueTextEvent` API**, confirmed by reading `TMP_InputField.cs`
   directly after `QueueTextEvent` + manual `Process()` calls left the field's text
   untouched. The test instead drives selection through the real `EventSystem.
   current.SetSelectedGameObject` (a genuine regression check: this is a no-op without a live
   `EventSystem`, which is exactly what was missing) and feeds characters through
   `TMP_InputField.ProcessEvent(Event)`, that component's own public hook into the same
   `KeyPressed()` logic a real keystroke drives -- not a weaker test, just the technically
   correct injection point for this specific legacy-Event-queue code path.

**Every other screen with input fields or buttons (Login, Home, New patient, Start session,
Esc password overlay, Settings) is covered by the same structural fix, not by N separate
tests:** `EventSystemSetup.EnsureExists()` runs once, in `ClinicianAppController.Start()`,
and nothing in this project ever loads a second scene or destroys that `EventSystem` --
every screen this session builds afterward (all of them, patient and clinician) shares the
exact same live `EventSystem` for the rest of the app's run.

**PROVISIONAL -- the app now launches in an ordinary resizable window (not full screen).**
SPEC never specifies a window mode for any screen. The real built app launching
borderless-fullscreen with no visible minimize/close chrome is what made "no way to exit"
part of the same bug report; the safest, simplest fix is a normal window with standard OS
title-bar controls, the same as any other Windows desktop app a clinician already knows how
to use (`PlayerSettings.fullScreenMode = Windowed`, `resizableWindow = true`, applied via a
new `WindowModeSetup.cs` Editor tool, same pattern as `AppIconSetup.cs` -- Unity's own API,
not hand-edited `ProjectSettings.asset` YAML). The richer behavior the user suggested
(windowed for clinician screens, full screen only during the actual gameplay session) is a
real, reasonable idea but a materially bigger feature (dynamic mode switching at session
start/end) -- deferred, not built now, to land the blocking fix quickly. Revisit if SPEC is
ever updated to pin an exact window-mode rule, or if the richer dynamic behavior is wanted.

**Clinician-screen visual fixes (also from the same bug report: "looks unfinished... full-
width white boxes on light blue, and the button has a two-tone stripe"):**
1. **`CogniButton`'s puffy highlight/shadow overlay (SPEC 14.2's "slightly puffy" patient
   style) was being applied to clinician-screen buttons too**, a direct violation of
   CLAUDE.md's "clinician screens = flat minimal bento grid" art-direction split -- it read
   as an unintended two-tone stripe at clinician-button scale rather than a subtle 3D
   highlight. Added an optional `flat` parameter (default `false`, patient screens
   unaffected) that skips both overlays entirely; `ClinicianScrollScreen.AddButton` and
   `SystemCheckController`'s own button-building code now pass `flat: true`.
2. **`ClinicianScrollScreen.AddTextField`'s background was a borderless pure-white
   rectangle** on the panel's own near-white fill (`panel-light.fill` `#f4f7ff`), reading as
   an undefined, "floating" box with no visible edge. Added a thin border using the existing
   `text-secondary` token at low alpha (`BuildRoundedRectRingMask`) -- not a new invented
   color, and not threaded through every `ClinicianScrollScreen.Build()` call site as a new
   parameter.
3. **The real underlying issue behind "full-width": `ClinicianScrollScreen`'s Content
   spanned the full viewport width with no cap**, so on a real 1920px-wide window a short
   form (First-time setup, Settings) stretched every field and button edge-to-edge -- itself
   a "flat minimal bento grid" violation (a bento grid is contained cards, not one full-bleed
   column). Content is now a fixed 1100px, centered, regardless of window size -- re-ran the
   Step 13 screenshot tests (`docs/screenshots/step_13/`, regenerated, not corrupted) to
   confirm the Results Dashboard's widest rows (detection map, direction bars) still render
   correctly inside the narrower container; they do.
4. **New screenshot test, `ClinicianShellVisualFixScreenshotCapture.cs`**, the first ever
   taken of `FirstRunSetupController` (`docs/screenshots/clinician_shell_visual_fix/
   first_run_setup.png`) -- per quality rule 2 (any step that changes something visible
   captures a real screenshot), confirming the fix visually rather than only by test count.

## 2026-12-16 (evening) — Extension to 20 December, new build order, autonomous mode

**The 16 December 10 AM cut-off is superseded. New final deadline: 20 December**
(user instruction, given the same evening the cut-off's final item — a fresh Windows build
and full-suite run — was delivered; see "Windows build refresh" entry below). Milestone B
resumes rather than staying stopped after Step 19.

**New build order (replaces the old Milestone B order, Step 11→19→16→18→17):** HUMAN_CHECKS
bug fixes (still the standing top priority) + wire the Export/Backup buttons in Settings →
Step 16 → one new galaxy (Step 18) → rest of Step 20 + the full §22.1 release checklist →
galaxy 2 → galaxy 3 → Step 17. Same exit criteria and "nothing half-built" rule as every
earlier step; whatever is not reached by 20 December stays "Not started" in `PROGRESS.md`,
with no stub code. Reasoning for the specific reordering (export/backup wiring and the
§22.1 checklist moved earlier than the remaining two galaxies): these are mostly-finished
backend work and verification/paperwork respectively, lower-risk and faster to close out
than building two more full visual environments, so they are taken first within the
available time.

**Galaxy pipeline reuse rule (Step 18):** the first new galaxy must be built so its
environment-building pipeline, config/catalog plumbing, and validation/luminance-measurement
tooling are directly reusable for galaxies 2 and 3 (the same relationship Step 9's Lunar
Frontier environment already has to this one) — but reuse is of *tooling only*; each galaxy
still gets its own full §11.5 (destination-body check)/§11.6 (cockpit check)/§11.8
(background-luminance check) validation pass and its own commit before the next galaxy
starts, never a validation result copied across galaxies.

**Autonomous mode (new standing rule):** while the user is away, never stop mid-task to ask
a question. Choose the safest/most conservative option for any SPEC ambiguity, record it in
this file as PROVISIONAL (same discipline as every other PROVISIONAL entry here — what was
chosen, why, and what would need to change if SPEC is later updated), and continue building.
The only exception: stop and ask if a choice would weaken security (crypto, authorization,
data handling) or risk deleting/losing real data — those still get a human decision before
proceeding. A status is given every morning regardless of whether the user is present to
read it immediately: what's done, which PROVISIONAL decisions from the prior day need
review, and an honest read on whether 20 December is still realistic.

## 2026-12-16 (evening) — Windows build refresh: full suite re-run, one build warning fixed

Not a numbered SPEC §22 step — the cut-off's own final item (a fresh Windows build and a
final full-suite run), done before the extension above was granted. Full detail:
`docs/step_reports/windows_build_refresh_2026-12-16.md`.

Ran the full suite cold (no code changes yet): 371/371 EditMode, 47/47 PlayMode (without
`-nographics`), 128/128 pytest, `check_hardcoding.py` clean, no generator drift — all green,
confirming Step 19's commit is still in a fully working state two days later. While
rebuilding the Windows Release player, the build log showed one compiler warning
(`totalWarnings=1`) that had been present, unnoticed, since before this handoff:
`PatientFlowController.BuildText` set the obsolete `TMP_Text.enableWordWrapping` property
(`CS0618`, obsoleted by TextMeshPro in favor of `textWrappingMode`). Not a HUMAN_CHECKS bug
report and not a behavior change — fixed anyway since it was a one-line, zero-risk API
migration with an identical default (`TextWrappingModes.Normal`) caught in passing, not
something worth leaving in a "final" build. Full suite re-confirmed green after the fix;
Windows build re-run clean (`totalErrors=0 totalWarnings=0`).

## 2026-12-16 — Step 19: Session Comparison, and the cut-off decision point

**Session Quality (Step 13) was never actually reachable.** Its screen
(`SessionQualityController`) and its aggregator (`SessionQualityViewModel`) existed, but
nothing in `ClinicianAppController` ever constructed the screen, and nothing had ever queried
the database for the `TrialRow`/`EventRow` lists the aggregator needs — found while building
Session Comparison's own entry point (which hangs off Session Quality per SPEC §13.4's own
flow). Closed as a required prerequisite, not scope creep: wired `ClinicianAppController.
ShowSessionQuality` to build the real view-model from real rows via a new
`SessionQualityDataRepository`.

**`SessionQualityDataRepository` lives in `CogniVision.Session`, not `CogniVision.Data.
Repositories`.** It needs `CogniVision.Analysis`'s `SessionQualityViewModel` row types, and
`CogniVision.Data` cannot reference `CogniVision.Analysis` (Analysis already depends on
Data — that would be circular). `CogniVision.Session` references both, the same pattern
`ExportVisitScreeningAugmenter` (Step 15) already established for the same constraint.

**Comparison eligibility uses `config_sha256` as a stand-in for SPEC's "same
scene_limits + target_appearance" requirement (§13.4).** SPEC names the specific config
sections that must match but never defines a dedicated hash column for just those sections;
`config_sha256` (already stored on every session from the whole config snapshot) is a
conservative superset — two sessions matching on it are guaranteed to match on
scene_limits/target_appearance too, though the converse is not proven. Revisit only if a real
scenario needs comparison across sessions that differ in some other config section but share
scene_limits/target_appearance exactly.

**The report-envelope `comparison` field (SPEC §16.1 step 8) stays `comparison: null`
always.** SPEC marks that sub-item optional on its own, and the clinician-facing panel built
this step needs no pre-computed field — it queries eligibility live and reads each session's
own already-stored report directly.

**Cut-off decision (2026-12-16, ~15:05 IST): Step 16 is not started.** The final cut-off
(16 December 10 AM) was reached before Step 16 could begin. Per the user's own explicit,
ahead-of-time instruction ("estimate honestly whether Step 16 can be FULLY finished, with
full suites green, before 16 December 10 AM. If it cannot, do not start it.") and the
2026-12-14 hour estimate (~6-9 hours for Step 16 alone, before Step 18/17 after it), starting
it now would guarantee an unfinished, half-built step — explicitly forbidden ("Nothing gets
half-built"). Step 16, Step 18 and Step 17 remain "Not started" in `PROGRESS.md`, with no
stub code anywhere. Per the same instruction, remaining work shifts to: fix any
`docs/HUMAN_CHECKS.md` bug reports, a fresh Windows build, a final full-suite run, and final
`DEMO_GUIDE.md`/`PROJECT_GUIDE.md` updates.

## 2026-12-15 — Step 11 fix (user-caught, before Step 19): scenery brightness and placement

User review of Step 11 found two real gaps before Step 19 started, exactly matching SPEC
requirements the step report's own checklist had not actually proven:

1. **Scenery was never scaled by `scenery_asteroids.max_brightness` at all.**
   `SceneryDirector.TryStartPass` set each pass's material color to
   `SceneryAsteroidMeshLibrary.GetCategoryColor(category)` directly, with no brightness
   multiplier -- so the "brightness after galaxy lighting must stay <= max_brightness" rule
   (SPEC §5.3/§11.8) was only ever checked at the config-validation level
   (`AssessmentConfigRules.IsDecorativeBrightnessValid`), never actually applied to what
   rendered on screen. Fixed: the category color is now multiplied by `_cfg.MaxBrightness`,
   the same uniform-color-multiplier convention `TargetAsteroidPlaceholder.Place` already
   uses for its own `brightness` parameter (SPEC §5.2). A new PlayMode test
   (`SceneryBrightnessTests`) renders a scenery asteroid at its configured max brightness and
   a target at its dimmest configured brightness through the same camera/shader and asserts
   the measured luminance is actually lower -- not just that the config numbers imply it.

2. **Scenery was placed inside the assessment field, not outside it.** SPEC §2.3 explicitly
   lists scenery asteroids among content that is "outside the assessment field," and §11.8
   defines that field as the annulus from `central_exclusion_deg` to `eccentricity_range_deg
   [1] + size_range_deg[1]/2` -- exactly the zone targets appear in. The original
   implementation drew scenery eccentricity from `0.6 x eccentricity_range_deg[1]` to
   `eccentricity_range_deg[1]`, which sits almost entirely inside that annulus. Fixed:
   `SceneryDirector.Config` now takes `AssessmentFieldOuterEdgeDeg` (computed by
   `SessionEngine` as the exact §11.8 formula) and draws eccentricity from that edge outward.

**PROVISIONAL -- the outer bound of scenery's placement band is
`AssessmentFieldOuterEdgeDeg * 1.15`.** SPEC says scenery must be outside the assessment
field but names no upper limit; an unbounded outward draw risks scenery drifting past the
cockpit's visible clear window and never actually being seen. 15% beyond the field's own edge
is a judgment call, not a derived value -- revisit if SPEC is ever updated to pin an exact
scenery placement range, or once a real cockpit `cockpit_window` half-angle check is wired in
(it is not consulted here today).

## 2026-12-15 — Step 11 (Milestone B, 1/5): Scenery Director, and the GameplaySession gap it found

Full detail in `docs/step_reports/step_11.md`; only the real design choice here.

**Decision — a minimal `GameplaySession` row is created per assessment session, scoped
narrowly to what `GameplayEvent`'s foreign key needs, not Step 16's mission/unlock logic.**
`GameplayEvent.gameplay_session_id` is a mandatory, non-null foreign key to `GameplaySession`
(SPEC §4), but nothing had ever created a `GameplaySession` row — that table's real meaning
(mission choice, rocket skin choice, unlocks) is Step 16 scope, built later in this same
Milestone B. Rather than leave Scenery Director's own "GameplayEvent logging" exit criterion
broken, or reach ahead into Step 16's actual logic, `GameplaySessionRepository.Create` writes
exactly the one row needed, with the only real values that exist today: the single galaxy
("lunar_frontier"), the single rocket skin ("scout", SPEC §5.4's named default), `chosen_by =
"clinician"` (no patient-facing galaxy/skin picker exists yet — the clinician starts every
session). `unlocked_content` is stored as `"[]"` — an honest empty list, not a placeholder
implying unlocks happened. When Step 16 builds real mission/unlock logic, it extends this
same row (real mission choice, real skin, real `chosen_by`, real unlocked_content) rather than
replacing a parallel mechanism — there is only ever one `GameplaySessionRepository.Create`
call site.

**Not a design choice, a dormant-code fix:** `SceneSeed.Derive` (SPEC §3.4's scene_seed
formula) was written in early build-order groundwork and mirrored in
`analysis/cv_analysis/scene_seed.py`, but no runtime code had ever actually called it — Step
11 is its first real caller, now wired into `SessionEngine`'s constructor.

## 2026-12-14 — Windows build: first real Player build, two real bugs found, telemetry disabled

The project's first actual Windows Standalone Player build (Milestone A's final item) surfaced
problems nothing in the EditMode/PlayMode/pytest suites could have caught, because nothing had
ever actually built or run the real app before this day.

**Real bug 1 — no scene anywhere ever referenced `ClinicianAppController`.** Every existing
`.unity` scene was a Step 7/8/9/12 dev/preview scene; the production shell built across Step
13b/13b-follow-up/Step 20-partial had never been instantiated, in a scene or a test, so nothing
had proven `ClinicianAppController.Start()` even runs without throwing. Fixed by a new
one-off Editor tool, `MainSceneSetup.cs` (`CogniVision/Create Main Scene` menu item), which
creates `Assets/CogniVision/Scenes/Main.unity` (a single `ClinicianApp` GameObject carrying
only `ClinicianAppController` -- it builds its whole screen flow from StreamingAssets at
runtime and needs nothing else) and sets it as the sole `EditorBuildSettings` scene, replacing
the unused default `SampleScene.unity`.

**Real bug 2 — three `#if UNITY_INCLUDE_TESTS` guards were malformed**, closing the enclosing
namespace's brace *before* `#endif` instead of after (`GameViewResolutionNotice.cs`,
`PreviewLunarFrontierLiveSessionBootstrap.cs`, `PreviewPatientFlowBootstrap.cs`). A release
build never defines `UNITY_INCLUDE_TESTS`, so the preprocessor stripped the guarded region --
namespace-closing brace included -- leaving the namespace permanently open: "} expected",
only catchable by an actual Player build. `LiveSessionController.cs` already had the correct
ordering (class closes, then `#endif`, then the namespace closes) and was unaffected; the other
three were fixed to match. `ReleaseBuildCleanlinessTests.cs` gained a new project-wide test,
`EveryUnityIncludeTestsGate_ClosesTheEnclosingNamespaceOutsideTheGuard`, replacing the old
single-file `LiveSessionController`-only check, so this exact bug class cannot recur silently.

**Decision -- Company Name changed from Unity's default "DefaultCompany" to "CogniVision
Team" (PROVISIONAL -- SPEC.md names no company/organization anywhere).** Found because the
per-user data folder (`%AppData%\LocalLow\<company>\<product>\`) was still using Unity's
template default, which would have shipped a real clinic install's database, keystore and
logs under a folder literally named "DefaultCompany" -- confusing and unprofessional, though
not itself a privacy issue. Changed before any real data existed under the old path (the user
asked to keep the old `DefaultCompany` folder in place for them to remove manually, not
deleted by this session). New path:
`%AppData%\LocalLow\CogniVision Team\CogniVision\`. Revisit if SPEC or the project supervisor
ever names an actual organization.

**Decision -- every telemetry/analytics/crash-reporting channel in the build turned off,
user-directed: "The app must work fully offline."** Project Settings fields are not code --
Unity itself can silently re-enable some of these (re-linking a cloud project in the Editor,
a package update re-enabling Insights), so a new EditMode test,
`TelemetryDisabledTests.cs`, scans the actual committed Project Settings files every suite run
and fails if any of them flips back on. Turned off / unlinked:
- `UnityConnectSettings.asset`: `m_Enabled` (the whole Unity Connect/cloud-services layer,
  was `1`), `InsightsSettings.m_EngineDiagnosticsEnabled` (Unity Insights/Engine Diagnostics,
  was `1` -- this was the one actually writing data: the `Unity/<project-id>/Insights/` and
  `Unity/<project-id>/Editor/Analytics/` folders found under the app's data folder during the
  earlier build smoke test came from this flag), `CrashReportingSettings.
  m_EnableCloudDiagnosticsReporting` (already `0`), `CrashReportingSettings.
  m_CaptureEditorExceptions` (was `1`, Editor-only but turned off for consistency),
  `UnityPurchasingSettings.m_Enabled`/`UnityAnalyticsSettings.m_Enabled`/
  `UnityAdsSettings.m_Enabled`/`PerformanceReportingSettings.m_Enabled` (all already `0`,
  confirmed and now covered by the test so they stay `0`).
- `ProjectSettings.asset`: `submitAnalytics` (Unity Editor's own "send usage statistics" flag,
  was `1`), `enableCrashReportAPI` (already `0`), `cloudProjectId`/`organizationId` (were
  linked to a real Unity Cloud project/org from whenever this Unity install was first set up
  on this machine -- cleared to unlink this project from any cloud account entirely;
  `cloudEnabled` was already `0`).
- Not touched: `AndroidReportGooglePlayAppDependencies`/`webGLShowDiagnostics` -- Android/WebGL-
  only fields, dead configuration for platforms this project never builds (Windows Standalone
  only), not a real data path.
- `com.unity.modules.unityanalytics` stays in `Packages/manifest.json` -- it is a built-in
  engine module providing the `UnityEngine.Analytics` API surface, not itself a data-sending
  mechanism, and nothing in this codebase calls it (confirmed by grep); removing it risked an
  unpredictable change to Unity's default module dependency web for no safety benefit once
  `UnityAnalyticsSettings.m_Enabled` is `0`.

## 2026-12-14 — Step 20 (partial): privacy/terms screens, app icon, splash off, tutorial,
language test, asset licences

Full detail in `docs/step_reports/step_20_partial.md`; only the PROVISIONAL points here.

**PROVISIONAL — `LegalNoticeVersion`/`LegalNoticeDate` ("1" / "2026-12-09").** SPEC §14.6
requires the privacy/terms screens to state a version and date, but names no source for
either. Chose "1" as the first draft's version (no prior draft history exists) and
2026-12-09 as the date (when the legal text itself was written, the Step 13 merge), kept as
constants in `ClinicianAppController` rather than invented per-screen or left blank. Revisit
if a real legal-review process establishes its own versioning.

**Decision — app icon is procedurally generated, not sourced externally.** Same reasoning
as every other visual asset so far (Step 9's `asset_licenses.md` entry): a procedurally
generated PNG, built from `design_tokens.json`'s own exact colors and the app's own
fixation-target motif, needs no license research and cannot carry an unclear-license risk.
Applied via a one-off Editor tool (`AppIconSetup.cs`) run through Unity's own
`PlayerSettings` API rather than hand-editing `ProjectSettings.asset`'s YAML directly, to
avoid the risk of a malformed `m_BuildTargetIcons` block.

## 2026-12-14 — Step 13b follow-up: production path was skipping the entire patient-facing
flow and the Esc clinician-pause overlay

Found while confirming the Debug.Log*/CvLog audit for Step 13b's own status report (not a
new feature, a real bug in what Step 13b already claimed to be done): `ProductionSessionController`
built its own `LunarFrontierEnvironmentBuilder` and immediately constructed `SessionEngine`
(whose constructor starts trial 1 synchronously), so the instant a clinician clicked
"Start session" through System Check, the patient was dropped straight into trials with no
Welcome, Galaxy Selection, Mission Briefing, Instructions, Calibration, or Countdown screen
at all -- a direct violation of SPEC §13.1/§13.2's required flow, and something no amount of
PlayMode testing caught because every PlayMode test for the production path exercised
`SessionEngine`/`LiveSessionController` directly, never `ProductionSessionController`'s own
screen hand-off (it had none). Separately, SPEC §7.5's Esc clinician-pause ("opens the
password overlay... requires the clinician password before Abort/Resume") was never wired
into the real shell either -- `SessionEngine` already raised `ClinicianPauseRequested` and
exposed `ResumeAfterClinicianAuthenticated()`/`Abort()`, proven by PlayMode tests against
`LiveSessionController`, but `ClinicianAppController` subscribed to neither.

**Fixed both, same session.** `ProductionSessionController.Build()` now builds the
environment and a real `PatientFlowController` (Welcome → Galaxy Selection → Mission
Briefing → [Instructions, gated on the real `Patient.has_seen_tutorial` column, which had no
repository getter/setter before this fix -- added `PatientRepository.HasSeenTutorial`/
`MarkTutorialSeen`] → Calibration → Countdown) and only constructs `SessionEngine` once
Countdown's `GameplayShouldStart` fires -- unsubscribing immediately after the first fire,
since `PatientFlowController.ResumeFromPaused()` re-shows the same Countdown state and would
otherwise raise `GameplayShouldStart` again on every pause/resume and silently reconstruct
(losing) the in-progress session. A new `ClinicianPauseOverlayController` (re-verifies the
password via the same `KeystoreService.TryLogin` the real Login screen uses, same
generic-error/lockout behavior) handles Resume/Abort; `ClinicianScrollScreen` gained a second
entry point, `BuildAsScreenSpaceOverlay`, additive only (existing `Build()` untouched) since
the pause overlay must render on top of the running session's own live camera rather than
owning a dedicated camera the way every other clinician screen does.

**PROVISIONAL — 4-second dwell on the patient-facing Mission Complete/Ended Early screen
before the clinician view takes back control.** SPEC does not specify this transition's
timing; chosen so the patient actually sees the end-of-session screen rather than it flashing
and being destroyed the instant `Completed`/`Aborted` fires. Revisit if SPEC is ever updated
to pin an exact value.

**Deliberately not built (tracked, not silent):** Esc itself only becomes live once
`SessionEngine` exists (trial 1 has started) -- during the pre-game Welcome/Galaxy
Selection/Mission Briefing/Instructions/Calibration/Countdown screens, Esc does nothing yet,
a smaller gap than the one fixed above (nothing time-sensitive or data-collecting happens in
those screens) but still short of SPEC §7.5's literal "at any time during the patient flow."
Also not built: the patient-facing Confirmation-phase-start transition message
(`PatientFlowController.ShowConfirmationPhaseStart()` exists and is tested in isolation, but
`SessionEngine.ConfirmationPhaseAdded` is a property set once with no event, so there is no
host-side hook to call it from yet) -- confirmation trials still run and are logged and
scored correctly; only the patient-facing "a few more targets" heads-up is missing. Mission
Complete's unlock fields (`newGalaxyUnlockedName`/`newShipUnlockedName`) and
`asteroidsFlownPast` are passed as null/zero rather than invented, since mission progression
(Step 16) and Scenery Director (Step 11) are not built yet.

## 2026-12-10 — Step 13b: clinician shell, production session controller, security fixes

User-directed insertion before the remaining Step 20 items: "the clinician shell and a
production session controller are required for Milestone A." Full gap audit, build, and
test results are in `docs/step_reports/step_13b.md`; only the open PROVISIONAL points and
reasoning are recorded here.

**PROVISIONAL — `idle_lock_minutes` default and schema bounds.** SPEC.md names the setting
(inactivity auto-lock) but gives no default value and no min/max. Set the default to `15`
(minutes) and the JSON Schema bounds to `minimum: 1, maximum: 120`. Reasoning: 15 minutes is
a conventional clinical-workstation idle timeout (long enough not to interrupt a clinician
mid-conversation with a patient, short enough that an unattended unlocked session doesn't
sit open for hours); 1–120 minutes rejects both "effectively always locked" and "never
locks" misconfigurations while leaving room for a slower clinic workflow. Revisit if SPEC
is ever updated to pin an exact value.

**PROVISIONAL — `app.log` size cap.** SPEC §17.6 describes the message-catalog/parameter-
allowlist rules in detail but states no size limit for `app.log` itself. Added a 10 MB
single-backup rotation (`CvLog`, `MaxLogFileBytes`) purely as an engineering safety net
against unbounded disk growth over a long-running clinic install, not because SPEC asks for
it. Revisit if SPEC is ever updated to pin an exact retention/rotation policy.

**PROVISIONAL — `ProtectedConfigLoader.NoApprovedVersionYet` on a file that already exists
on disk.** SPEC §17.8 covers "file matches its approved hash" and "file changed since
approval" but not the edge case of a file that exists in `<data_dir>` with no
`approved_config_version` row at all (e.g. a `<data_dir>` folder that predates this feature,
or one assembled by hand during testing). Chose to self-heal by auto-approving the file as
it stands, rather than throwing — reasoning: there is no tampering signal to react to (no
prior approved hash exists to compare against), and refusing to start the app over a
missing administrative record would be a worse outcome than silently establishing one. If
SPEC is ever updated to require an explicit admin action for this case instead, revisit.

**Decision — exception messages must never embed patient codes, session-id+patient-code
pairs, usernames, passwords, or key material.** Not previously stated anywhere in SPEC.md
or CLAUDE.md, but necessary to prevent exactly the kind of leak `SessionReassignmentService`
had: putting the correct target patient code inside `TypedCodeMismatchException.Message`
defeats the point of typed confirmation (a UI error-text display becomes a place to read
back the value the clinician was supposed to type blind) and risks the same value reaching
`app.log` or a crash report. Fixed message text everywhere; any data a caller genuinely
needs (role, action, counts, paths) stays on public exception properties, never composed
into `.Message`.

**Decision — `CvLog` enforces SPEC §17.6 at compile time, not by caller discipline.**
Previously `CvLog`-equivalent logging (direct `UnityEngine.Debug.Log*` calls) trusted every
call site to remember the no-identifying-data rule by convention. Redesigned so a violation
cannot compile: message ids are a closed enum, parameter keys are a closed allowlisted enum
with no patient-code/username/password/key member defined at all. `tools/check_hardcoding.py`
now fails any `Debug.Log*` call found outside `CvLog.cs` itself (tests/Editor excepted),
closing the gap where a future call site could bypass the catalog entirely.

**Decision — fast-timing test configs moved out of StreamingAssets.** Found while writing
`ReleaseBuildCleanlinessTests.cs` (the user's explicit "a release build contains no test DB
key, no test-gated code, and no `_fast.json` config" requirement): the two
`assessment_laptop_quicktest_fast*.json` files (DECISIONS.md 2026-11-27) lived under
`StreamingAssets/CogniVision/config/`, which Unity packages verbatim into every Player
build regardless of any `#if` compile guard — so the claim (made in a doc comment at the
time, never actually tested) that a release build shipped no such file was false. Moved
both files to `Tests/PlayMode/TestData/config/`, a plain folder that is not `Resources/` and
not `StreamingAssets/` and therefore genuinely excluded from any Player build. Added
`LiveSessionController.DebugConfigDirectoryOverride` (test-only, same null-safety pattern as
the pre-existing `DebugConfigFileNameOverride`) so tests can still point at the relocated
files.

**Decision — shell working directory.** The Bash tool's shell was observed resetting its
working directory to an unrelated OneDrive folder between calls this session. `CLAUDE.md`
now states the project lives only at `C:\Dev\CogniVision`; every command in this and future
sessions must `cd /c/Dev/CogniVision` first rather than assuming the previous command's
directory carried over.

**Not a decision, a correction while building this step:** `KeyboardClinicianControls.cs`
(built Step 4, never live-tested until this session, since nothing drove a real clinician
shell before now) used `InputAction.performed`, which does not reliably fire from simulated
`InputSystem.QueueStateEvent`/`InputSystem.Update()` events in batch-mode PlayMode tests —
the same bug class already found and fixed for `KeyboardResponseInput` in Step 1/8.
Rewritten to the same low-level `InputSystem.onEvent` + `ButtonControl.ReadValueFromEvent`
rising-edge pattern.

## 2026-12-10 — Step 14 finished: rehabilitation training wired into a real live session

Line 2's merged checkpoint (same one Step 15 was built on) already built and unit-tested
every standalone SPEC §19.2/19.3 piece (region weighting, per-region levels, the trial
generator, the training report builder, `analyze.py`'s training-mode guard) but, by its own
`docs/step_reports/step_14.md` draft, explicitly left three things undone: the "most recent
eligible assessment session" DB query, a real `training` key in `assessment_laptop.json`,
and any live wiring at all. Finished all three.

**Added the real `training` config key** to all four `assessment_laptop*.json` files and
their JSON Schema, with exactly `TrainingConfig.Default()`'s own already-documented
PROVISIONAL values (`confirmed_region_multiplier` 1.5, `min_region_weight_fraction` 0.05,
three `levels[]` entries) — no new numbers invented, just making the existing provisional
choice real instead of a C#-side fallback. `TrainingConfig.FromRootOrDefault` needed no
code change at all; it was already forward-compatible with this key the moment it existed.

**Built `TrainingWeightingSource.FindRegionInputs`** (`CogniVision.Data.Repositories`): the
query `TrainingWeighting.ComputeWeights` was always designed to need (per its own doc
comment, "the caller is responsible for finding... and reading that session's stored
report_json") — most recent `Session` with the same patient/eye/platform, `mode =
'assessment'`, `quality_flag != 'invalid'`, reads its `report_json`'s `regions[]`/
`confirmation_results` into the exact `RegionInput` shape `ComputeWeights` expects. 5 new
EditMode tests (no eligible session, invalid quality excluded, most-recent-not-oldest,
different eye/platform excluded, rates/confirmation status read correctly).

**Wired `mode = "training"` into `LiveSessionController`** — the only "live" session driver
that exists at all (test-gated, `#if UNITY_INCLUDE_TESTS`; there is still no production
session controller, same gap flagged in Step 12/13/15's entries). A new
`DebugModeOverride` field (same null-safety pattern as `DebugConfigFileNameOverride`)
switches the controller into a training-mode branch:
- Region + trial parameters are drawn **one trial at a time, right before it starts**
  (`TrainingTrialGenerator.Generate(1, ...)`), never pre-generated for the whole session —
  each draw must see the region's CURRENT level, which only that region's own prior-trial
  outcomes in this same session can have changed (SPEC 19.2: levels change "per region, per
  eye", trial by trial). This is a real architectural difference from the assessment path,
  which pre-builds its whole stimulus list upfront from a pre-shuffled region order.
- Every trial's outcome is fed to `TrainingLevelSessionBuffer.RecordTrial` immediately after
  it is written (both the exposure-window close path and the focus-lost invalid-trial path
  funnel through the same `WriteTrial`, so both get this for free).
- The confirmation phase is never even checked for training (SPEC 19.3) — a separate
  training-only "is the session over" check against the fixed planned trial count, not
  `_stimuli.Count` (which would be wrong for training: it grows lazily to match
  `_trialIndex` exactly, unlike assessment's pre-sized-then-possibly-extended list).
- At session end, training never calls `SessionAnalysisService.RunAndStore` (never shells
  out to `analyze.py`, per the already-documented architecture decision) — a new
  `TrainingSessionReportService.BuildAndStore` (`CogniVision.Analysis`) reads this session's
  own `Trial` rows, calls `TrainingReportBuilder.ComputeTrainingReportCore`, serializes it
  (a new `TrainingReportBuilder.BuildReportJson` — deliberately a different JSON shape than
  an assessment report's, no `screening` block at all, field names chosen to match what
  `TrainingReportViewModel.Build` (Step 13) will read once a caller wires a stored training
  report to that view-model), stores it via the same `SessionReportRepository.Insert` +
  `SessionRepository.SetReportStatus("ok")` pattern `SessionAnalysisService` uses, and
  commits the level buffer (`CommitIfNotInvalid`) — same "only if quality is not invalid"
  rule as everywhere else this buffer is touched.

2 new PlayMode tests prove this live, with real simulated Input System key events and real
frame-by-frame elapsed time (not just the already-existing unit tests of the pieces in
isolation): a training session completes, is `Session.mode = "training"`, never schedules a
confirmation/control trial, every trial is phase `"main"`, the stored report has no
`screening` block, and — the real end-to-end proof that detections actually flow into the
level buffer, not just that persisted levels stay in range — detecting every trial levels up
at least one region that the fixed test seed draws more than once.

**`training_report.disclaimer`** (added in Step 13) is now the real string-table key for
SPEC 19.1's fixed disclaimer sentence; `TrainingDisclaimerText.cs`'s constant is kept only as
a byte-for-byte regression guard and for training-mode code with no UI/string-table access
of its own (same gap as always: no clinician shell exists to show this sentence through yet).

**Still not done, same gap as Steps 12/13/15:** no production (non-test-gated) session
controller and no clinician UI to choose `mode = training` before System Check (SPEC 19.1).
This live wiring proves the Step 19 logic actually works end to end; it does not make
training reachable from a running app.

## 2026-12-10 — Step 15 finished: Line 2's data-management checkpoint merged and completed

Merged `line2-step15-14`'s WIP checkpoint into master (one trivial `CogniVision.slnx`
conflict, an auto-generated file; resolved by keeping HEAD's line and letting Unity
regenerate it on next import). Full suites green immediately after the merge itself: 299/299
EditMode, 42/42 PlayMode, 123/123 pytest, hardcoding clean, no generator drift — the
checkpoint's own real file-I/O tests (export, backup, restore-with-crash-simulation,
deletion, retention, account management, ~37 tests across `DataManagementTests.cs`) were
already comprehensive, not just "groundwork" despite the commit message's modest wording.

**What was actually still missing, found by checking against SPEC §17.7 directly rather
than assuming the merge was complete:**
1. `analysis/tools/decrypt_export.py` did not exist at all, despite SPEC naming it as the
   tool that decrypts a `.cvx` export. Built it: parses the CV-AE1 header to recover the
   salt/iteration count (never assumes today's constants), derives keys, decrypts, and
   extracts the ZIP. Prompts for the password interactively (`getpass`), never as a CLI
   argument, matching `analyze.py`'s own "key on stdin only" reasoning (SPEC 17.6). New
   `analysis/tests/test_decrypt_export.py` (5 tests): round-trip, wrong password, a damaged
   blob, and the CLI's `main()` end to end (including that nothing is written to `--out` on
   a wrong password).
2. **The visit-level screening field in exports was explicitly left out** by Line 2's own
   doc comment, because the shared function it must call (`ReportStatistics.ComputeVisitScreening`,
   SPEC 18.5 "one function, every surface") lives in `CogniVision.Analysis`, which Step 13
   built on a different parallel line and had not landed in this worktree when Line 2 wrote
   `ExportService.cs`. It has landed now (this session's own Step 13 work). Wiring it in hit
   a real architectural constraint: `CogniVision.Data` (where `ExportService` lives) cannot
   reference `CogniVision.Analysis`, because `CogniVision.Analysis` already references
   `CogniVision.Data` -- the reverse reference would be circular. Solution: `ExportService.BuildExportZipBytes`
   gained an optional `augmentReportJson` callback (sessionId, raw report_json) -> report_json,
   called right before each session's report is written into the ZIP; `CogniVision.Session`
   (which already sees both `Data` and `Analysis`) supplies the actual implementation,
   `ExportVisitScreeningAugmenter.Augment` -- finds the fellow-eye session closest in time
   to this one, checks it is within `screening.<platform>.visit_window_hours` (read from
   this session's own stored `config_snapshot`, never a possibly-different current config),
   and if so calls `ComputeVisitScreening` and adds a `visit_screening` field. Returns the
   report unchanged whenever no screening block exists (training sessions), the eye is
   `not_recorded`, or no fellow-eye session exists in the window -- matching
   `ResultsDashboardViewModel`'s own "no fellow eye -> no visit card" rule exactly, so the
   export and the dashboard never disagree about when a visit-level result exists at all.
   4 new EditMode tests (`ExportVisitScreeningAugmenterTests.cs`), real temp encrypted DB.
3. `strings/en.json`'s `export.disclaimer` key (added by this session's own Step 13 work,
   after Line 2 wrote `ExportService.cs`'s README-text constant as a documented placeholder)
   is now wired in: `BuildExportZipBytes` takes an optional `StringTable strings` and uses
   the real key when supplied, falling back to the old constant (kept, not deleted, so
   existing direct callers need not all be updated at once) only when it is not.
4. `docs/export_howto.md`, `docs/deletion_howto.md`, `docs/backup_restore_howto.md` were
   still title-only stubs from Step 0, despite SPEC §17.7 explicitly requiring each to
   explain the real procedure/responsibility to a clinician or admin. Filled in for real,
   matching exactly what the merged code actually does (the restore marker's five named
   steps and what startup recovery does at each one; what deletion does and does not
   guarantee; the plaintext-export warning sequence).

**Known gap, not Step 15 scope:** none of this is reachable from a running clinician UI yet
-- there is still no Login/Home/Settings shell (see "Step 13 UI built" entry below). These
services are complete, real, and fully tested as a backend layer; wiring buttons to them is
deferred to whichever step eventually builds that shell (see the same open question raised
in the Step 13 entry).

## 2026-12-09 — Step 13 UI built: Results Dashboard, Session Quality, Training Report, Mission
Summary card; two real bugs found via screenshots, not inferred from tests passing

Line 3's merged checkpoint (previous entry below) provided the real analysis plumbing for
Step 13 (`ReportStatistics.ComputeVisitScreening`, three Dashboard view-models) but
explicitly documented, in its own doc comments, that the actual Unity UI screens were not
yet built ("Step 12/13's remaining UI-wiring work"). Built them now: `ResultsDashboardController`,
`SessionQualityController`, `TrainingReportController` (+ a new, small `MissionSummaryViewModel`
for the Mission Summary card's own data, which no existing view-model covered), all sharing
a new `ClinicianScrollScreen` scaffold (ScrollRect + VerticalLayoutGroup + ContentSizeFitter)
since the Results Dashboard in particular has an unbounded number of rows (direction bars,
confirmation table, unlocks) that will not fit a fixed set of fractional rows the way
`SystemCheckController`'s short fixed checklist does.

**PROVISIONAL scope decision:** SPEC §13.4's full table also lists Login, Home, Patient
detail, Confirm code and Settings -- the rest of the clinician desktop shell. None of that
exists on this branch (no Login/Home scene, confirmed by search), and `PROJECT_GUIDE.md`'s
own step breakdown scopes Step 13 narrowly ("the real clinician-facing Results Dashboard,
session quality screen, and the Mission Summary game-progress card"). Built these three
screens as standalone, independently testable/screenshot-able controllers (same precedent as
Step 12's `PreviewPatientFlow` scene for screens not yet reachable through a full app shell),
not wired into any Login/Home navigation flow -- that shell is not currently assigned to any
step in the build order and is a gap worth flagging, not something to silently build now
without the user's input on when it belongs.

**Two real bugs found by actually capturing and looking at screenshots** (same discipline as
Step 12's two bugs and Step 7's three bugs):
1. **`Mask` component silently clips everything when the screenshot test's RenderTexture has
   no usable stencil attachment.** The clinician screens use a `ScrollRect` with a masked
   viewport; the first screenshot attempt (first with a `ScreenSpaceCamera` canvas, then
   after switching to the same `RenderMode.WorldSpace` + camera.Render()-into-RenderTexture
   technique already proven for every other screen) rendered completely blank except the
   camera's own clear color -- a plain `Image` placed directly on the same canvas (outside
   the masked hierarchy) rendered perfectly, isolating the bug to the mask specifically.
   `Mask` clips via the stencil buffer, which the manual capture path's RenderTexture does
   not reliably provide; `RectMask2D` clips geometry directly instead, has no such
   dependency, and is Unity's own recommended choice for a `ScrollRect` viewport unless a
   non-rectangular mask shape is needed. Switched to `RectMask2D`; fixed.
2. **The detection map (8-wedge radial chart) rendered many times its intended 340x340 size,
   overflowing the frame.** `Content`'s `VerticalLayoutGroup` has `childForceExpandWidth =
   true` (so ordinary text/bar rows stretch to the column's full width); this also force-
   stretched the detection-map container to the same full width regardless of its own
   `LayoutElement.preferredWidth`, since `childForceExpandWidth` overrides preferred/fixed
   sizes for every child. Fixed with the standard nested-layout-group technique: a new
   `ClinicianScrollScreen.AddFixedSizeCenteredContainer` wraps the fixed-size element in its
   own `HorizontalLayoutGroup` (`childForceExpandWidth = false`, centered), carving out one
   fixed-size child inside an otherwise force-expanding column.

**Deliberately not built in this step** (tracked, not silently skipped): the Export button
and the Retry button both exist and fire real C# events (`ExportRequested`/`RetryRequested`)
but do nothing yet -- the actual export (§17.7) is Step 15 scope and not merged into this
branch. Session Comparison (§13.4, marked *optional*) is not built. The detection map is a
real procedurally-generated 8-wedge radial chart (reusing the Step 9/12 SDF-texture
convention, `ProceduralUiTextures.BuildDonutWedgeFill`/`BuildDonutWedgeOuterRing`), not a
placeholder, but its soft-shading/legend styling is simpler than the reference image's
smooth blended heatmap (already an explicit, SPEC-sanctioned deviation per §13.6: "8 discrete
band-colored wedges with soft shading" is the spec'd build, not the smooth heatmap).

## 2026-12-09 — Step 13 merge: Line 3's checkpoint merged, StringTable reconciled, one real
language-scanner bug found and fixed

Line 1 (this session) merged `line1-step12` into master (fast-forward, Step 12 complete),
then merged `line3-step20-13`'s WIP checkpoint (Step 20-partial language/legal infra +
privacy/terms content + Step 13 dashboard view-models, including a real, working
`compute_visit_screening`/`ComputeVisitScreening` between-eye/visit combination function --
saved real work for Step 13). The merge itself had no file conflicts (the two lines never
touched the same files, per the parallel-execution rule).

**StringTable reconciliation** (user instruction): two independently-built loaders existed
-- this session's `CogniVision.Core.Config.StringTable` (simple, static, tuple-based
substitution) and Line 3's `CogniVision.Core.Strings.StringTable` (instance-based, a real
`{name}` template parser mirrored by `language_scan.py`, needed for the Step 20 language
scanner to validate rendered text). Kept Line 3's (more capable, already has a Python
mirror); migrated `PatientFlowController`/`SystemCheckController` and their tests to it;
deleted the duplicate and its tests. Also merged `strings/en_pending_orchestrator_merge.json`
(Line 3's staging file, created because `strings/en.json` was orchestrator-owned during the
parallel run) into the real `strings/en.json`, updated every test that referenced the
staging file to use the real one, deleted the staging file, and removed the now-dead
`StringTable.Merged` fallback method that existed only to bridge the two files.

**Real bug found while re-running the full suite after the merge** (not inferred from the
merge "looking clean" -- found by actually running pytest): the Step 20 language scanner's
patient-screen checks (`region_names`/`extra_words` in `forbidden_phrases.json`) used naive
substring containment (`needle in haystack`) instead of whole-word matching. Short region
codes like `"BR"` and words like `"age"` are literal substrings of entirely innocent English
words -- `"break"` contains `"br"`, `"message"` contains `"age"` -- so the scanner flagged
`patient.paused.message` ("Taking a short break…") as forbidden, a false positive that would
have made the language test permanently red the moment any patient-facing sentence
happened to contain one of these short substrings (extremely likely given the list includes
2-letter codes). Fixed in both `language_scan.py` and `ForbiddenPhraseScanner.cs` with a
`\bneedle\b` regex word-boundary match (identical fix mirrored in both languages, per the
project's cross-language parity convention) -- never loosened the check or the forbidden-word
list itself, found and fixed the actual bug in the matching logic.

## 2026-12-09 — Step 12 screenshots caught two real bugs (not inferred from tests passing)

Same project pattern as Step 7's three bugs (DECISIONS.md 2026-11-25): "found only because
an actual screenshot was captured and looked at, not inferred from the test passing." Both
below were invisible to the PlayMode tests (which checked `CurrentState` transitions and
text content, both of which were already correct) and only showed up as visibly broken
screenshots.

1. **Screen GameObjects leaked across tests, bleeding into later screenshots.**
   `PatientFlowController.CreateScreen` created each screen (Welcome, Countdown, etc.) as an
   independent root-level GameObject, never parented under the controller itself. A test's
   `TearDown` destroying the controller's own GameObject therefore never destroyed the
   screens it built, so later tests (and the screenshot capture) ran in a scene still full of
   previous tests' leftover, supposedly-inactive screens at the same world position --
   `SetActive(false)` was being called correctly, but on screens nobody ever cleaned up, so a
   NEW controller's `ShowOnly` call only ever affected its OWN ten screens, leaving old ones
   from earlier tests simultaneously visible. Fixed by parenting every screen under the
   controller's own transform in `CreateScreen`, and removing `SpatialPanel.Build`'s
   `transform.SetParent(null, false)` (unnecessary -- world position/rotation are set
   explicitly regardless of parent, so it was only getting in the way of correct ownership).
2. **`Transform.Find` paths were wrong.** `ShowMissionComplete`/countdown-number/calibration-
   caption code searched for `"Content/X"`, but `SpatialPanel`'s actual hierarchy is
   `PanelCanvas/PanelContent/X` (`Content` is a C# property name, not a GameObject name).
   This silently returned `null` and the dependent code threw `NullReferenceException` the
   moment it ran (`ShowMissionComplete`, the screenshot capture) -- never a quiet wrong value.

**Known, non-blocking layout gap (not fixed, logged instead):** buttons on several screens
visually extend slightly past the panel's rounded bottom edge (still fully visible and
clickable, not a functional defect) -- needs a follow-up visual-layout pass once there is
time to iterate on exact anchor/padding values, not chased further right now given the
schedule. Also still true from the earlier Step 12 entry: `SpatialPanel`'s background blur
is not implemented, Instructions' icons are text-only, and the production (non-test-gated)
live-session hand-off is still open.

## 2026-12-09 (mid-morning) — Deadline moved to 2026-12-16; back to one line

**Deadline:** moved again, from 2026-12-10 to **2026-12-16**. Full schedule (see
`docs/PROGRESS.md`'s DEADLINE note for the authoritative version): Milestone A
(Steps 12/13/15/14/20-partial, Windows build+E2E+DEMO_GUIDE) by evening 2026-12-11, then a
mandatory STOP to hand the user `docs/HUMAN_CHECKS.md`; Milestone B (16, 11, 18, 17, 19,
rest of 20) by evening 2026-12-14; 2026-12-15 is the full §22.1 checklist with evidence;
2026-12-16 is spare.

**Execution mode:** back to a single line. The 2026-12-08/09 three-line git-worktree
parallel experiment is dropped — its entire reason (racing an hours-away deadline) no
longer applies with six more days available, and single-line execution removes the real
risks that experiment surfaced (GPU contention on concurrent rendering tests; the
account-wide rate limit hitting two subagents at once). Lines 2 (`line2-step15-14`, WIP
checkpoint `581f6d1`) and Line 3 (`line3-step20-13`, WIP checkpoint) are not resumed as
subagents; their work is absorbed into master one checkpoint at a time, when this session's
single line of work reaches Step 13 (Line 3's checkpoint) and Steps 15/14 (Line 2's
checkpoint), each merge followed by a full green suite run on master before continuing.
The worktrees are removed once their work is merged in, not before. The GPU lock directory
(`C:\CogniVisionGPULock`) was confirmed absent — nothing was left behind to clean up.

**Still true, unchanged:** same exit criteria per step, same security rules, same
PROVISIONAL-decision protocol for SPEC ambiguity, same status-update cadence, same
demo-readiness rule at every merge to master.

## 2026-12-09 — Step 12: screens built, production session hand-off still open

**What's deferred, and why.** `PatientFlowController` builds every required patient screen
(SPEC §13.2) with real content, real string-table text, and real keyboard navigation. Three
things are explicitly NOT solved by it, each a deliberate, tracked choice rather than a
silent gap:
1. **Production live-session hand-off.** `LiveSessionController` (the actual trial engine --
   timing, confirmation phase, results) is gated `#if UNITY_INCLUDE_TESTS` and creates its
   own disposable dev-only encrypted DB with an embedded test key (Step 8 review finding:
   embedding a key in a class that could ship in a release build). `PatientFlowController`
   exposes `GameplayShouldStart` precisely so this hand-off can be wired later without
   reworking the screen flow, but connecting a *production* (non-test-gated, no embedded
   key, real patient/eye/mode from the real login+consent flow) session engine to these
   screens has not happened yet. This must be resolved before the Milestone A "Windows
   build + one full end-to-end session" item, not after -- that item is impossible while
   the only live engine is test-gated.
2. **SpatialPanel's background blur** (`spatial_ui.panel_blur_px`) is not implemented --
   see `SpatialPanel.cs`'s own doc comment. Everything else in SPEC §14.2's panel paragraph
   (distance, rounded corners, tint/opacity, rim, contact shadow, idle float) is real.
3. **Instructions' three icon steps are text-only** (no icon asset pipeline exists yet in
   this all-procedural project) and the galaxy-card arc layout is implemented for the
   general case but only ever renders a single centered card, because the catalog has one
   galaxy until Step 16/18.

None of these are safety, security, or SPEC-correctness gaps -- they are visual-polish or
later-step integration items, explicit here so nobody mistakes "screens exist" for "a
patient can actually run a session through them."

## 2026-12-09 09:33 — Deadline corrected (2026-12-10, not 2026-12-09 14:00); rate limit
paused Lines 2/3; revised plan

**Deadline:** 2026-12-09 14:00 was only an internal target the user set earlier; the real
deadline is 2026-12-10. This removes the hour-by-hour time pressure that drove the 3-line
parallel decision below, but the parallel work already in flight is kept rather than
unwound (real, compiling progress on two lines; unwinding it would waste it for no reason).

**Rate limit:** at 09:33, both background subagents (Line 2 and Line 3) hit the same
shared-account API rate limit simultaneously and stopped mid-task (reset time: 2026-12-09
20:40). Per the standing rule, neither was retried. Their uncommitted work was verified to
compile (0 errors each) and checkpointed: `line2-step15-14` @ `581f6d1`, `line3-step20-13`
@ (see git log) — **both marked WIP, not finished steps**, in `docs/PROGRESS.md`'s PARALLEL
EXECUTION section, so neither is mistaken for done work. Full suites were never run on
either checkpoint.

**Revised plan:** Line 1 (this session) finishes Step 12 fully (its own full suites green),
merges to master, then personally takes over Step 13 (merging Line 3's checkpoint into
master first, full suites green after that merge, reconciling the two independently-built
StringTable loaders into one), then Step 15 and Step 14 the same way using Line 2's
checkpoint. Lines 2/3 as separate subagents stay paused until 20:40, then resume only
whichever of those steps Line 1 has not already absorbed, capped by whatever concurrency
the rate limit allows at that time.

**New standing rule:** at every merge to master from now on, master must be demo-ready --
launch and run one full session end to end with whatever exists at that point --
and `docs/DEMO_GUIDE.md` must reflect exactly what can honestly be shown right now, so a
real demo exists on 2026-12-10 even if Milestone A's full scope is not finished by then.

## 2026-12-08 — Switched to 3-line parallel execution (git worktrees) for Milestone A

**Decision:** after Step 10, gave the user a numeric estimate for the rest of Milestone A
(Steps 12, 13, 15, 14, partial 20, Windows build+E2E+DEMO_GUIDE): 50 hours of work at
Step 10's own measured rate (8.08h for its scope), against 18.7 hours of calendar time left
to the 2026-12-09 14:00 deadline — honestly past the deadline under any pacing assumption.
User asked to assess parallelizing with git worktrees (separate Unity project copies so
batch-mode runs don't lock each other) before accepting that. Assessed: git-worktree
isolation is sound; main risk is GPU/render-device contention across concurrent Unity
batch-mode instances (we had just root-caused exactly this failure shape — a wrongly-used
`-nographics` flag, not contention, but the symptom, `RenderTexture.Create failed`/null
graphics device, is identical to what real contention would produce) and increased
rate-limit exposure (one subagent already hit a rate limit during Step 10 alone). Best-case
parallel critical path ≈ 22h (longest line 17h + the unavoidably-serial final Windows
build/E2E/DEMO_GUIDE step, 5h) vs 50h serial — real but partial savings; still past the
deadline either way, by roughly half a day (optimistic) to several days (realistic, after
contention/rate-limit friction), vs 4-5 days late if serial.

**User approved parallelizing**, with explicit safety rules (see `docs/PROGRESS.md`'s
"PARALLEL EXECUTION" section for the exact mechanics): a GPU mutex so only one line renders
at a time (a failure is only accepted as real after a re-run with the lock held — never
dismissed as contention without that proof); pause (don't retry-loop) on a rate limit, drop
to fewer lines if it keeps happening; shared generated/config/string files owned by one
session only; one line merges into master at a time, full suites green on master after
each merge, never merge red; same exit criteria and security rules as every prior step.

**Lines:** Line 1 (`C:\Dev\CogniVision`, branch `line1-step12`) = Step 12, driven directly
by the orchestrating session. Line 2 (`C:\Dev\CogniVision-line2`, branch `line2-step15-14`)
= Step 15 then 14, a background subagent. Line 3 (`C:\Dev\CogniVision-line3`, branch
`line3-step20-13`) = Step 20-partial then 13, a background subagent. All branched from
master @ `37045d9` (Step 10's final commit), each with its own imported Unity Library and
Python venv (confirmed working: two concurrent `-nographics -quit` imports and two
concurrent EditMode runs against separate project copies under the one Unity licence both
succeeded with 0 errors before the lines were briefed).

## 2026-12-08 — Two small Step 10 confirmation-retest choices SPEC leaves open

**Control-trial region distribution.** SPEC §18.2 says control trials are "drawn from
unflagged regions" but not how they are distributed among them. Used the same even-spread
formula as main-phase region allocation (`RegionAllocator.AllocateCounts`), restricted to
the unflagged-region subset — consistent with the stated purpose ("the patient cannot
predict from the trial count alone whether a region is being retested"): an even spread
gives no region a statistically distinctive count.

**Confirmation-phase transition message is not logged as a `SessionEvent`.** SPEC §18.2
point 5 requires a patient-facing transition message, but that UI does not exist yet
(patient-facing screens are Step 12, same deferral the Step 10 SPEC row itself states).
`SessionEvent.event_type`'s CHECK constraint (Step 6 schema) has no transition-marker value;
widening it for a message that has nothing to display yet was judged out of scope for this
step. `LiveSessionController.DebugConfirmationPhaseAdded` stands in as the observability
hook for tests until Step 12 builds the real screen. Needs no mentor review (not a clinical
or safety choice) but flagged here so Step 12 remembers to add real logging alongside the
real screen if SPEC intends one.

## 2026-12-08 — PROVISIONAL (needs mentor review): wording for two screening reason strings

**Decision:** SPEC §18.5 gives exact example wording for most REPEAT_TEST/FURTHER_TESTS_RECOMMENDED
reasons ("Assessment quality was INVALID", "Not enough valid trials in the upper half...",
"Confirmed reduced detection in Bottom-left", etc.) but does not give exact wording for the
REPEAT_TEST trigger "any flagged region's confirmation status is INCONCLUSIVE" (§18.5 rule 1).
Chose: `"Confirmation result for {Region} was inconclusive"` (one entry per INCONCLUSIVE
region, canonical order). Recorded in `testdata/screening_fixture_01.json`'s
`reason_ordering_convention` note and used identically by both the Python and C#
implementations (golden-fixture tested, so at least internally consistent even if the exact
wording needs a later change).

**Reason this is safe:** purely descriptive, no diagnosis/probability language, consistent
with every other fixed reason string's tone; a later wording change is a one-line fixture +
format-string edit in both languages, not a logic change.

**Needs mentor review:** confirm this exact sentence (or supply the intended one) before
real clinical use. Added to `PROJECT_GUIDE.md`'s open questions.

## 2026-12-08 — RESOLVED (was PROVISIONAL): Migration0002 backfill for Session.eye uses a
"not recorded" sentinel, never guessed as left/right

**Original decision (superseded):** SPEC §22's Step 10 row says the migration adds
`Session.eye`, but does not say what a pre-existing Session row (one logged before `eye`
existed) should get. First attempt backfilled an arbitrary `'left'` — flagged PROVISIONAL
for mentor review.

**User correction (2026-12-08):** old sessions must never be guessed as left or right. Fixed:
added a third `session_eye` enum value, `'not_recorded'`; Migration0002 now backfills to
`'not_recorded'` instead of `'left'`; `SessionRepository.Create` throws if asked to write
`'not_recorded'` for a *new* session (it is a schema-level sentinel only, never a real
clinician choice). `'not_recorded'` sessions are excluded from the §18.5 screening result and
the between-eye comparison (Step 10 part 3 implements this exclusion in `analyze.py`/
`ReportStatistics.cs`) and shown as "Eye not recorded" wherever a report names the eye.

**Still true:** every database that exists anywhere right now is disposable dev/test data
(see the "Data note" entry below) — never a real patient's session — so this backfill never
mislabels a real person's data either way; the correction is about the right general pattern
for a future migration with the same shape, not about any present risk.

## 2026-12-08 — Switch to CONTINUOUS MODE; build order reordered for a deadline-driven demo

**Decision:** User set a deadline (complete product by evening of 2026-12-09, final
check/demo 2026-12-10) and switched from MANUAL MODE (stop for approval between every step)
to CONTINUOUS MODE (build every remaining step in order without waiting). The *build order*
was also changed from SPEC §22's plain numeric sequence to a reordering that produces a
complete, demo-ready, end-to-end product as early as possible ("Milestone A": Steps
10, 12, 13, 15, 14, partial 20, Windows build + demo guide), with everything else
("Milestone B": Steps 16, 11, 18, 17, 19, rest of 20 + full §22.1 checklist) after.

**Reason:** nothing in the SPEC is dropped, simplified, or lowered in quality — only the
*order* changes, so that whatever is finished at the deadline is a working whole rather than
several disconnected pieces (e.g. having Step 18's three extra galaxies built but no export/
backup, or training sessions built but no screening result card to show a clinician).

**Consequence for standing quality rules:** the independent-reviewer-subagent milestones
(`docs/PROGRESS.md` quality rule 3, after Steps 8/12/13/15/18/20) still apply, but now trigger
in the *reordered* sequence — e.g. the "after Step 15" review happens once Step 15 is built
in this new order, which is earlier in calendar time than Step 18's review, even though 15
is SPEC-numbered before 18 already. No milestone is skipped or merged.

**Where a later step's feature is needed earlier:** built correctly and minimally for what's
needed now, not faked. E.g. Step 12 (Milestone A) needs a "Galaxy Selection" screen before
Step 16 (Milestone B, mission progression/unlocks) exists — Step 12 builds it correctly for
the one galaxy that exists (Lunar Frontier) with real data from `galaxy_catalog.json`, and
Step 16 extends it later (more galaxies, real unlock state) without rewriting it. No
hardcoded "galaxy 1 of 1" or placeholder unlock logic.

**Feasibility flagged to the user at the time of this decision, honestly:** the full
Milestone A list (5 steps including two full UI builds, one of them a clinician-facing
analysis dashboard, plus a Windows build and demo guide) by 2026-12-09 14:00 is tight but
judged achievable if no major unexpected bug consumes a full step's budget, same pattern as
Steps 0-9. Milestone B (3 more galaxies with independent luminance validation each, plus the
full §22.1 manual-heavy release checklist) is explicitly NOT expected to fully fit before
2026-12-10 and will be reported honestly as in-progress if so, per the user's own "tell me at
once if A is at risk" instruction.

## 2026-12-08 — Data note: the sRGB/linear shader fix does not affect any stored data

The 2026-11-28 shader fix (ShaderLab `Color`-type properties being auto-gamma-decoded,
`CvFixedUnlit.shader`/`CvSolidUnlit.shader` changed to `Vector`) changes only how
`brightness` maps to **rendered pixel colour** — a presentation-layer concern. It does not
touch `Trial.brightness` or any other stored column: the config-sampled brightness value is
written to the database exactly as drawn, before and after the fix, unchanged. No stored
session data of any kind needed migration or correction because of this fix.

The only sessions that exist in this project at all so far are disposable per-run dev/test
databases created by `LiveSessionController`'s own throwaway key (Step 8) and automated test
fixtures — there is no persistent patient data store yet (that begins at Step 10+ with the
real login/keystore path, per the Step 8 note already in this log). So as a practical
matter: **every session stored before this fix was development/test data only, created and
discarded within a single debugging or test run, never a session a clinician could see or
rely on.** Nothing needs to be re-run or corrected retroactively.

## 2026-11-28 — Step 9: Lunar Frontier environment, and a real shader color-space bug

Built the real cockpit/starfield/Moon/target-set environment (SPEC §22 Step 9, §5.2, §5.3,
§11.5, §11.6, §11.8, §14.1). Full narrative in `docs/step_reports/step_09.md`. Decisions not
already covered there:

- **Real bug: ShaderLab `Color`-type properties are auto-gamma-decoded by Unity in Linear
  color space.** `CvFixedUnlit.shader` and the new `CvSolidUnlit.shader` both declared
  `_Color ("Color", Color)`; every brightness-scaled value set via `material.SetColor(...)`
  was silently sRGB-decoded before reaching the shader, so `brightness * baseColor` was never
  the literal linear multiply SPEC §5.2/§11.8 assume. Found by Step 9's own target-consistency
  test, which requires that exact relationship; the measured value matched an sRGB decode of
  the expected value to within 1%, confirming the cause rather than guessing. Fixed by
  changing both shaders' `_Color` property type from `Color` to `Vector` (plain numeric data,
  no implicit conversion) — the correct fix is at the property-type level, not by pre-
  compensating the literal values call sites pass in. This also required fixing Step 7's
  `TargetLuminance_ScalesWithBrightness_AndIgnoresSceneLighting` test, whose old gamma-space
  readback had been passing only by coincidence (tolerance wide enough to swallow the
  distortion), not because the underlying math was correct — it now reads back in linear
  space and checks the true ratio.
- **`TargetAsteroidPlaceholder` moved onto `SceneLayers.FixationLayer`** (the same always-
  on-top overlay camera `FixationTarget` uses), rather than relying only on
  `CvFixedUnlit.shader`'s own ZTest-Always/Queue-Overlay trick. This project's own history
  (the original fixation "always on top" fix) already found that trick unreliable under
  URP's Render Graph once real competing opaque geometry shares the base camera — which
  Step 9's cockpit frame is the first to introduce. Moving the target to the proven overlay
  path avoids reintroducing that same class of bug now that the precondition for it (real
  opaque scene geometry) finally exists.
- **Cockpit rim is a few edge pixels, not a thick border, and this is correct, not a bug**:
  the laptop display profile's actual camera FOV is only ~0.5° wider than the configured
  `cockpit_window` clear-window angles, so the frame's visible sliver (inner edge pinned to
  the clear-window boundary, same boundary the §11.6 raycast test checks) is necessarily
  thin. Confirmed correct by the passing raycast test, not just by appearance; left as-is
  rather than fattening the frame in a way that would either violate the clear-window
  contract or require faking a different FOV than the real profile reports.
- **Starfield distribution is full-sphere, not frustum-biased** (SPEC §5.3 only requires
  streaming outward under a brightness cap for Step 9; a denser, camera-facing distribution
  is a deferred polish item, see the step report's "What I did not test").
- **`GalaxyCatalog` startup validation is scoped to what has a real asset pipeline today**
  (galaxy/mission/rocket-skin cross-references only) — mission events, scenery categories
  and intro/outro sequences are not existence-checked until Steps 11/16 build something real
  to check them against. Checking fields no step has populated yet would either be a
  trivial always-pass (no value) or require fabricating placeholder "assets" with no actual
  content behind them, which §14.6 and this project's own anti-placeholder stance both argue
  against.

## 2026-11-28 — SPEC v2.13 clarification: exports and the dashboard share one visit-result code path

User-requested, approved right after v2.13: the visit-level screening result and the
between-eye check are computed on demand (§18.5), not stored — but that was under-specified
for exports and any future printed report. Clarified: the Results Dashboard, encrypted/
plaintext exports and any future printed report **all call the exact same shared function**
(§17.7, §18.5, §22 Step 13/15) — never a separate implementation, never re-worded. A new
test (§23.5) proves the dashboard and export code paths produce byte-for-byte identical
`result`/`reasons`/wording for the same fixture pair of sessions.

## 2026-11-28 — SPEC v2.13: glaucoma screening result, VR readiness, future-model prep

Full plain-language summary: `docs/spec_changes_v2_13.md`. Docs-only change; no code,
schema, or shipped config touched. Key decisions not already covered in that summary:

- **Screening thresholds (`screening.<platform>.*`) are first-pass engineering values, not
  clinically validated.** They need review by the project's faculty guides or an eye doctor
  before any real screening use. Every screening result says so on screen (SPEC §20); this
  is the same category of open item as the SPEC v2.12 assessment-timing defaults.
- **The between-eye/visit screening combination is computed at dashboard display time, not
  stored.** Considered adding a new "Visit" table or a stored visit-level result, but
  rejected it: a session can be reassigned, discarded or deleted, and a stored visit result
  would then need invalidation logic with no clear trigger. Recomputing from the two most
  recent same-visit per-eye reports at display time is simpler, always current, and avoids
  a schema concept (a persisted "visit") the rest of the schema doesn't otherwise have.
- **`Patient.follow_up_outcome` is write-mostly and never an input to anything the app
  computes.** This was a deliberate design constraint, not just a default: the app must
  never create even the appearance of using the eventual diagnosis to tune or validate its
  own screening logic in this version, since the thresholds are explicitly unvalidated and
  doing so would blur the line between "pending future offline research" and "an
  undisclosed feedback loop in a decision that recommends referring someone to an eye
  doctor." The SPEC states this explicitly (§18.5, §21) and a test proves it has zero effect
  on the computed result (§23.5).
- **The VR headset step is deliberately left unnumbered in §22**, rather than inserted at a
  fixed position, specifically to avoid forcing yet another full renumbering of the build
  order (as v2.12 already had to do once) before there is even a headset to build against.

## 2026-11-27 — Four queued pre-Step-9 fixes (code, each committed separately)

Fixes recorded in `docs/PROGRESS.md` "Queued fixes" after Step 8's commit, done once SPEC
v2.12 was approved:

1. **Manual quicktest timing.** `assessment_laptop_quicktest.json` (the config
   `LiveSessionController._configFileName` defaults to, i.e. what the real Editor scene
   runs) now uses real SPEC 3.1 timing (`exposure_ms_range [500,1500]`, `response_grace_ms
   200`, `timeout_ms 2000`, `inter_trial_interval_ms [800,1500]`), still 8 trials. A new
   `assessment_laptop_quicktest_fast.json` keeps the old fast values, used only by automated
   PlayMode tests via a new `LiveSessionController.DebugConfigFileNameOverride` field (same
   pattern as the existing `DebugIsApplicationFocusedOverride`).
2. **Stray presses shown.** The Step 8 debug results screen now prints the stray-press
   count (already tracked internally for the quality flag, just never displayed). New test
   `LiveSession_PressesBetweenTrials_AreCountedAsStrayAndChangeNoTrial` presses continuously
   at a cadence shorter than the fast config's inter-trial window, so several presses land
   between trials; asserts at least one `stray_press` event, zero invalidated trials, at
   least one still-correctly-detected trial, and that the displayed count matches the
   logged event count.
3. **Per-direction results shown.** The debug results screen now lists, per canonical
   region, shown/detected/missed/late counts read directly from the stored report JSON
   (never recomputed in C#, so this debug text can never disagree with `analyze.py`), plus
   the missed-response summary sentence from `missed_pattern` when any trial went
   not-detected.
4. **Lockout timing side-channel fixed.** `KeystoreService.TryLogin`'s locked-known-account
   path used to return immediately, answering faster than the unknown-username path (which
   burns a dummy PBKDF2 derivation) -- a timing side-channel that could reveal a username is
   registered even though it's locked. Extracted the dummy-work logic into
   `BurnDummyPbkdf2Work` and call it from both paths. New test
   `LockedKnownAccount_BurnsDummyPbkdf2Work_NotNearInstant` asserts the locked path now takes
   over 100ms (real PBKDF2 derivation time, ~800ms per the measured Editor CNG timing),
   not a near-instant return. This supersedes the "accepted gap" note in the Step 8
   independent review (`docs/reviews/review_after_step_08.md`, finding 4) and the matching
   entry below (2026-11-27, "First independent review") — the gap is now closed, not just
   documented as accepted.

Full suites (EditMode/PlayMode/pytest/hardcoding/drift) run once after all four, per the
user's fast-inner-loop instruction; each fix still got its own targeted compile-only check
and test run during development. All four committed separately, as requested.

## 2026-11-27 — SPEC v2.12 review fixes

User-reviewed and approved v2.12 with three fixes, all docs-only:
1. **Wording conflict fixed.** The opening "what this product is" paragraph is explicitly
   marked as developer framing, not user-visible wording; §20 now states the distinction
   directly (developer docs may say "visual field test", the app itself never does). The
   intro sentence that said the prototype "does not provide personalized vision training"
   was reworded — it directly contradicted the new §19 rehabilitation training feature.
2. **Confirmation edge case resolved.** §18.2: if every region is flagged, zero control
   trials are added (no unflagged region exists to draw one from) — not a reduced count,
   not a substitution from a flagged region. Test added to §23.5.
3. **Open questions triaged** (full detail in `docs/spec_changes_v2_12.md` §7): the privacy/
   terms-of-use adult-framing question was resolved directly in §14.6 (explicit content
   requirements added, even though the screen itself isn't built until Step 20). The
   timing defaults (§3.1) and the confirmation/training numeric defaults are **not**
   resolved — deciding clinical/engagement parameter values without supervisor input would
   be exactly the kind of unilateral improvisation CLAUDE.md says to ask about first. Both
   are left as explicitly flagged "provisional, needs supervisor review" in the SPEC, and
   reported to the user as open rather than guessed at.

## 2026-11-27 — SPEC v2.12: adult patients, one eye per session, confirmation retest, rehabilitation training

Full plain-language summary: `docs/spec_changes_v2_12.md`. Record here only the decisions and
process notes that summary doesn't already cover.

- **Build order renumbering supersedes earlier step references.** v2.12 inserts two new steps
  (per-eye/adult/confirmation after old Step 9; rehabilitation training after the dashboard
  step), renumbering everything after Step 9. The mapping is in SPEC §22's header note:
  old 9→9, old 10→11, old 11→12, old 12→13, old 13→15, old 14→16, old 15→17, old 16→18,
  old 17→19, old 18→20. **Any earlier DECISIONS.md entry or step report that says "Step 11"
  for the real login/keystore path (the note that `LiveSessionController` must not be reused)
  now means new Step 12** (Patient-facing screens) under this renumbering — the requirement
  itself (use the real login/keystore path, never the test-only controller or its test DB key)
  is unchanged, only the step number that will implement it.
- **This was a docs-only change.** No code, schema migration, or config file was touched.
  Steps 0–8 remain built and committed exactly as before; the schema/config additions
  described in SPEC §4, §18, §19 (Session.eye, Session.mode=training, Trial.phase,
  patient_consent_recorded rename, TrainingRegionLevel, confirmation/training config blocks)
  are specification only until the new Step 10 and Step 14 actually implement them.
- **Config field layering kept deliberately simple:** `confirmation.*` and `training.*` live
  in the same `assessment_laptop.json` file as the rest of the assessment config, rather than
  a separate file, since they are still per-platform tuning values with the same validation
  and `config_snapshot`/`ApprovedConfig` machinery (§17.8) as everything else in that file.
- **`§18`/`§19`** (previously "(reserved)") were used for the new Confirmation Retest and
  Rehabilitation Training content specifically so no later section had to be renumbered —
  only the build-order table in §22 needed renumbering.
- Timing defaults (`exposure_ms_range`, `response_grace_ms`, `timeout_ms`,
  `inter_trial_interval_ms`, SPEC §3.1) are **unchanged and provisional** for the adult
  population — they were tuned without adult-specific validation. Must be reviewed with the
  project supervisor before any clinical use; flagged directly in SPEC §3.1.

## 2026-11-27 — Step 8 pre-commit checks: Editor Play-mode confirmed; Step 11 must not reuse the test controller

**Editor workflow confirmed, empirically, not just by reasoning about `UNITY_INCLUDE_TESTS`.**
After gating the entire `LiveSessionController` class behind `#if UNITY_INCLUDE_TESTS` (finding
1 of the independent review, above), re-ran a genuine compile-only Editor pass
(`Unity.exe -batchmode -projectPath ... -logFile batchmode-compileonly.log`, no `-runTests`, no
`-nographics` concern since this is just a compile) and grepped the log for `error CS`: zero
errors, and the `PlayMode` test assembly (which directly references `LiveSessionController`)
compiled cleanly in that same pass. A normal Editor session that opens the project and presses
Play runs exactly this same kind of compilation (not a test run), so this is direct evidence,
not just citing Unity's documented behavior, that `Step08LiveSession.unity` still opens and
plays in the Editor with the class gated this way. Full EditMode (165/165) and PlayMode
(16/16) suites, which also compile and load this same code, both still pass at 0 failed/0
skipped after the gating change, reinforcing the same point.

**Step 11 must not reuse `LiveSessionController` or its test database key.**
`LiveSessionController` exists only to prove the Step 8 live vertical slice end-to-end
(fixture-driven 8-trial quicktest, a hardcoded disposable `_testKeyHex` for a throwaway DB
deleted in `OnDestroy`, dev-only Python paths under `analysis/.venv`). None of that is a real
login flow. Step 11's production session flow must go through the real
`KeystoreService`/`Authorization` login path to obtain the MK (never the test key), and must
use the config's real `analysis.python_path`/`script_path` (never the dev-only `.venv` path
this controller hardcodes). `LiveSessionController` and its scene stay dev/test-only tooling,
not a template to extend.

## 2026-11-27 — First independent review (after Step 8): findings and disposition

Full review at `docs/reviews/review_after_step_08.md` (quality rule 3's first milestone,
covering Steps 0-8). Summary and what was done with each finding:

1. **Medium, fixed.** `LiveSessionController.cs` had a hardcoded 64-hex-char throwaway DB
   key, and only its debug accessor members (not the class itself) were gated behind
   `#if UNITY_INCLUDE_TESTS` — so the class and the key literal would compile into a real
   release build if the script/scene were ever included there. Also: `check_hardcoding.py`
   could not see the literal at all (its numeric-literal regex requires a digit run bounded
   by non-word characters; every digit in a hex string is letter-adjacent). Fixed both:
   gated the **entire** `LiveSessionController` class behind `#if UNITY_INCLUDE_TESTS`
   (confirmed this does not break the user's "open the scene and press Play in the Editor"
   workflow, since `UNITY_INCLUDE_TESTS` is defined for the Editor and development player
   builds generally, not only while tests are actually executing); and added
   `HEX_STRING_LITERAL_RE` (`"[0-9a-fA-F]{32,}"`) to `check_hardcoding.py` as a new,
   independent finding category. Re-ran the checker: it now correctly flagged the literal,
   confirming the gap is closed; the line now carries a reviewed `allow-literal:` comment
   since the key itself is fine (a disposable per-run key for a DB that's deleted in
   `OnDestroy`, never real patient data) once the class is properly gated out of releases.
2. **Low, fixed with a comment.** The dev controller hardcodes the analysis venv's
   `python.exe`/`analyze.py` paths instead of the loaded config's `analysis.python_path`/
   `script_path`. Left the behavior as-is (the config values, "python" on PATH and a
   deploy-relative path, are not reliable for an in-repo dev session and would silently
   break the Editor workflow on a machine without a global `python` that has matplotlib
   installed) but added an explicit comment explaining why, so this is never mistaken for
   the right pattern to copy into real production wiring later.
3. **Low, accepted as documented risk, not independently re-verified.** The reviewer
   correctly notes `UNITY_INCLUDE_TESTS` release-exclusion rests on Unity's own documented
   behavior, not an empirical build-and-check in this repo. Accepted without a dedicated
   proof build: (a) this is well-established, version-stable Unity behavior, not something
   specific to this project's configuration; (b) `Step08LiveSession.unity` is not in
   `EditorBuildSettings` today, so it structurally cannot ship in any real build of the
   actual game regardless of this define. Revisit at Step 18's release checklist, which
   does involve an actual release-configuration build.
4. **Informational, not changed.** A login attempt against an *already* locked-out known
   account returns immediately without the dummy-PBKDF2 work or failure-buffering that
   unknown-username attempts get, which could in principle let a timing-sensitive attacker
   distinguish "locked" from "wrong password, not locked" for a known username. SPEC §17.5
   only specifies the dummy-work requirement for unknown usernames, and the stated threat
   model (SPEC §17.2) excludes an attacker capable of this kind of precision timing attack.
   Not changed, since adding new security behavior beyond what SPEC specifies is exactly
   the kind of improvisation CLAUDE.md says to ask about first, not do unilaterally. Noted
   here as a known, accepted gap for future reference.
5. **Informational, not changed.** `SessionAnalysisService`'s failure path surfaces raw
   Python stderr verbatim in the (temporary, diagnostic-only) results text. Confirmed
   `analyze.py` only ever writes fixed-shape, non-identifying diagnostics to stderr, so this
   is not a current leak, but nothing tests that invariant going forward. Left as-is for
   this temporary Step 8 screen; worth a guard test once the real Results Dashboard (Step
   12) has a permanent error-display path to test against.

## 2026-11-26 — Fast inner-loop workflow (process change, user instruction)

While debugging or building, do NOT run the full EditMode/PlayMode suites for every change.
Instead: (1) a compile-only check (`Unity.exe -batchmode -nographics -quit -projectPath ...
-logFile ...`, no `-runTests`, then `grep -c "error CS"` the log), and (2) `-testFilter` to
run only the tests related to the change. Run the FULL suites (EditMode, PlayMode, pytest,
hardcoding, drift, language test) only once at the end of a step, before the report. This
cut iteration time from several minutes per check to under a minute for most changes.

## 2026-11-26 — Two real bugs found via user-directed investigation, not left as flakes

**1. PBKDF2 was genuinely 10-13x too slow, not a flaky timeout.** `CryptoCvAe1Tests` and
`SecurityTests.FirstRunSetup_ThenLogin_Succeeds` were occasionally exceeding NUnit's 180s
default timeout. The user correctly refused to accept "system load" as an explanation and
asked for a direct measurement: one 600,000-iteration PBKDF2-HMAC-SHA256 derivation via
.NET's `Rfc2898DeriveBytes` (a managed HMAC loop under Unity's Mono runtime) took
**10.4-11.3 seconds**. Fixed by deriving via Windows CNG instead (`Pbkdf2Native.cs`,
`BCryptDeriveKeyPBKDF2` in `bcrypt.dll`, P/Invoke, same pattern as the existing
`DpapiProtector.cs`), with the **same iteration count** (never lowered) and verified
byte-for-byte against the same OpenSSL-generated `testdata/crypto_vectors.json` this
project already uses as its independent reference. Measured after the fix: **801 ms** in
the Unity Editor (`Pbkdf2PerformanceTests`, a permanent regression guard asserting under 2
seconds). The managed `Rfc2898DeriveBytes` path was removed outright, not kept as a
fallback -- Windows CNG is a native OS API call, not Mono-JIT-dependent, so there is no
reason to keep a slower managed alternative on a Windows-only app (SPEC 2.1).

**2. The live input path was silently dropping every response, not a timing-window miss.**
The first live PlayMode screenshot showed "Detected: 0, Missed: 8" despite continuous
simulated Space presses throughout the session. Diagnostic logging showed
`KeyboardResponseInput.OnPerformed` (the `InputAction.performed` callback) never firing at
all -- zero times across ~70 queued press/release cycles. Root cause, found by re-reading
this project's own Step 1 history: Step 1 already discovered that `InputAction` callbacks
do not reliably fire from events injected via `InputSystem.QueueStateEvent` + `Update()` in
this environment, which is exactly why `InputTimingTests` deliberately uses the low-level
`InputSystem.onEvent` API instead of an `InputAction` -- `KeyboardResponseInput` was simply
never updated to the same proven pattern, and nothing had exercised it with real simulated
input until this step. **First fix attempt** (setting `InputSystem.settings.
backgroundBehavior = IgnoreFocus` and the Editor-only `editorInputBehaviorInPlayMode`) was
a reasonable hypothesis but did not work -- confirmed via the same diagnostic logging
showing zero firings even with those settings changed. **Working fix:** rewrote
`KeyboardResponseInput` to use `InputSystem.onEvent` directly, edge-detecting the
configured response key's own value from the raw event (matching `InputTimingTests`'
mechanism exactly) instead of depending on `InputAction.performed`. Confirmed: all 8 trials
in the live PlayMode test now show real press timestamps landing inside the valid window
and `detected=True`.

**Decision: `InputSystem.settings.backgroundBehavior` stays at its Unity default
(`ResetAndDisableNonBackgroundDevices`) in the shipped app; `IgnoreFocus` is never set in
production.** The first fix attempt above was reverted once the real fix (the `onEvent`
rewrite) was confirmed to work without it. SPEC 7.5 already makes focus-loss pause our own
responsibility; Unity's own device-level focus gating stops background key presses from
reaching the app at all in production, so there is nothing extra to configure. As a second,
explicit guarantee (not just reliance on the engine default), `KeyboardResponseInput` also
checks an injectable `isApplicationFocused` provider (defaulting to `Application.
isFocused`) and drops any event while it returns false, before even looking at which key it
is -- proven by `KeyboardResponseInputTests.EventWhileUnfocused_IsNeverRecorded` (the
provider is injected because `Application.isFocused` itself can't be set directly in a
test). `KeyboardResponseInputTests` also separately proves: the reported timestamp is the
input event's own `InputEventPtr.time`, not a clock read when the handler happens to run
(`ResponseReceived_UsesTheInputEventsOwnTimestamp`); key-up is ignored (`KeyUp_IsIgnored`);
OS auto-repeat (a resent "still down" state) is ignored (`AutoRepeat_StillDownState_
IsIgnored`); and only the configured response key counts (`OtherKey_IsIgnored`). Phase-
scoped debounce (SPEC 7.4) is unchanged -- that logic lives entirely in `KeyEventFilter`
(untouched by this fix) and remains covered by Step 4's `KeyEventFilterTests`.

All test-only members added to `LiveSessionController` for this investigation
(`IsSessionComplete`, `DebugResultsText`, `DebugCamera`, `DebugCountSessionEvents`,
`DebugCountTrialsWithValidity`, `DebugCountDetectedTrials`) are wrapped in `#if
UNITY_INCLUDE_TESTS`, so none of them compile into a real release build.

## 2026-11-26 — TextMeshPro: temporary legacy-font workaround, then superseded

See the entry below (2026-11-25, point 3) for the original bug and workaround. The user
imported TMP Essential Resources in the Editor on 2026-11-26 (Window > TextMeshPro > Import
TMP Essential Resources); `Assets/TextMesh Pro/` is now committed, and
`LiveSessionController`'s results screen is back on `TextMeshProUGUI` per SPEC 2.2. No
legacy `UnityEngine.UI.Text` remains anywhere in the project.

## 2026-11-25 — Step 8 live wiring: three real rendering/UI bugs found via screenshots

User asked for real (not just headless) live wiring for Step 8: an actual Play-testable
scene (`LiveSessionController`, `Step08LiveSession.unity`), a short 8-trial fixture config
(`assessment_laptop_quicktest.json`) for fast manual checks, a PlayMode test exercising the
live path with simulated Input System events, and screenshots per the existing quality rule.
Building and testing this surfaced three real bugs, found only because the user insisted on
an actual screenshot rather than trusting "the test passed":

1. **A real object-leak bug in `LiveSessionController`.** `BuildScene()` creates the camera,
   fixation, target and results canvas as separate top-level GameObjects (not children of
   the controller's own GameObject), so destroying the controller's GameObject alone left
   them running forever. The first PlayMode run after adding `LiveSessionControllerTests`
   broke two previously-passing Step 7 `SceneProofTests` (identical "brighter must be
   brighter" pixel values; a placement centroid off by 25px instead of ≤1px) -- both
   consistent with a second, leftover camera+target still rendering into later tests'
   capture. Fixed by having `OnDestroy()` explicitly `DestroyImmediate` every object it
   created, matching the cleanup pattern `SceneProofTests` itself already used.
2. **`ScreenCapture.CaptureScreenshotAsTexture()` does not work in batchmode** (needs
   `WaitForEndOfFrame`, itself unsupported in batchmode -- the same `-nographics` trap from
   Step 7, one layer further in). Fixed by manually rendering the live session's own camera
   to an offscreen `RenderTexture` instead, the same approach Step 7's capture test already
   used.
3. **The results text was completely invisible** in the first successful screenshot --
   present in code, active, correctly populated, but zero visible pixels. Cause: this
   project never ran Unity's "Import TMP Essential Resources" step, so `TextMeshProUGUI`
   had no default font asset and silently rendered nothing (no error, no warning).
   Temporarily worked around with the built-in legacy `UnityEngine.UI.Text` and
   `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")` so the step could keep moving.
   **Superseded 2026-11-26:** the user ran Window > TextMeshPro > Import TMP Essential
   Resources in the Editor themselves; `Assets/TextMesh Pro/` (LiberationSans SDF font
   asset + materials) is now committed, and the results screen is back on
   `TextMeshProUGUI` per SPEC 2.2 -- no legacy-font workaround remains anywhere. Also: a
   `ScreenSpaceOverlay` canvas renders directly to the backbuffer outside any camera's
   `Render()` call, so capturing it via a manual camera-to-RenderTexture render (needed
   because of point 2) requires `ScreenSpaceCamera` mode with `worldCamera` set instead --
   this part of the fix stays regardless of which Text component is used.

All three were caught only because an actual screenshot was captured and looked at, not
inferred from "the test passed" -- the PlayMode tests for the live path were green through
every one of these bugs (they assert trial counts and DB state, which were never wrong).

## 2026-11-25 — Step 7: `-nographics` cannot be used for any PlayMode test that renders;
"always on top" needs URP's real camera stack, not render-queue/ZTest tricks

**`-nographics` silently fakes rendering.** The first PlayMode run of Step 7's new
rendering tests passed `-nographics` (used for every prior step, none of which rendered
anything). All three pixel-reading tests came back with the exact same uniform placeholder
color regardless of scene content -- `-nographics` disables the real GPU device, and
`Camera.Render()`/`ReadPixels` silently return a meaningless constant instead of failing.
**Rule from Step 7 on: any PlayMode run that includes a test touching rendered pixels must
omit `-nographics`.** Confirmed this briefly opens a visible (but inert, batch-mode) Unity
window; acceptable since this machine is not shared during these runs.

**"Always drawn on top" (SPEC 14.1) needed three attempts to get right:**
1. First attempt: a single camera, custom shader with `ZTest Always, ZWrite Off` and a
   high render queue. Passed with `-nographics` faking renders (see above); once real
   rendering was on, this approach produced a pure-red result at the fixation's position --
   URP's opaque/transparent pass bucketing did not reliably draw it over an opaque occluder
   the way the SPEC-era mental model (fixed draw order, single camera) assumed.
2. Second attempt: a dedicated overlay camera, layer-masked to render only the fixation
   (`SceneLayers.FixationLayer = 31`), manually called as `mainCam.Render(); overlayCam.
   Render();` with `overlayCam.clearFlags = Depth` so (in theory) it would draw on top
   without erasing the main camera's output. This looked plausible and even passed the
   narrowly-written test for it, but the full 1920x1080 capture showed the truth: the
   background was wrong (a flat, muted blue matching neither our design tokens nor any
   computed value) and the target asteroid was entirely missing. Diagnosis: with Unity 6's
   Render Graph, two independent `Camera.Render()` calls into the same RenderTexture do not
   reliably composite -- the second call's "depth-only" clear still effectively resets the
   frame, so only whatever the second camera itself drew survives, cleared to *its own*
   untouched default `backgroundColor` (Unity's classic default camera blue), not ours.
3. **Final, correct approach: URP's own camera stack.** The overlay camera is added to the
   base camera's `UniversalAdditionalCameraData.cameraStack`, with its own `renderType =
   CameraRenderType.Overlay`; only the base camera's `Render()` is ever called, and URP
   composes the stack internally in one render-graph-safe pass. This is documented Unity
   behavior for exactly this situation and is the version now shipped
   (`FixationOverlayCameraSetup.cs`).
- **A real test-quality bug found along the way:** the fixation-on-top test initially
  checked one exact center pixel. At real (small) angular sizes the fixation core is only a
  few pixels wide, so which exact pixel its rasterized center lands on is not reliable --
  the test now scans a small window (±10 px) for the bluest pixel, which is what the
  requirement ("drawn on top, somewhere at the fixation's position") actually means. It also
  now separately checks a corner pixel still shows the occluder's red, so a future "erases
  everything" regression (like attempt 2's) would fail loudly instead of accidentally
  passing (the original single-pixel assertion happened to still pass under the broken
  attempt 2, because the center pixel genuinely was blue there too -- it just proved the
  wrong thing).
- **A real production bug found and fixed along the way:** `GameplayCameraSetup.Apply`
  originally set `camera.clearFlags`/`backgroundColor` before calling `GetUniversalAdditional
  CameraData()` (needed to disable post-processing); fetching/creating that component resets
  `clearFlags` back to its own `Skybox` default as a side effect. Fixed by setting the real
  clear state *after* that call, and changed the hard-coded black placeholder background to
  the actual `design_tokens.json` `bg-deep-space.from` color via a new `DesignTokensLoader.
  LoadDeepSpaceBackgroundColor`, since Step 7 has no galaxy art yet but should still use a
  real config-driven color rather than a stand-in.

## 2026-11-24 — Zero-skipped-tests policy; removed `com.unity.inputsystem` from `testables`

**Process change (user instruction):** from Step 7 onward, a skipped or ignored test counts
as a failure; every step report must show 0 failed and 0 skipped, or explain and stop.

**Investigated the 2 PlayMode tests skipped since Step 1: `IntegrationTests.
WindowsInput_MouseMovements_AreDetected` and `...RemoteDesktopMouseMovements_AreDetected`.**
These are not CogniVision tests — they are part of the `com.unity.inputsystem` package's
own internal PlayMode test suite, only visible to our test run because `manifest.json` had
a `testables: ["com.unity.inputsystem"]` entry. That entry was added during the Step 1 input-
timing investigation; per Step 1's own conclusion (step_01.md), the approach that actually
worked (`InputSystem.onEvent`, mirroring Unity's own `Integration_CanSendAndReceiveEvents`
pattern) never needed it. Unity's package authors themselves mark these two `[Ignore]` with
reason "Unstable due to 1252825" (a Unity-engine-internal bug tracking id for Windows raw
mouse-input detection) — they test mouse movement, which this project never uses (SPEC:
keyboard Space-bar response only, no mouse, no VR). We cannot and should not patch Unity's
own shipped package source to force an engine bug to pass.

**Fix:** removed `testables` from `Packages/manifest.json` entirely. Confirmed nothing in
our own code (`CogniVision.Tests.EditMode`/`PlayMode`) references `InputTestFixture` or any
other testables-only API (grepped, zero matches). Re-ran both suites: EditMode still
155/155, PlayMode now 1/1 (only our own `InputEventTime_SharesBaseWithRealtimeSinceStartup`),
0 failed, 0 skipped. This is scope correction, not suppression: Unity's package-internal
tests were never part of CogniVision's own test suite to begin with.

## 2026-11-24 — Step 6

**Generated CHECK constraints: a new `GeneratedEnumChecks.cs`, not just the existing
`enum_checks.sql` comments.** SPEC §0.3's generator list only names `enum_checks.sql`, which
`tools/generate.py` has produced since Step 0 as documentation-only comments (`-- region:
CHECK (value IN (...))`) — never anything a migration could actually use. Rather than hand-type
enum value lists into the Step 6 migration SQL (a no-hardcoding violation) or parse the `.sql`
comment file at runtime (fragile), added a second generated output,
`Scripts/Generated/GeneratedEnumChecks.cs`, a `CogniVision.Generated` class of per-enum usable
SQL fragments (e.g. `RegionCheck = "IN ('UL', 'U', ...)"`), built from the same
`schema_enums.json` source. `Migration0001InitialSchema.cs` interpolates these into its
`CREATE TABLE` statements, so every enum CHECK constraint's value list is generated, never
hand-typed. `CogniVision.Data.asmdef` now references `CogniVision.Generated` to use it.

**`EncryptedConnection`: disabled ADO.NET connection pooling.** Discovered via Step 6's own
test suite: `Microsoft.Data.Sqlite`'s default pooling kept the native SQLite handle alive
briefly after `Dispose()` (for reuse by a future connection with the same connection string),
which raced against immediate `File.Delete` in test teardown ("process cannot access the file").
All 33 new tests' actual assertions passed on the first real run; only teardown failed. This
is not just a test artifact — SPEC §17.7 backup/restore needs to close a connection and
immediately move/replace the file (`<data_dir>` rename, `File.Replace`), so a connection pool
quietly holding a handle open would break that later. Fixed in production code: `Pooling =
false` on the connection string builder in `EncryptedConnection.Open`.

**AuditEvent final-row retry: made idempotent via `ON CONFLICT(audit_uuid) DO NOTHING`, not a
plain `INSERT`.** SPEC §4/16.4 says the file-operation final row's `audit_uuid` is "created
before the first attempt... a retry can never create a duplicate" — a plain `INSERT` would
throw on a same-uuid retry instead of being a safe no-op. Matches the same idempotent pattern
used for Trial/SessionEvent (`IdempotentWriter`), applied here via a simpler `ON CONFLICT DO
NOTHING` directly in `AuditEventRepository` since AuditEvent's only identity column is
`audit_uuid` (no multi-column re-read-and-compare needed the way Trial's `(session_id,
trial_id)` identity does).

**Patient-ID generation alphabet lives in a new `PatientIdConstants.cs`, not
`SecurityConstants.cs`.** SPEC §17.1's patient-code alphabet
(`23456789ABCDEFGHJKMNPQRSTUVWXYZ`) is a different, non-ambiguous-but-not-cryptographic
constant from the §17.2 security constants (recovery-key alphabet, PBKDF2 iterations, etc.) —
kept separate since it's about anti-transcription-error patient codes, not key material, even
though both are compile-time fixed alphabets for the same no-hardcoding reason.

**Scope: schema, repositories, idempotent writer queue, crash recovery, emergency files,
audit log, config integrity and patient/consent workflow are built and tested now; the
*background* thread that drains the writer queue every inter-trial interval, the clinician
UI for recovery dialogs/config approval/consent screens, and `GameplaySession`/
`PlayerProgress`/`GameplayEvent` *default-row and unlock business logic* are deferred.**
Reasons: (1) the actual background thread and inter-trial-interval timing are Unity
Update-loop wiring with no scene to wire into yet — same deferral pattern as Steps 4 and 5;
the queue's enqueue/attempt/retry-count/still-queued semantics are built and tested
synchronously instead. (2) No clinician UI exists until later steps (§22 Step 11+). (3) SPEC
§22 explicitly assigns "GameplaySession lifecycle, unlock rules, PlayerProgress... galaxy
lock, reset progress" to Step 14 ("Mission progression"), and `galaxy_catalog.json` (which
would supply the default-unlock content ids, e.g. a starting galaxy and rocket skin) does not
exist yet — only the table *schemas* for GameplaySession/PlayerProgress/GameplayEvent are
created now, per SPEC §4's full data model, with minimal repository methods (`Insert` for
GameplayEvent) needed by later steps' own tests, not full CRUD.

## 2026-11-21 — Step 5

**Recovery-key alphabet: Crockford's Base32.** SPEC §17.3 says the recovery key is "base32,
no ambiguous chars" but never pins the exact alphabet. Chose Crockford's Base32
(`0123456789ABCDEFGHJKMNPQRSTVWXYZ`, 32 characters, excludes `I`, `L`, `O`, `U`) — a
well-known standard designed for exactly this purpose (transcription without visual
ambiguity). 6 groups of 5 = 30 characters, matching SPEC's stated format.

**`check_hardcoding.py`: trailing `//`/`#` comments weren't stripped before scanning.**
Writing `// SPEC 17.3` or `# allow-literal: ...` as a trailing comment on a code line (not a
whole-line comment) caused the checker to scan the comment text itself for numeric
literals, flagging "17.3" and double-counting the JSON `\uXXXX` allow-literal lines from
Step 2. Fixed by stripping everything after an unquoted `//` (C#) or `#` (Python) from the
line before running the literal/pattern regexes, while still checking the *original*
(unstripped) line for the `allow-literal:` marker itself (since that marker usually lives
inside the very comment being stripped).

**Scope: keystore/login/lockout/authorization/DPAPI business logic now; first-run UI,
account-management screens, and AuditEvent persistence deferred.** SPEC §22 Step 5 lists
"minimal UI" for first-run setup/login, and audit-logging every allowed/refused action — the
UI doesn't exist until later clinician-screen steps, and `AuditEvent` is a database table
that doesn't exist until Step 6 builds the persistence layer. Built now: the real DPAPI
P/Invoke wrapper (tested with an actual Windows `crypt32.dll` round-trip, not mocked), the
keystore data model + JSON (de)serialization, first-run setup, login with lockout
(doubling, clock-rollback protection, unknown-username timing-safe handling), recovery-key
generation/normalization/use, the `Authorization` permission matrix exactly as SPEC §17.5's
table states it (including "cannot disable the last active admin"), and idle-lock tracking.
Buffered pre-unlock login failures are modeled and capped (`MaxBufferedLoginFailures`,
`dropped_count`) but not yet flushed anywhere, since there's no `AuditEvent` table to flush
them into yet — that wiring happens in Step 6.

## 2026-11-21 — Step 4

**Scope: classification/debounce/hold-tracking logic now; full live Update-loop trial state
machine deferred to steps 7-8.** SPEC §22 Step 4 lists `IClock`, `IResponseInput`,
`KeyboardResponseInput`, `IClinicianControls`, `IHeadTracker`+`NoHeadTracker`, phase-scoped
debounce, key-repeat/held-key rules, classification, and pause/focus/display-change
invalidation. Built now: all the interfaces and concrete input implementations, plus the
*pure, directly testable* pieces of the algorithm -- `TrialClassifier` (SPEC §7.3/§8
windows and classification math), `KeyEventFilter` (§7.4 phase-scoped debounce + held-key
rule), `HoldTracker` (§7.4 long-hold, pause-time-excluded). **Not built yet:** a live
MonoBehaviour-driven trial loop that actually calls these every `Update()`, wires pause/
focus-loss/display-change detection, and emits real `SessionEvent`/`Trial` database rows.
SPEC's own build order puts "Scene proof" (step 7) and the "End-to-end vertical slice"
(step 8) after this step specifically because they need a running scene to wire into --
building the live loop now, before there is any scene or persistence layer to connect it
to, would mean writing untestable glue code or a throwaway stand-in. The classification math
itself (the part §23.2/§23.5's tables actually check) is complete and tested now; wiring it
into a live Update loop happens in step 7/8 as SPEC's own order implies.

**`CogniVision.Input` asmdef changed from engine-free to engine-aware.** Step 0 set
`noEngineReferences: true` on this asmdef, which was wrong once real `KeyboardResponseInput`
/ `KeyboardClinicianControls` (needing `UnityEngine.InputSystem`) and `RealtimeClock`
(needing `UnityEngine.Time`) were written. Flipped to `noEngineReferences: false` and added
`Unity.InputSystem` to its references. `CogniVision.Assessment` (which references `Input`)
stays engine-free, since none of its own files use `UnityEngine.*` directly -- Unity allows
an engine-free assembly to reference an engine-aware one, as long as the engine-free
assembly's own code never names a `UnityEngine` type.

## 2026-11-21 — Step 3

**SPEC §6.4 fixed draw order: documented and locked here, per the spec's own instruction
("document in DECISIONS.md; never change without bumping config_version").** Per trial, in
this exact order, all from PRNG stream 1: `angle_deg` (uniform within
`region_center ± angular_jitter_deg`, normalized to [0,360)), `eccentricity_deg` (uniform
from `eccentricity_range_deg`), `size_deg` (uniform from `size_range_deg`), `brightness`
(uniform from `brightness_range`), `exposure_ms` (uniform int from `exposure_ms_range`),
`inter_trial_interval_ms` (uniform int from the ITI range), `asteroid_id` (uniform int 1-6,
formatted `asteroid_0N`). Before this, stream 1 is also used for: the region-count tie-break
shuffle (§6.2) and the region-order shuffle plus any repair reshuffles (§6.3) — both
upstream of the per-trial draws above. Implemented in `StimulusSequenceGenerator.cs` /
`scheduler.py`, exercised by `SchedulerTests.cs` / `test_scheduler.py`.

**PCG32 and its algorithm constants.** Implemented O'Neill's published PCG32 exactly
(multiplier `6364136223846793005`, xorshift shifts 18/27, rotation shift 59) in both C# and
Python, cross-checked via `testdata/pcg32_vectors.json` (generated from the Python side,
EditMode test reads the same file) rather than an independent third-party reference — PCG32
has no OpenSSL-equivalent CLI tool to generate vectors from, unlike Step 1's crypto vectors;
confidence instead comes from implementing the published algorithm's exact published
formula identically in both languages and checking the translation carefully.

**check_hardcoding.py false positive: PCG32/SHA-256 structural constants.** The algorithm's
fixed bit-shift amounts (18, 27, 59, 31), the multiplier, 2^32, and SHA-256 byte-prefix
count (8) were flagged as hardcoded literals. These are fixed by the external, published
algorithms (not tunable config), so named as `UnitConstants.Pcg32*`/`units.PCG32_*` fields,
same treatment as Step 1's CV-AE1 structural constants and Step 2's geometry constants.

## 2026-10-25 — Step 2

**check_hardcoding.py bug fixed: value-based, not text-based, allowed-literal matching.**
The checker compared a literal's exact source text against `{"0","1","-1","2","0.5"}`, so
`2.0` (written as a float) didn't match the already-allowed integer `2`. New geometry code
legitimately writes these as doubles (`2.0`, `-1.0`, `1.0`). Fixed by parsing each literal as
a float and comparing by numeric value against `{0.0, 1.0, -1.0, 2.0, 0.5}`.

**New compile-time constants files**, per SPEC §0.3's design (mirrors Step 1's
`SecurityConstants.cs` pattern): `Scripts/Core/Constants/UnitConstants.cs` +
`analysis/cv_analysis/units.py`, holding degree/radian conversion, the SPEC §5.1 canonical
region-centre angles, the FOV/cockpit candidate-generation algorithm's axis angles and
full-turn constant, and the FOV failure message's rounding precision. Both excluded from
`check_hardcoding.py` (file names added to `EXCLUDED_FILE_NAMES`, same category as
`SecurityConstants.cs`).

**No generic JSON Schema library added.** Core has no engine references and the project
avoids adding more NuGet/package dependencies after Step 1's friction finding one. Wrote a
minimal hand-rolled JSON parser (`JsonValue.cs`) and schema validator
(`JsonSchemaValidator.cs`) instead, covering only the draft-07 features CogniVision's own
schemas actually use. If a later config needs an unsupported schema feature (e.g. `$ref`,
`oneOf`), the validator will need extending then — tracked as an open limitation in
`docs/step_reports/step_02.md`.

**§11.5/§11.6 rendering-dependent checks deferred to step 9.** The destination-body
measured-luminance check and the cockpit raycast test both require real 3D content
(galaxy environment, cockpit geometry) that doesn't exist until SPEC §22 step 9 (Lunar
Frontier). Step 2 implements and tests only the numeric/structural halves of both checks,
which is everything step 2's own stated exit criteria requires. Full detail in
`docs/step_reports/step_02.md`.

## 2026-10-25 — SPEC.md [v2.11] edit applied (user-authorized)

Per the user's explicit instruction, applied the SQLite3MC edit to SPEC.md directly, marked
`[v2.11]`:
- **§2.2**: names `SQLite3MC.PCLRaw.bundle` + `Microsoft.Data.Sqlite.Core` as the database
  stack (replacing `SQLitePCLRaw.bundle_e_sqlcipher`), states the provider registration call,
  and restates "only `Microsoft.Data.Sqlite.Core`, never the plain package" and "exactly one
  SQLite native library."
- **§4.1**: splits the previously-identical connection initialization order into Python's
  (unchanged: `PRAGMA key` first) and Unity's (SQLite3MC: `PRAGMA cipher`/`PRAGMA legacy`
  before `PRAGMA key`), and notes SQLite3MC has no `cipher_version` pragma equivalent.

Both edits point back to `docs/step_reports/step_01.md` and this log for the full reasoning
and proof. No other SPEC section touched.

## 2026-10-25 — check_hardcoding.py fixes and SecurityConstants

**Checker bugs fixed.** Running the full suite surfaced two real `check_hardcoding.py` bugs:
(1) it did not skip Python docstrings (multi-line or single-line), so prose like "SPEC
17.3" inside a docstring was flagged as a numeric literal; (2) its numeric-literal regex
matched the "8" in string literals like `"utf-8"` because a leading hyphen wasn't excluded
from the lookbehind. Both fixed directly in `tools/check_hardcoding.py`.

**CryptoCvAe1.cs / crypto_cv_ae1.py genuinely needed SecurityConstants.** The remaining 75
(then 8) findings were real: CV-AE1's structural sizes (IV/tag/magic bytes, the 4-byte
iteration field, raw key hex-char count, SQLCipher legacy version/page size, max blob
sizes per magic) were inline literals in logic files. Per SPEC §0.3 these belong in
`Scripts/Security/SecurityConstants.cs` (deliberately compile-time, excluded from the
scanner). Created that file plus a Python mirror, `analysis/cv_analysis/
security_constants.py` -- SPEC §0.3's exclusion list only names `SecurityConstants.cs`,
`UnitConstants.cs` and `units.py` (C#-oriented), so `security_constants.py` was added to
`check_hardcoding.py`'s `EXCLUDED_FILE_NAMES` to mirror the same principle on the Python
side. Both `CryptoCvAe1.cs`/`crypto_cv_ae1.py` and `EncryptedConnection.cs` now reference
these named constants instead of inline numbers. `CogniVision.Data.asmdef` was given a
reference to `CogniVision.Security` so `EncryptedConnection.cs` can use them.

## 2026-10-25 — AUTONOMOUS MODE

**Process change, not a SPEC change.** The user has authorized autonomous building through
SPEC §22 Steps 1-18 without stopping for review after each step, overriding ONLY the
"stop after each step and wait" rule in CLAUDE.md and SPEC §0.1 rule 2. Every other rule
(no hardcoding, exact crypto, no security shortcuts, no Appendix C, polish/art direction,
never claim untested work passes) remains in full force. Work proceeds step by step, each
step's full exit criteria (including the complete existing EditMode+PlayMode+pytest suite,
`tools/check_hardcoding.py`, and the generator drift check) must pass before moving on, a
step report is written and committed after each step, `docs/PROGRESS.md` is kept current so
a new session can resume, and `docs/MANUAL_CHECKS.md` collects everything that needs a human
in the Editor without stopping to wait for it. Work stops only for: a Step 1-style go/no-go
failure, an unfixable security test failure, a fix that would need a SPEC change beyond the
already-approved [v2.11] SQLite3MC edit, a test still failing after 3 honest attempts,
something only the user can do (license, paid asset, account), or a genuine SPEC
contradiction.

## 2026-10-25 — Step 1

**§2.2/§4.1 SQLCipher-for-.NET: substituted `SQLite3MC.PCLRaw.bundle` for the SPEC-named
`SQLitePCLRaw.bundle_e_sqlcipher`.** Before writing any code, researched the SPEC-named
package and found it formally deprecated by its maintainer (confirmed directly on NuGet:
"legacy and no longer maintained", frozen at 2.1.11 since 2025-03-07), and its same-vintage
sibling package carries an unpatched CVSS 7.2 high-severity CVE (CVE-2025-6965, SQLite
memory corruption / potential RCE), with no 2.1.x fix available. Reported this to the user
with three alternatives before writing any code (per CLAUDE.md: "never weaken encryption or
swap libraries silently; stop and ask"). User chose **SQLite3 Multiple Ciphers**, specifically
**`SQLite3MC.PCLRaw.bundle`** (by utelle, the package author, not the deprecated community
bundle `SQLitePCLRaw.bundle_e_sqlite3mc`). Confirmed on NuGet: not deprecated, 2.6.1,
published 2026-10-12, based on SQLite 3.54.0 (well past the CVE-2025-6965 fix line).

**Packages actually used, vendored manually (not via NuGetForUnity) into
`Assets/Plugins/SQLite/` (managed, Any Platform) and `Assets/Plugins/x86_64/` (native,
Windows x64 only):**
- `Microsoft.Data.Sqlite.Core` 10.0.13 (netstandard2.0 lib) — Core variant only, never the
  plain `Microsoft.Data.Sqlite` package (which bundles an unencrypted SQLite engine).
- `SQLitePCLRaw.core` 3.0.2 (netstandard2.0) — the version `SQLite3MC.PCLRaw.provider`
  2.6.1 actually requires; `Microsoft.Data.Sqlite.Core` 10.0.13 only pins a *minimum* of
  2.1.13, and NuGet's real dependency resolution would unify both consumers onto the higher
  version, so 3.0.2 is correct and is what was used.
- `SQLite3MC.PCLRaw.provider` 2.6.1 (netstandard2.0) — provider class
  `SQLitePCL.SQLite3Provider_sqlite3mc`, registered explicitly via
  `SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3mc())` in
  `Scripts/Data/EncryptedConnection.cs` rather than relying on `batteries_v2`'s
  reflection-based auto-detection (more explicit, easier to reason about for a
  security-relevant registration).
- `SQLite3MC.PCLRaw.lib`'s `runtimes/win-x64/native/sqlite3mc.dll` — the one and only
  SQLite native library in the project; confirmed by an automated test
  (`Step1SpikeTests.OnlyOneSqliteNativeLibraryInProject`, passing) that scans
  `Assets/Plugins` for any other SQLite-named native DLL.

**§4.1 connection initialization order — adapted for SQLite3MC, proposed SPEC wording
change (not applied to SPEC.md; user to review/apply):** SPEC's order (open → `PRAGMA key`
first → `PRAGMA cipher_compatibility = 4` → ...) is SQLCipher-native phrasing and does not
work with SQLite3MC, which requires the cipher scheme to be selected *before* the key is
applied. The order actually used and proven working in
`Scripts/Data/EncryptedConnection.cs`:
```
open
PRAGMA cipher = 'sqlcipher';       -- select the SQLCipher-compatible cipher scheme
PRAGMA legacy = 4;                 -- SQLCipher 4 compatibility
PRAGMA legacy_page_size = 4096;    -- SQLCipher 4's default page size, set explicitly
PRAGMA key = "x'<64 lowercase hex chars>'";   -- raw 32-byte key, same syntax SPEC specifies
SELECT count(*) FROM sqlite_master;           -- verifies the key; throws SqliteException if wrong
PRAGMA foreign_keys = ON;
PRAGMA secure_delete = ON;
-- writer connection only: PRAGMA journal_mode = WAL;
```
Python's connection (via the real `sqlcipher3` package, genuine SQLCipher, unaffected by
this substitution) keeps the SPEC's original order exactly: `PRAGMA key` first, then
`PRAGMA cipher_compatibility = 4`. **Proposed SPEC §4.1 wording change:** state the Unity
and Python orders separately, since they are no longer identical statement-for-statement
(they still converge on the same on-disk SQLCipher 4 format and the same raw-key
semantics). Full detail in `docs/step_reports/step_01.md`.

**No `PRAGMA cipher_version` equivalent in SQLite3MC.** SPEC §4.1 requires recording
`PRAGMA cipher_version` (must report 4.x). SQLite3MC has no equivalent read-back pragma
for an open connection (confirmed against its SQL-interface docs). Recorded instead: the
cipher scheme and `legacy` value actually set (`'sqlcipher'`, `4`), the SQLite3MC package
version (2.6.1) and underlying SQLite version (3.54.0) it bundles. On the Python side,
`PRAGMA cipher_version` **does** work (real SQLCipher) and reports `4.19.0 community`,
confirmed live.

**Result: checks (a) and (b) both PASS, proven bidirectionally.** `Step1SpikeTests.cs` (10
tests, EditMode, permanent) and `analysis/tests/test_step1_spike.py` (7 tests, pytest,
permanent) together prove: a database Unity creates (SQLite3MC) opens correctly with
Python's real `sqlcipher3`, and a database Python creates (real SQLCipher) opens correctly
in Unity (SQLite3MC) — both directions actually run and passing, not assumed. Right key
opens, wrong key fails, no key fails, on both sides. Plain `sqlite3`/`sqlite3` stdlib cannot
read either file. Exactly one SQLite native library present in the Unity project. Full
command/result log in `docs/step_reports/step_01.md`.

## 2026-10-25 — Step 0 (continued)

**§0.2 / §17 Project location must be outside any cloud-synced folder.** The project
originally lived at `%USERPROFILE%\OneDrive\Desktop\CogniVision`. Unity's package
resolver (`UnityPackageManager.exe`) repeatedly hung or ran at extreme sustained CPU
(observed up to ~9,200 CPU-seconds over ~25+ minutes on one `resolve-packages` call) while
the project sat under active OneDrive sync, with free system RAM as low as 2.2 GB. Diagnosis
from `%LOCALAPPDATA%\Unity\Editor\upm.log`: a `project:resolve-packages` request was sent
and never answered; `Editor.log` consistently stopped at `Application.AssetDatabase Initial
Refresh Start` with no crash signature. When the folder was moved to `C:\Dev\CogniVision`
(copied, verified byte-identical via `du -sh`, git history/status confirmed identical, then
the OneDrive copy was deleted), the per-machine `OneDrive.Sync.Service` and `FileCoAuth.exe`
processes were found still holding file handles on the directory tree even after the
per-user `OneDrive.exe` tray process had been quit — both had to be stopped before any move
or delete of files under the old path would succeed.

**Decision: the project root must never live inside a OneDrive-, Dropbox-, or any other
cloud-sync-monitored folder**, for two independent reasons: (1) **performance** — Unity's
Library/Temp churn (thousands of small file writes per second during import/compile) fights
with real-time cloud sync for file locks and causes exactly this class of hang; (2) **SPEC
compliance** — SPEC §17 ("Private by default... No patient data ever exists in a plaintext
file unless...") and the threat model in §17.2 assume patient data stays on this one laptop
only; a project folder living under an active cloud-sync root risks the encrypted DB (or,
worse, any future debug/temp file containing unencrypted intermediate data) being uploaded
off the machine, which SPEC never sanctions. Canonical project location from this point
on: **`C:\Dev\CogniVision`**.

**Result after the move:** resolve-packages succeeded in 70 seconds on the first run at the
new location (one transient `ECONNRESET` from `packages.unity.com`, then a retry succeeded —
confirming the earlier multi-thousand-CPU-second hangs were environment contention, not a
genuinely unreachable registry). EditMode batch-mode tests then ran to completion.

**§0.1.9 Bug found and fixed: `AssemblyMarker` accessibility.** The first real compile
(previously never reached) surfaced four `CS0122` errors: `'AssemblyMarker' is inaccessible
due to its protection level`. Every per-assembly `AssemblyMarker.cs` placeholder (added in
Step 0 so each asmdef compiles to something non-trivial) was declared `internal`, but
`Tests/EditMode/AsmdefSeparationTests.cs` lives in a different assembly
(`CogniVision.Tests.EditMode`) and reflects on `typeof(CogniVision.Core.AssemblyMarker)` etc.
— `internal` types aren't visible across assemblies without `InternalsVisibleTo`. Fixed by
changing all eleven `AssemblyMarker` classes from `internal static class` to `public static
class` (simplest fix for a throwaway marker with no reason to hide it). Confirmed working:
EditMode batch run now passes 4/4 tests.

**Working batch-mode EditMode test command** (direct Editor invocation, not through Hub or
the `unity` CLI wrapper):
```
"C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Dev\CogniVision\unity\CogniVision" -runTests -testPlatform EditMode -testResults "C:\Dev\CogniVision\unity\CogniVision\test-results-editmode.xml" -logFile "C:\Dev\CogniVision\unity\CogniVision\batchmode-editmode.log"
```
No `-quit` needed — Unity terminates on its own once `-runTests` finishes writing the
results file. Took about 6-7 minutes end-to-end on a cold `Library/` (most of it spent
importing/compiling all 57 packages for the first time at the new location); a second run
with a warm `Library/` and resolved-package cache completed in under 2 minutes.

**Known residual issue:** the original OneDrive copy of this repo
(`%USERPROFILE%\OneDrive\Desktop\CogniVision`) could not be deleted — "device or
resource busy" persisted even after stopping OneDrive, `OneDrive.Sync.Service` and
`FileCoAuth.exe`, almost certainly because the active Claude Code session itself is rooted
at that path. The user needs to delete it manually once this session ends and the lock is
released.

## 2026-10-24 — Step 0

**§2.2 Unity version.** Unity **6000.3.27f1** (newest 6.3 LTS patch available at install
time) installed by the user through Unity Hub's GUI (my own unattended CLI install attempt
was slow/stalled extracting into `Program Files` and was stopped by the user, who then
installed it manually and activated a Personal license). Verified via `unity editors -i`
(location `C:\Program Files\Unity\Hub\Editor\6000.3.27f1\Editor\Unity.exe`), on-disk presence
of `Editor\Data\PlaybackEngines\windowsstandalonesupport` and `Editor\Data\il2cpp` (Windows
Build Support + IL2CPP both present even though the beta Unity CLI's `--list-modules`
reports an empty list — a CLI bug, not a missing module), and `unity license status`
(Unity Personal, active, assigned).

**§22 Step 0 project creation method.** The `unity` CLI's headless batch-mode project
creation (`unity projects create ... --template 3d`) hung at the identical point
(`Application.AssetDatabase Initial Refresh Start`, zero CPU/log progress for minutes) on
three separate attempts, including with OneDrive sync paused. The user created the project
instead through Unity Hub's normal GUI (New Project → **Universal 3D** template →
6000.3.27f1 → name `CogniVision`), which completed normally. Hub's GUI defaults to its own
project-storage location rather than a path inside this repo, so the finished project
(`Assets/`, `Packages/`, `ProjectSettings/`, `UserSettings/`, `.vscode/`) was moved into
`unity/CogniVision/` after creation; `Library/`, `Temp/` and `Logs/` were left behind
(regenerable, already `.gitignore`d). Confirmed in `ProjectSettings/ProjectVersion.txt`
(`6000.3.27f1`), `ProjectSettings.asset` (`m_ActiveColorSpace: 1` = Linear), and
`GraphicsSettings.asset` (`m_CustomRenderPipeline` set to a URP asset). For any future step
that needs to create or recreate a Unity project from a template, use Unity Hub's GUI
directly rather than the CLI's headless `projects create`, unless this is retested against
a newer Unity CLI release.

**§2.2 Unity Hub distribution.** The `winget`/Microsoft Store build of Unity Hub (3.22.4,
MSIX package) has no usable CLI: `Unity Hub.exe -- --headless ...` fails inside the MSIX
sandbox with a Node module-resolution error, and the Hub CLI itself is deprecated since Hub
3.18.0 per Unity's own docs. Installed the traditional Unity Hub 3.22.4 `.exe` installer
instead (`UnityHubSetup-x64.exe /S`, official Unity CDN) for GUI/licensing use, and the new
standalone **Unity CLI** (`winget install Unity.CLI`, currently 1.0.0-beta.14) for all
scripted editor installs and automation. This is a dependency change outside the spec's
original NuGetForUnity/Hub-CLI assumption, noted here rather than in SPEC.md itself since it
does not change any assessment behavior.

**§2.2 / §2.4 SQLCipher route (chosen now, proven in Step 1).** Use
**`Microsoft.Data.Sqlite.Core`** (not the plain `Microsoft.Data.Sqlite` package, which pulls
in `SQLitePCLRaw.bundle_e_sqlite3`, an unencrypted SQLite build) together with
**`SQLitePCLRaw.bundle_e_sqlcipher`** registered as the raw provider. Only one SQLite native
library may be present in the Unity project at a time; if both `.bundle_e_sqlite3` and
`.bundle_e_sqlcipher` end up referenced (e.g. transitively through another package), that is
a build-blocking error to fix before Step 1 is considered done, not something to silently
tolerate. The key is passed with `PRAGMA key = "x'<64 hex chars>'"` exactly per SPEC §4.1;
the `Password=` connection-string option is never used (it runs its own KDF and would not
match the raw key Python receives).

**§2.2 Python SQLCipher package.** SPEC.md allows `sqlcipher3` or `sqlcipher3-binary` "where
wheels exist". Checked on this machine (Python 3.13.17, Windows x64, `pip 26.2.2`):
`sqlcipher3-binary` has **no** published wheel at all (`pip install --dry-run
sqlcipher3-binary` → "Could not find a version that satisfies the requirement ... from
versions: none"). Plain `sqlcipher3` **does** ship a `cp313-win_amd64` wheel
(`sqlcipher3==0.6.4`). Decision: use `sqlcipher3==0.6.4`, pinned in
`analysis/requirements.txt`. To be proven end-to-end (opens a Unity-created encrypted DB
with the key on stdin) in Step 1.

**§0.2 doc skeleton stubs.** `docs/fov_formula.md`, `docs/timestamp_limitation.md`,
`docs/head_orientation.md`, `docs/security.md`, `docs/display_setup.md`,
`docs/export_howto.md`, `docs/deletion_howto.md`, `docs/backup_restore_howto.md` are created
in Step 0 as title-only stubs (developer docs, not user-visible text, so no "coming soon"
placeholder-text conflict with §14.6). Each is filled in by the step that produces its real
content (§2 geometry → fov_formula.md, §5 security → security.md, etc.).

**§14.2/§14.3 `spatial_ui.*` numeric defaults — PROVISIONAL.** SPEC.md names these design
tokens (`panel_distance_m`, `panel_curve_deg`, `card_arc_radius_m`, `card_spacing_deg`,
`focus_push_m`, `focus_scale`, `idle_float_amplitude_m`, `idle_float_period_s`,
`panel_radius_px`, `panel_opacity`, `panel_blur_px`, `transition_ms`) but never gives
numeric defaults anywhere in the document. Chose starting values (see
`config/design_tokens.json`) consistent with the stated ranges (`panel_radius_px` 14-18,
`panel_opacity` 0.80-0.85) and the reference image's proportions. **Confirmed provisional by
the user (2026-10-25): every value in this block is a placeholder, not a settled choice, and
must be re-tuned by eye in the step that actually builds the spatial panels (Step 11+).**

**§4.1 folder layout.** `<app_root>` = `Application.persistentDataPath`,
`<data_dir>` = `<app_root>/data/`. Exact resolved paths to be recorded once the Unity
project exists and this is exercised (Step 6).

**§0.3 `check_hardcoding.py` scan scope.** The spec excludes `Tests/`, `analysis/tests/`,
fixture files, `Generated/` and the two constants files, but does not mention the Python
virtual environment. Added `.venv` and `__pycache__` to the excluded directory names: without
this, the checker scans vendored third-party packages (matplotlib, numpy, etc.) installed
into `analysis/.venv`, which is not project code and was never meant to be scanned.

**Unity splash screen / "Made with Unity".** SPEC §14.6 says disabling the splash screen is
"allowed for all Unity 6 licence tiers" — confirmed true for 6000.3.27f1 Personal via
Player Settings → Splash Screen → uncheck "Show Splash Screen" (no Pro requirement in Unity
6.x, unlike pre-2018 versions). To be set and verified once the project exists.

## 2026-12-08 — Step 14 (Rehabilitation Training Sessions, §19) choices

**§19.2 "equal-weight fallback" definition — PROVISIONAL, needs mentor review.** SPEC says
a null-rate region (no valid main-phase trials) "uses the equal-weight fallback for that
region only", and that with no eligible prior session at all "all regions are weighted
equally", but never states the numeric fallback value. Decision: use `1.0` in both cases.
Reasoning: `weight(r) = 1 - rate(r)` is already exactly `1.0` when `rate(r) = 0`, so using
`1.0` for "no rate at all" extends the same formula rather than inventing a second rule, and
it makes every region's weight before the CONFIRMED multiplier/floor step directionally
comparable (nothing is weighted below the "detected on every trial" case). Implemented in
`TrainingWeighting.cs` (`EqualWeightFallback = 1.0`) and covered by
`TrainingWeightingTests.NullRateRegion_UsesEqualWeightFallbackOfOne` and
`.NoEligiblePriorSession_AllRegionsWeightedEqually`.

**§19.2 `training.levels[]` numeric defaults — PROVISIONAL, needs mentor review.** SPEC
fixes the *ordering* rule (level 1 easiest/largest/brightest/longest .. level 3 hardest) but
gives no numbers, and `assessment_laptop.json` has no `training` key yet (claimed by the
orchestrator coordinating the three parallel work lines this step runs alongside — see the
`TrainingConfig.cs` TODO comment). Chose: level 2 = exactly the main assessment's own
`size_range_deg`/`brightness_range`/`exposure_ms_range` ([0.3,1.0] / [0.3,1.0] /
[500,1500]ms today), so the "middle" training difficulty matches assessment difficulty;
level 1 widens/brightens/lengthens from there ([0.6,1.6] / [0.6,1.0] / [1000,2000]ms); level
3 narrows/dims/shortens from there ([0.15,0.45] / [0.15,0.45] / [300,700]ms). Placeholder
only — `TrainingConfig.Default()`, every value commented `allow-literal: PROVISIONAL
training default, see DECISIONS.md`. The orchestrator needs to add a real `"training"` key
to `assessment_laptop.json` (and its JSON Schema) shaped as:
`{"confirmed_region_multiplier": 1.5, "min_region_weight_fraction": 0.05, "levels": [
{"size_range_deg": [..,..], "brightness_range": [..,..], "exposure_ms_range": [..,..]},
... (3 entries) ]}`; `TrainingConfig.FromRootOrDefault` already reads it the moment it
exists and `Default()` can then be deleted.

**§19.2 training PRNG stream id.** SPEC §6.1 fixes stream 1 (main stimulus sequence) and
streams 2-4 (scenery/mission events, never statistics) but says nothing about training.
Decision: training's weighted region draw + per-trial stimulus-parameter draw uses a new
stream id, **5** — the first unused id, keeping "multiple independent streams, never
shared" (§6.1) literally true for the new mode. Seeded the same way stream 1 is
(`new Pcg32(sessionRandomSeed, 5)`), so a training session's draws are reproducible from its
own `random_seed` exactly like an assessment session's are. Enforced by
`TrainingWeightingTests.DrawRegion_IsPcg32Driven_SameSeedSameSequence`.

**§19.3 training reports bypass the Python `analyze.py` pipeline entirely (architecture
decision, not just a config flag).** SPEC says "a training session never runs the
main-phase report pipeline (§16) at all; it has its own, separate report", and that report
needs the in-session level-change history (region, old level, new level, reason) that only
exists in `TrainingLevelSessionBuffer`'s in-memory list while the session is running —
`analyze.py` only ever sees a read-only DB snapshot after the fact, and there is no DB table
designed to carry that history (the existing generic `SessionEvent` table has no detail/JSON
column, and adding a new `event_type` enum value would mean editing
`schema_enums.json`, which is claimed by the orchestrator for this step). Decision: Unity
builds and stores the training report itself (`TrainingReportBuilder.cs` +
`SessionReportRepository.Insert`), and never invokes `analyze.py` for a `mode = 'training'`
session at all. `analyze.py` gained a defensive guard (reuses exit code 1, since SPEC §2.4's
exit-code list 0-5 is fixed and none of the named cases fit) in case it is ever invoked on a
training session by mistake — this is not the normal path. **Open item:** the actual wiring
of `TrainingLevelSessionBuffer`/`TrainingReportBuilder`/`SessionAnalysisService`'s training
branch into the live session-end flow (`LiveSessionController.cs`/`SessionRunner.cs`) is not
done this step — see `docs/step_reports/step_14.md` open questions. The pieces are built and
unit-tested standalone; the splice into the existing large session controllers needs its own
careful pass.

**2026-12-22 (later still) — Step12ScreenshotCapture never hid the Fixation crosshair, so
every regenerated comparison screenshot misrepresented an already-fixed bug.** While
re-rendering screens for the Part B item 13 reference comparison, `docs/screenshots/step_12/
patient_mission_complete.png` still showed the fixation crosshair overlapping "You flew past
54 asteroids." -- the exact bug the user reported (HUMAN_CHECKS 2026-12-20/22: "the fixation
circle overlaps the text (past 67)") and that `ProductionSessionController.cs` already fixes,
twice over: it hides `_environment.Fixation` immediately after building the environment
(before `PatientFlowController.Build()` fires its first, unsubscribed `StateChanged(Welcome)`),
then keeps it in sync via a `StateChanged` subscription for every state after that.
`Step12ScreenshotCapture.cs` built `PatientFlowController` standalone for its screenshots and
did neither, so `Fixation` stayed at its default active state through every patient-menu
screen the harness captured. Fixed by mirroring both of production's steps in the harness
(hide immediately post-build, then subscribe). Regression-proofed: temporarily removed the
immediate hide, confirmed `CapturePatientFlowScreens` failed on the new `Assert.IsFalse`
("Fixation must be hidden on the Welcome screen" -- caught even before reaching Mission
Complete, since the bug affects the very first screen captured), restored it, confirmed
60/60 PlayMode passed again, and visually re-inspected the regenerated screenshot. The
console-glow dot still faintly visible behind the text in that screenshot is unrelated
background dressing (not a fixation reticle, no longer overlapping the text in a way that
reads as a UI element), left as-is.

**§19.2 "not_recorded" exclusion on `TrainingRegionLevel.eye`.** The generated
`SessionEyeCheck` (from `schema_enums.json`'s existing `session_eye` enum) allows
`'not_recorded'` because `Session.eye` needed that value for Migration0002's historical
backfill (pre-existing rows). `TrainingRegionLevel` has no such historical rows (it is a new
table), and a training session always has a real eye (SPEC §19.1's per-eye System Check,
same as assessment), so Migration0003 adds an explicit `AND eye != 'not_recorded'` clause on
top of the generated check rather than defining a new enum.

**2026-12-22 (new report) — item 1: "every confirmation and control trial was missed" despite
a normal 58% main-phase detection rate.** Investigated whether confirmation/control targets
are rendered at the right brightness/position and whether responses in that phase are
classified -- both turned out correct (`SessionEngine.StartTrial()`/`WriteTrial()` use the
exact same `TargetPlaceholder.Place()`/`TrialClassifier` path for every phase, and
`ConfirmationScheduler.Plan()`'s stimulus generation uses the same ranges as the main phase).
The real bug: SPEC §18.2 step 5 requires a short neutral transition message between the main
phase and the confirmation phase ("A few more targets."), and `PatientFlowController` already
had the screen built (`ShowConfirmationPhaseStart()`/`HideConfirmationPhaseStart()`, unused)
-- but nothing in `ProductionSessionController` ever called either. Confirmation/control
trials started with zero warning, immediately after what looked like the end of the session,
the most likely real reason the patient stopped responding. Fixed by adding a new
`SessionEngine.Phase.ConfirmationTransition` (a genuine pause, not just a UI overlay: the
trial clock does not advance and no exposure window starts until the dwell elapses and
`StartTrial()` is explicitly called) plus two new events
(`ConfirmationPhaseStarting`/`ConfirmationPhaseEnded`), wired in
`ProductionSessionController.StartGameplay()` to show/hide the screen and explicitly
re-show the Fixation crosshair (HideConfirmationPhaseStart() only hides the screen, it never
calls ShowOnly(), so it never re-fires StateChanged -- without the explicit re-show, Fixation
would stay hidden for the rest of the session, a second real bug caught before it shipped).
**New PROVISIONAL config:** `confirmation.transition_display_ms` (default 2500 ms) -- SPEC
names no duration for this message, optional in the schema the same way `min_engagement_rate`
is, for backward compatibility with existing config snapshots.

Proven with a new real-production-flow PlayMode test
(`ProductionPatientFlowRealInteractionTests.RealProductionSession_RespondsToEveryConfirmationAndControlTarget_AllCountedDetected`)
that deliberately leaves exactly one region's main trials unanswered (flagging it), responds
to every main/confirmation/control target, and asserts every one actually responded to is
stored `detected = true` with the right `phase` -- including in the per-trial log. Writing
this test surfaced a second, test-infrastructure-only gap: `ProductionSessionController`
hardcoded `SessionEngine.Config.IsApplicationFocusedOverride = null` ("production: always the
real `Application.isFocused`"), silently defeating the already-existing
`DebugIsApplicationFocusedOverride` test hook for anything downstream of the session engine --
in batch-mode PlayMode (no real OS window focus), `KeyboardResponseInput`'s own focus gate
discarded every single simulated key press, main-phase included, with zero error. Fixed by
threading the override through (still `null` in real production, since the field is only
ever set by a test) -- this is what made the test above possible at all, and likely explains
why no earlier automated test in this codebase ever exercised a real detected response
through the full `ProductionSessionController` path (the existing
`RealProductionSession_WalksEveryPatientScreenInOrder...` test explicitly avoided pressing
during its one trial for exactly this reason, per its own comment).

**2026-12-22 (same report) — item 3: "Report: Failed" still appears after the path fix,
with nothing in Player.log to diagnose it.** Found that `SessionAnalysisService.RunAndStore`'s
own diagnostic `ErrorMessage` (exit code + stderr tail, or the invalid-envelope reason) was
computed but never logged or stored anywhere -- `ClinicianAppController.cs` already called
`CvLog.Info(LogMessageId.SessionAnalysisFailed)` on this exact outcome, but with two
compounding bugs: (a) `Info` level is silently dropped in a release build by CvLog's own SPEC
§17.6 "release builds log warnings and errors only" rule, and this app always ships as a
release build; (b) the call carried zero parameters, even though `LogParamKey.Reason` and
`LogParamKey.SessionId` already exist in CvLog's allowlist for exactly this. Both explain why
`<data_dir>/logs/app.log` was completely empty even after a real failed session. Fixed: the
call now uses `CvLog.Warn` with `SessionId` and a sanitized `Reason` (newlines collapsed,
capped at `MaxLogReasonLength` = 300 chars, PROVISIONAL, so one long stderr tail can never
break app.log's one-line-per-entry format). `SessionEngine.Outcome` gained a `SessionId` field
to make this possible. This does not by itself explain why analysis is still failing for the
user's real session -- it makes the *next* real failure diagnosable from `app.log` alone,
which was impossible before. If item 1's fix (above) does not fully resolve the user's
reported session, the next step is reading the now-populated `app.log` for the real
`Reason`, not guessing further.

## 2026-12-24 -- HUMAN_CHECKS item 2 (background uniformity during trials): root cause
found, fix attempted and reverted -- NOT shipped this session, left for the next one

**The real bug, confirmed.** The user's `docs/screenshots/human/trial_brightness.png`
showed a hard diagonal edge splitting the field (half near-black, half blue-green nebula), a
large grey Moon, and an orange dot -- i.e. `BackgroundDressing`'s nebula wash and planets
bleeding into the assessment field during a real trial, which SPEC requires to be uniform
background everywhere a target can appear. A new test,
`BackgroundUniformityDuringTrialTests.BackgroundLuminance_IsUniformAcrossAllEightRegions_1920x1080`,
confirmed this quantitatively: sampling all 8 canonical region angles at the assessment
field's own representative eccentricity found region U at 0.148 versus ~0.036-0.042 for the
other seven (tolerance 0.01). Re-deriving `BuildNebulaWash`'s eccentricity math by hand found
two real bugs: (1) its position used `upDeg * 0.5` where `upDeg` was already
`bandMidUpDeg` (the band's own midpoint eccentricity) -- halving an already-midpoint value
computes a point half-way between the field's centre and the band midpoint, not "half-way up
the band" as the old comment claimed, landing the wash very close to (sometimes inside) the
assessment field's own outer edge; (2) its size, `diameter = 2 * bandMidRightDeg`, means a
quad whose radius alone reaches back toward the centre regardless of where it is positioned.

**The fix attempt and what it broke.** Repositioning via the same safe-interpolation formula
already used (and proven correct) for the planets a few lines below, and resizing based on
the band's own width instead of the midpoint's full distance from centre, did fix the new
uniformity test. It also broke an existing, unrelated one:
`Step09VisualQualityRenderTests.TargetSilhouette_IsNotASquare_1366x768`/`_1920x1080`, which
places a target asteroid at (angle 90 deg, eccentricity 5 deg) and asserts its rendered
silhouette is irregular, not a filled square/rectangle. With the fix applied, the ENTIRE
rendered frame read as "lit" (minX/maxY spanning literally 0 to width/height, ~99.9-100% of
all pixels above the test's 0.02 grayscale threshold) -- not a localized bleed near the
target, the whole image.

**This was isolated as thoroughly as the time budget allowed, and the result does not point
at any single obvious cause:**
- Disabling `BuildNebulaWash()` entirely (planets still built, with the *new* position/size
  values) -- still 100% fill.
- Also disabling both `BuildPlanet()` calls (`BackgroundDressing.Build()` a complete no-op,
  destroying children and doing nothing else) -- still 100% fill.
- Reverting `BackgroundDressing.cs` to the exact committed version at `6040a5c` (original
  buggy position/size, original opaque `CogniVision/SolidUnlit` shader) -- passes reliably,
  confirmed on multiple repeated runs.
- A `CogniVision/NebulaGlow` alpha-blended shader was tried first (to also fix the nebula's
  hard edge, a secondary complaint in the same report) and independently reproduced the same
  100%-fill regression on its own, with the ORIGINAL position/size formula still in place --
  so this is not specific to the position/size fix either.
- Confirmed the compiled assembly (`Library/ScriptAssemblies/CogniVision.Scene.dll`) was
  genuinely newer than each edited source file before every test run (ruling out a stale
  compiled-assembly/cache artifact, which several earlier, contradictory-seeming results in
  this same investigation had pointed at).

In short: the ORIGINAL, buggy position/size/shader combination happens to avoid tripping this
other test; every tried correct-looking variant (new position, new size, new shader, or no
nebula dressing at all) trips it, including combinations that share no code path with each
other. This smells like a URP transparent-queue or render-target side effect interacting
with `Step09VisualQualityRenderTests`' own manual `cam.Render()`-to-`RenderTexture` capture
technique (the same technique every screenshot/visual-quality test in this project uses), not
a straightforward logic bug in `BackgroundDressing.cs` -- but this was not proven, only
suspected, before time ran out.

**Decision: reverted `BackgroundDressing.cs` entirely back to `6040a5c` (no HUMAN_CHECKS item
2 code change shipped this session).** Shipping a fix that trades one failing test for
another is not an improvement, and CLAUDE.md's "never claim something works without running
it" / full-suite-green discipline rules out committing a test suite with a new, known
failure. `BackgroundUniformityDuringTrialTests.cs` (the new correctness test, which DOES
correctly fail against the still-buggy committed code) was not committed either, since a
known-failing test in the tree would misrepresent the suite as unhealthy to the next person
who runs it -- its full source is preserved in this session's transcript and the fix attempt
above is detailed enough to reconstruct exactly. **Next session: reconstruct both changes
together, then specifically investigate why they interact with
`Step09VisualQualityRenderTests` before committing either -- the debugging approach that
worked here was dumping the rendered frame to a PNG (`Texture2D.SetPixels`/`EncodeToPNG`
right before the assertion) and viewing it, plus a one-line `Debug.Log` of the computed
bbox/litCount/fillRatio, both far more informative than guessing from the numbers alone.**
