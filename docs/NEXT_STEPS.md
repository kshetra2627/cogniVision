# NEXT_STEPS — handoff for whoever continues (written 2026-12-22)

This file exists because the user's Claude plan runs out around 2026-12-23 12:00. It lists
every unfinished item from the current build order, in the order SPEC §22 and the user's own
priority list put them, each with: the SPEC section(s) to read first, the files involved, how
to test it, and any PROVISIONAL decision the mentor still needs to review. Read
`CLAUDE.md` and `docs/SPEC.md` (v2.13) before touching anything — its rules (no GUI
automation, no hardcoding, pure C# logic, one step per session, etc.) still apply in full.

`docs/PROGRESS.md` has the full day-by-day history; `docs/PROJECT_GUIDE.md` section 8 has a
shorter "remaining steps" summary. This file is the actionable version of both, specifically
for picking the work back up.

---

## 0. Where things stand right now

As of commit `4e148d7` (2026-12-22): all of HUMAN_CHECKS Part A (screening result always
shown, reliability/REPEAT_TEST rule, scenery color confusion, §11.8 brightness check already
passing before this round of fixes) and Part B items 1-11 are done, tested and committed.
Full suites are green: EditMode 409/409, PlayMode 60/60, `check_hardcoding.py` clean,
`generate.py --check` clean. A rebuild via `tools/run_build.sh` succeeded earlier this session
(0 errors/0 warnings) and should be repeated as the very last step before handing off (see
§8 below) so the build on disk matches the final commit.

**Still blocked, pick up first if the file now exists:** the user said they would take a real
in-trial screenshot and save it as `docs/screenshots/human/trial_brightness.png` (not a phone
photo) to let us measure actual pixel values of the Moon, its glow, the background and a
target during a real trial, per SPEC §11.8. As of this writing that file does not exist yet.
If it appears: read it, measure the four regions' pixel values (a short Python script with
Pillow is enough — no need to add it as a permanent tool unless the measurement finds a real
problem worth guarding with a test), and report whether the Moon/glow are dimmer than the
dimmest target and whether the glow lowers target contrast near fixation. Only recolor the
Moon or cockpit materials if the measurement shows a real problem — do not recolor on
suspicion alone, since both sit inside SPEC §11.5/§11.6's measured regions and an
unmeasured change there is exactly the kind of risk this file exists to flag.

---

## 1. Rest of the UI redesign (Part B items 7/12/13, open-ended)

**SPEC:** §13.6 (the spec wins where it conflicts with `docs/ui_reference/
cognivision_reference.png`), §14.2 (art direction: patient = spatial glass-panel cockpit,
gameplay = minimal, clinician = flat bento grid), §14.6 (polish rules: no purple gradients,
no pill buttons, no emoji, no em dashes, no placeholder/fake text, no AI-generated images).

**Status:** detection map, stat tiles/screening card contrast, direction-bar labels, per-trial
log, discarded-session gating, System Check tick, and clinician card/bar rounding + glow rim
are all done (see `docs/DECISIONS.md` 2026-12-21/22 entries and the matching step reports in
`docs/step_reports/human_checks_part_b_*.md`). What is **not** done is a full layout
restructure of the Results Dashboard into the reference's side-by-side bento grid (currently
one long vertical scroll — compare `docs/screenshots/step_13/results_dashboard.png` against
the reference's "Performance Summary" panel) and the patient-menu screens' backgrounds, which
are currently flat grey outside the glass panel (see `docs/screenshots/step_12/
patient_welcome.png`) where the reference shows a starfield/nebula/planets behind every panel.

**Files:** `unity/.../Session/UI/ClinicianScrollScreen.cs` and `ResultsDashboardController.cs`
(layout), `unity/.../Session/UI/PatientFlowController.cs` + `Scene/Galaxy/
LunarFrontierEnvironmentBuilder.cs` + `Scene/BackgroundDressing.cs` (patient-menu background —
**investigate first**: `BackgroundDressing` is built as part of the environment and is never
explicitly hidden, so the flat-grey appearance behind patient-menu panels needs tracing before
assuming it's a quick fix; it may be a camera FOV/distance issue rather than a missing
feature).

