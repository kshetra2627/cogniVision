# CogniVision — Project Guide

A beginner-friendly guide to the whole project. Written in plain English; every technical
word is explained the first time it appears. If you're new to the team, start here, then
read `/docs/SPEC.md` (the detailed rulebook) and `/docs/DECISIONS.md` (the log of real
choices made along the way) when you need more depth on something specific.

**Keeping this file current is part of every build step.** Whoever finishes a step updates
the progress table and the "Completed steps" section in the same commit — see `CLAUDE.md`.

---

## 1. What CogniVision is

CogniVision is a **glaucoma screening test** — the kind of visual field check done at an
eye-care centre to look for early vision loss — made more engaging by presenting it as a
space game. Glaucoma is an eye disease that can quietly damage side (peripheral) vision
before a person notices anything is wrong, so catching it early matters.

**Who uses it:** adult patients, tested under the supervision of a clinician or a trained
operator, at an eye-care centre or clinic. It is not for children, and never used
unsupervised.

**What the patient does:** sits in front of a laptop, looking at a crosshair in the centre
of the screen (inside a simple spacecraft cockpit view). Small "asteroids" (the actual
visual test targets) appear briefly, one at a time, in different directions around that
centre point. The patient presses the Space bar the moment they see one. That's the whole
interaction — everything else (the space theme, the galaxies, the unlockable ship skins) is
there to make repeating this test more pleasant, not to change what gets measured.

**What it gives the clinician**, per eye (one eye is tested at a time, with the other one
patched):
- A **detection map**: how often the patient responded to a target in each of 8 directions.
- A **confirmation retest**: if a direction looked weak, the app automatically asks a few
  more questions in that direction (and a few in unaffected directions, so the patient can't
  tell which is being double-checked) to see if the weak result holds up.