**How to test:** `unity/.../Tests/PlayMode/Step12ScreenshotCapture.cs` (patient screens) and
the clinician screenshot tests (`Step13ScreenshotCapture.cs` or equivalent — check
`docs/screenshots/step_13/`) regenerate 1920x1080 PNGs; compare by eye against
`docs/ui_reference/cognivision_reference.png` after every change, the way this session did
(the fixation-overlap bug in `Step12ScreenshotCapture.cs`, fixed in commit `4e148d7`, was only
caught by actually looking at a regenerated screenshot, not by the suites passing).

**PROVISIONAL:** none new; this is open-ended polish, not a SPEC requirement, and is
deliberately last priority per the user's 2026-12-22 instruction ("Part B items in this
order: ... then the UI redesign").

---

## 2. Step 16 — Mission progression

**SPEC:** §22's build order (unlocking new galaxies and rocket skins by **finishing** a
mission, never by detection performance — "Missions complete by presenting all trials, never
by detection performance" is a standing CLAUDE.md rule, not just this step's).

**Status:** not started. `GameplaySessionRepository` already exists but is deliberately scoped
to only what Step 11 (Scenery Director) needed — its real meaning (mission/rocket-skin choice,
unlocks) is this step's scope (see `docs/DECISIONS.md` 2026-12-15).

**Files to look at first:** `unity/.../Scripts/Data/Repositories/GameplaySessionRepository.cs`,
`unity/.../Scripts/Scene/Galaxy/GalaxyCatalog.cs`, `unity/.../Scripts/Session/UI/
PatientFlowController.cs` (galaxy/ship selection screens already exist, currently showing a
single galaxy with "Change ship" disabled-looking text — see
`docs/screenshots/step_12/patient_galaxy_selection.png`).

**How to test:** a new test proving unlocks are driven strictly by "mission presented all
trials" (session completion), never by `detection_rate` or any other performance metric —
this is the exact acceptance test CLAUDE.md and PROJECT_GUIDE.md section 8 already call for.

**PROVISIONAL:** none recorded yet; this step will likely need its own PROVISIONAL decisions
for exact unlock thresholds (e.g. "one galaxy unlocks per N completed missions") since SPEC
does not give numbers — record whatever is chosen in `docs/DECISIONS.md` before implementing.

---

## 3. Step 18 — Additional galaxies (three more)

**SPEC:** §11.5/§11.6/§11.8 (every galaxy must pass the same destination-body, cockpit and
background-luminance checks as Lunar Frontier); "Galaxies are richer, not harder" and "Galaxy
asteroid styles are scenery only" (CLAUDE.md).

**Status:** not started. The first new galaxy should build the environment/validation pipeline
reusably (per `docs/PROJECT_GUIDE.md` section 8) so galaxies 2 and 3 are much cheaper.

**Files:** `galaxy_catalog.json` (add entries, no galaxy-specific code branches per CLAUDE.md),
`unity/.../Scripts/Scene/Galaxy/LunarFrontierEnvironmentBuilder.cs` (generalize into a
catalog-driven builder if it is not already fully data-driven), `unity/.../Scripts/Scene/
SceneryAsteroidMeshLibrary.cs` (scenery styles per galaxy), the §11.5/11.6/11.8 validation
tests already written for Lunar Frontier (find via `Step09VisualQualityRenderTests.cs` /
`SceneryBrightnessTests.cs` / `SceneProofTests.cs` and generalize them to run per-galaxy).

**How to test:** re-run the exact same FOV/destination-body/cockpit/luminance checks per new
galaxy and skin; "a galaxy or skin that fails any check is hidden" (CLAUDE.md) — write a test
proving a failing galaxy is excluded from the selection screen, not just logged.

**PROVISIONAL:** none yet; each new galaxy's specific color/scenery choices should go through
the same "no purple gradients, scenery is cool/dark-toned, targets stay warm-toned" rule this
session confirmed via SPEC §5.2/§2.5/§22 for the color recolor work (see `docs/DECISIONS.md`
2026-12-22 entry on scenery color confusion).

---

## 4. Step 17 — Rocket skins

**SPEC:** §22 build order; same "never changes any stimulus parameter" rule as galaxies
(CLAUDE.md: "Galaxy/mission/rocket never change any stimulus parameter").

**Status:** not started. The four cosmetic ship-skin options have no code yet.

**Files:** likely a new `RocketSkinCatalog` (config-driven, no hardcoding per SPEC §0.3) plus
a small addition to the galaxy/ship selection screen in `PatientFlowController.cs`
("Change ship" is already a placeholder label there, see `docs/screenshots/step_12/
patient_galaxy_selection.png`).

**How to test:** a test proving a skin change never alters any `Trial` stimulus parameter for
a fixed seed (the same invariant Step 11's scenery-on/off test already proves for scenery —
reuse that pattern).

**PROVISIONAL:** none yet; the four skins' actual visual designs are an open design choice,
not a SPEC value.

---

## 5. Rest of Step 20 — Polish and final verification

**SPEC:** §14.6 (polish rules), §20 (validation/language rules), §22.1 (release checklist,
below — overlaps heavily with this step).

**Status (partial, done 2026-12-19/20):** privacy/terms screens, procedural app icon,
splash screen off, the Instructions tutorial actually reachable, §20 language test re-confirmed
clean, `asset_licenses.md` updated. **Not done:** the manual click-through across every screen
at 1366x768 / 1920x1080 / 2560x1600 and Windows scaling 100%/125%/150% (this is a
`docs/HUMAN_CHECKS.md` item per CLAUDE.md's GUI-automation ban, not something to script);
build size and cold-start time have not been recorded; the app icon's presence in the
**installer** specifically (vs. just the window/taskbar) is unverified.

**Files:** `docs/HUMAN_CHECKS.md` (add the resolution/scaling click-through steps here if not
already present), `tools/run_build.sh` / `WindowsBuildScript.cs` (build size/cold-start
timing), `docs/asset_licenses.md`.

**How to test:** most of this section is inherently a human check (CLAUDE.md forbids
automating screen/window interaction) — write the exact steps into `docs/HUMAN_CHECKS.md`
rather than attempting it directly, the same discipline used for every other Part A/B item
that needed real-build verification this session.

**PROVISIONAL:** none new.

---

## 6. §22.1 Release checklist (full)

Copied from `docs/SPEC.md` §22.1 for convenience — track completion in
`docs/release_checklist.md` (create it if it does not exist), each item noting how it was
verified:

- [ ] All automated test suites pass (Unity EditMode, PlayMode, pytest, hardcoding check,
  language test, security tests) — **currently true** as of commit `4e148d7`; re-verify before
  calling this item done for real.
- [ ] Every button and menu item clicked through manually on every screen; none dead, none
  placeholder. (Human check.)
- [ ] Every action shows a success or a clear error message (test by forcing each failure).
- [ ] No horizontal scrolling or clipped text on clinician screens at 1366×768, 1920×1080 and
  2560×1600, at Windows scaling 100%, 125% and 150%. (Human check.)
- [ ] Patient screens checked at the same resolutions in full-screen. (Human check.)
- [ ] No placeholder text, no emoji, no em dashes, no purple UI gradients, no pill buttons, no
  fake numbers (automated scans — `check_hardcoding.py` and the §20 language test cover part
  of this — plus a manual pass).
- [ ] App icon present in the window, taskbar **and installer**; window titles correct.
- [ ] Unity splash screen disabled; no "Made with" badges anywhere. (Already done — verify it
  survives the final rebuild.)
- [ ] Privacy notice and terms of use screens present, reviewed by the supervisor or
  institution, versions and dates shown. (The versions/dates are PROVISIONAL placeholders —
  see §7 below; the supervisor/institution review itself cannot be done by Claude.)
- [ ] About screen version, build date and computed copyright year correct.
- [ ] `/docs/asset_licenses.md` lists every asset; no AI-generated images.
- [ ] Textures compressed; build size and cold-start time recorded.
- [ ] **Clean install on a second Windows laptop** (or a fresh Windows account): first-run
  setup, one full session, backup, restore on that machine — this is the "Part C
  second-computer checks" the user referred to. Write exact steps into
  `docs/HUMAN_CHECKS.md`; CLAUDE.md's GUI-automation ban applies here just as much as on this
  machine — never attempt to drive it remotely or script it.
- [ ] Spec disclaimer text appears on every report and export.

---

## 7. VR headset version (Appendix C, the intended final product)

**SPEC:** Appendix C.1 (Bluetooth response button), C.2 (VR headset — explicitly "not merely
an optional future milestone, it is the intended final product"), C.3 (head tracking). The
whole appendix is explicitly **not to be built** until a specific headset model is confirmed
("Claude Code must not implement any of this until the spec is updated to a version that moves
it into §22" / CLAUDE.md: "do NOT build any VR code ... until told which headset model has
arrived").

**Status:** correctly unstarted. `IResponseInput`/`IHeadTracker` abstractions already exist
and are the only VR-readiness this codebase should have right now — do not add more.

**What to do when a headset arrives:** C.2 needs a headset display profile (model, resolution,
native/usable FOV, IPD handling) and a new, wider assessment config (eccentricity 5-25°
instead of the laptop's ~7°, central exclusion 5°, edge margin 3°, size 0.5-2.0°, destination
body max 4.0°) — all of §11's checks (FOV, destination body, cockpit, background luminance)
must be re-run per galaxy and skin on the new profile, and headset results must never be
compared with laptop results. C.3's head-hold calibration replaces the laptop's "press Space
when ready" entirely for VR sessions.

**PROVISIONAL (flagged for the mentor, from `docs/PROJECT_GUIDE.md` section 12):** which VR
headset model the project should actually target, and when it will arrive, is still unknown —
the whole step stays unscheduled until this is answered. `screening.vr_headset.*` thresholds
(hemifield_diff_min, min_trials_per_half, overall_rate_min, between_eye_diff_min,
visit_window_hours) do not exist yet and SPEC explicitly says not to guess them before real
headset data is available (§C.2) — this is not a gap to fill with a placeholder the way other
PROVISIONAL defaults in this project were.

---

## 8. Known PROVISIONAL decisions awaiting mentor review (consolidated)

These are scattered through `docs/DECISIONS.md`; the ones most likely to matter to a mentor
review (as opposed to internal engineering choices) are:

- **Screening/timing/training numeric defaults are not clinically validated** — exposure
  length, response window (§3.1), screening thresholds (§18.5, including this session's new
  `min_engagement_rate` 0.05 PROVISIONAL rule — `docs/DECISIONS.md` 2026-12-22 "reliability"
  entry), confirmation-retest and rehabilitation-training defaults (§19). Every screening
  result already says so in its own text per SPEC §20 — this is a standing, acknowledged gap,
  not a bug.
- **2026-12-08, PROVISIONAL, needs mentor review:** exact wording of the screening reason
  string for an INCONCLUSIVE confirmation result ("Confirmation result for {Region} was
  inconclusive") — SPEC §18.5 gives no example wording for this case.
- **§19.2 "equal-weight fallback" definition** and **§19.2 `training.levels[]` numeric
  defaults** — both marked "needs mentor review" in `docs/DECISIONS.md` (search for those
  exact phrases to find the full entries).
- **Company Name "CogniVision Team"** and **`LegalNoticeVersion`/`LegalNoticeDate`
  ("1"/"2026-12-09")** — both PROVISIONAL placeholders SPEC never names a real value for.
- **This session's new PROVISIONAL rule (2026-12-22):** a session with overall detection rate
  at or below `min_engagement_rate` (0.05), or where control trials were shown but none were
  detected, now forces REPEAT_TEST rather than a screening result — added because a session
  with zero patient responses was scoring "OK" quality with 0% detection, indistinguishable
  from genuine total field loss. Safest conservative choice per CLAUDE.md's "flag anything
  uncertain and ask" rule; needs the same mentor review as every other screening threshold.

Full detail for all of the above is in `docs/DECISIONS.md` — search for "PROVISIONAL" to find
every entry; the ones above are the subset most likely to need a real clinical/mentor answer
rather than an engineering one.