- A **screening result**: one of three plain outcomes — *further tests recommended*, *no
  further tests indicated*, or *repeat the test* (the result wasn't reliable enough). This
  is combined across both eyes into one visit-level result too.
- Optional **rehabilitation training sessions**: extra practice sessions that focus more on
  a patient's weaker directions, for engagement — not treatment.

**What it never does:**
- It never gives a **diagnosis**. A screening result is a recommendation about whether to
  seek further testing, not a medical conclusion. Only an eye doctor, after proper testing,
  diagnoses glaucoma.
- It never gives a **probability or percentage chance** of having glaucoma.
- It never claims that the training exercises **improve, protect, repair or restore
  vision**, or **slow glaucoma**. The fixed, approved wording for that feature is:
  "Rehabilitation exercises. Effect on vision has not been established."

The current build runs on a Windows laptop, using the Space bar as the only response button.
**The laptop version is step one — the final intended product is a VR headset version**,
which can test a much wider field of vision than a flat screen can. Everything is being
built so a VR headset can be added later without rewriting the test logic, but no VR code is
written until the team knows which headset model will be used.

---

## 2. Progress at a glance

| Step | What it builds | Status | Commit |
|---|---|---|---|
| 0 | Foundation: Unity project, folder layout, no-hardcoding tooling | ✅ Done | `a80afa3` |
| 1 | Dependency spike: proved encryption + input timing work for real | ✅ Done | `5d1addd` |
| 2 | Config loading, screen-size math, geometry formulas | ✅ Done | `4426d7c` |
| 3 | Trial scheduler (randomized but reproducible) | ✅ Done | `faacd2a` |
| 4 | Trial timing engine (onset, response window, classification) | ✅ Done | `abd4d9a` |
| 5 | Security core: login, passwords, keys, lockout | ✅ Done | `949d387` |
| 6 | Encrypted database + crash recovery | ✅ Done | `512b1fc` |
| 7 | First real 3D rendering proof | ✅ Done | `9cf8274` |
| 8 | First full working session, end to end | ✅ Done | `4f3a190` (+`c8633c7`) |
| 9 | Lunar Frontier environment (cockpit, starfield, Moon, targets) + visual-quality pass | ✅ Done | `948b106` (+`cd94179`) |
| 10 | Per-eye sessions, adult wording/consent, confirmation retest, screening rule | ✅ Done (Milestone A, 1/7) | — |
| 12 | Patient-facing screens for one galaxy | ✅ Done (Milestone A, 2/7) | — |
| 13 | Full analysis + Results Dashboard | ✅ Done (Milestone A, 3/7) | — |
| 15 | Data management: export, backup, restore, deletion | ✅ Done (Milestone A, 4/7) | — |
| 14 | Rehabilitation training sessions | ✅ Done (Milestone A, 5/7) | — |
| 13b | Clinician shell + production session controller (user-directed insertion) | ✅ Done (Milestone A, 6/7) | — |
| 20 (partial) | Privacy/terms screens, app icon, splash off, tutorial, language test, licences | ✅ Done (Milestone A, 7/8) | — |
| — | Windows standalone build, log/file-evidence verification, `docs/DEMO_GUIDE.md` | ✅ Done (Milestone A, 8/8) — full interactive click-through is now a human check, `docs/HUMAN_CHECKS.md` | — |
| 11 | Scenery Director (background asteroids between trials) | ✅ Done (Milestone B, 1/5) | — |
| 19 | *(optional)* Session Comparison | ✅ Done (Milestone B, 2/5) | — |
| — | Fresh Windows build + full-suite run (cut-off's final item) | ✅ Done (Milestone B, part 1, final) | — |
| — | HUMAN_CHECKS fix: EventSystem missing (app unusable), window mode, clinician visuals | ✅ Done (fixed first, standing priority rule) | — |
| — | Wire Export/Backup buttons in Settings | ✅ Done (Export wired 2026-12-17; Backup was already wired) | — |
| 16 | Mission progression: unlocks, galaxy selection | ⬜ Not started (Milestone B, part 2) | — |
| 18 | One galaxy (Crystal Expanse, Ember Nebula or Horizon Reach — pick one) | ⬜ Not started (Milestone B, part 2) | — |
| 20 (rest), §22.1 | Remaining polish + full release checklist | ⬜ Not started (Milestone B, part 2) | — |
| 18 (galaxy 2) | Second new galaxy | ⬜ Not started (Milestone B, part 2) | — |
| 18 (galaxy 3) | Third new galaxy | ⬜ Not started (Milestone B, part 2) | — |
| 17 | Rocket skins | ⬜ Not started (Milestone B, part 2) | — |
| VR | VR headset version (the final intended product) | ⬜ Not started — planned, unscheduled; waiting to be told which headset has arrived | — |

**Current status:** the project is in **CONTINUOUS MODE** (since 2026-12-08), building every
remaining step in order, without stopping for approval between steps, on a **single line**,
now also running **autonomously** while the user is away (2026-12-16: proceed on the safest
option for any open question, log it in `docs/DECISIONS.md` as PROVISIONAL, never stop
unless a choice would weaken security or delete data). **Final deadline: 20 December
(updated 2026-12-16 evening, superseding the earlier 16 December 10 AM cut-off).** Milestone
A (Steps 12/13/15/14/13b/20-partial + Windows build/E2E/DEMO_GUIDE) finished 2026-12-14. The
build order was reordered early on (table above; see `docs/DECISIONS.md` 2026-12-08) so a
complete, demo-ready product exists as early as possible.

**Milestone B, part 1** (Step 11 → Step 19, user-set order 2026-12-15): both done
(`docs/step_reports/step_11.md`, `docs/step_reports/step_19.md`). The 16 December 10 AM
cut-off was then reached before Step 16 could start (`docs/DECISIONS.md` 2026-12-16
"Cut-off decision") — its own final item (a fresh Windows build and full-suite run) is done
(`docs/step_reports/windows_build_refresh_2026-12-16.md`).

**Milestone B, part 2** (new order, extension granted 2026-12-16 evening —
`docs/DECISIONS.md` "Extension to 20 December, new build order, autonomous mode"): wire the
Export/Backup buttons in Settings → Step 16 → one new galaxy (Step 18, building its
environment/validation pipeline reusably for galaxies 2 and 3) → rest of Step 20 + the full
§22.1 release checklist → galaxy 2 → galaxy 3 → Step 17. Each fully finished (same exit
criteria as every other step) before the next starts — nothing half-built; whatever isn't
reached by 20 December stays "Not started" here, with no stubs in the code. **Standing
priority rule, unchanged:** a bug the user reports from `docs/HUMAN_CHECKS.md` Part A (the
real built app) is fixed first, with a reproducing test, before any further work below it.
**One such bug landed 2026-12-17** — the real app was completely unusable (no `EventSystem`
anywhere, so no click or keystroke was ever routed); fixed, with a new regression test
proven failing before and passing after, plus a window-mode and clinician-screen visual fix
from the same report. **Follow-up same day:** the live session now switches to full screen
(back to windowed when it ends) so outer targets are never cut off by a small window, with
its own regression test. Full detail: `docs/DECISIONS.md` 2026-12-17 (two entries),
`docs/step_reports/human_checks_fix_eventsystem_2026-12-17.md`. Rebuilt into the shipped
`.exe` once the user finished testing the previous build.

**A second blocking bug landed 2026-12-18** (build `c90e691`): System Check's confirmation
toggles and START SESSION never responded to a click at all (missing `GraphicRaycaster` on
that screen's own canvas), plus no `Toggle` anywhere ever showed a checkmark. Fixed, with a
new regression test proven failing before and passing after. **Priority change the same
day: the user demos 19 December**, so Step 16 is stashed (not committed) and the project is
now working through the rest of that bug report (functional findings, then a full UI
redesign matching `docs/ui_reference/cognivision_reference.png`) before resuming Step 16.
Full detail: `docs/DECISIONS.md` 2026-12-18, `docs/step_reports/
human_checks_fix_system_check_2026-12-18.md`.

**A third blocking bug landed the same day**, found only once a real build was driven
through an actual session: both of this project's custom shaders were stripped from every
Windows build (looked up only via `Shader.Find`, never statically referenced), leaving the
live session completely blank with no full-screen switch. Fixed by adding both to Project
Settings > Graphics > Always Included Shaders, automatically, every build; new EditMode
regression test checks this directly (the real root cause is invisible to any PlayMode
test, since the Editor never strips shaders). Full detail: `docs/DECISIONS.md` 2026-12-18
(third entry), `docs/step_reports/human_checks_fix_shader_stripping_2026-12-18.md`.

**A real full session on the built player surfaced four more bugs 2026-12-19:** the
Countdown overlay never hid itself (stayed bouncing over every trial); "report failed"
sessions had no way to open anything (fixed with the SPEC-required C# live-counts
fallback, `LiveResultsFallback.cs`, when analysis can't run); and every text field's typed
text was invisible (white on white, from a stale pre-redesign fill color). Full detail:
`docs/DECISIONS.md` 2026-12-19, `docs/step_reports/
human_checks_fix_countdown_report_fields_2026-12-19.md`. Committed but not yet rebuilt --
the user was actively testing the previous build.

**Three more Part B items fixed 2026-12-19 (same session):** System Check's tick-mark
rendering (was two blue squares, now a real two-stroke tick via a new
`ProceduralUiTextures.BuildCheckmarkIcon()`); Home's unfinished-session card (now shows
patient code and date, not just a bare trial count) and session-count pluralization ("1
session" vs "N sessions"); Patient Detail's Reassign fields now hidden behind a "Reassign
session" button, mirroring Delete's existing two-step reveal pattern. Full detail:
`docs/step_reports/human_checks_part_b_system_check_home_reassign_2026-12-19.md`. Also
committed, not yet rebuilt, same reason.

**Settings fully redesigned 2026-12-19 (same session):** sectioned into Accounts/Backup &
restore/Export/Organisation contact (admin)/About; Restore, an account list with disable,
account-creation role choice/confirm-password, validated export destination, danger-style
plaintext export, and an admin-editable clinician contact (new
`ClinicianContactSettingsService`, writing back to `app_settings.json`) were all missing or
unwired before this. Full detail:
`docs/step_reports/human_checks_part_b_settings_redesign_2026-12-19.md`. Also committed,
not yet rebuilt, same reason.

**No "- -" placeholders, 2026-12-19 (same session):** the literal cause was
`PatientDetailController`'s null-`QualityFlag` fallback landing next to the session row's
own `" - "` field separator; fixed there and in two other bare-dash fallbacks
(`SessionComparisonController`, `ClinicianAppController.ShowSessionQuality`). Full detail:
`docs/step_reports/human_checks_part_b_no_double_dash_placeholders_2026-12-19.md`. Also
committed, not yet rebuilt, same reason.

**UI redesign screenshot batch + reference comparison, 2026-12-19 (same session):** new
`UiRedesignScreenshotCapture.cs` renders Home/Patient detail/Settings/Start session at
1920x1080; compared against `docs/ui_reference/cognivision_reference.png`. Clinician
screens and the Results Dashboard already match their own correct art-direction target
(CLAUDE.md 14.2); patient-facing flow screens (Welcome/Instructions/Calibration/Countdown)
still have a real, flagged gap that needs a richer procedural scene, not a quick fix. Full
detail: `docs/step_reports/human_checks_part_b_ui_redesign_screenshots_2026-12-19.md`. Also
committed, not yet rebuilt, same reason.

**New Part A report 2026-12-20, against the real built `.exe`:** re-confirmed several
2026-12-19 fixes were correct in source but never proven in a real rebuild, and found two
new real bugs while investigating "only Mission Briefing appears, other patient screens
skipped" -- the countdown briefly showed "0" (SPEC 13.3 is exactly 3, 2, 1, never 0), and
`KeyboardResponseInput` could silently fire a spurious press if a new listener is
constructed while the response key is still physically held down (the real production
race: the clinician holding the key from System Check's own confirmation at the exact
moment `BeginProductionSession` constructs `PatientFlowController`'s listener). Also fixed
Mission Complete's hardcoded "0 asteroids" to count real completed Scenery Director passes,
and a related `has_seen_tutorial`-marked-too-early bug. New end-to-end
`ProductionPatientFlowRealInteractionTests.cs` drives the real `ProductionSessionController
.Build()` through every patient screen to a real trial completion. Full detail:
`docs/step_reports/human_checks_part_a_countdown_asteroids_patientflow_2026-12-20.md`.

**New Part A report 2026-12-21, against rebuild `06b8dc4`:** root-caused "every session
says Report: Failed in the built app" to `ProductionSessionController` resolving
`analysis.python_path`/`script_path` against an unguaranteed process working directory
instead of `Application.dataPath` (new `AnalysisPathResolver`); added a PROVISIONAL SPEC
18.5 rule forcing REPEAT_TEST on near-zero engagement or all-control-trials-missed
(`screening.<platform>.min_engagement_rate`, needs clinical review before real use); made
the screening card always compute in C# from live Trial rows when Python fails
(`LiveResultsFallback`, supersedes the 2026-12-19 decision to leave it out); fixed
low-contrast stat tiles/screening cards; fixed the environment's Fixation crosshair
overlapping every patient-menu screen (new `PatientFlowController.StateChanged` event); and
removed the full stop from "MISSION COMPLETE". Full detail: `docs/step_reports/
human_checks_part_a_analysis_reliability_fixation_2026-12-21.md`.

**Item 3 (scenery confusion) also done, 2026-12-21 (same session):** root cause was
Lunar Frontier's "rocky"/"cratered" scenery colors nearly matching the target's own fixed
warm color (SPEC 5.2 "cool/dark-toned" violated), not a timing overlap (already proven
absent by existing `SceneryDirectorLiveTests`). Recolored every warm-toned scenery
category; new quantitative color-distance test. Full detail: `docs/step_reports/
human_checks_part_a_scenery_color_confusion_2026-12-21.md`. Still outstanding: item 4
(brightness in the built Player -- flagged open, existing automated luminance checks all
pass so nothing confirms the cause yet; user will supply a real in-trial screenshot at
`docs/screenshots/human/trial_brightness.png` to measure before any fix is attempted).

**Rebuilt successfully at commit `1a87bf8`** (0 errors, 0 warnings) -- Part A is complete
except item 4 above. **Part B item 1 (visual field map) done 2026-12-21:** fixed the
detection map's angular-edge pixelation (new antialiasing + a higher-resolution baked
texture used only for this widget), added a region-code + percentage label per wedge,
filled the previously-empty center donut hole with a fixation-cross icon, and gave the
legend real color swatches instead of plain text. Full detail: `docs/step_reports/
human_checks_part_b_detection_map_redesign_2026-12-21.md`. **Part B item 2 (screening
card/stat tiles) also done:** found and fixed one more surface with the same low-contrast
bug (`SessionComparisonController`'s own session cards). **Part B item 3 (direction-bar
labels) also done:** added the "Direction-wise performance" heading and a one-line
"Counts at right: missed / late" explainer. **Part B item 4 (per-trial log) also done:** a
new "Per-trial log" section on the Results Dashboard reads directly from Trial rows (the
report JSON never carried per-trial data) via new `TrialRepository.ListForTrialLog`.
**Part B item 5 (discarded-session gating) also done:** "View results" now only shows for
`session_status = "complete"`; other statuses show a real status sentence instead. **Part
B item 6 (System Check tick) also done:** `BuildCheckmarkIcon`'s middle vertex was the
highest point, not the lowest, drawing a caret ("^") instead of a checkmark. **Part B item
7 (continued UI redesign) started:** `BackgroundDressing`'s near-grey planets recolored
(blue ice-giant, rust-orange), nebula now two color layers; Moon/cockpit deliberately
deferred until the item-4 brightness measurement lands. **Also done: clinician card/bar
polish** -- `ClinicianScrollScreen.AddCard`/`AddBarRow` now have rounded corners and a
glow rim, matching the reference image's panel style (a real layout bug was caught and
fixed before committing).

**Part B item 13 (screenshot re-render) surfaced one more real bug, fixed 2026-12-22:**
`Step12ScreenshotCapture.cs` built `PatientFlowController` standalone and never hid the
environment's Fixation crosshair the two ways `ProductionSessionController.cs` already does,
so regenerated patient-menu screenshots still showed the exact "fixation circle overlaps the
text" bug the real app had already fixed — misrepresenting a fix that was real. Mirrored both
of production's steps in the harness; new assertions guard against it regressing (full
detail: `docs/DECISIONS.md` 2026-12-22 "Step12ScreenshotCapture" entry).

**A further HUMAN_CHECKS cycle (2026-12-24) fixed two more real bugs, through `6040a5c`:**
item 1, confirmation/control-phase trials all showing undetected despite a normal main-phase
rate, root-caused to SPEC §18.2 step 5's required transition screen never being wired up
(patients got no warning that trials resumed after what looked like Mission Complete) --
fixed with a new `SessionEngine` phase + events, proven by a real-production-flow test, and
incidentally surfacing a test-infrastructure gap (`IsApplicationFocusedOverride` hardcoded
null, silently discarding every simulated key press in batch-mode tests). Item 3, analysis
failures being undiagnosable, fixed by logging the failure reason via `CvLog`. Item 2
(background uniformity during trials) was root-caused precisely but its fix broke an
unrelated pre-existing render test in a way this session could not resolve in time, and was
reverted rather than shipped broken -- full detail in `docs/DECISIONS.md`'s 2026-12-24 entry.
Items 4-6 of the same priority message (detection map regressed to one disc, quality can say
OK when screening says repeat-the-test, clinician layout compaction) were not reached.

**This was the final HUMAN_CHECKS cycle before the user's Claude plan ran out.** Still open:
items 2, 4, 5, 6 above, the Moon/cockpit color question (blocked on the user's own in-trial
brightness screenshot, which never arrived), the rest of the open-ended UI redesign, and
everything after Step 19 in the table above. **`docs/NEXT_STEPS.md` is the actionable
handoff** for all of that — read it before starting new work in a future session, right after
this file and `docs/PROGRESS.md`'s handoff note.
See `docs/PROGRESS.md`'s current handoff note for the full order and the §22.1 checks that
need a second Windows account/laptop (`docs/HUMAN_CHECKS.md` Part C has the exact steps).

---

## 3. The tools we use, and why

| Tool | What it's for |
|---|---|
| **Unity** (6.3 LTS) | The game engine that renders the 3D cockpit/space scene and runs the whole app. |
| **C#** | The programming language Unity uses; almost all of this project's code is C#. |
| **Input System** (a Unity package) | Reads real keyboard presses (the Space bar) with precise timestamps — needed because the test measures reaction time. |
| **TextMeshPro** (a Unity package) | Renders all on-screen text sharply, at any size. |
| **URP** (Universal Render Pipeline) | Unity's rendering system; chosen for predictable, controllable lighting, which matters because the test needs every target to look equally bright regardless of which "galaxy" the patient is in. |
| **VS Code** | A lightweight code editor, useful for quickly reading or editing files, searching the project, and running git commands. |
| **Claude Code** | The AI assistant used to write and review most of this project's code, following the rules in `SPEC.md` and `CLAUDE.md`. |
| **Visual Studio Community 2022** | A full Windows development environment with a real debugger — used to step through C# code line by line while Unity is running (see §9 below). Free for this kind of use. |
| **Python** | Runs the statistics/analysis step after each session (counts, rates, the detection-map picture) and the screening-result rules, kept separate from Unity so the maths can be checked independently. |
| **SQLite3MC** (C# side) / **sqlcipher3** (Python side) | Two different libraries that both read and write the *same* encrypted database format (SQLCipher-compatible), so Unity and Python can share one file safely. |
| **Git** | Version control — every finished build step is one commit, so the project's whole history can be reviewed or rolled back. |
| **Windows DPAPI and CNG** | Built-in Windows security features. DPAPI protects the login keystore file so it only opens on this Windows account; CNG is used for fast, correct password-based key derivation (see the Step 8 note in §6 below). |
| **matplotlib** | A Python charting library, used to draw the 8-direction detection map picture that goes into each report. |

---

## 4. How the app works, end to end

1. A clinician **logs in** on the desktop screen (password-protected; the database stays
   locked/encrypted until then).
2. The clinician picks a **patient** (a random code like `CV-7K3M9Q`, never a real name),
   confirms consent, and chooses **which eye** to test and **assessment or training** mode.
3. A **System Check** confirms the screen is set up correctly, the response key works, and
   the other eye is patched.
4. The **session runs** inside Unity: the patient looks at the crosshair, asteroids (test
   targets) appear one at a time in a randomized-but-reproducible order and position, the
   patient presses Space when they see one, and every detail (when the target appeared, when
   — if ever — the key was pressed, how long it took) is written to the **encrypted
   database** as it happens.
5. If a direction looked weak, the app runs a short **confirmation retest** right after the
   main set of targets, before the session ends.
6. When the session finishes, Unity hands the database key to a **Python script**
   (`analyze.py`) over a private channel (never visible in logs or process lists), which
   reads the trial data, computes the statistics, the screening result, and draws the
   detection map picture, then hands it all back as one structured block of data.
7. Unity stores that report in the database and shows a **results screen**.
8. The clinician can later open the **Results Dashboard** to review results, export them, or
   compare sessions.

Unity never computes the statistics itself and Python never writes anything to disk
directly — the encrypted database is the single shared source of truth between them.

---

## 5. Key words (glossary)

- **Trial** — one single test event: one target asteroid shown, and whatever the patient did
  (or didn't do) about it. A session is built from many trials.
- **Region** — one of 8 directions around the centre (Upper-left, Upper, Upper-right, Right,
  Bottom-right, Bottom, Bottom-left, Left), always listed in that exact order everywhere in
  the project.
- **Eccentricity** — how far from the centre crosshair a target appears, measured in degrees
  of visual angle (not pixels, since that depends on screen size and viewing distance).
- **Exposure** — how long a target stays visible before it disappears.
- **Response window** — the time during which a key press still counts as "responding to
  this target" (a little longer than the exposure itself, since a patient can react just
  after a target vanishes).
- **Detected / missed / late** — the three possible outcomes of a trial: the patient pressed
  in time (*detected*), never pressed (*missed*), or pressed just after the allowed window
  closed (*late*).
- **Stray press** — a key press that happens when no target is currently active (e.g.
  between trials). Logged, but never counted as a response.
- **Invalid trial** — a trial thrown out for a technical reason (the window lost focus, the
  screen resolution changed mid-trial, etc.) — excluded from every statistic, never guessed
  at or invented.
- **Quality flag** — one overall label (OK / WARNING / INVALID) for how trustworthy a whole
  session's data is, based on things like how many trials were invalid or how many stray
  presses happened.
- **Main phase** — the first, fixed set of trials in a session (the ones all the main
  statistics are based on).
- **Confirmation retest** — extra trials added after the main phase, only in directions that
  looked weak, to check whether that weak result holds up.
- **Control trials** — extra trials added in *unaffected* directions during the confirmation
  retest, purely so the patient can't tell which directions are being double-checked.
- **Hemifield difference** — how much better or worse the top half of vision performed
  compared to the bottom half (or vice versa) — one of the signals used to decide the
  screening result.
- **Screening result** — the one clinical-facing output of the whole test: further tests
  recommended / no further tests indicated / repeat the test. Never a diagnosis.
- **Training session** — an optional rehabilitation/practice mode, excluded from every
  screening calculation.
- **Config** (configuration) — a plain data file that controls numbers and settings (e.g.
  how many trials, how bright, how long) without needing to change any code.
- **Golden fixture** — a fixed, shared example dataset used to prove that two different
  programs (the Unity/C# side and the Python side) compute exactly the same answer from the
  exact same input.
- **Step report** — a write-up, one per build step, describing what was built, how it was
  tested, and what wasn't tested yet (see §8 below for how to read one).
- **Commit** — one saved, named snapshot of the whole project in git, usually one per
  finished step (or one per meaningful fix).

---

## 6. Where things live

```
/SPEC.md-adjacent docs            (see /docs/ below — this is the reference material)
/CLAUDE.md                        working rules for whoever (human or AI) builds this project
/docs/
  SPEC.md                         the full, detailed rulebook (single source of truth)
  PROJECT_GUIDE.md                this file
  DECISIONS.md                    every real choice and bug found, with reasons, in date order
  PROGRESS.md                     a shorter, build-tracking version of the same history
  step_reports/step_NN.md         one detailed report per finished build step
  reviews/                        independent-reviewer findings at project milestones
  screenshots/step_NN/            real captured screenshots per step, for visual comparison
  asset_licenses.md               where every image/model/texture came from and its license
  ui_reference/                   the target visual look (a reference mockup image)
  luminance_report.md             measured brightness-consistency results (auto-generated)
  spec_changes_v2_12.md, _v2_13.md  plain-language summaries of major rulebook updates

/unity/CogniVision/               the actual Unity project
  Assets/CogniVision/
    Scripts/
      Core/        pure logic with no Unity dependency: randomness, timing, geometry, config
      Trials/      the trial state machine (what counts as detected/missed/late)
      Input/       reading the real keyboard response
      Security/    login, encryption, keys, accounts
      Data/        the encrypted database and its tables
      Analysis/    launching and talking to the Python script
      Scene/       everything visible: cockpit, starfield, Moon, targets, cameras
      Scene/Galaxy/  the galaxy catalog and environment-building code
      Session/     wires all of the above into one real, running session
      Adventure/   (future) galaxy/mission/unlock game-layer logic
      UI/          (future) the real on-screen menus and dashboard
      Generated/   files a script writes automatically (never hand-edited)
    Scenes/        the actual Unity scene files you can open and press Play on
    Tests/EditMode/   fast logic tests (no rendering)
    Tests/PlayMode/   real-rendering tests (camera, raycasts, screenshots)
  Assets/StreamingAssets/CogniVision/
    config/        every tunable number/setting lives here, never hard-coded in a script
    profiles/       the laptop display profile (screen size, viewing distance, etc.)
    strings/        every piece of user-visible text (not built yet)

/analysis/                        the Python side
  analyze.py                      the script Unity launches after each session
  cv_analysis/                    the actual statistics/report-building code
  tests/                          Python's own test suite

/tools/
  generate.py                     keeps generated files in sync with their data sources
  check_hardcoding.py             fails the build if a number/color/text is hard-coded

/Builds/Windows/                  the built CogniVision.exe (gitignored, build it yourself --
                                   see docs/DEMO_GUIDE.md)
```

**Where the running app's own data lives (not in this repo):**
`%AppData%\LocalLow\CogniVision Team\CogniVision\` — `logs\app.log` (the audit log, SPEC
§17.6), and, once first-run setup completes, `data\` (the encrypted database) and
`keystore.dat` (DPAPI-protected to the Windows account that created it). Company Name is
"CogniVision Team" (PROVISIONAL, changed 2026-12-14 from Unity's default "DefaultCompany" —
see `docs/DECISIONS.md`); an older `DefaultCompany\CogniVision\` folder from earlier manual
testing may still exist on this machine and is left for the user to remove themselves.

---

## 7. Completed steps, in detail

- **Step 0 — Foundation.** Set up the Unity project (version pinned exactly), the folder
  layout above, the rule that "Assessment" code can never depend on "Adventure" (game-layer)
  code, and the two automated checkers (`generate.py`, `check_hardcoding.py`).
- **Step 1 — Dependency spike.** Before building anything real, proved the two riskiest
  pieces actually work together on a real Windows build: the encrypted database (written by
  Unity, read by Python) and the exact timing behaviour of keyboard input. Nothing further
  was built until this was proven.
- **Step 2 — Config + display + geometry.** Config file loading and validation, plus the
  exact maths for converting "how far from centre, in degrees" into an actual screen
  position for any given screen size and viewing distance.
- **Step 3 — Assessment core.** The trial scheduler: which direction each trial lands in,
  in what order, using a reproducible random-number method (same settings always produce
  the same sequence, which matters for testing and fairness).
- **Step 4 — Trial state machine.** The exact rules for when a target appears, how long a
  key press still counts, and how a trial gets classified as detected/missed/late.
- **Step 5 — Security core.** Login, password hashing, account lockout after repeated wrong
  attempts, and the encryption building blocks everything else relies on.
- **Step 6 — Encrypted persistence.** The real database: tables, migrations (version-by-
  version schema changes), and crash recovery (what happens if the app closes unexpectedly
  mid-session — nothing is ever guessed or invented, only what was actually saved is kept).
- **Step 7 — Scene proof.** The first real 3D rendering: a camera matching the real screen's
  field of view, a fixation crosshair, and one placeholder target — proving the placement
  maths actually lines up with real rendered pixels.
- **Step 8 — End-to-end vertical slice.** The first version where a whole session could
  really run: real key presses, real timing, a real encrypted save, a real Python analysis
  run, and a basic results screen. **Two real bugs found and fixed here**: the password-based
  encryption key was taking 10+ seconds to compute (fixed using a faster Windows security
  feature, bringing it under a second); and simulated key presses in automated tests weren't
  being detected at all (a genuine input-handling bug, not a test problem).
- **Step 9 — Lunar Frontier environment, then a visual-quality pass.** Built the real
  cockpit, starfield, Moon and six target-asteroid shapes. The first version was
  "functionally correct but far from the reference" look, so a second pass added rounded
  cockpit-frame corners with a bevel highlight, a denser varied starfield, real crater/lunar
  surface textures, and background nebula/planets — plus a new preview scene that runs a
  real live session inside the finished-looking environment. **Two more real bugs found and
  fixed**: a missing step in building the target's 3D shape meant any texture would have
  looked completely flat; and a screen color bug (Unity was silently re-interpreting colour
  values as if a human had picked them in an art tool, when they were actually exact numbers
  from code) was distorting every brightness value in the scene.
- **Step 10 — Per-eye sessions, adult wording/consent, confirmation retest, screening
  rule.** Added a schema migration (`Session.eye`, `Trial.phase`, consent-field rename,
  research-consent/follow-up-outcome fields), a confirmation-retest trial scheduler (flags
  weak directions, adds extra trials, caps/prioritizes if there are too many), the §18.5
  screening-result rule (further tests recommended / no further tests indicated / repeat
  the test) in both Python and C# proven against shared test fixtures, the eye-patch
  confirmation gate, and the four fixed screening sentences. **One real bug caught at
  review, not by a test:** `Session.eye` was first going to default old rows to "left" when
  backfilled — caught before it shipped and changed to a `not_recorded` value that is never
  guessed and is excluded from the screening result. **Built partly by a background
  specialist sub-session** (the confirmation scheduler and C# side) working in parallel with
  the main session (the Python side) on separate files, then checked and merged together.
- **Step 12 — Patient-facing screens for one galaxy.** All ten patient screens (Welcome,
  Galaxy Selection, Mission Briefing, Instructions, Calibration, Countdown, Paused,
  Confirmation-phase-start, Mission Complete, Mission Ended Early) as real, working,
  keyboard-navigable spatial-style world-space glass panels (section 14.2), plus the
  clinician-facing System Check gate (section 12). **Two real bugs caught by looking at
  actual screenshots, not by tests passing:** screen objects leaking across tests (never
  parented under their controller, so a test's cleanup never destroyed them, and leftover
  screens from earlier tests visibly bled into later screenshots); wrong internal lookup
  paths that crashed the moment certain screens tried to update their own text. Three
  things deliberately not done yet, tracked in `DECISIONS.md` rather than silently skipped:
  the background blur behind each glass panel, icon-free text-only Instructions (no icon
  art pipeline exists yet), and the wiring from these screens to a real (not test-only)
  running session — that last one must be finished before the Windows-build end-to-end
  test later in Milestone A.
- **Step 13 — Full analysis + Results Dashboard.** The real clinician-facing Results
  Dashboard (screening-result card(s), three status badges, trial statistics, direction
  bars, an 8-wedge detection map, missed-response pattern, confirmation results table,
  Export/Retry buttons, provenance line, laptop banner), Session Quality screen, Training
  Report, and the separate Mission Summary card — all built on the analysis plumbing
  (`ReportStatistics.ComputeVisitScreening`, three Dashboard view-models) merged earlier from
  a background specialist sub-session. **Scoped to these three screens only** (not the rest
  of SPEC §13.4's clinician desktop shell — Login/Home/Patient detail/Settings — which is not
  assigned to any step yet; see `DECISIONS.md` 2026-12-09). **Two real bugs caught by looking
  at actual screenshots, not by tests passing:** a `Mask` component silently clipped all UI
  to nothing in the screenshot test (no usable stencil buffer in the capture RenderTexture;
  switched to `RectMask2D`, which doesn't depend on one); the detection map rendered many
  times its intended size because the parent layout group's force-expand setting overrode
  its fixed size (fixed with a nested layout group). Export/Retry buttons fire real events
  but do nothing yet — the actual export is Step 15 scope.
- **Step 15 — Data management.** Merged from a background specialist sub-session working in
  parallel, then checked against SPEC §17.7 directly and finished rather than assumed
  complete because the merge had no conflicts: `ExportService` (encrypted `.cvx` + admin-only
  plaintext export, cloud-sync folder refusal), `BackupService`, `RestoreService` (the full
  crash-safe marker-based restore protocol — force-quit after any step and restart lands in
  either the fully restored or fully original state, never a mix), `DeletionService`,
  `RetentionService`, `AccountManagementService`. Four real gaps found and closed this
  session: `analysis/tools/decrypt_export.py` (SPEC names it, didn't exist at all); the
  visit-level screening field in exports (needed this session's own Step 13
  `ComputeVisitScreening`; wired in via a new `CogniVision.Session`-layer
  `ExportVisitScreeningAugmenter`, since `CogniVision.Data` cannot reference
  `CogniVision.Analysis` without a circular assembly reference); `export.disclaimer` wired to
  the real string table; the three export/deletion/backup-restore "howto" docs (Step-0
  title-only stubs) filled in for real. 37+4 real file-I/O tests (genuine temp files/DB
  throughout). **Same clinician-desktop-shell gap as Step 13:** none of this is reachable
  from a running UI yet.
- **Step 14 — Rehabilitation training.** Merged from the same background sub-session as
  Step 15: every standalone SPEC §19 piece (region weighting, per-region levels, trial
  generator, training report builder) already built and unit-tested, but not wired into a
  live session. Finished it: the real "most recent eligible assessment session" DB query
  (`TrainingWeightingSource`), a real `training` config key (exactly the already-documented
  PROVISIONAL defaults), and live wiring into `LiveSessionController` (the only "live"
  session driver that exists — still test-gated, no production controller exists yet).
  Training trials are drawn one at a time, right before each starts, since each draw must
  see the region's current level after this session's own prior outcomes — a real
  architectural difference from the assessment path's pre-built stimulus list. At session
  end, a new `TrainingSessionReportService` builds and stores the training report directly,
  never shelling out to `analyze.py`. Proven live (not just unit-tested) with real simulated
  key presses: a training session completes, schedules no confirmation phase, stores a
  report with no screening block, and detecting every trial levels up at least one repeated
  region. **Same clinician-desktop-shell gap:** this proves the logic works end to end, not
  that training is reachable from a running app.
- **Step 13b — Clinician shell + production session controller.** User-directed insertion
  that closes the gap every one of the three prior reports flagged. Built the full
  clinician screen flow (First-run setup, Login, Home — pseudonymous patient codes only,
  Patient detail, Start session, System Check as a real pre-session gate, Results/reports,
  Settings, About, Logout, idle-timeout auto-lock) and a new `ProductionSessionController`
  — the first real, shippable (not test-gated) session driver — sharing its trial-engine
  core with the test-only `LiveSessionController` through a new `SessionEngine` class so the
  logic is never duplicated. Also fixed, as required before this step could be committed:
  exception messages that embedded patient codes (now fixed, non-identifying text
  everywhere in `Scripts/`); `CvLog`, redesigned so SPEC §17.6's message-catalog and
  parameter-allowlist rule is enforced by the compiler, not caller discipline, with
  `tools/check_hardcoding.py` now failing on any stray `Debug.Log*` call; and a
  `ReleaseBuildCleanlinessTests.cs` proving a release build contains no test DB key, no
  test-gated code, and no fast-timing test config — which caught a real problem along the
  way: those test configs had been shipping inside `StreamingAssets` (packaged into every
  build regardless of `#if` guards) and were relocated to a genuinely build-excluded
  test-data folder. 336/336 EditMode, 45/45 PlayMode, 128/128 pytest, all 0 failed/0
  skipped.
- **Step 13b follow-up (same session, 2026-12-14) — the production path was actually
  skipping the entire patient-facing flow.** Found while re-verifying Step 13b's own status:
  `ProductionSessionController` jumped straight into trials the instant the clinician
  clicked through System Check, with no Welcome/Galaxy Selection/Mission Briefing/
  Instructions/Calibration/Countdown at all, and the Esc clinician-pause overlay (SPEC §7.5)
  was never wired into the real shell either, even though `SessionEngine` already exposed
  everything needed. Fixed: `ProductionSessionController` now builds a real
  `PatientFlowController` and only constructs `SessionEngine` once Countdown's
  `GameplayShouldStart` fires; a new `ClinicianPauseOverlayController` handles the
  password-gated Resume/Abort overlay via a new `ClinicianScrollScreen.BuildAsScreenSpaceOverlay`
  entry point (additive, existing screens unaffected).
- **Step 20 (partial) — Privacy/terms screens, app icon, splash off, tutorial, language
  test, licences.** Privacy notice / terms of use screens reusing Line 3's already-merged
  legal text and `LegalNoticeContent` (built, never reachable from any screen before this
  step), wired from Login and Settings → About. A procedurally generated app icon (reusing
  the fixation-target motif and `design_tokens.json`'s own colors, applied via a one-off
  Editor tool rather than hand-edited `ProjectSettings.asset` YAML). Splash screen off. The
  tutorial Instructions screen — already built in Step 12 but, per the follow-up fix above,
  never actually reachable in a real session — now genuinely runs. §20 language test
  re-confirmed clean; `asset_licenses.md` updated.
- **Windows standalone build + E2E (Milestone A, final item).** The project's first actual
  Player build, which found two real bugs nothing in the test suites could have caught: no
  scene anywhere referenced `ClinicianAppController` (fixed with a new `Main.unity` scene and
  Editor tool, `MainSceneSetup.cs`), and three dev-preview scripts had a malformed
  `#if UNITY_INCLUDE_TESTS` guard that only broke in an actual release build (fixed; a new
  project-wide `ReleaseBuildCleanlinessTests.cs` check guards against the same mistake
  recurring). A new `WindowsBuildScript.cs` builds Release-configuration
  `Builds\Windows\CogniVision.exe`. Company Name changed to "CogniVision Team"
  (PROVISIONAL) and every telemetry/analytics/crash-reporting channel turned off so the app
  is fully offline (`TelemetryDisabledTests.cs` enforces this every run) — full detail in
  `docs/DECISIONS.md` 2026-12-14. **A permanent rule now forbids driving the app's GUI or
  controlling the screen at all** (launching and testing the real build visibly took over
  the user's own in-use screen) — verification from here on is log/file evidence and
  automated suites only; the full interactive click-through moved entirely into
  `docs/HUMAN_CHECKS.md`.
- **Step 11 — Scenery Director (Milestone B, 1/5).** The real scenery asteroid library (5
  categories × 6 deterministic procedural models, generalizing `TargetAsteroidMeshLibrary`'s
  seeded-displacement pattern) and a real `SceneryDirector`: two independent PCG32 streams
  seeded from `scene_seed` (never stream 1), object pooling built before the first trial
  starts, and SPEC §5.3's three scheduling rules (only during inter-trial delay, must clear
  before the next already-known onset, respects `max_concurrent`/`min_gap_between_ms`), each
  completed pass logging one `GameplayEvent`. Found that `GameplayEvent`'s
  `gameplay_session_id` foreign key had nothing to point at — no `GameplaySession` row had
  ever been created, since that table's real meaning (mission/rocket-skin choice, unlocks) is
  Step 16 scope. Added a minimal `GameplaySessionRepository` scoped strictly to what this step
  needs, not Step 16's logic (full reasoning in `docs/DECISIONS.md` 2026-12-15). Also gave
  `SceneSeed.Derive` — written early, never called by any runtime code — its first real
  caller. A dedicated PlayMode test proves, through a real live session, both that scenery
  never renders during an active trial and that a real pass actually completes and logs an
  event.
- **Step 19 — *(optional)* Session Comparison (Milestone B, 2/5, last item before the
  cut-off).** A side-by-side view of two past sessions' detection rate, mean reaction time
  and detection maps, reached from the Session Quality screen. Found that Session Quality
  itself (built Step 13) had never been wired into the real app at all — closed as a
  required prerequisite, not scope creep (full reasoning `docs/DECISIONS.md` 2026-12-16).
  Only offered for assessment sessions (never training), and only when a prior session
  exists for the same patient/eye/platform/config with a valid (non-invalid) quality flag.

---

## 8. Remaining steps, and how each will be checked

- **Step 16 — Mission progression.** Unlocking new galaxies and rocket skins by finishing a
  mission (never by test performance). Not started yet — next in the current build order
  (`docs/PROGRESS.md`). Checked with: tests proving unlocks never depend on detection rate.
- **Step 17 — Rocket skins.** The four cosmetic ship-skin options. Not started yet.
- **Step 18 — Additional galaxies.** Three more visual environments, each re-checked against
  the same brightness-consistency rule as Lunar Frontier. Not started yet; the first one
  will build the environment/validation pipeline reusably for the other two.
- **Step 20 — Polish and final verification.** Every remaining polish item (app icon, no
  placeholder text, language checks, etc.) and the full release checklist.
- **VR headset version.** The real final product — planned in detail (`SPEC.md` Appendix
  C.2) but deliberately not started until a specific headset model is confirmed.

---

## 9. How to run and check things yourself

**Opening a scene and pressing Play:**
1. Open Unity Hub, open the `CogniVision` project.
2. In the **Project** window, go to `Assets/CogniVision/Scenes/`.
3. Double-click a scene (e.g. `PreviewLunarFrontierLiveSession.unity`) to open it.
4. Press the **Play** button at the top of the Editor.

**Running the automated test suites** (from a terminal, with Unity closed):
- Unity's own tests run through Unity itself in "batch mode" (no visible window) — this is
  normally done for you as part of a build step, but the short version is: Unity is launched
  with `-runTests -testPlatform EditMode` (fast logic tests) or `-testPlatform PlayMode`
  (real rendering tests), and writes a results file you can read afterward.
- Python's tests run with `pytest` from the `analysis/` folder.
- `python tools/check_hardcoding.py` scans for any number/color/text that should have been
  put in a config file instead.
- `python tools/generate.py --check` confirms the auto-generated files still match their
  data sources.

**Reading a step report** (`docs/step_reports/step_NN.md`): every report follows the same
shape — what was built, a checklist mapping each rulebook requirement to the test or
screenshot that proves it, the full test-suite counts (should always read "0 failed, 0
skipped"), a section on what was *not* tested yet (so nothing is silently assumed to work),
and manual steps you can do yourself to see it working.

---

## 10. Learning path: where to look first

If you want to understand the code, read things in roughly this order:
1. **`docs/SPEC.md` §1 and §5–§8** — the core rules about trials, regions, and timing. This
   is the "why" behind almost everything else.
2. **`Scripts/Core/Scheduling/StimulusSequenceGenerator.cs`** — how the sequence of trials
   gets built. Pure logic, no Unity dependency, a good first read.
3. **`Scripts/Trials/` (TrialClassifier, KeyEventFilter)** — how a key press (or its
   absence) turns into detected/missed/late.
4. **`Scripts/Session/LiveSessionController.cs`** — the single file that ties the whole
   trial loop together for a real, running session. Long, but it's the clearest "whole
   picture in one place" file in the project.
5. **`Scripts/Scene/Galaxy/LunarFrontierEnvironmentBuilder.cs`** — how the visible
   cockpit/starfield/Moon/target scene gets built.
6. **`analysis/cv_analysis/`** — the Python side that turns raw trial rows into the
   statistics and the screening result.
7. **A recent `docs/step_reports/step_NN.md`** — to see how a finished piece of work is
   actually described and proven.

---

## 11. Reading and debugging the code with Visual Studio Community 2022

This is the mentor's recommended setup for actually stepping through the code while it runs,
not just reading it.

**One-time setup:**
1. Open **Unity Hub** → **Installs** → find this project's Unity version → the **gear/⋮
   menu** → **Add Modules** → tick **Microsoft Visual Studio Community** (if not already
   installed) and install it.
2. In the **Unity Editor**, go to **Edit → Preferences → External Tools**, set the external
   script editor to **Visual Studio 2022**, then click **Regenerate project files**. This
   creates/refreshes the `.sln`/`.csproj` files Visual Studio needs to understand the whole
   project (not just one script).

**What IntelliSense does:** as you type in Visual Studio, it shows you what fields/methods
exist on a class, catches typos and type mistakes before you even run anything, and lets you
jump straight to a method's definition (right-click → **Go to Definition**).

**What "Attach to Unity" does:** normally Visual Studio and Unity are two separate programs.
"Attach to Unity" (**Debug → Attach Unity Debugger** in Visual Studio, with the Unity Editor
already open) connects them, so a **breakpoint** you set in Visual Studio will actually pause
Unity the moment that line of code runs, and you can inspect every variable's real value at
that exact moment. **The Unity Editor must already be open for this to work** — if Unity is
closed (as it usually is while an automated batch-mode build/test is running), there is
nothing to attach to.

**The 3 best places to set a breakpoint to understand one trial**, in the order a trial
actually happens:
1. **Where a target appears** — `LiveSessionController.StartTrial()` (in
   `Scripts/Session/LiveSessionController.cs`), specifically the line that calls
   `TargetAsteroidPlaceholder.Place(...)`. Pausing here shows you exactly which direction,
   size and brightness were chosen for this trial.
2. **Where a key press is classified** — `KeyEventFilter.RegisterKeyDown(...)` (in
   `Scripts/Trials/KeyEventFilter.cs`) to see the debounce check, then
   `TrialClassifier.Classify(...)` (in `Scripts/Trials/TrialClassifier.cs`) to see the actual
   detected/missed/late decision being made from the onset/offset/press timestamps.
3. **Where a trial is saved** — `LiveSessionController.WriteTrial(...)` (in
   `Scripts/Session/LiveSessionController.cs`), which builds the record that then goes into
   `TrialRepository.InsertIdempotent(...)` (in `Scripts/Data/Repositories/TrialRepository.cs`)
   — the actual database write.

---

## 12. Open questions for our mentor

- The assessment timing defaults (`SPEC.md` §3.1: exposure length, response window, etc.)
  have not been reviewed by a clinical expert for an older-adult population — they are
  engineering placeholders, not validated numbers.
- The screening-result thresholds (`SPEC.md` §18.5: how big a hemifield difference counts,
  how low an overall detection rate counts, etc.) are first-pass engineering values, not
  clinically validated.
- The confirmation-retest and rehabilitation-training numeric defaults (how many extra
  trials, how the difficulty levels adjust) are similarly unvalidated placeholders.
- Which VR headset model the project should actually target, and when it will arrive — the
  whole VR step is planned but intentionally unscheduled until this is known.
- **(2026-12-08, PROVISIONAL)** The exact wording of the screening reason string for an
  INCONCLUSIVE confirmation result ("Confirmation result for {Region} was inconclusive") —
  SPEC §18.5 does not give example wording for this one case. See `DECISIONS.md` 2026-12-08.
