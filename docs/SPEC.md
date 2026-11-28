# CogniVision: Space Escape
## Build Specification v2.13 — software-only version (implementation-ready, for Claude Code)

**[v2.13] What this product is (developer framing — see §20 for the exact user-visible wording rule).** CogniVision is a **glaucoma screening test**, like the visual field screening done at eye-testing centres, made more engaging as a space game. Clinicians and trained operators use it to screen adults at eye-care centres or clinics, and to monitor adults already diagnosed, over time. **If the test finds a problem, the person is referred for further tests, and only an eye doctor confirms or rules out glaucoma.** The app gives a **screening result** — further tests recommended, no further tests indicated, or repeat the test (§18.5) — **never a diagnosis and never a probability or percentage chance of having glaucoma.** The space-game layer (galaxies, missions, unlocks, rocket skins) exists to make repeat testing and rehabilitation exercises more engaging; it never changes a test result, and detection performance never changes what the game shows. The product is being built for a laptop first; **the final intended product is a VR headset version** (§22, Appendix C) — everything built now is kept VR-ready, but no VR code is written until the project is told which headset has arrived. **This paragraph describes the product for the people building and configuring it; it is not wording the app itself ever shows.** No screen, report or export ever calls the assessment "a visual field test" — those always say "visual-response assessment" (§20).

**CogniVision: Space Escape is a first-person space exploration game that incorporates a controlled visual-response assessment prototype, used under clinician supervision by adult patients.** The patient sits inside a spacecraft cockpit and journeys through multiple original galaxies, encountering procedurally varied scenery asteroids, distinct cosmic environments and unlockable cosmetic spacecraft skins.

The game has two strictly separated components:
- the **Space Adventure System** — galaxy progression, environments, animations, mission completion and cosmetic rewards;
- the **Assessment System** — controlled visual targets, response timing, trial validity, directional detection statistics and report generation.

Galaxies become **richer, not harder**. Assessment targets follow a predefined, recorded protocol and never change because a player advances to a new galaxy.

The prototype records responses to visual targets, summarizes observed detection patterns, and from them computes a **screening result per eye and per visit** (§18.5): further tests recommended, no further tests indicated, or repeat the test. It is not a clinically validated visual-field instrument and does not by itself diagnose glaucoma or any other condition — **only an eye doctor diagnoses glaucoma, after the further tests this screening may recommend.** **[v2.12]** It offers optional rehabilitation training sessions (§19) that adapt only trial difficulty for patient engagement; these sessions, and the prototype as a whole, never provide treatment recommendations and never claim to improve, protect or restore vision, or to slow disease progression (§20).

Stack: Unity 6.3 LTS and C# for the game and desktop application, SQLCipher-encrypted SQLite for local storage, Python for analysis.

**[v2.5] Software-only (for now — see VR readiness below).** This version runs entirely on a Windows laptop with no extra hardware: the game is shown full-screen on the laptop display and the patient responds with the **Space bar**. There is no VR headset, no Bluetooth button and no head tracking. The code keeps clean interfaces (`IResponseInput`, `IHeadTracker`, display profiles) so a Bluetooth button and a VR headset can be added later without rewriting the assessment; that future work is described only in Appendix C and must not be built now.

**[v2.13] VR readiness.** The laptop version is the first build target, not the final product — the final intended product is a VR headset version, which gives the full peripheral field a screening test needs (the laptop version only covers the central ~7°, §18.5, §20). Every interface, config shape and schema field is written so a VR headset step can be added later (§22, Appendix C.2) without rewriting the assessment or the screening logic. **No VR code is written until the project is told which headset model has arrived; until then, Appendix C.2 is a plan, not a build target.**

This document is the **single source of truth**. It supersedes v2.1–v2.12. Rules new or changed in **[v2.13]** are marked inline: the product is reframed as a glaucoma screening test (not a general assessment) whose purpose is to recommend further testing, never to diagnose; a computed screening result per eye and per visit (§18.5); fixed screening wording (§20); a dashboard screening-result card (§13.4); preparatory (not yet used) fields for a clinician to record the eventual diagnosis, for training a future AI model (§4, §21); and a planned (not built) VR headset step (§22, Appendix C.2). **[v2.12]** marks adult patients (not children) as the user population; one-eye-at-a-time sessions with an eye patch on the other eye; a confirmation retest phase for flagged regions (§18); rehabilitation training sessions (§19); an updated build order (§22). v2.11 marks the SQLite3MC substitution (§2.2, §4.1); v2.10 marks polish and anti-template rules (§14.6) and the release checklist (§22.1); v2.9 marks the spatial-style art direction (§14.2); v2.8 marks pre-build corrections (Unity version pin, SQLCipher key interface, restore marker, audit lifecycle, key zeroing); v2.7 marks the second-review corrections; older markers are kept for history. v2.6 resolves an external review: exact geometry, timing and debounce rules, crash recovery, display handling, exact encryption format, config integrity, parity rules and a de-risked build order.
**Must** marks a requirement. Nothing here is optional unless marked *optional*.

> **Scope:** this is a prototype glaucoma **screening** game used to recommend (or not recommend) further testing for adult patients; it is not a clinically validated visual-field instrument and must never be described as one (§20); the app never states a diagnosis and never a probability or percentage chance of glaucoma — only an eye doctor diagnoses. Adaptive difficulty, region weighting and per-region levels are permitted **only** inside rehabilitation training sessions (§19), which are excluded from every assessment statistic and every screening calculation; the assessment phase itself is never adaptive. Training sessions never claim to restore, repair, improve or protect vision, or to slow glaucoma (§20). Eight directional regions can show descriptive missed-response patterns, optionally followed by a same-session confirmation retest of flagged regions (§18.2–§18.4), feeding into the screening result (§18.5) — but none of this by itself establishes a clinically meaningful visual-field defect; any clinical claim requires comparison against an accepted reference assessment in a separate validation study, which is exactly what the recommended further tests and the eye doctor's diagnosis provide.

---

## 0. Instructions to Claude Code (read first)

### 0.1 Working rules
1. Read this whole file before writing any code. Keep it at `/docs/SPEC.md` and re-read the relevant section before each step.
2. Follow the build order in §22 **one step at a time**. Do not start step N+1 until step N runs and its tests pass. **[v2.8] One step per work session:** after finishing a step, stop and wait for the human to review the step report and explicitly say to continue. Never begin the next step in the same session, and never implement the whole game in one pass. At the end of each step, stop and report: what was built, how to test it manually, test results, open questions.
3. **Small increments.** Prefer creating or changing one file at a time, each compilable and testable. Never generate the whole project in one go.
4. Do not add features from §21 (Out of Scope). Where behavior is not stated, choose the simplest behavior consistent with this spec, implement it, and record it in `/docs/DECISIONS.md` (date, section, decision, reason).
5. **No hardcoding.** Every value that could ever need changing lives in a data file, never in code. §0.3 lists where each kind of value lives and how this is enforced.
6. Never use `UnityEngine.Random` or `System.Random` for anything that affects stimuli or scenery timing. Use the project PRNG (§6.1).
7. Never write patient codes, keys, passwords or report contents to `Debug.Log`, Player.log, stdout, or any plaintext file (§17).
8. Never commit secrets, databases, keystores, or generated reports. Add them to `.gitignore` in step 0.
8a. **[v2.5] Start from an empty project.** No existing code is provided; write everything from this spec.
8b. **[v2.5] Software-only.** Do not build anything in Appendix C (Bluetooth, VR, head tracking). Only keep the interfaces named there so it can be added later.
9. Game/trial logic lives in **plain C# classes** with injected dependencies (`IClock`, `IResponseInput`, `IClinicianControls`, `IHeadTracker`, `IRandom`, `ITrialStore`), not inside MonoBehaviours, so it can be unit-tested without Play mode. MonoBehaviours are thin adapters.
10. **[v2.3] Visuals and assessment logic are separate.** The cockpit, motion, Moon and scenery are presentation only. They must never read from or write to the trial engine except through the explicit scheduling rules in §5.3.
11. **[v2.4] Adventure and Assessment are separate assemblies.** `CogniVision.Adventure` (galaxies, missions, rockets, unlocks, scenery) may reference `CogniVision.Assessment` events but **Assessment must not reference Adventure** (enforced by asmdef references). Nothing in a galaxy, mission or rocket definition can reach a stimulus parameter.
12. **[v2.4] Content is data.** Galaxies, missions and rocket skins come from `galaxy_catalog.json` (§3.4). No galaxy-specific `if`/`switch` in code.
13. If a library named here is unavailable or does not work on the target platform, stop, explain the problem, propose an alternative, and record the decision. Do not silently swap in something weaker (especially for encryption).

### 0.2 Repository layout
```
/CLAUDE.md                         short working rules (Appendix A)
/docs/SPEC.md                      this file
/docs/DECISIONS.md                 decisions log
/docs/ui_reference/                friends' UI reference images (the visual target)
/docs/fov_formula.md               world-to-visual-angle + FOV/cockpit validation formulas
/docs/timestamp_limitation.md      §7 limitation text
/docs/head_orientation.md          §15 statement
/docs/security.md                  key hierarchy, threat model, recovery
/docs/display_setup.md             screen size, viewing distance, limits of laptop sessions
/docs/export_howto.md
/docs/deletion_howto.md
/docs/backup_restore_howto.md
/unity/CogniVision/                Unity project
  Assets/CogniVision/
    Scripts/Core/          PRNG, clock, config, geometry, scheduler (pure C#)
    Scripts/Trials/        trial state machine, classification (pure C#)        } Assessment
    Scripts/Input/         IResponseInput, KeyboardResponseInput, IHeadTracker, NoHeadTracker }
    Scripts/Adventure/     [v2.4] galaxy catalog, missions, unlocks, rocket skins (pure C#)
    Scripts/Data/          SQLCipher access, repositories, schema migrations
    Scripts/Security/      keystore, DPAPI, KDF, crypto, accounts, audit
    Scripts/Analysis/      Python launcher bridge
    Scripts/Scene/         cockpit, forward motion, Moon, fixation, target asteroid
    Scripts/Scene/Galaxy/  [v2.4] environment loader, scenery director, procedural scenery asteroids, pooling
    Scripts/UI/Patient/    full-screen patient screens (world-space canvas)
    Scripts/UI/Clinician/  desktop screens (screen-space overlay)
    Tests/EditMode/        pure logic tests
    Tests/PlayMode/        state machine + scene + luminance tests
  Assets/CogniVision/Content/
    Galaxies/<galaxy_id>/  [v2.4] environment prefab, preview image, music/ambience
    Rockets/<skin_id>/     [v2.4] exterior model, materials, completion animation
    Asteroids/Target/      [v2.4] fixed target asteroid set (shared by all galaxies)
    Asteroids/Scenery/     [v2.4] scenery categories: rocky, cratered, icy, volcanic, metallic
  Assets/StreamingAssets/CogniVision/
    config/assessment_laptop.json
    config/galaxy_catalog.json     [v2.4]
    config/app_settings.json       [v2.5] data folder name, python path, analysis script path, log level
    config/schema_enums.json       [v2.5] single source for DB/C#/Python enums
    config/schemas/                [v2.5] JSON Schemas for every config, catalog, profile and string table
    strings/en.json                [v2.5] every user-visible string
    config/design_tokens.json      [v2.6] colors, fonts, radii, spacing, band colors (Unity + Python)
    config/forbidden_phrases.json  [v2.6] user-facing language test (§23.3)
    profiles/laptop_display_default.json
/analysis/
  analyze.py
  cv_analysis/ db.py metrics.py quality.py bands.py heatmap.py comparison.py report.py
  tools/decrypt_export.py
  tests/
  requirements.txt
/testdata/                         shared golden fixtures used by BOTH C# and Python tests
/testdata/crypto_vectors.json      [v2.6] CV-AE1 known-answer vectors (§17.3)
/tools/generate.py                 [v2.6] generates enums, string keys, SQL checks (§0.3)
/tools/check_hardcoding.py         [v2.6] hardcoding check (§0.3)
```

Each C# folder gets its own Assembly Definition; test folders reference them.

### 0.3 No-hardcoding rules [v2.5, clarified v2.6]
| Kind of value | Where it lives | Never in code |
|---|---|---|
| Experimental parameters (trial count, sizes, brightness, timing, geometry, thresholds, seed, quality limits, band cut-offs) | `config/assessment_laptop.json` (§3.1) | numbers in trial, scheduler or analysis code |
| Game content (galaxies, missions, rockets, scenery categories, mission events) | `config/galaxy_catalog.json` (§3.4) | galaxy-specific `if`/`switch`, asset names in scripts |
| Screen size, viewing distance, cockpit window | display profile (§11.3) | FOV or cm values in camera code |
| Keys (response, menu, clinician pause) | `input` block of the config | `KeyCode.Space` etc. in scripts |
| All visible text (patient screens, clinician screens, errors, report labels, disclaimer) | `strings/en.json` (one key per string) | string literals shown to a user |
| Colors, fonts, corner radii, spacing, band colors | `config/design_tokens.json` (§14.3) — read by Unity **and** by Python for the detection map, so both use identical colors | hex colors or font names in scripts/prefabs |
| Forbidden user-facing phrases | `config/forbidden_phrases.json` (§23.3) | word lists in test code |
| Data folder name, Python path, analysis script path, log level | `config/app_settings.json` | absolute paths, user names, drive letters |
| Unit conversions and mathematical constants (1000 ms per s, degrees↔radians, π) | `Scripts/Core/Constants/UnitConstants.cs` and `analysis/cv_analysis/units.py` | inline `1000`, `57.2958`, `3.14` |
| Security parameters (key length, PBKDF2 iterations, lockout rules) | `Scripts/Security/SecurityConstants.cs` — **deliberately compile-time**: an editable file would let anyone weaken security | config files |
| Database enums (region codes, statuses, event types, invalid reasons) | **source:** `config/schema_enums.json` → **generated:** C# enums, Python module and SQL `CHECK` fragments (see below) | hand-typed copies |
| String keys | **source:** `strings/en.json` → **generated:** `StringKeys.cs` constants, so a missing key is a compile error | string-key literals |

**Build-time inputs and generated files**
- Inputs (hand-edited, committed): `config/schemas/*.schema.json`, `config/schema_enums.json`, `strings/en.json`, `config/design_tokens.json`.
- Generator: `tools/generate.py` (run manually and in tests) produces `Assets/CogniVision/Scripts/Generated/SchemaEnums.cs`, `Assets/CogniVision/Scripts/Generated/StringKeys.cs`, `analysis/cv_analysis/generated/schema_enums.py` and `Scripts/Data/Generated/enum_checks.sql`. Output is deterministic (sorted, no timestamps) and committed.
- A test regenerates into a temp folder and fails if the output differs from the committed files (no drift).
- Generated files carry a header "GENERATED. Do not edit." and are excluded from the hardcoding check.

**What counts as hardcoding — rules for `tools/check_hardcoding.py`**
- **Scanned:** C# under `Assets/CogniVision/Scripts/` and Python under `analysis/`.
- **Excluded:** `Tests/`, `analysis/tests/`, test fixture files, `Generated/` folders, `SecurityConstants.cs`, `UnitConstants.cs`, `units.py`.
- **Fails on:** numeric literals other than `0`, `1`, `-1`, `2` (and `0.5` when halving); hex colors; key names (`KeyCode.`, `"Space"`, `<Keyboard>/`); absolute paths or drive letters; string literals assigned to any UI text property (`.text =`, `SetText`, labels); asset names or galaxy ids in code.
- **Allowed structural literals:** config/JSON key names used to read config (e.g. `"trial_count"`), log message-catalog ids, SQL column names inside the data layer, enum member names, array indices, and loop bounds taken from collection sizes.
- Anything else needs an inline `// allow-literal: <reason>` (`# allow-literal:` in Python). The checker prints every allowed exception so they can be reviewed.
- **Temporary test fixtures** (e.g. the config used in build step 3 before JSON loading exists) live in `Tests/Fixtures/` as JSON files and are loaded by tests only; production code never contains config values, even temporarily.

**Startup validation:** every config, catalog, profile, design-token file and string table is validated against its JSON Schema. A missing key, an unknown key or a wrong type stops the app before any patient screen opens, with a clinician-facing message naming the file and key. No silent defaults. The only built-in text is a minimal bootstrap error message shown when `strings/en.json` itself cannot be read (an allowed, listed exception).

**Config integrity:** see §17.8 — config files cannot change silently between sessions.

---

## 1. Core Principles

- Every **target asteroid** is one controlled visual-response trial. The patient experiences a game; the system logs a structured dataset. No patient-facing screen may look medical.
- The **Trial table is the single source of truth** for assessment results. All summaries, direction-wise performance, the detection map and comparisons are computed from it, never from in-session counters, scenery events, or gameplay counters.
- **Canonical region order everywhere** (DB enum, JSON, Unity, Python, UI, docs): `UL → U → UR → R → BR → B → BL → L` (upper-left, upper, upper-right, right, bottom-right, bottom, bottom-left, left). No other ordering anywhere, including UI bar charts.
- **Exactly one assessment target is active at a time.** Scenery never overlaps an active trial (§5.3).
- **Escaping is not detecting [v2.3].** The spacecraft flies itself and every asteroid passes it. Passing an asteroid says nothing about whether the patient saw it. Detection is recorded only from the response button during a trial.
- **[v2.4] Galaxies are richer, not harder.** Changing galaxy, mission or rocket skin never changes target size, brightness, exposure, angular position, region distribution, response windows or trial count. Targets look the same and are lit the same in every galaxy (§5.2).
- **[v2.4] Progress is never a reward for seeing well.** Missions are completed by playing to the end, never by detection performance. Nothing patient-facing depends on detection results.
- **Private by default.** All patient-related data is encrypted at rest. No patient data ever exists in a plaintext file unless a clinician with the admin role explicitly exports it in plaintext after a typed confirmation (§17.7).
- **[v2.13] A screening result, never a diagnosis.** The app's only clinical-facing output is one of three screening results per eye and per visit (§18.5): further tests recommended, no further tests indicated, or repeat the test. It never outputs a diagnosis, a disease stage, or a probability or percentage chance of glaucoma. Only an eye doctor diagnoses glaucoma, using the further tests this screening may recommend.

---

## 2. Platforms, Stack and Architecture

### 2.1 Target platforms
| Platform | Status | Notes |
|---|---|---|
| `laptop_display` | **this version** | Windows 10/11 laptop, game full-screen on the laptop display, Space bar as the response button, fixed camera (no head tracking). |
| `vr_headset` | future (Appendix C) | Not built in this version. The value is reserved in the database so no migration is needed later. |

Platform is stored on every session (`Session.platform`). Laptop results depend on screen size and viewing distance (§11.3) and will never be compared directly with future headset results.

### 2.2 Tech stack
- **[v2.8] Unity 6.3 LTS, pinned.** Unity 6.0 LTS support ends in October 2026; 6.3 LTS is supported until December 2027. Step 0 installs the newest 6.3 LTS patch available (a `6000.3.x` version), records the exact version string in `DECISIONS.md` and `ProjectSettings/ProjectVersion.txt`, and every later step uses that exact version. Changing the Unity version requires a spec update and re-running the full test suite. Universal Render Pipeline. Package versions are pinned in `Packages/manifest.json` and recorded in each step report.
- **Input System** package (new). Active Input Handling = Input System Package.
- **TextMeshPro** for all text.
- **UI:** uGUI. Patient screens = world-space Canvas in front of the camera (chosen so they will also work in VR later). Clinician screens = Screen Space – Overlay Canvas.
- **No XR packages** in this version.
- **[v2.11] Database:** SQLite with **SQLCipher 4 compatible** encryption via **SQLite3 Multiple Ciphers (SQLite3MC)**, NuGet packages `SQLite3MC.PCLRaw.bundle` (maintained by SQLite3MC's author, utelle) + `Microsoft.Data.Sqlite.Core`, with the `SQLite3MC.PCLRaw.lib` native library for win-x64. The SPEC originally named `SQLitePCLRaw.bundle_e_sqlcipher`; that package was found deprecated (frozen since 2025-03-07, unmaintained) with an unpatched high-severity SQLite CVE in its vintage, and was replaced after Step 1's go/no-go spike (see `DECISIONS.md` and `docs/step_reports/step_01.md`). Register the provider explicitly: `SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3mc())`. Only `Microsoft.Data.Sqlite.Core` is used, never the plain `Microsoft.Data.Sqlite` package (which bundles an unencrypted SQLite engine). Exactly one SQLite native library may be present in the build.
- **Python 3.11+**: `sqlcipher3` (or `sqlcipher3-binary` where wheels exist) for reading the encrypted DB, `matplotlib` for the detection map, `cryptography` for decrypting exports, `pytest` for tests. Claude Code must verify Windows installation in the analysis step and document it.
- **Tests:** Unity Test Framework (EditMode + PlayMode); pytest.

### 2.3 Architecture
```
Clinician desktop UI (screen-space)  ── login, patients, results dashboard, export, settings
        │
SPACE ADVENTURE SYSTEM [v2.4]  (Scripts/Adventure + Scene/Galaxy)
  Galaxy catalog -> Galaxy Selection -> Mission Briefing -> environment + rocket skin loaded
  Scenery Director, mission events, Mission Complete + unlocks -> GameplaySession / PlayerProgress
        │  (listens to assessment events; cannot change them)
ASSESSMENT SYSTEM
Gameplay view (Unity, full-screen): first-person cockpit, forward motion, destination ahead,
  central fixation, target asteroids (fixed camera)
  -> Trial Engine (pure C#): trial state machine, timing, region logic
  -> IResponseInput (KeyboardResponseInput: Space bar) -> Trial Engine (ResponseReceived)
  -> Scenery Director (presentation only): schedules scenery inside inter-trial gaps (§5.3)
  -> Encrypted Local Storage (SQLCipher)  <== single source of truth
  -> Python Analysis (reads DB read-only; key passed on stdin)
  -> report JSON returned on stdout -> stored in SessionReport table (encrypted)
  -> Desktop Results Dashboard reads reports from the DB
```

- **[v2.3] Presentation layer:** the gameplay environment is a real 3D first-person spacecraft cockpit with forward motion through space, the Moon ahead, and realistic rocky asteroids. The cockpit is geometry in the scene, not a static background image. The scene layer subscribes to trial-engine events (`TrialStarted`, `StimulusOn`, `StimulusOff`, `TrialClosed`, `InterTrialStarted`) to show/hide the target and to know when scenery is allowed. It never changes trial timing.
- **Response input abstraction [v2.5]:** the Trial Engine depends only on `IResponseInput`, which raises `ResponseReceived(double monotonicTimeSeconds)`. The only implementation in this version is `KeyboardResponseInput`, which listens to `input.response_key` (Space). All other keys are ignored by the trial engine. The source is recorded per trial in `response_source = 'keyboard'`. A Bluetooth implementation can be added later behind the same interface (Appendix C).
- **Head tracking abstraction [v2.5]:** `IHeadTracker` returns head yaw/pitch/roll or `null`. The only implementation now is `NoHeadTracker` (always `null`). The camera is fixed.
- Input timestamps come from the Input System event time (`InputAction.CallbackContext.time`), not the frame time.
- **Key handling:** exact rules for key-down, auto-repeat, held keys and phase-scoped debounce are in §7.4. Esc goes through a separate `IClinicianControls` path and never reaches the trial engine (§7.5).

### 2.4 Unity ↔ Python contract
- SQLCipher DB is the single source of truth. Python reads it **read-only** (`PRAGMA query_only = ON`, `PRAGMA foreign_keys = ON`).
- At Session Complete, Unity launches:
  `python analyze.py --session <session_id> --db <path_to_db> --key-stdin`
- Unity writes the database key (64 lowercase hex characters plus a newline) to the process's **stdin**, then closes stdin. The key must never appear in command-line arguments, environment variables, or files. Exact database key handling: §4.1.
- `analyze.py` writes **one JSON envelope to stdout** and nothing else:
  `{ "report": { ...§16.2 report... }, "detection_map_png_base64": "<base64 PNG>" }`
  All diagnostics go to stderr. **Python never writes report files to disk.**
- Unity validates the envelope (required fields, invariants §16.2) and stores it in the `SessionReport` table.
- Exit codes: `0` ok, `1` unexpected error, `2` bad arguments, `3` cannot open DB / wrong key, `4` session not found, `5` invariant violation.
- Unity kills the process after `analysis.timeout_s` and treats it as failure.
- Python executable and script paths come from config (`analysis.python_path`, `analysis.script_path`).
- CSV/JSON is used **only** for explicit clinician-triggered export (§17.7), never as a pipeline step.

### 2.5 Galaxy Progression and Mission System [v2.4]

**Objective.** A progressive space-exploration experience across multiple galaxies, each with its own visual theme, background assets, scenery asteroid library, lighting outside the assessment field, distant celestial objects, rocket skin and mission-completion sequence. Progression is an engagement feature only.

**Mission = one assessment session.** In v2.4 every mission run contains exactly one assessment session (1:1). Free exploration without an assessment session is out of scope (§21).

**Galaxies (original environments; all assets original or appropriately licensed, licenses recorded in `DECISIONS.md`):**

| # | Galaxy | Environment | Rocket skin unlocked on arrival | Presentation richness |
|---|---|---|---|---|
| 1 | **Lunar Frontier** | Deep navy space, the Moon ahead, sparse stars, rocky scenery asteroids | Scout (default) | Low. Introduces fixation, the button and the mission sequence. |
| 2 | **Crystal Expanse** | Icy scenery asteroids, blue-purple nebulae, a distant ringed planet | Explorer | Moderate: more background objects, more elaborate transitions |
| 3 | **Ember Nebula** | Dark volcanic scenery asteroids with orange cracks, red nebulae, distant planetary debris | Cruiser | Richer scenery and non-assessment mission events (§5.5) |
| 4 | **Horizon Reach** | Vast starfield, a large distant alien planet ahead, layered nebulae, cinematic lighting | Horizon | Richest presentation and a final completion sequence |

"Richness" applies only to things outside the assessment field and outside active trials: the destination body, nebula placement at the far periphery, scenery asteroids between trials, intro/outro sequences, menus, music and completion animations. Every galaxy must pass the background-luminance check (§11.8), so the area where targets appear looks equivalent in all galaxies.

**Unlocking rules**
1. Lunar Frontier and the Scout skin are available by default.
2. A mission is **complete** when the assessment session presented every planned trial (`Session.status = complete`, `early_exit = 0`). Mission completion, assessment quality and report status are independent (§10). Detection rate, quality flag, invalid trials or stray presses never affect completion. A session with a technical problem (e.g. the window lost focus) still completes the mission if every planned trial was presented.
3. Completing galaxy N's mission unlocks galaxy N+1 and its rocket skin. Unlocks are permanent for that patient profile.
4. An abandoned or aborted mission (`early_exit = 1`) is `incomplete` and unlocks nothing. Already-saved trials are kept (§16.3).
5. Unlock state is stored per patient profile in `PlayerProgress` (§4), separately from assessment tables.
6. Replaying an unlocked galaxy creates a new GameplaySession and a new assessment session; it never changes earlier records.
7. Completing a galaxy does not imply better vision or better assessment performance, and nothing says so.

**Who chooses.** On the clinician desktop, before System Check, the clinician may either let the patient choose (default) or lock the session to one unlocked galaxy. The patient picks from unlocked galaxies on the Galaxy Selection screen (§13.2).

**Progression boundaries.** Galaxy, mission and rocket may change scenery, cosmetic appearance, non-assessment events and presentation. They must not change target brightness, size, exposure, angular position, region distribution, response windows, inter-trial intervals, trial count, target asset set or target lighting. Any future change to assessment parameters must be an explicit, versioned assessment-config change stored in `config_snapshot` — never a side effect of progression.

**Galaxy never changes mid-session.** The galaxy and rocket skin are fixed from Countdown until Mission Complete.

---

## 3. Config Object

### 3.1 Assessment config (`assessment_laptop.json`) [v2.5]
The only assessment config in this version. Values are sized for a laptop screen (§11.3).
```json
{
  "config_version": "2.12",
  "mode": "assessment",
  "random_seed": null,
  "trial_count": 50,
  "regions": ["UL","U","UR","R","BR","B","BL","L"],
  "size_range_deg": [0.3, 1.0],
  "brightness_range": [0.3, 1.0],
  "exposure_ms_range": [500, 1500],
  "response_window_mode": "exposure_only",
  "response_grace_ms": 200,
  "debounce_ms": 150,
  "timeout_ms": 2000,
  "inter_trial_interval_ms": [800, 1500],
  "region_geometry": {
    "eccentricity_range_deg": [2, 7],
    "central_exclusion_deg": 2,
    "edge_margin_deg": 2,
    "angular_jitter_deg": 20
  },
  "max_consecutive_same_region": 2,
  "input": {
    "response_key": "Space",
    "menu_previous_key": "LeftArrow",
    "menu_next_key": "RightArrow",
    "clinician_pause_key": "Escape"
  },
  "calibration": { "success_display_ms": 1000 },
  "countdown_seconds": 3,
  "feedback": { "enabled": true, "duration_ms": 400, "sound_enabled": true },
  "target_appearance": {
    "target_asset_set_id": "target_rocky_v1",
    "target_lighting": "fixed_unlit_v1"
  },
  "scene_limits": {
    "cockpit_interior_id": "cockpit_01_laptop",
    "forward_motion": { "enabled": true, "speed_m_per_s": 6.0, "star_streak_max_brightness": 0.20 },
    "destination_body": { "max_diameter_deg": 2.5, "max_brightness": 0.25, "clearance_deg": 0.5 },
    "assessment_field_background": {
      "reference_galaxy_id": "lunar_frontier",
      "mean_luminance_tolerance": 0.02,
      "p99_luminance_max": 0.20,
      "check_frames": 60,
      "startup_check_frames": 5
    },
    "scenery_asteroids": {
      "enabled": true,
      "max_concurrent": 1,
      "min_gap_between_ms": 3000,
      "pass_duration_ms": 500,
      "clear_before_onset_ms": 400,
      "max_brightness": 0.25,
      "size_scale_range": [0.4, 0.7]
    },
    "mission_events": { "enabled": true, "clear_before_onset_ms": 400 }
  },
  "quality": { "max_invalid_ratio": 0.10, "max_focus_losses": 2, "max_stray_presses": 20,
               "long_hold_ms": 3000, "max_long_holds": 3, "low_framerate_fps": 45 },
  "display_limits": { "diagonal_in": [10.0, 18.5], "width_cm": [20.0, 42.0], "height_cm": [12.0, 26.0],
                      "viewing_distance_cm": [35, 80], "max_aspect_mismatch": 0.02 },
  "bands": { "higher_min": 0.80, "mixed_min": 0.60 },
  "comparison_epsilon": 0.05,
  "failure_handling": { "db_write_max_retries": 3, "db_retry_backoff_ms": 250, "resume_countdown_seconds": 3 },
  "analysis": { "python_path": "python", "script_path": "../analysis/analyze.py", "timeout_s": 60 },
  "clinician_ui": { "idle_lock_minutes": 5 },
  "retention": { "review_after_days": 365, "backup_reminder_days": 7 },
  "display_profile_id": "laptop_display_default",
  "confirmation": {
    "trigger_min_not_detected": 2,
    "trials_per_region": 4,
    "control_trials": 4,
    "max_extra_trials": 24,
    "confirm_min_not_detected": 3
  },
  "training": {
    "confirmed_region_multiplier": 1.5,
    "min_region_weight_fraction": 0.05,
    "levels": [
      { "level": 1, "size_range_deg": [0.7, 1.0], "brightness_range": [0.7, 1.0], "exposure_ms_range": [1000, 1500] },
      { "level": 2, "size_range_deg": [0.5, 0.8], "brightness_range": [0.5, 0.8], "exposure_ms_range": [700, 1100] },
      { "level": 3, "size_range_deg": [0.3, 0.6], "brightness_range": [0.3, 0.6], "exposure_ms_range": [500, 800] }
    ]
  }
}
```
These values must pass all §11 checks with the display profile. If the clinician's screen is smaller or the viewing distance shorter and the check fails, the session does not start and the error says the largest eccentricity that would fit (§11.4). Never shrink values silently.

**[v2.12]** The timing defaults above (`exposure_ms_range`, `response_grace_ms`, `timeout_ms`, `inter_trial_interval_ms`) are unchanged from earlier versions and are **provisional for the adult-patient population** — they were not re-derived for older adults with suspected or diagnosed glaucoma. Record this in `DECISIONS.md` and review with the project supervisor before any clinical use.

**[v2.3]** `region_weights` and per-trial difficulty levels on the assessment path are removed; assessment regions are always equally weighted (§6.2). **[v2.12]** `training` and `confirmation` blocks are restored/added for the confirmation retest (§18) and rehabilitation training sessions (§19) respectively; neither ever changes an assessment-phase (`phase = main`) trial's parameters or region weighting — region weighting and levels apply only when `Session.mode = training`.

**[v2.4]** The assessment config does not *choose* the scene; `scene_limits` sets the **limits** every galaxy must stay inside. Galaxy content lives in `galaxy_catalog.json` (§3.4). `target_appearance` pins the target asteroid set and lighting so they are identical in every galaxy.

**[v2.5]** Software-only changes: the keyboard is the response button (`input.response_key`); head-tracking settings, the debug-keyboard flag, headset grace periods and the 25° headset config are removed from this version and listed in Appendix C for the hardware milestone.

### 3.2 (reserved — headset config moves to Appendix C)

### 3.3 Rules
- **Random seed:** if `random_seed` is null, generate one at session start from a cryptographic RNG and store it in `config_snapshot`. Same seed + same config ⇒ identical stimulus sequence (§6).
- **Response window mode:** `exposure_only` (default) or `full_timeout_window`. Both it and `response_grace_ms` are stored in `config_snapshot`.
- **Stimulus parameters:** size, brightness and exposure are sampled from the top-level ranges. These are fixed across assessment sessions for comparability.
- **Config validation at load** (reject with a clear error naming the field):
  - **[v2.8 reworded]** `timeout_ms` is the **total response window measured from stimulus onset** (§7.3). It must be **strictly greater** than `exposure_ms_range[1] + response_grace_ms`, so the valid window always ends before the active window does. **Reject the config if** `timeout_ms ≤ exposure_ms_range[1] + response_grace_ms`. With the defaults, 2000 > 1500 + 200 = 1700, so the default config is valid. Tests: 2000 accepted; 1701 accepted; 1700 rejected; 1500 rejected.
  - any inverted range or negative value
  - `regions` not exactly the 8 canonical regions in canonical order
  - `angular_jitter_deg > 22.5` or `central_exclusion_deg > eccentricity_range_deg[0]`
  - **[v2.3]** `feedback.duration_ms > inter_trial_interval_ms[0]` (feedback must finish before the next target can appear)
  - **[v2.3]** `scenery_asteroids.pass_duration_ms + clear_before_onset_ms > inter_trial_interval_ms[1]` (scenery could never fit; reject so the setting isn't silently useless)
  - **[v2.4]** `star_streak_max_brightness`, `destination_body.max_brightness` or `scenery_asteroids.max_brightness` ≥ `brightness_range[0]` (decorative light must stay dimmer than the dimmest target)
  - **[v2.4]** Destination body check and cockpit check (§11.5, §11.6)
  - FOV validation failure (§11.4)
  - **[v2.12]** `confirmation.confirm_min_not_detected > confirmation.trials_per_region` (confirmation could never be CONFIRMED); `confirmation.trigger_min_not_detected > confirmation.trials_per_region`; any `confirmation.*` or `training.*` value negative
  - **[v2.12]** each `training.levels[]` entry's `size_range_deg`/`brightness_range`/`exposure_ms_range` must fall inside the top-level `size_range_deg`/`brightness_range`/`exposure_ms_range` (training never samples outside what assessment itself would ever show) and `training.levels` must have exactly 3 entries, levels 1, 2, 3, in order
  - unknown keys (reject typos)
- **Snapshot integrity:** `config_snapshot` stores the full resolved config plus `config_sha256`, the full display profile JSON and, **[v2.4]** the resolved gameplay context: `galaxy_id`, `mission_id`, `rocket_skin_id`, `catalog_version`, `asset_library_version`, `procgen_algorithm_version`, `scene_seed`, `unity_version`, `app_version`. **[v2.12]** Also the session's `eye` and `mode`, which are clinician choices made at session start, not config values, but are stored in the same snapshot for provenance.
- **[v2.3] Scene settings are part of the snapshot** because motion, destination and scenery may affect detection. Sessions run with different `scene_limits` or `target_appearance` are flagged as not directly comparable (§16.1). Different galaxies with the same `scene_limits` are comparable only because every galaxy must pass §11.8. **[v2.12]** Sessions of different `eye` are never comparable and never combined in any statistic (§18.3); sessions of different `mode` are never comparable (§19.3).

### 3.4 Galaxy catalog (`galaxy_catalog.json`) [v2.4]
Game content only. Loaded and validated at startup; it can never override anything in the assessment config.
```json
{
  "catalog_version": "1.0",
  "asset_library_version": "1.0",
  "procgen_algorithm_version": "1.0",
  "default_galaxy_id": "lunar_frontier",
  "galaxies": [
    {
      "id": "lunar_frontier",
      "order": 1,
      "display_name": "Lunar Frontier",
      "unlock_requirement": "default",
      "environment_asset_id": "environment_lunar_01",
      "destination_body_id": "moon_01",
      "scenery_asteroid_categories": ["rocky", "cratered"],
      "scene_seed_policy": "derived_from_session_seed",
      "scenery_complexity": "low",
      "unlocks_rocket_skin_id": "scout",
      "mission_id": "mission_01"
    },
    {
      "id": "crystal_expanse",
      "order": 2,
      "display_name": "Crystal Expanse",
      "unlock_requirement": "previous_mission_complete",
      "environment_asset_id": "environment_crystal_01",
      "destination_body_id": "ringed_planet_01",
      "scenery_asteroid_categories": ["icy", "rocky"],
      "scene_seed_policy": "derived_from_session_seed",
      "scenery_complexity": "moderate",
      "unlocks_rocket_skin_id": "explorer",
      "mission_id": "mission_02"
    },
    {
      "id": "ember_nebula",
      "order": 3,
      "display_name": "Ember Nebula",
      "unlock_requirement": "previous_mission_complete",
      "environment_asset_id": "environment_ember_01",
      "destination_body_id": "debris_planet_01",
      "scenery_asteroid_categories": ["volcanic", "rocky"],
      "scene_seed_policy": "derived_from_session_seed",
      "scenery_complexity": "moderate",
      "unlocks_rocket_skin_id": "cruiser",
      "mission_id": "mission_03"
    },
    {
      "id": "horizon_reach",
      "order": 4,
      "display_name": "Horizon Reach",
      "unlock_requirement": "previous_mission_complete",
      "environment_asset_id": "environment_horizon_01",
      "destination_body_id": "alien_planet_01",
      "scenery_asteroid_categories": ["metallic", "rocky"],
      "scene_seed_policy": "derived_from_session_seed",
      "scenery_complexity": "high",
      "unlocks_rocket_skin_id": "horizon",
      "mission_id": "mission_04"
    }
  ],
  "missions": [
    { "id": "mission_01", "briefing_key": "brief.lunar", "intro_sequence_id": "intro_lunar", "outro_sequence_id": "outro_lunar", "mission_event_ids": [] },
    { "id": "mission_02", "briefing_key": "brief.crystal", "intro_sequence_id": "intro_crystal", "outro_sequence_id": "outro_crystal", "mission_event_ids": ["ice_shard_drift"] },
    { "id": "mission_03", "briefing_key": "brief.ember", "intro_sequence_id": "intro_ember", "outro_sequence_id": "outro_ember", "mission_event_ids": ["comet_flyby", "debris_glitter"] },
    { "id": "mission_04", "briefing_key": "brief.horizon", "intro_sequence_id": "intro_horizon", "outro_sequence_id": "outro_finale", "mission_event_ids": ["station_pass", "comet_flyby"] }
  ],
  "rocket_skins": [
    { "id": "scout",    "display_name": "Scout",    "exterior_asset_id": "rocket_scout_01",    "engine_glow": "#4fb3ff", "completion_animation_id": "anim_scout" },
    { "id": "explorer", "display_name": "Explorer", "exterior_asset_id": "rocket_explorer_01", "engine_glow": "#9b8cff", "completion_animation_id": "anim_explorer" },
    { "id": "cruiser",  "display_name": "Cruiser",  "exterior_asset_id": "rocket_cruiser_01",  "engine_glow": "#ff9b4f", "completion_animation_id": "anim_cruiser" },
    { "id": "horizon",  "display_name": "Horizon",  "exterior_asset_id": "rocket_horizon_01",  "engine_glow": "#7fffd4", "completion_animation_id": "anim_horizon" }
  ]
}
```
**Catalog rules**
- `scenery_complexity` (`low` / `moderate` / `high`) maps to fixed presets in code-free data (number of background objects, intro/outro length, scenery pass frequency **within** `scene_limits`). It can never exceed `scene_limits`.
- `scene_seed_policy`: `derived_from_session_seed` = `scene_seed` = the first 8 bytes of `SHA-256` of the UTF-8 string `"<random_seed>|scene|<galaxy_id>"` (decimal `random_seed`, no spaces), read as an unsigned big-endian 64-bit integer and masked with `0x7FFFFFFFFFFFFFFF` so it fits a signed 64-bit database integer. `random_seed` itself is an unsigned 32-bit integer from the cryptographic RNG. C# and Python must give identical values (§23.5); `fixed:<int>` = a constant seed. The resolved `scene_seed` is always stored.
- `order` must be 1..N with no gaps; `unlock_requirement` is `default` for order 1 and `previous_mission_complete` otherwise.
- **Startup validation:** every referenced environment, destination body, scenery category, mission, intro/outro sequence, mission event, rocket exterior and animation must exist; every galaxy × every rocket skin must pass §11.5, §11.6 and §11.8 for the display profile. A galaxy failing any check is **hidden** from Galaxy Selection and reported on the clinician System Check — never shown with relaxed checks.
- Display text (briefings, names) comes from a string table keyed by `briefing_key`; all strings pass the §20 language test.

---

## 4. Data Model

**[v2.8] Folder layout:** `<app_root>` = `Application.persistentDataPath`. `<data_dir>` = `<app_root>/data/`, which holds the database, keystore, approved config copies and emergency files, and is the folder moved during a restore. `<app_root>` itself is never moved and holds only the restore state file (§17.7). All tables live in the single SQLCipher database `<data_dir>/cognivision.db`. Record the exact paths in `DECISIONS.md`.

Timestamps are Unix epoch milliseconds (UTC, INTEGER). Reaction times come from monotonic-clock values (§7.1).

### Patient
| Field | Type | Notes |
|---|---|---|
| patient_id | TEXT PK | random local code `CV-` + 6 chars (§17.1) |
| created_at | INTEGER | |
| has_seen_tutorial | INTEGER (0/1) | |
| patient_consent_recorded | INTEGER (0/1) | **[v2.12 renamed from `guardian_consent_recorded`]** sessions cannot start when 0 |
| consent_recorded_at | INTEGER, nullable | |
| consent_version | TEXT, nullable | e.g. `consent-2026-10` |
| consent_recorded_by | TEXT, nullable | **[v2.7]** clinician username who recorded consent; audit `consent_record`. **[v2.12]** This is the patient's own consent (the clinician ticks "patient is an adult"); no age, date of birth or guardian/contact name is stored. Withdrawal of consent is handled by the admin deleting the patient history (§17.7). |
| **[v2.13] research_consent_recorded** | INTEGER (0/1) | separate from `patient_consent_recorded`; a dedicated checkbox for using this patient's data (incl. the eventual diagnosis below) in future research/model training. Defaults 0. |
| **[v2.13] research_consent_recorded_at** | INTEGER, nullable | |
| **[v2.13] follow_up_outcome** | TEXT, nullable | `glaucoma_confirmed` / `glaucoma_suspect` / `not_glaucoma` / `other_condition` / `unknown`. **Can only be set when `research_consent_recorded = 1`** (§17.1). Entered later by a clinician after the eye doctor's own diagnostic workup; never computed or inferred by the app. |
| **[v2.13] outcome_recorded_at** | INTEGER, nullable | |
| **[v2.13] outcome_recorded_by** | TEXT, nullable | clinician username; audit `outcome_record` |
| created_by | TEXT | clinician username |

**[v2.3]** `staircase_state` removed. No names, addresses, contact information, dates of birth, or free-text fields about the patient may be stored anywhere. **[v2.13]** `follow_up_outcome` is the one deliberate exception to "the app never states a diagnosis" (§1, §20): it is not computed, suggested or pre-filled by the app in any way — it is a plain clinician-entered record of what the eye doctor eventually found, kept only to let a **future** glaucoma-likelihood model be trained and validated later (§21); the running app never reads this field back into any screening result, report, or patient-facing or clinician-facing screen other than the field itself.

### Session
| Field | Type | Notes |
|---|---|---|
| session_id | TEXT PK (GUID) | |
| patient_id | TEXT FK → Patient ON DELETE CASCADE | |
| mode | TEXT | **[v2.12]** `assessment` or `training` (§19); chosen by the clinician, never mixed in one session |
| **[v2.12] eye** | TEXT | `left` or `right`; chosen by the clinician before System Check; §18.3 |
| platform | TEXT | `laptop_display` (`vr_headset` reserved) |
| started_at / ended_at | INTEGER | ended_at nullable while running |
| config_snapshot | TEXT (JSON) | §3.3 |
| quality_flag | TEXT, nullable | ok / warning / invalid; null while running |
| early_exit | INTEGER (0/1) | |
| status | TEXT | running / complete / incomplete / discarded |
| report_status | TEXT | pending / ok / failed |
| display_profile_id | TEXT | §11 |
| started_by | TEXT | clinician username |
| planned_trial_count | INTEGER | **[v2.6]** trials planned at session start; **[v2.12]** for an assessment session this is the main-phase count plus any confirmation/control trials added after the main phase (§18.2) — the confirmation addition happens once, right after the main phase, so the final planned count is still fixed before any of those trials run and interrupted trials are still never repeated |

**[v2.3]** `difficulty_level` removed (it returns, scoped to training sessions only, as `TrainingRegionLevel` below — never on `Session` or `Trial`, and never read by assessment code).

### Trial (authoritative assessment record)
| Field | Type | Notes |
|---|---|---|
| trial_id | INTEGER | 1-based within session |
| session_id | TEXT FK → Session ON DELETE CASCADE | |
| **[v2.12] phase** | TEXT | `main` / `confirmation` / `control` (§18.2); always `main` for a training session (§19 trials are not phased) |
| asteroid_id | TEXT | `asteroid_01`..`asteroid_06` from the fixed target set (`target_appearance.target_asset_set_id`) |
| region | TEXT | intended region chosen at spawn |
| angle_deg | REAL | authoritative, [0, 360) |
| eccentricity_deg | REAL | authoritative |
| x_pos, y_pos | REAL | derived (§5) |
| size_deg | REAL | |
| brightness | REAL | 0–1 |
| exposure_ms | INTEGER | |
| timeout_ms | INTEGER | |
| stimulus_onset_timestamp | INTEGER | epoch ms (§7.1) |
| stimulus_offset_timestamp | INTEGER | epoch ms |
| response_time | INTEGER, nullable | epoch ms of classifying response |
| reaction_time_ms | INTEGER, nullable | from monotonic clock |
| trial_validity | TEXT | valid / invalid |
| invalid_reason | TEXT, nullable | §8 |
| response_validity | TEXT | valid / late / none |
| detected | INTEGER (0/1) | |
| response_source | TEXT | `keyboard` (`bluetooth_remote` reserved) |
| head_yaw, head_pitch, head_roll | REAL, nullable | **[v2.5]** always null in this version (no head tracking); kept for the future headset |
| head_warning | INTEGER (0/1), nullable | **[v2.5]** always null in this version |

### TrainingRegionLevel [v2.12]
Per-patient, per-eye, per-region training difficulty state (§19). **Never read by any assessment query.**

| Field | Type | Notes |
|---|---|---|
| patient_id | TEXT FK → Patient ON DELETE CASCADE | |
| eye | TEXT | `left` / `right` |
| region | TEXT | canonical region code |
| level | INTEGER | 1–3 |
| consecutive_valid_detections | INTEGER | resets on a miss/late or a level-up |
| updated_at | INTEGER | |

PRIMARY KEY `(patient_id, eye, region)`. A row is created with `level = 1` the first time a training session for that patient/eye/region saves (only when session quality is not invalid, §19.3).

### GameplaySession [v2.4]
Adventure metadata for one mission run. **Never used for any assessment statistic.**

| Field | Type | Notes |
|---|---|---|
| gameplay_session_id | TEXT PK (GUID) | new row for every run, including replays |
| patient_id | TEXT FK → Patient ON DELETE CASCADE | |
| assessment_session_id | TEXT FK → Session ON DELETE CASCADE, UNIQUE | required in v2.4 (1:1 with the assessment session) |
| galaxy_id | TEXT | |
| mission_id | TEXT | |
| rocket_skin_id | TEXT | |
| chosen_by | TEXT | `patient` / `clinician` |
| catalog_version | TEXT | |
| asset_library_version | TEXT | |
| procgen_algorithm_version | TEXT | |
| scene_seed | INTEGER | resolved seed for streams 2–4 (§6.1) |
| mission_status | TEXT | started / complete / incomplete |
| started_at | INTEGER | |
| completed_at | INTEGER, nullable | |
| unlocked_content | TEXT (JSON array) | ids newly unlocked by this run, e.g. `["crystal_expanse","explorer"]` |

### PlayerProgress [v2.4]
Per-patient unlocks and current rocket choice. Separate from assessment tables; deleted with the patient.

| Field | Type | Notes |
|---|---|---|
| patient_id | TEXT FK → Patient ON DELETE CASCADE | |
| item_type | TEXT | `galaxy` / `rocket_skin` |
| item_id | TEXT | |
| unlocked_at | INTEGER | |
| unlocked_by_gameplay_session_id | TEXT, nullable, FK → GameplaySession ON DELETE SET NULL | null for defaults |
| selected | INTEGER (0/1) | at most one selected rocket skin per patient |

PRIMARY KEY `(patient_id, item_type, item_id)`. Default rows (Lunar Frontier, Scout) are inserted when a patient is created.

### GameplayEvent [v2.3, extended v2.4]
Non-assessment scenery and mission events. **Never used for any assessment statistic.**

| Field | Type | Notes |
|---|---|---|
| event_id | INTEGER PK AUTOINCREMENT | |
| gameplay_session_id | TEXT FK → GameplaySession ON DELETE CASCADE | [v2.4] |
| session_id | TEXT FK → Session ON DELETE CASCADE | |
| event_type | TEXT | `scenery_asteroid` / `mission_event` [v2.4] |
| event_ref | TEXT, nullable | [v2.4] scenery category (e.g. `icy`) or mission event id (e.g. `comet_flyby`) |
| direction | TEXT, nullable | region the object passed through (canonical enum); null for full-screen intro/outro events |
| outcome | TEXT | `passed` (scenery) / `played` (mission event) |
| phase | TEXT | [v2.4] `intro` / `inter_trial` / `outro` |
| event_timestamp | INTEGER | epoch ms when it ended |
| preceding_trial_id | INTEGER, nullable | trial whose inter-trial gap it appeared in |

Notes:
- Assessment targets are **not** duplicated into this table; their outcome lives only in `Trial`.
- There is no `avoided` or `detected` outcome: the patient has no steering control and the ship always passes everything. A button press during scenery or an inter-trial mission event is a `stray_press` (§8); presses during intro/outro sequences are not logged (§13.1).

### SessionEvent
| Field | Type | Notes |
|---|---|---|
| event_id | INTEGER PK AUTOINCREMENT | |
| event_uuid | TEXT UNIQUE | **[v2.6]** created in memory when the event happens; makes retries idempotent (§16.4) |
| session_id | TEXT FK → Session ON DELETE CASCADE | |
| timestamp | INTEGER | |
| phase | TEXT | **[v2.6]** `pre_first_trial` / `trial` / `inter_trial` / `paused` |
| event_type | TEXT | stray_press / focus_lost / focus_regained / display_changed / key_held_long / clinician_pause / db_write_retry / application_interruption / recovered_after_crash / pause / resume |

### SessionReport
| Field | Type | Notes |
|---|---|---|
| session_id | TEXT PK, FK → Session ON DELETE CASCADE | |
| generated_at | INTEGER | |
| analysis_version | TEXT | |
| report_json | TEXT | §16.2 report |
| detection_map_png | BLOB | |

### AuditEvent
| Field | Type | Notes |
|---|---|---|
| audit_id | INTEGER PK AUTOINCREMENT | |
| audit_uuid | TEXT UNIQUE | **[v2.8]** created in memory before the write, so a retried write never creates a duplicate |
| operation_id | TEXT, nullable | **[v2.8]** links the `started` and final rows of one file operation |
| timestamp | INTEGER | |
| actor | TEXT | clinician username, or `system` |
| action | TEXT | enum below |
| target_type | TEXT, nullable | patient / session / account / backup / export / config |
| target_id | TEXT, nullable | |
| outcome | TEXT | success / failure |
| detail | TEXT, nullable | system-generated only, from a fixed message catalog |

`action` enum: `app_start`, `db_unlock`, `login_success`, `login_failure`, `account_locked`, `logout`, `idle_lock`, `patient_create`, `patient_view`, `consent_record`, `session_start`, `session_complete`, `progress_reset` [v2.4], `session_mark_incomplete`, `session_discard`, `session_reassign`, `session_delete`, `patient_delete`, `report_view`, `export_encrypted`, `export_plaintext`, `backup_create`, `backup_restore`, `account_create`, `account_disable`, `password_change`, `recovery_key_used`, `config_change` [v2.5], `config_tamper_detected` [v2.5], `display_profile_change` [v2.5], `session_recovered` [v2.6], `emergency_dump_created` [v2.6], `emergency_import` [v2.6], `authorization_denied` [v2.6], **[v2.8]** for file operations `export_started`, `backup_started`, `emergency_dump_started`, `restore_started`, `file_operation_outcome_unknown`, and **[v2.13]** `research_consent_record`, `outcome_record`.

Audit rows cannot be edited or deleted through the app. Login failures before unlock are buffered in the keystore (§17.5) and written to AuditEvent at the next successful unlock.

**[v2.7] Audit write failure.** A sensitive action never proceeds as if audited when it was not:
- Database actions (create, delete, reassign, consent, approve config, account changes) write the audit row **in the same transaction** as the change. If the audit insert fails, the whole transaction rolls back and the action is reported as failed.
- **[v2.8] File operations (export, backup, emergency file, restore) use two linked rows**, sharing one `operation_id`:
  1. Generate `operation_id`, then commit the `…_started` row (e.g. `export_started`). If this commit fails, the operation does not start and no file is written.
  2. Do the file work.
  3. Commit the final row (e.g. `export_encrypted` / `export_plaintext` / `backup_create` / `backup_restore` / `emergency_dump_created`) with the same `operation_id` and `outcome` success or failure. Its `audit_uuid` is created before the first attempt.
  4. If the final commit fails, the file is kept, the clinician sees "the action completed but could not be recorded", and the final row (same `audit_uuid`) is held in a small pending list in the keystore and retried at every unlock. Because `audit_uuid` is unique, a retry can never create a duplicate.
  5. **Crash between steps 2 and 3:** at the next unlock the app looks for `…_started` rows with no final row for the same `operation_id`, writes one `file_operation_outcome_unknown` row for each (same `operation_id`), and tells the admin: "An export or backup was interrupted. A file may or may not have been written. Check the destination folder." The app never guesses success.
- Audit `detail` never contains patient codes, file contents or full file paths — only counts and fixed message ids.

### ApprovedConfig [v2.6]
| Field | Type | Notes |
|---|---|---|
| file_name | TEXT | |
| version_no | INTEGER | PRIMARY KEY `(file_name, version_no)` |
| sha256 | TEXT | hash of the exact file bytes |
| content | TEXT | full approved file |
| approved_by | TEXT | admin username |
| approved_at | INTEGER | |

### SchemaVersion
Single-row table `(version INTEGER)`. Schema changes are applied by numbered migrations in code, inside a transaction.

### 4.1 SQLite constraints
- **[v2.8] Exact SQLCipher key interface (identical in Unity and Python):**
  - The 32-byte master key is passed as a **raw key**, not a passphrase: `PRAGMA key = "x'<64 lowercase hex characters>'";`. The raw-key form means SQLCipher uses the bytes directly with no key derivation, so Unity and Python produce exactly the same database key.
  - **Never** use a connection-string password option (e.g. `Password=` in `Microsoft.Data.Sqlite`), because it treats the key as a passphrase and runs a key derivation, which would not match Python.
  - SQLCipher-compatibility settings: Python (real SQLCipher via `sqlcipher3`) uses `PRAGMA cipher_compatibility = 4`; `PRAGMA cipher_version` must report 4.x or later, recorded in every step report. Unity (SQLite3MC) has no `cipher_version` pragma -- record the cipher scheme/legacy value set and the SQLite3MC package + underlying SQLite version instead.
  - **[v2.11] Connection initialization order differs by runtime** (see `DECISIONS.md` for why): **Python** (unchanged): open → `PRAGMA key` (first statement) → `PRAGMA cipher_compatibility = 4` → `SELECT count(*) FROM sqlite_master` (fails here if the key is wrong) → `PRAGMA cipher_version` non-empty → `PRAGMA foreign_keys = ON` → `PRAGMA secure_delete = ON` → `PRAGMA query_only = ON`. **Unity** (SQLite3MC requires the cipher scheme selected before the key): open → `PRAGMA cipher = 'sqlcipher'` → `PRAGMA legacy = 4` → `PRAGMA legacy_page_size = 4096` → `PRAGMA key = "x'<64 lowercase hex characters>'"` → `SELECT count(*) FROM sqlite_master` (fails here if the key is wrong) → `PRAGMA foreign_keys = ON` → `PRAGMA secure_delete = ON` → `PRAGMA journal_mode = WAL` (writer only). Both runtimes still use the same raw-key `PRAGMA key = "x'<hex>'"` form and produce/read the same on-disk SQLCipher-4-compatible format.
  - **Python receives the key only on stdin** (one line of 64 hex characters), builds the PRAGMA string in memory, and never logs, prints or stores it. The key is never put in command-line arguments, environment variables, files or log output in either runtime. SQL statement logging is disabled for any statement containing `PRAGMA key`.
  - The Step 1 spike must prove that a database created by the actual Unity Windows build opens with the actual Python `sqlcipher3` package using this exact interface, and that both reject a wrong or missing key.
- `Trial`: PRIMARY KEY `(session_id, trial_id)`.
- CHECK constraints:
  - **[v2.12]** `Session.mode IN ('assessment','training')`; `Session.eye IN ('left','right')`; `Session.platform IN ('laptop_display','vr_headset')`
  - `Session.quality_flag IN ('ok','warning','invalid') OR quality_flag IS NULL`
  - `Session.status IN ('running','complete','incomplete','discarded')`; `Session.report_status IN ('pending','ok','failed')`
  - `Trial.region IN ('UL','U','UR','R','BR','B','BL','L')`
  - **[v2.12]** `Trial.phase IN ('main','confirmation','control')`; `TrainingRegionLevel.level BETWEEN 1 AND 3`
  - `Trial.angle_deg >= 0 AND Trial.angle_deg < 360`
  - `Trial.brightness BETWEEN 0 AND 1`
  - `Trial.exposure_ms > 0`; `Trial.timeout_ms > 0`
  - `Trial.detected IN (0,1)`; `Trial.head_warning IN (0,1) OR head_warning IS NULL`
  - `Trial.response_validity IN ('valid','late','none')`
  - `Trial.trial_validity IN ('valid','invalid')`
  - `Trial.invalid_reason IN ('focus_lost','display_changed','clinician_pause','application_interruption','manual_abort') OR invalid_reason IS NULL`
  - `SessionEvent.phase IN ('pre_first_trial','trial','inter_trial','paused')`
  - All enum CHECKs are generated from `config/schema_enums.json` (§0.3), never typed by hand.
  - `(trial_validity = 'valid' AND invalid_reason IS NULL) OR (trial_validity = 'invalid' AND invalid_reason IS NOT NULL)`
  - `detected = 0 OR (trial_validity = 'valid' AND response_validity = 'valid')`
  - `Trial.response_source IN ('keyboard','bluetooth_remote')`
  - `GameplayEvent.event_type IN ('scenery_asteroid','mission_event')`; `GameplayEvent.outcome IN ('passed','played')`; `GameplayEvent.phase IN ('intro','inter_trial','outro')`; `GameplayEvent.direction IN ('UL','U','UR','R','BR','B','BL','L') OR direction IS NULL`
  - `(event_type = 'scenery_asteroid' AND outcome = 'passed') OR (event_type = 'mission_event' AND outcome = 'played')`
  - `GameplaySession.mission_status IN ('started','complete','incomplete')`; `GameplaySession.chosen_by IN ('patient','clinician')`
  - `PlayerProgress.item_type IN ('galaxy','rocket_skin')`; `PlayerProgress.selected IN (0,1)`; `selected = 0 OR item_type = 'rocket_skin'`
  - partial UNIQUE index on `PlayerProgress(patient_id) WHERE selected = 1`
  - **[v2.12 renamed]** `Patient.patient_consent_recorded IN (0,1)`
  - **[v2.13]** `Patient.research_consent_recorded IN (0,1)`; `Patient.follow_up_outcome IN ('glaucoma_confirmed','glaucoma_suspect','not_glaucoma','other_condition','unknown') OR follow_up_outcome IS NULL`; `(follow_up_outcome IS NULL) OR (research_consent_recorded = 1)` (the outcome can only be stored once research consent is on record)
  - SessionEvent and AuditEvent enums as listed above.
- Indexes: `Session(patient_id, started_at)`, `SessionEvent(session_id)`, `GameplayEvent(session_id)`, `GameplaySession(patient_id, started_at)`, `AuditEvent(timestamp)`.
- **[v2.4] Separation rule:** no assessment query (C# repositories for results, Python `metrics.py`) may read `GameplaySession`, `PlayerProgress` or `GameplayEvent`. Only `quality.py` may read `GameplayEvent` (for counts in the quality section), and only the report's `gameplay_context` may read `GameplaySession`. **[v2.12]** `TrainingRegionLevel` is read and written only by the training trial generator (§19.2) and the training report (§19.3); no assessment query may read it, and the main-phase assessment report never reads `Session.mode`/`TrainingRegionLevel` to alter its own numbers — it simply never runs for a training session (§19.3).

---

## 5. Region Geometry and Gameplay

### 5.1 The eight regions and the geometry convention [v2.6]
| Code | Name (UI) | Center angle (deg, counter-clockwise from right) |
|---|---|---|
| UL | Upper-left | 135 |
| U | Upper | 90 |
| UR | Upper-right | 45 |
| R | Right | 0 |
| BR | Bottom-right | 315 |
| B | Bottom | 270 |
| BL | Bottom-left | 225 |
| L | Left | 180 |

**Region rules**
- R1. Each region is a 45° sector. Target directions (`angle_deg`) are sampled uniformly within `center ± angular_jitter_deg` and normalized to [0, 360). Region R therefore spans [340°, 360°) ∪ [0°, 20°].
- R2. `eccentricity_deg` is sampled uniformly from `eccentricity_range_deg`. Nothing is placed within `central_exclusion_deg` of fixation.
- R3. Targets must stay inside the display and cockpit window with `edge_margin_deg` to spare. This is validated before a session starts and is **never fixed by silent clamping** (§11).
- R4. Region assignment for analysis is always the intended region stored at spawn.
- R5. `x_pos = eccentricity_deg·cos(angle_deg) / eccentricity_range_deg[1]` and `y_pos = eccentricity_deg·sin(angle_deg) / eccentricity_range_deg[1]` are stored for display only and never used to reconstruct a region or a position.

**Geometry convention (one convention for placement, size, FOV checks, cockpit checks, rendering and tests)**
- G1. **Eye point** = camera position. **Forward** = the camera's forward axis through the fixation target. Right = +x, up = +y, forward = +z.
- G2. **`eccentricity_deg` is the radial visual angle**: the angle between the forward axis and the line from the eye to the target's centre. **`angle_deg` is the direction** of that offset around fixation, measured counter-clockwise from the right.
- G3. **Target direction (unit vector):** `d = ( sin(ecc)·cos(angle), sin(ecc)·sin(angle), cos(ecc) )`.
- G4. **Target position:** `P = D · d`, where `D` = `render_distance_m` from the display profile. Every target centre is the same distance `D` from the eye.
- G5. **`size_deg` is the full angular diameter** of the target's circular silhouette as seen from the eye. The target is a camera-facing object whose bounding circle has world diameter `2·D·tan(size_deg / 2)`. Its silhouette radius must be measured (in the asset pipeline) and the mesh scaled so the bounding circle, not the mesh bounds, matches.
- G6. **Screen projection.** The display profile defines the screen's full horizontal and vertical angles (§11.3). A direction `d` lands at horizontal screen angle `h = atan(d.x / d.z)` and vertical screen angle `v = atan(d.y / d.z)`. Because the target is a disc of angular radius `r = size_deg/2` around `d`, its outermost horizontal and vertical extents are bounded by `|h| + r` and `|v| + r`.
- G7. These formulas are written once in `Scripts/Core/Geometry/VisualAngle.cs` (and mirrored in `analysis/cv_analysis/geometry.py` for tests) and used everywhere. Documented in `/docs/fov_formula.md`.

**Required geometry unit tests**
- `ecc = 0` → `d = (0, 0, 1)`; position straight ahead at distance `D`.
- Cardinal directions (0°, 90°, 180°, 270°) at `ecc = 5°` → the expected signs and zeros in `d`, and `h` or `v` equal to 5° (±1e-9).
- Diagonal (45°) at `ecc = 5°` → `h = v = atan(tan(5°)·cos 45°)`.
- Target diameter: a target with `size_deg = 1.0` at `D = 10 m` has bounding diameter `2·10·tan(0.5°)` m.
- Round trip: placing a target and computing the angle between `P` and forward returns `ecc` (±1e-9).
- **Rendering test (PlayMode):** with the laptop profile, render a target at each cardinal and diagonal direction and check its centre pixel lands within 1 pixel of the pixel predicted from the physical screen model.

### 5.2 Target asteroid behaviour [v2.3, tightened v2.4]
- The target appears at its controlled location, **stays fixed in visual-angle position** for `exposure_ms` (it does not fly, drift or scale with forward motion), then disappears.
- It may slowly rotate in place for realism; its apparent size and position must not change.
- **[v2.4] Same target in every galaxy.** Targets always come from the fixed set `target_appearance.target_asset_set_id` (six realistic rocky asteroids), rendered with the fixed shader `target_appearance.target_lighting`, which ignores scene lights, fog, post-processing tint and galaxy color grading. Galaxy asteroid categories (icy, volcanic, metallic…) apply to scenery only. A volcanic glow or blue nebula light therefore cannot make a target look brighter, darker or differently colored.
- Its luminance is controlled by `brightness` through a material multiplier on a texture whose own contrast is normalized across all six shapes (§14.1), so `brightness` stays meaningful.
- The target is rendered in front of the cockpit window and behind nothing (never occluded).
- **[v2.4] Target vs scenery distinction without relying on brightness:** targets are warm-toned, stationary, sharp-edged and appear only during trials; scenery is cool/dark-toned for that galaxy, always moving, motion-blurred and appears only between trials.

### 5.3 Procedural scenery, forward motion and the Scenery Director [v2.3, extended v2.4]
- **Forward motion:** the starfield streams gently outward from the center to suggest flight. Speed and streak brightness come from `scene_limits` and are constant for the whole session (no acceleration bursts). Streaks never exceed `star_streak_max_brightness`, which must be below the dimmest target (§3.3).
- **Scenery asteroid library [v2.4]:** reusable prefabs, at least six distinct models per category (`rocky`, `cratered`, `icy`, `volcanic`, `metallic`), each with material variants. Each galaxy chooses eligible categories in the catalog. Categories are purely visual and never imply anything about vision or health.
- **Procedural variation [v2.4]:** per scenery pass the director resolves model, material variant, scale (within `size_scale_range`), rotation axis and speed, path, and entry direction. All values are drawn from deterministic PRNG streams (§6.1) and are reproducible from `scene_seed` + `catalog_version` + `asset_library_version` + `procgen_algorithm_version`. Brightness after galaxy lighting must stay ≤ `scenery_asteroids.max_brightness` (measured, §11.8).
- **Scenery rules** (unchanged from v2.3, now apply to all galaxies):
  1. Scenery may appear **only during the inter-trial delay** (`INTER_TRIAL_DELAY` state), never during an active trial window or pause.
  2. A scenery pass may start only if it ends at least `clear_before_onset_ms` before the next target onset (the next ITI is known in advance from the stimulus sequence). Otherwise it is skipped.
  3. At most `max_concurrent` at a time and at least `min_gap_between_ms` between passes. `scenery_complexity` only chooses values inside these limits.
  4. Visually distinct from targets (§5.2).
  5. Scenery never uses stream 1, so enabling, disabling or reseeding scenery never changes the stimulus sequence.
  6. Each completed pass writes one `GameplayEvent` (`scenery_asteroid`, `passed`, with `event_ref` = category).
- **Performance [v2.4]:** object pooling for all scenery and mission-event objects; pools and galaxy assets are fully loaded **before Countdown**. No instantiate, destroy, asset load or garbage-heavy work during an active trial. Concurrent objects and VFX are capped by config.
- **Destination ahead [v2.4]:** each galaxy's destination body (Moon, ringed planet, debris planet, alien planet) sits straight ahead, centered behind the fixation target, inside the central exclusion zone, and dimmer than the dimmest target (§11.5). Larger dramatic views of these bodies are allowed in Galaxy Selection, briefing, intro and outro sequences, which are outside the assessment.

### 5.4 Rocket skins and cosmetic unlocks [v2.4]
- Four original skins: **Scout** (default), **Explorer**, **Cruiser**, **Horizon**. Unlocked per §2.5.
- **One shared cockpit interior.** Every skin uses the same cockpit interior (`scene_limits.cockpit_interior_id`), camera position, clear viewing window and fixation geometry. Skins differ only in: exterior model and materials (seen in Galaxy Selection, briefing, intro/outro and Mission Complete), engine-glow color, a completion animation, and optional trim decals placed **outside the clear window** that are static (no animation, no emissive light above `scene_limits.destination_body.max_brightness`).
- Skins must not change target angular position, apparent size, brightness, exposure, response window or schedule.
- The selected skin is stored in `PlayerProgress` and recorded per run in `GameplaySession.rocket_skin_id` and in `config_snapshot`.
- Every skin is validated with the cockpit check (§11.6) and the luminance check (§11.8).
- Cosmetic only: no gameplay advantage, no effect on any measurement.

### 5.5 Mission events [v2.4]
Galaxies 2–4 add non-assessment events (e.g. `comet_flyby`, `station_pass`, `ice_shard_drift`, `debris_glitter`) for richness.
- **Allowed phases:** `intro` (after Mission Briefing, before Calibration), `outro` (after the last trial, before Mission Complete) and `inter_trial` (same timing rules as scenery, including `mission_events.clear_before_onset_ms`). Never during Calibration, Countdown, an active trial or pause.
- Inter-trial mission events must obey the same brightness, size and distinction rules as scenery. Intro/outro events may be large and bright because no trial is running.
- Each event writes one `GameplayEvent` (`mission_event`, `played`, `event_ref` = event id, `phase`).
- Mission events never require input. Presses during inter-trial events are stray presses; presses during intro/outro are not logged.

---

## 6. Trial Scheduling and Randomization

### 6.1 PRNG
- Implement **PCG32** (`IRandom`) in `Scripts/Core`, supporting multiple streams. Methods: `NextUInt()`, `NextDouble()` in [0,1), `UniformFloat(min,max)`, `UniformInt(minInclusive,maxInclusive)` (unbiased), `Shuffle<T>(IList<T>)` (Fisher–Yates).
- **[v2.4] Four independent streams, never shared:**

| Stream | Seeded from | Used for |
|---|---|---|
| 1 Assessment | `random_seed` | region order, angles, eccentricities, sizes, brightness, exposure, ITIs, target `asteroid_id` |
| 2 Scenery timing & motion | `scene_seed` | whether/when a pass starts, direction, path, speed |
| 3 Scenery appearance | `scene_seed` | model, material variant, scale, rotation |
| 4 Cosmetic presentation | `scene_seed` | background object placement, intro/outro variation, mission-event selection |

- Streams 2–4 use distinct PCG32 stream ids. The Scenery Director may *read* the pre-generated ITIs from stream 1's output but never draws from stream 1.
- Changing galaxy, rocket skin or `scene_seed` never changes any stream-1 value.

### 6.2 Region allocation
Equal distribution: `base = trial_count / 8`, `extra = trial_count % 8`; the `extra` regions that get +1 are the first `extra` of the canonical list shuffled with the PRNG. Max difference between any two regions ≤ 1.

### 6.3 Order
Build the region list from the counts, shuffle. **Run repair:** scan left to right; when position `i` would make a run longer than `max_consecutive_same_region`, swap it with the first later position `j` that creates no new violation. If none exists, reshuffle and retry (max 100 attempts); if still impossible, reject the config.

### 6.4 Fixed draw order (document in `DECISIONS.md`; never change without bumping `config_version`)
1. Allocation tie-break shuffle
2. Region order shuffle (+ repair reshuffles)
3. For each trial in order: `angle`, `eccentricity`, `size`, `brightness`, `exposure_ms`, `inter_trial_interval_ms`, `asteroid_id`.

The whole sequence is pre-generated at session start.

---

## 7. Trial State Machine and Timing [v2.6 rewritten]

```
IDLE -> SPAWN_TARGET (single) -> EXPOSURE_WINDOW -> STIMULUS_OFFSET
  -> RESPONSE_WINDOW -> WINDOW_CLOSED (at timeout_ms after onset)
  -> LOG_TRIAL -> INTER_TRIAL_DELAY (scenery / inter-trial mission events allowed here only) -> next trial or SESSION_COMPLETE
PAUSED is reachable from any state (§7.5).
```

### 7.1 One clock, one rounding rule
- `IClock.MonotonicSeconds` = `Time.realtimeSinceStartupAsDouble`. Onset, offset and input events all use this time base.
- **Input event times** come from the Input System event time (`InputAction.CallbackContext.time`). Build step 3 must verify that this shares the base of `Time.realtimeSinceStartupAsDouble` on the target Unity version; if there is an offset, measure it once at startup, apply it, and record it in `DECISIONS.md`.
- **Session timeline in integer milliseconds:** `t_ms(x) = floor((x − mono0) × 1000)`, where `mono0` is captured at session start. Onset, offset and every input event are converted with this one function **once, in C#, at the moment the event is handled**, and **all comparisons use these integers**. Fractional milliseconds are always truncated (floor). No other rounding is ever applied to timing. Python never converts raw clock values; it only reads the stored integers.
- **[v2.7] Same-millisecond ordering:** if a key-down and an onset have the same `t_ms`, the onset comes first (the key-down is inside the window). If a key-down and the window end (`on + T`) coincide, the window has already closed (stray). If a key-down and a pause coincide, the pause comes first (the trial is invalidated; the key-down is a pause-phase stray press).
- Stored timestamps: `epoch_ms = epoch0 + t_ms`, where `epoch0` is the UTC epoch ms captured at session start.
- `reaction_time_ms = t_ms(response) − t_ms(onset)`.
- Tests use a `FakeClock` advanced manually, and fake input events with explicit timestamps.

### 7.2 When onset and offset happen
- The target is made visible in an `Update`; `onset` is the clock value read in that same `Update`. Offset likewise.
- **Timestamp limitation (write in `/docs/timestamp_limitation.md`):** onset is the application time of the frame in which the target is made visible, not a photodiode-measured display time.
- Head orientation at onset comes from `IHeadTracker` (null in this version).

### 7.3 Windows (all in integer ms on the session timeline)
Let `on = t_ms(onset)`, `off = t_ms(offset)`, `g = response_grace_ms`, `T = timeout_ms`.

| Window | `exposure_only` | `full_timeout_window` |
|---|---|---|
| Active window (trial accepts responses) | `on ≤ t < on + T` (half-open: a press at exactly `on + T` is **after** the window) | same |
| Valid | `on ≤ t ≤ off + g` (inclusive) | `on ≤ t < on + T` |
| Late | `off + g < t < on + T` | none |
| Stray (not this trial) | `t < on` or `t ≥ on + T` | same |

Config validation guarantees `off + g < on + T` for every trial (§3.3).

### 7.4 Key handling and debounce
- **Only key-down events of `input.response_key` count.** Key-up events are ignored. OS auto-repeat key-downs (sent while a key is held) are ignored, so holding Space produces exactly one press.
- **A held key never counts for a later trial.** If Space is already down at onset, nothing is recorded until it is released and pressed again.
- **Debounce is scoped to a phase.** Phases are: each trial's active window, each inter-trial interval, each pause, and the time before the first trial. A key-down within `debounce_ms` of the previous key-down **in the same phase** is discarded (not a response, not a stray press). Debounce state resets at every phase change, so **the first key-down at or after onset is always eligible**, even if a stray press happened just before onset.
- **Long holds [v2.7 exact]:** a `key_held_long` SessionEvent is emitted **at the moment** the hold reaches `quality.long_hold_ms` (not at release), once per hold, with the hold start time and the phase it started in. Holds are only timed in the `trial` and `inter_trial` phases; time spent paused does not count. On resume the key state is re-read: a key still down starts a new hold timer; a key released during the pause ends the hold. Quality reporting only (§10).

### 7.5 Pause (clinician key and focus loss)
- `input.clinician_pause_key` (Esc) is a **clinician control, never a patient response**. It is handled by a separate `IClinicianControls` input path; the trial engine never sees it.
- Esc is allowed at any time during the patient flow. It opens the password overlay and pauses the session immediately.
- **Pause during an active trial:** the trial is closed at the pause moment and marked invalid with `invalid_reason = clinician_pause` (Esc) or `focus_lost` (window lost focus) or `display_changed` (resolution or display changed). `response_validity` records whatever was observed before the pause.
- **Pause outside a trial:** no trial is affected.
- **Resume:** a `resume_countdown_seconds` countdown, then the next planned trial. The interrupted trial is not repeated, so the planned trial count stays fixed.
- Key-downs while paused are logged as `stray_press` with `phase = paused` and never affect a trial.

---

## 8. Response Handling, Detection and Classification [v2.6 clarified]

### First-response rule
**The first eligible key-down inside the active window (§7.3, §7.4) determines the classification. Later key-downs in the same window are ignored** (not stray presses).
- First response in the valid window → `response_validity = valid`; `detected = true` if the trial is valid.
- First response in the late window (`exposure_only` only) → `late`, `detected = false`.
- No eligible response before `on + T` → `none`, `detected = false`.

### Presses outside an active window
Any eligible key-down outside an active window (inter-trial interval, before the first trial, at or after `on + T`, while paused) is a `stray_press` SessionEvent with its `phase`, and never modifies a trial or GameplayEvent. Stray-press logging starts when Countdown starts and ends when the last trial window closes.

### Detected
```
detected = trial_validity == valid
       AND a classifying response exists
       AND it falls inside the valid window
```

### Trial validity
- Independent of `response_validity`.
- `invalid_reason` is required iff invalid: `focus_lost`, `display_changed`, `clinician_pause`, `application_interruption` (the OS suspended the app, e.g. sleep), `manual_abort` (clinician ended the session during the trial).
- **On an invalid trial**, `response_validity` keeps the observed value (valid / late / none, as of the moment the trial was closed) for debugging, and `detected` is always 0. Invalid trials are excluded from every assessment metric, rate and reaction-time statistic.
- **Never invented:** a trial that was never committed to the database (e.g. lost in a crash) is not reconstructed or counted as missed (§16.4).

### Mutually exclusive categories
| Category | Rule |
|---|---|
| detected | valid AND detected = 1 |
| missed | valid AND response_validity = none |
| late | valid AND response_validity = late |
| invalid | trial_validity = invalid |

`detected + missed + late + invalid = total_trials` (logged trials).

---

## 9. Detection Rates and Directional Patterns [v2.3]

**[v2.12] All statistics in this section use `phase = main` trials only** (§18.1), so sessions stay comparable to sessions run before the confirmation retest existed. Confirmation-phase and control-phase trials are reported separately (§18.4), never folded into these numbers. A training session (`Session.mode = training`) never computes any of these statistics at all (§19.3).

- `detection_rate(r) = detected(r) / valid_trials(r)`; null if 0 valid trials.
- Overall = `detected / (total − invalid)`.
- **Directional pattern of missed responses:** for each region, `missed(r)`, `late(r)` and `not_detected(r) = missed(r) + late(r)`, plus `share_of_not_detected(r) = not_detected(r) / Σ not_detected` (null if no not-detected trials). This is descriptive only and is how the report "identifies directional patterns in missed responses".
- Each region gets a display band (§14.4). Bands describe performance in this session only; they are not recommendations.
- No assessment-phase weighting, staircase, or recommendations exist. (Region weighting and per-region levels exist only inside training sessions, §19, and never feed back into assessment statistics.)
- **[v2.4]** Galaxy, mission and rocket are never inputs to any of these calculations.

---

## 10. Session Quality [v2.6 clarified]

**[v2.12]** This rule applies to the whole session, counting committed trials and events from **every** phase (`main`, `confirmation`, `control`) — unlike §9's statistics, which are main-phase only. A confirmation phase that runs long or draws extra stray presses can still push a session to WARNING or INVALID; that is intended, since it is still the same patient session.

Inputs (all from stored rows):
- `total_trials` = trials committed for the session; `invalid_trials`; `early_exit`.
- `focus_losses` = count of `focus_lost` SessionEvents.
- `stray_presses` = count of `stray_press` SessionEvents in phases `inter_trial` and `pre_first_trial` (pause-phase presses are reported but not counted here). `stray_presses_during_scenery` is the subset that happened while a scenery asteroid or inter-trial mission event was visible.
- `long_holds` = count of `key_held_long` SessionEvents.
- **Head movement:** not measured in this version; reported as "not measured".

Rule (strict `>`; defaults from config: `max_invalid_ratio 0.10`, `max_focus_losses 2`, `max_stray_presses 20`, `max_long_holds 3`):
```
if total_trials == 0 OR early_exit OR invalid_trials / total_trials > max_invalid_ratio:   INVALID
elif focus_losses > max_focus_losses
     OR stray_presses > max_stray_presses
     OR long_holds > max_long_holds:                                                    WARNING
else:                                                                                   OK
```

What these do and do not detect:
- `stray_presses` detects **excessive discrete presses** between targets (e.g. tapping Space constantly). It does not detect a key held down, because a held key is one press (§7.4).
- `long_holds` detects a key held down for long periods.
- Neither proves the patient was or was not looking at the screen.

Unity computes `quality_flag` at session end; Python recomputes it. They must agree (golden fixtures, §23.1).

**Independent outcomes.** Mission completion (§2.5), assessment quality (`quality_flag`) and report status (`report_status`) are three separate fields. None of them changes another. A mission can be complete and unlock the next galaxy while the assessment is INVALID; the dashboard then shows the INVALID quality prominently and the Mission Summary never implies anything about detection performance. A failed or pending report never changes completion or unlocks.

---

## 11. Display Profile, Calibration and Validation

### 11.1 Profile contents
JSON in `StreamingAssets/CogniVision/profiles/`, copied into `config_snapshot`: `display_profile_id`, `platform`, screen size, viewing distance, computed `usable_fov_horizontal_deg` / `usable_fov_vertical_deg` (**full-angle**), `render_distance_m`, `cockpit_window` (§11.6), and the visual-angle formula id.

### 11.2 (reserved — headset profile moves to Appendix C)

### 11.3 Laptop display profile (`laptop_display_default.json`) [v2.6]
```json
{
  "display_profile_id": "laptop_display_default",
  "platform": "laptop_display",
  "size_source": "diagonal",
  "screen_diagonal_in": 15.6,
  "screen_width_cm": 34.5,
  "screen_height_cm": 19.4,
  "viewing_distance_cm": 50,
  "render_distance_m": 10,
  "cockpit_window": { "left_deg": 18.5, "right_deg": 18.5, "up_deg": 10.5, "down_deg": 10.5 }
}
```
**How each value is obtained**
- **Native resolution** is read at startup from the primary display (`Display.main.systemWidth` / `systemHeight`). Gameplay runs in **exclusive full-screen at exactly that resolution** on the **primary (built-in) display**. Windows display scaling (e.g. 125%) does not change the pixel count in exclusive full-screen; the app verifies `Screen.width/height` equal the native resolution before every session.
- **Physical size**, entered by an admin in Settings, either:
  - `size_source = "diagonal"`: diagonal in inches; width and height are computed assuming square pixels: `width_cm = diag × 2.54 × W / √(W² + H²)`, `height_cm = diag × 2.54 × H / √(W² + H²)` (W, H = native pixels); or
  - `size_source = "measured"`: width and height measured with a ruler (more accurate; recommended).
- **Viewing distance** is entered by the admin. **The app cannot measure it**; before each session the clinician confirms on System Check that the patient is seated at that distance with the screen at eye level. Reports state the distance as "entered, not measured".
- **Allowed ranges** (`display_limits` in the config): diagonal, width, height and distance must fall inside configured ranges, otherwise the profile is rejected as implausible.
- Profile edits go through Settings (admin), are written to the profile file, approved in the same step (§17.8) and audit-logged (`display_profile_change`).

**What blocks a session** (System Check shows the reason in plain words)
- Not running in exclusive full-screen at native resolution, or running on a non-primary display.
- Pixel aspect ratio (W/H) differs from physical aspect ratio (width/height) by more than `display_limits.max_aspect_mismatch` (would mean non-square pixels or letterboxing).
- FOV, cockpit or destination checks fail (§11.4–11.6).

**During a session:** a resolution or display change pauses the session (`display_changed`, §7.5). It can resume only if the original resolution and display are restored; otherwise the session ends early.

- Camera vertical FOV = `2 × atan((height_cm/2) / viewing_distance_cm)`. A test asserts Unity's resulting horizontal FOV equals `2 × atan((width_cm/2) / viewing_distance_cm)` within 0.1°.
- Every report and export carries: **"Laptop display session. Results depend on screen size and viewing distance (entered, not measured)."**
- **[v2.12] Limitations text**, shown on every report, export and the About screen: "The laptop version tests only the central visual field (about 7 degrees from the centre). Wider coverage needs the future VR headset version. There is no eye tracking, so steady central fixation is not verified. Results must be validated against a standard clinical visual field test before clinical use."
- **Cockpit on laptop:** the cockpit frame is a thin rim at the screen edges (`cockpit_01_laptop`). It must pass §11.6.

### 11.4 FOV validation [v2.6 — uses the §5.1 convention]
```
halfH = atan((width_cm / 2) / viewing_distance_cm)
halfV = atan((height_cm / 2) / viewing_distance_cm)
E = eccentricity_range_deg[1]
r = size_range_deg[1] / 2
m = edge_margin_deg
for each region centre c, for θ in {c − jitter, c + jitter} ∪ {0°, 90°, 180°, 270° inside that interval}:
    h = atan(tan(E) · |cos θ|)          # screen angle of the target centre, G6
    v = atan(tan(E) · |sin θ|)
    require h + r + m ≤ halfH
    require v + r + m ≤ halfV
```
Checking those candidate angles is sufficient because `|cos θ|` and `|sin θ|` reach their maximum on an interval at an endpoint or an axis angle, and `atan(tan(E)·x)` increases with `x`.

On failure the session must not start. The message names the limiting axis and the largest eccentricity that would fit on that axis, `E_max = atan( tan(half − r − m) / c_max )` where `c_max` is the largest `|cos θ|` (horizontal) or `|sin θ|` (vertical) among the candidates, rounded **down** to 0.1°. Never alter parameters silently.

**Required test profiles** (with the §3.1 config):
| Profile | Width × height (cm) | Distance | Expected |
|---|---|---|---|
| Small 13.3" | 29.4 × 16.6 | 40 cm | pass |
| Typical 15.6" | 34.5 × 19.4 | 50 cm | pass |
| Large 17.3" | 38.2 × 21.5 | 60 cm | pass |
| Small 13.3" far | 29.4 × 16.6 | 60 cm | **fail**, vertical axis, "largest eccentricity that fits: 5.3°" |
| Aspect mismatch | 34.5 × 25.0 at 1920×1080 | 50 cm | **fail**, aspect mismatch |

### 11.5 Destination body check [v2.3 Moon check, generalized v2.4]
For every galaxy's destination body: `diameter_deg / 2 + destination_body.clearance_deg ≤ central_exclusion_deg`, `diameter_deg ≤ destination_body.max_diameter_deg`, and measured peak luminance (§11.8 method) `≤ destination_body.max_brightness` (which is itself `< brightness_range[0]`, §3.3). Rings, glow halos and atmospheres count toward the diameter. A failing galaxy is hidden (§3.4).

### 11.6 Cockpit clear-window check [v2.6]
The cockpit declares its clear window as screen half-angles from fixation in the display profile: `cockpit_window.left_deg`, `right_deg`, `up_deg`, `down_deg`. With the same `E`, `r`, `m`, candidates and `h`, `v` as §11.4:
```
h + r + m ≤ (cos θ ≥ 0 ? right_deg : left_deg)
v + r + m ≤ (sin θ ≥ 0 ? up_deg : down_deg)
```
A PlayMode test also renders the real cockpit and raycasts from the camera to a grid of target positions covering every region (centre angle, both jitter edges, minimum and maximum eccentricity, and the rim of the largest target). It fails if any ray hits cockpit geometry. The raycast test runs for every rocket skin (trim decals included) and every galaxy. Reject the session if either check fails.

### 11.7 Calibration [v2.5 software-only]
- There is no head to calibrate. The Calibration screen is a "get ready" step: the fixation marker is shown, the patient is asked to sit back and look at the centre, and presses Space when ready; then a clear success state shows for `success_display_ms`.
- Before START SESSION the clinician confirms on System Check that the patient is seated at the profile's viewing distance with the screen at eye level.

### 11.8 Assessment-field background luminance check [v2.4, method made exact v2.6]
Target visibility depends on what is behind it, so every galaxy must present an equivalent background where targets appear.

**Rendering settings that make the check meaningful** (asserted by a test):
- Project color space = **Linear**.
- The gameplay camera has **no post-processing**: no bloom, no tone mapping (mode None), no color grading, no auto-exposure, no vignette, no film grain. Menus, briefings and intro/outro may use post-processing on a different camera or volume that is disabled during the trial loop.
- Target asteroids use the fixed unlit target shader (`target_appearance.target_lighting`), unaffected by scene lights, fog and post-processing.

**Measurement (PlayMode, automated)**
- **Assessment field** = the annulus from `central_exclusion_deg` to `eccentricity_range_deg[1] + size_range_deg[1]/2` around fixation, mapped to screen pixels with the §5.1 G6 projection.
- For each galaxy × rocket skin with the display profile: run the gameplay scene with targets hidden and no scenery active, render `check_frames` frames spread over the forward-motion cycle into a `RenderTexture` created with linear read/write and a half-float format, read back with `AsyncGPUReadback`.
- Per pixel, relative luminance on **linear** values: `Y = 0.2126·R + 0.7152·G + 0.0722·B`.
- Over field pixels across all frames: mean `Y` and 99th-percentile `Y`.
- **Pass if** `|mean − mean_reference| ≤ mean_luminance_tolerance` (reference = `reference_galaxy_id`, same skin and profile) **and** `p99 ≤ p99_luminance_max`.
- **Target consistency test:** render one target over a black background in each galaxy; its mean linear `Y` must equal `brightness × normalized_albedo_Y` within 1%.
- Results (mean, p99, pass/fail, date, app version) are written to `/docs/luminance_report.md`.
- A failing galaxy or skin is hidden from selection (§3.4). A fast version (`startup_check_frames`) runs at startup to catch broken asset builds.
- **Limitation (document it):** this is a software consistency guard on rendered pixel values. It is **not** a calibration of physical luminance from the screen, which depends on screen brightness settings and would need a photometer.

---

## 12. Pre-Session System Check

Gate before the patient flow. Shown on the clinician screen. **[v2.12]** Before System Check opens, the clinician has already chosen the session mode (assessment or training, §19.1) and the eye under test (§18.1); both are shown at the top of System Check and cannot be changed without restarting System Check.
```
SYSTEM CHECK
Session: assessment | training  —  Eye under test: left | right
✓ Display ready: primary display, exclusive full-screen at native resolution, pixel and physical aspect ratios match (§11.3)
✓ Response key works (press SPACE once)
✓ Patient seated at the viewing distance, screen at eye level (clinician ticks)
✓ Other eye covered with an eye patch (clinician ticks)   [v2.12]
✓ Database unlocked and writable (foreign keys enabled, cipher verified)
✓ Configuration loaded and validated (FOV, destination body, cockpit window)
✓ Settings files match the admin-approved versions (§17.8)   [v2.5]
✓ Galaxy catalog valid; galaxies offered: N of M (hidden ones listed with reason)   [v2.4]
✓ Patient selected, code confirmed, patient consent recorded
✓ Analysis engine available (python + script found)   [warning only]
READY -> START SESSION
```
Checks appear one by one with checkmarks. Start is enabled only when all required checks pass. Failures are explained in plain language (e.g. "Press SPACE once to test the response key").

**[v2.7] Re-check at START.** Pressing START SESSION immediately re-runs the display, config-integrity and database checks. If the display profile, resolution, display or any protected file changed since the checks were shown, the session does not start and System Check reopens with the reason. During a session, display changes follow §7.5.

---

## 13. Screen Flow and Screens

The friends' UI reference images in `/docs/ui_reference/` are the visual target. Match their layout, palette, typography and mood; where they conflict with a rule in this spec, the spec wins and the difference is listed in §13.6.

### 13.1 Flow [v2.4]
```
[Clinician desktop]
App start -> Unlock / Login -> Home (patient list) -> Patient detail
  -> Confirm patient code -> choose session mode (assessment/training) and eye (left/right) [v2.12]
  -> (optional) lock galaxy -> System Check (incl. eye-patch confirmation) -> START SESSION
[Patient view: dedicated full-screen view on the laptop]
Welcome -> Galaxy Selection -> Mission Briefing (+ intro sequence)
  -> Instructions -> Calibration -> Countdown
  -> Full-screen Space Gameplay (controlled target trials, Detection Feedback,
     scenery and mission events between trials only)
  -> [v2.12] assessment sessions only: if any region flagged, confirmation phase start
     message -> confirmation + control trials
  -> outro sequence -> Mission Complete + Cosmetic Unlock
[Clinician desktop]
Desktop Results Dashboard (Assessment Report incl. confirmation results [v2.12], or
  Training Report [v2.12] for a training session; separate Mission Summary card)
  -> Session Quality -> (optional) Session Comparison (assessment sessions, same eye, only)
Settings (admin): accounts, display profile (screen size, viewing distance), backup/restore, export, retention, about
```
- **[v2.5] Patient menu input:** Left/Right arrow keys move the highlight between galaxy cards; Space selects. Mouse clicks also work in menus. Menu presses happen before the assessment begins: they are not trials and are not logged as stray presses. Stray-press logging starts when Countdown starts and ends when the last trial window closes.
- If the clinician locked the galaxy, Galaxy Selection shows only that galaxy, preselected.
- Gameplay always opens as a **dedicated full-screen view** (exclusive full-screen).
- The results dashboard is a separate clinician screen, never shown during the patient flow.
- Clinician screens are hidden during the patient flow. **Esc** opens a clinician pause overlay that requires the clinician password before Abort/Resume.
- The patient never sees patient codes, region names, clinical terms, scores, bands or comparisons.

### 13.2 Patient-facing screens [v2.12 adult tone]
All patient screens: dark deep-space look (§14.3), calm legible text at the §14.3 minimum sizes, accent-blue glows, world-space canvas. **[v2.12]** Copy is calm, respectful and adult throughout: no childish exclamations, no "Space Explorer"-style address, no treating the patient as a child. "Great job, Space Explorer!" becomes "Mission complete. Well done."

| Screen | Required content |
|---|---|
| Welcome | CogniVision logo, **"SPACE ESCAPE"** title, **START** button (rounded rectangle, §14.6). Cockpit view with the Moon ahead and slow forward drift behind the UI. |
| **Galaxy Selection [v2.4]** | Horizontal row of galaxy cards in catalog order: preview image, title, one-line mission description. Unlocked cards glow; locked cards are dimmed with a padlock and "Finish the previous mission to unlock". The currently selected rocket skin is shown with a small "Change ship" option listing unlocked skins. No scores, rates or clinical words. |
| **Mission Briefing [v2.4]** | Calm, plain text for the destination (e.g. "This mission heads through the Crystal Expanse to the ringed planet."), a large view of the destination body and ship exterior, and a one-line controls reminder ("Look at the centre. Press SPACE when you see a space rock."). Then the galaxy's intro sequence plays. |
| Instructions | Three icon steps: **"Look at the centre"**, **"Spot the asteroid"**, **"Press SPACE"** (keyboard-key icon); START. Shown when `has_seen_tutorial = 0` (clinician can force it). |
| Calibration ("Get ready") [v2.5] | Central fixation marker; caption **"Sit back, look at the centre, and press SPACE when you're ready"**; on the press, a clear success state ("Ready.", check pulse) for `success_display_ms`. |
| Countdown | **"GET READY"** and a three-second countdown 3 → 2 → 1 (`countdown_seconds`), soft tick. |
| Gameplay | First-person cockpit, forward motion (parallax, star streaks), the galaxy's destination body ahead, realistic rocky target asteroids, central fixation always visible, scenery asteroids and inter-trial mission events per §5.3/§5.5. No HUD, no score, no progress bar. |
| Detection feedback | Subtle: small green check pulse + soft chime near the fixation, lasting `feedback.duration_ms`. Must finish before the next target can appear (validated in §3.3). Nothing at the target location. |
| Missed target | The target simply disappears at offset. No feedback of any kind. |
| Paused (patient view) | Neutral "Taking a short break…" with the ship idling; no error colors. |
| **[v2.12] Confirmation phase start** | Shown once, between the main phase and the confirmation phase (§18), only when confirmation trials were added: a short neutral message, e.g. "A few more targets." No mention of which regions are flagged. |
| Mission Complete + Unlock [v2.4] | Galaxy name, **"MISSION COMPLETE."**, "Well done.", **"You flew past N asteroids."** where N = all target asteroids shown + scenery passes (every asteroid is passed, so this never reveals performance), the rocket skin's completion animation, and any newly unlocked content ("New galaxy unlocked: Crystal Expanse." + "New ship: Explorer."). **CONTINUE** button (same component as START). Triggers save + analysis. Unlocks are decided only by §2.5 rule 2, never by detection results. |
| Mission Ended Early [v2.4] | Shown when a session ends with `early_exit`: "This mission ended early. It can be run again at any time." No unlocks, no negative wording. |
| Region Demonstration | Documentation only (Settings → About): eight dashed spokes with region labels and one asteroid per region. The only view with multiple targets. Never reachable during a session. |

### 13.3 Keyboard and mouse in the patient flow [v2.5]
- Space is the only response key. Arrow keys and mouse clicks work only in menus (Galaxy Selection, Change ship, START/CONTINUE buttons).
- The mouse cursor is hidden from Countdown until Mission Complete; mouse clicks during gameplay are ignored (they are not responses).
- The camera never moves with the mouse; there is no head simulation in this version.
- Esc opens the clinician pause overlay (password required).

### 13.4 Desktop Results Dashboard (light cards) [v2.3]
All clinician screens: `panel-light`, rounded cards, navy text, band colors. Persistent footer: *"Visual-response assessment prototype. For research and screening-support use only. Not a substitute for clinical visual-field testing."*

| Screen | Content |
|---|---|
| Login | Username + password, "Use recovery key" link, lockout countdown. First run → Setup (§17.4). |
| Home | Searchable/filterable patient code list (code, session count, last session date); **New patient** (confirmation); **[v2.6]** "Last backup: N days ago" (highlighted after `backup_reminder_days`); recovery dialog for crashed sessions (§16.4). |
| Patient detail | Code, created date, consent status (record consent), session list (date, **eye [v2.12]**, platform, mode [v2.12], galaxy, mission status, quality, report status), unlocked galaxies/skins, actions: Start session (clinician chooses assessment or training and the eye [v2.12], with optional "Lock galaxy" dropdown of unlocked galaxies), View results, Reassign (confirmation), Reset game progress (admin, confirmation, audit `progress_reset`; never touches assessment data), Delete (typed confirmation). |
| Confirm code | Large code + session count + last session date; Confirm / Back. |
| System Check | §12. |
| **Results Dashboard** | **[v2.13] Screening result card, shown prominently at the top, above the three status badges:** one card for this eye's result and, when the fellow eye's session exists within `screening.<platform>.visit_window_hours`, a second card for the combined visit result (§18.5) — each showing the fixed result sentence (§20), the computed reasons, and the provisional-thresholds sentence; the laptop limitation sentence (§20) is added underneath on `platform = laptop_display` sessions only. **[v2.7] Three separate status badges, never merged into one "completed"/"successful" label and never merged into the screening card:** Mission (Complete / Ended early), Assessment quality (OK / WARNING / INVALID), Report (Ready / Pending / Failed). An INVALID quality is shown prominently even when the mission unlocked new content. **[v2.12]** Shown only for an assessment session; a training session shows the Training Report instead (below), which never has a screening card. **[v2.12] Eye badge**: which eye this session tested, shown prominently; never combined with the other eye's data anywhere on this screen except the visit-level screening card above. **Trial statistics** cards (main-phase trials only, §18.4): Total valid trials, Detected, Missed, Late responses, Detection rate, Mean and median reaction time. **Direction-wise performance**: 8 horizontal bars in canonical order with full names, detection-rate % at the right, bar color = band; per bar a small "missed / late" count. **Detection map**: 8-wedge radial chart (Upper at top, labels around, fixation dot center), wedge color = band, soft radial shading, **[v2.12]** CONFIRMED regions outlined; legend "Higher detection / Mixed detection / Lower detection / No data". **Missed-response pattern**: the region(s) with the largest share of not-detected trials, stated descriptively (e.g. "Most not-detected targets were in Bottom-left (4 of 11)"). **[v2.12] Confirmation results** (shown only when at least one region was flagged, §18.2): a table of flagged regions with confirmation trial counts, detected/not-detected, and status (CONFIRMED / NOT CONFIRMED / INCONCLUSIVE), plus the plain-language sentence for each CONFIRMED region (§18.4). **Export** button (§17.7). Every session shows the §11.3 laptop banner. "Report generation pending" + Retry when analysis failed. **[v2.4] Provenance line** (small text): config version, display profile (screen size, viewing distance), assessment seed, catalog/asset versions. |
| **[v2.12] Training Report** | Shown instead of the Results Dashboard for a training session (§19.3): trials per region, detections per region, level changes (region, old level, new level, reason); the fixed disclaimer "Rehabilitation exercises. Effect on vision has not been established."; no bands, no detection map, never shown among assessment statistics. |
| **Mission Summary card [v2.4]** | A separate, visually distinct card (navy header, labelled "Game summary (not part of the assessment)") at the bottom of the dashboard: galaxy, mission status, rocket skin, newly unlocked content, scenery asteroids and mission events shown. Never placed among the assessment cards; never uses band colors. |
| Session Quality | Head movement ("not measured"), early exit, invalid trials (with reasons), stray presses (total and during scenery/mission events), window focus losses, low-frame-rate trials, scenery asteroids shown, galaxy, quality OK / WARNING / INVALID. Descriptive only; **[v2.12]** counted across all trial phases (§10). |
| Session Comparison *(optional)* | Only if built: two **assessment** sessions of the same patient, **[v2.12] same eye**, same platform, quality ≠ invalid, same `scene_limits` and `target_appearance`, **[v2.12]** comparing main-phase statistics only: table (Detection rate, Mean RT) + two mini detection maps; galaxies shown as context. Label: "Descriptive comparison only. It does not adjust for configuration differences." Never offered for a training session. |
| Settings | Accounts (admin), display profile (screen size, viewing distance), backup/restore, export, retention review, change password, about (version, disclaimer, Region Demonstration). |

### 13.5 Removed screens [v2.3]
Personalized Training Setup and any training recommendation UI are removed.

### 13.6 Where the reference UI is intentionally not followed
| Reference shows | Build | Reason |
|---|---|---|
| Several target-like asteroids at once | One target at a time; dim moving scenery only between trials | Each target is one controlled trial (§1, §5.3) |
| "Visual-field map" | "Detection map" | Avoid clinical-instrument wording (§20) |
| "Needs training" / medical labels | "Higher / Mixed / Lower detection" | Descriptive language (§20) |
| "Keep looking at the center" (as a monitored step) | "Look at the centre … press SPACE when you're ready" | The instruction is kept, but nothing measures where the patient looks (§15) |
| Bars in non-canonical order | Canonical order | §1 |
| Smooth blended heatmap | 8 discrete band-colored wedges with soft shading | Shared band function |
| Bright Moon or cockpit parts near targets | Small dim Moon in central zone; cockpit clear window validated | §11.5, §11.6 |
| Any "asteroids dodged/avoided" score | "You flew past N asteroids" (all asteroids) | Escaping is not detecting (§1) |
| [v2.4] Bright nebulae or big planets across the view during play | Dramatic views in menus, briefing, intro/outro; dim periphery during trials | Equal background in every galaxy (§11.8) |
| [v2.4] Rockets earned by "good" play, stars or scores | Unlocks only for finishing the mission | Progress never rewards seeing well (§1) |
| [v2.9] Flat overlay menus | Spatial-style world-space glass panels inside the cockpit | §14.2; ready for the future headset |
| [v2.9] Instructions icon "Press the button" with a Bluetooth remote | "Press SPACE" with a keyboard-key icon | Software-only version (§2.1) |
| [v2.9] Stat card "Missed 11" (missed + late merged) | Separate Missed and Late cards | §13.4 |
| [v2.9] Session Comparison panel | Optional step 17 | §13.4 |
| [v2.9] "User presses button" photo, system architecture panel with VR headset and Bluetooth | Not app screens; architecture appears only in `/docs`, with headset and Bluetooth marked "future" | Software-only version |

---

## 14. Visual Design

### 14.1 Assets
- **Cockpit [v2.3]:** first-person spacecraft cockpit as 3D geometry: window frame, side struts, low dashboard with softly glowing (non-flashing, static) panels. Layout `cockpit_01_laptop` (thin rim around the screen edges). Each layout declares its clear window (§11.6). Dashboard lights never blink or animate during an active trial.
- **Space environments [v2.4]:** one environment prefab per galaxy (§2.5): starfield with forward-motion streaming (§5.3), destination body ahead (dim, inside central exclusion), and galaxy-specific nebulae/planets/debris placed in the far periphery so §11.8 passes. Each environment also provides a "hero" variant (brighter, larger bodies) used only in Galaxy Selection, briefing, intro/outro and Mission Complete.
- **Target asteroids [v2.3]:** 6 realistic rocky asteroids (`asteroid_01`..`06`, set `target_rocky_v1`): irregular meshes with rock/crater normal maps, warm grey-brown tones. Generated procedurally (seeded displacement + noise normal map) or from a CC0 source — license recorded. **Albedo textures are normalized** so each shape has the same mean luminance and contrast; `brightness` scales the final color uniformly. Shared by all galaxies.
- **Scenery asteroids [v2.4]:** categories `rocky`, `cratered`, `icy`, `volcanic` (dark with orange cracks), `metallic` (space debris); ≥ 6 models per category, pooled, motion-blurred; cool/dark tones so they never look like warm targets; brightness capped per §5.3.
- **Rocket skins [v2.4]:** Scout, Explorer, Cruiser, Horizon exterior models, engine glows and completion animations; one shared cockpit interior (§5.4).
- **Fixation target:** glowing core + thin crosshair + ring; one reusable component, always drawn on top of the destination body. Built as one `FixationTarget` component.
- **Icons, logo:** match the friends' UI reference; CC0 or self-made; licenses recorded.
- **Music [v2.4]:** one calm ambient track per galaxy (CC0 or original), constant volume during trials, no sudden stingers during an active trial.
- **Licensing [v2.4]:** every model, texture, sound and font has an entry in `/docs/asset_licenses.md` (source, license, author). No asset with an unclear license ships.
- **Sounds:** chime, countdown tick and a quiet constant engine hum, synthesized or CC0. No negative sounds. Hum must not change during trials.
- **Fonts:** rounded/geometric sans via TextMeshPro (e.g. Nunito body, Orbitron or Exo 2 for logo/titles; OFL). Record choice.

### 14.2 Art direction [v2.9]
| Layer | Style | Direction |
|---|---|---|
| Patient menus (Welcome, Galaxy Selection, Mission Briefing, Instructions, Calibration, Countdown, Pause, Mission Complete) | **Spatial-style UI** with soft glass panels and soft rounded buttons | See "Spatial-style patient UI" below. Match the reference image's palette, glow and typography. |
| Gameplay (Countdown end → last trial) | **Minimal** | Only the cockpit at the edges, the fixation target, one target at a time, scenery between trials, and the small detection check. No panels, glass, blur or glow anywhere in the assessment field (§11.8). |
| Cockpit and space | Realistic 3D (semi-realistic) | First-person cockpit as real geometry, calm cinematic space, destination body ahead. |
| Target asteroids | Realistic rocky, controlled luminance | §5.2. |
| Clinician screens | **Minimal, flat, bento grid** | Light background, high contrast, cards of different sizes in a grid; no glass, blur, glow or 3D. Match the reference image's dashboard layout with the §13.6 changes. |

**Spatial-style patient UI.** On the laptop, menus are **world-space panels floating inside the cockpit**, in front of the windscreen, so they have real depth instead of being flat overlays. The same panels become true spatial UI in the future headset version (Appendix C) without redesign.
- **Placement:** panels sit at `spatial_ui.panel_distance_m` in front of the camera, centred on the forward axis, slightly curved toward the viewer (`spatial_ui.panel_curve_deg`). Galaxy cards are arranged on a gentle arc (`spatial_ui.card_arc_radius_m`, `spatial_ui.card_spacing_deg`); the highlighted card moves toward the viewer by `spatial_ui.focus_push_m` and grows slightly (`spatial_ui.focus_scale`).
- **Depth cues:** a soft contact shadow under each panel, a thin bright rim on the panel edge, and the cockpit frame visibly in front of the panels at the screen edges. The camera stays fixed on the laptop (no head movement); a very slow idle float (`spatial_ui.idle_float_amplitude_m`, `spatial_ui.idle_float_period_s`) gives life.
- **Panels:** soft glass — rounded corners `spatial_ui.panel_radius_px`, tinted navy (`panel-navy`) at `spatial_ui.panel_opacity` (0.80–0.85, so text stays readable over stars), light blur of the background behind the panel (`spatial_ui.panel_blur_px`), thin rim in `accent-blue`.
- **Buttons:** soft, rounded, slightly puffy (inner highlight on top, soft shadow below), accent-blue fill, white text — the START / CONTINUE component from the reference image.
- **Transitions:** panels move in depth (fly in from behind, recede when leaving) over `spatial_ui.transition_ms`, never sideways whips.
- **Text contrast:** all text on panels meets WCAG AA (4.5:1 for normal text, 3:1 for large text), checked by a test that samples the rendered panel background.
- **Reduced motion:** `app_settings.reduced_motion` (clinician toggle in Settings) turns off idle float and depth fly-ins (instant fades instead). It is off by default.
- **Hard limits:** no spatial panel, glass, blur or glow is ever visible between Countdown's end and the last trial's window closing. The Pause overlay may appear during gameplay because the session is paused, and it is removed before the resume countdown ends. No liquid-glass refraction, no neumorphism, no brutalism or maximalism anywhere.
- All `spatial_ui.*` values live in `config/design_tokens.json` (§0.3), never in code.

### 14.3 Design tokens
| Token | Value | Use |
|---|---|---|
| bg-deep-space | #050915 → #0a1230 radial gradient | patient screens |
| panel-navy | #0d1530, border #1e2b52 | dark cards/headers |
| panel-light | #f4f7ff, border #dbe3f7 | clinician screens only |
| accent-blue | #4fb3ff (glow) / #2563eb (solid) | titles, buttons, fixation, progress |
| text-primary | #ffffff (dark) / #0d1530 (light) | headings |
| text-secondary | #7f8db3 | captions |
| band-higher | #33d17a | ≥ 80% |
| band-mixed | #f0c419 | 60–79% |
| band-lower | #f0554a | < 60% |
| band-none | #b8c0d6 | no data |
| Corner radius | 14–18 px outer, 8–10 px inner | |
| **[v2.12]** patient_body_font_size_px_min | 28 (at 1080p) | minimum body text size on every patient screen |
| **[v2.12]** patient_heading_font_size_px_min | 40 (at 1080p) | minimum heading text size on every patient screen |

Update token values to match the reference images if they differ; keep them in `config/design_tokens.json` (§0.3). No hard-coded colors elsewhere; Python's detection map reads the same file. **[v2.12] Readability for older adult patients:** every patient screen's body text is at least `patient_body_font_size_px_min` and every heading at least `patient_heading_font_size_px_min` at 1080p (scaled proportionally at other resolutions), and every text/background pairing on a patient screen meets WCAG AA (4.5:1 normal text, 3:1 large text) — the same contrast test already required for spatial-style panels (§14.2) is extended to check every patient screen, not only panels.

### 14.4 Display bands (not medical thresholds) [v2.3 labels]
One shared function (C# and Python), boundaries read from the config `bands` block (shown here with default values):

| Band | Rule | Label |
|---|---|---|
| higher | rate ≥ 0.80 | "Higher detection" |
| mixed | 0.60 ≤ rate < 0.80 | "Mixed detection" |
| lower | rate < 0.60 | "Lower detection" |
| none | null | "No data" |

### 14.5 Consistency rules
- One fixation component. START and CONTINUE share one button component.
- Clinician screens always light; patient screens always dark. Never mixed.
- No red or negative iconography in patient screens.
- Region order always canonical.
- Never use "Normal / Abnormal / Defective", "needs treatment", or diagnostic language in UI, code, comments, or reports.
- **[v2.4]** Game words (mission, galaxy, ship, unlock) appear only in patient screens and the Mission Summary card. Assessment words (detection, trial, region) never appear in patient screens.

### 14.6 Polish and anti-template rules [v2.10]
The app must look deliberately designed for this project, not like a generic AI-generated template. These rules apply to every screen and every user-visible string. Where they conflict with the reference image, these rules win.

**Visual**
- **No purple gradients in UI.** Buttons, panels, cards, backgrounds of menus and the dashboard never use purple or purple-to-pink/blue gradient fills. (Galaxy scenery such as Crystal Expanse's nebulae is environment art, not UI, and is allowed.) Accent colour stays `accent-blue` from the design tokens.
- **No pill-shaped buttons.** Buttons are rounded rectangles with corner radius `design_tokens.button_radius_px` (8–12 px). This replaces the pill START/CONTINUE buttons in the reference image.
- **No emoji anywhere** (UI, strings, reports, exports, docs shown to users). Icons come from one consistent icon set (vector sprites listed in `/docs/asset_licenses.md`).
- **No AI-generated images or artwork** in the shipped app (no AI "slop" photos, illustrations or textures). Use original, CC0 or properly licensed assets, recorded in `/docs/asset_licenses.md`. The reference image is a layout guide only and is never shipped.
- **No cursor effects or animations** (custom trailing cursors, glow cursors, magnetic buttons).
- **No gimmick motion:** no scroll-triggered animations, parallax scrolling, bouncing or auto-playing counters on clinician screens. Patient-screen motion is limited to §14.2 (depth transitions, idle float) and respects reduced motion.
- **No horizontal scrolling or clipped content** on any clinician screen at any supported window size (§22.1). Long tables scroll vertically only.

**Content and numbers**
- **No fake data of any kind:** no fake reviews or testimonials, no invented statistics, no fake user or customer counters, no placeholder metrics. Every number shown comes from the database or the config. Demo or test data, if ever shown, is labelled "Demo data" on screen.
- **No placeholder text** ("Lorem ipsum", "TODO", "Coming soon", "Sample", "Your text here") in any shipped string, screen, report or export.
- **No vague or hype copy.** Text says concretely what the screen does ("Start a new assessment session"), not marketing filler ("Revolutionizing vision with AI", "Unlock your potential", "seamless", "cutting-edge", "next-gen", "empower", "journey"). No AI-sounding phrasing.
- **No em dashes (—) in any user-visible text.** Use a full stop, comma, colon or brackets instead. Enforced by the user-facing language test (§23.3).
- No "Made with AI" or similar badges or tags anywhere.

**Every control works and gives feedback**
- Every button and menu item is wired to a real action. Unused or unfinished navigation is removed, not hidden or left inert.
- Every action that can succeed or fail shows a clear message: a short success message ("Patient CV-7K3M9Q created" on clinician screens only; "Backup saved") and a plain error message that says what happened and what to do next. No silent failures.

**Desktop-app equivalents of website basics**
- **App icon** (`.ico` with all Windows sizes) and a clear **window title** on every screen ("CogniVision: Space Escape" plus the screen name on clinician screens).
- **No "Made with Unity" splash screen:** the Unity splash screen is disabled in Player Settings (allowed for all Unity 6 licence tiers; Claude Code verifies this for the pinned 6.3 version and records it in `DECISIONS.md`).
- **About screen** shows the version, build date and a copyright line whose year is computed from the build date, never typed.
- **Privacy notice and terms of use** are in-app screens reachable from Login and Settings → About, written in plain language: what data is stored (pseudonymous codes, assessment results, no names, **[v2.12] no age or date of birth**), where (encrypted, on this laptop only), who can see it (roles), how long (retention review), how to delete it (admin deletion), the non-diagnostic disclaimer (§20), **[v2.12]** that consent is the adult patient's own (never a guardian's), and the contact for the responsible clinician or organisation (set in `app_settings.json`, never hardcoded). They are drafts for review by the project supervisor or institution; the app states the version and date of each. **[v2.12]** This text is written when Step 20 (§22) is reached and does not exist yet in committed code, so there is no existing guardian/child wording to find and rewrite here — this entry only records that the draft, when written, must reflect the adult-patient population and the consent model in §4/§17.1.
- **Optimised assets:** textures compressed with Unity's platform compression and capped at sizes listed in `design_tokens.json`; total build size and load time recorded in each step report from Step 9.

**Not applicable in this version (desktop app, no website):** custom domain, SEO meta descriptions, page titles for search, favicon, 404 page, mobile menu, clickable phone and email links. If a project website is made later, apply those website basics to it.

---

## 15. Fixation vs. Head Orientation

No eye tracking. The system measures head orientation relative to the fixation target, not gaze.
- Calibration copy: "Sit back, look at the centre, and press SPACE when you're ready." The app never claims to check where the patient is looking.
- Fields are `head_yaw/pitch/roll`, never `gaze_*`.
- `/docs/head_orientation.md`: "True gaze/fixation monitoring requires eye tracking and is out of scope for this MVP; head orientation is used as a proxy." **[v2.5]** In this software-only version there is no head tracking at all; the report states "Head movement: not measured", so a clinician knows fixation was not monitored.

---

## 16. Python Analysis and Error Handling

### 16.1 Responsibilities
**[v2.12]** This pipeline runs only for `Session.mode = assessment`; a training session never calls `analyze.py` at all and gets the separate Training Report built directly from `TrainingRegionLevel`/`Trial` rows by Unity (§19.3).
1. Read the key from stdin; open the DB read-only with §4.1 settings.
2. Read Session, Trial, SessionEvent and GameplayEvent rows for `session_id`, and the GameplaySession row for context only.
3. From **Trial rows with `phase = 'main'` only**: totals, detected, missed, late, invalid; overall rate; mean and median RT (**detected trials only**); per-region valid trials, detected, missed, late, not-detected share, rate, mean RT — canonical order.
4. **[v2.12]** From **Trial rows of every phase**: the confirmation results block (§18.3–§18.4) — flag check against the main-phase per-region not-detected counts, then confirmation status per flagged region from `phase = 'confirmation'` trials, plus a summary count of `phase = 'control'` trials shown/detected.
5. Apply §10 quality rules over trials and events of **every phase**. Count scenery/mission events and stray presses during them for the quality section only.
5a. **[v2.13]** Compute the **per-eye screening result** (§18.5) from the main-phase statistics (step 3), the confirmation results (step 4) and the quality flag (step 5 — needed for the REPEAT_TEST quality rule), using the `screening.<platform>.*` thresholds from the loaded config. Store it in this report's `screening` block. Never compute the between-eye/visit combination here (§18.5 — that is computed later, at dashboard display time, from two already-stored per-eye reports).
6. Assign bands (§14.4) to main-phase regions.
7. Render the 8-wedge detection map (matplotlib polar bars, band colors, Upper at top, **[v2.12]** CONFIRMED regions outlined) to an in-memory PNG.
8. *(optional)* Comparison with the most recent prior session: same patient, **[v2.12] same eye**, same platform, `quality_flag ≠ invalid`, same `scene_limits` + `target_appearance` hash, **[v2.12]** `mode = assessment`. Galaxy may differ (§11.8 makes them equivalent) but is reported. Otherwise `comparison: null`. Comparison itself uses main-phase statistics only.
9. **[v2.4]** Copy gameplay context and provenance from `config_snapshot` / GameplaySession into `gameplay_context` and `provenance`. These never feed steps 3–8.
10. Print the envelope (§2.4) to stdout.

### 16.2 Report JSON schema [v2.4, extended v2.12]
The report is the **Assessment Report**. The **Mission Summary** is built separately by Unity from GameplaySession/GameplayEvent/PlayerProgress and is never part of `regions`, `detection_map`, `missed_pattern`, `confirmation_results` or any statistic. **[v2.12]** This schema applies to assessment sessions only (§16.1); the Training Report (§19.3) is a separate, simpler structure that never uses `regions`/`detection_map`/bands.

Mandatory: `schema_version`, `generated_at`, `session_id`, `patient_id`, `mode`, `eye` [v2.12], `platform`, `quality_flag`, `total_trials`, `valid_trials`, `detected_trials`, `missed_trials`, `late_trials`, `invalid_trials`, `overall_detection_rate`, `mean_rt_ms`, `median_rt_ms`, `regions`, `detection_map`, `missed_pattern`, `confirmation_results` [v2.12], `screening` [v2.13], `comparison`, `provenance` [v2.4].
Additional permitted fields: `analysis_version`, `config_version`, `quality`, `gameplay_context` [v2.4], `warnings`.

```json
{
  "schema_version": "2.2",
  "analysis_version": "1.2",
  "config_version": "2.12",
  "generated_at": "ISO-8601",
  "session_id": "GUID",
  "patient_id": "CV-XXXXXX",
  "mode": "assessment",
  "eye": "left",
  "platform": "laptop_display",
  "quality_flag": "ok",
  "quality": { "head_movement_warnings": null, "early_exit": false, "invalid_ratio": 0.0,
               "stray_presses": 2, "stray_presses_during_scenery": 1, "long_holds": 0,
               "focus_losses": 0, "display_changes": 0, "clinician_pauses": 0, "low_framerate_trials": 0,
               "planned_trials": 54,
               "scenery_asteroids_shown": 9, "mission_events_shown": 2 },
  "provenance": { "config_sha256": "…", "display_profile_id": "laptop_display_default",
                  "assessment_seed": 184223, "catalog_version": "1.0",
                  "asset_library_version": "1.0", "procgen_algorithm_version": "1.0",
                  "unity_version": "6000.3.x", "app_version": "0.4.0" },
  "gameplay_context": { "galaxy_id": "crystal_expanse", "mission_id": "mission_02",
                        "rocket_skin_id": "explorer", "scene_seed": 99120 },
  "total_trials": 50, "valid_trials": 50,
  "detected_trials": 39, "missed_trials": 8, "late_trials": 3, "invalid_trials": 0,
  "overall_detection_rate": 0.78, "mean_rt_ms": 612, "median_rt_ms": 588,
  "regions": [ { "region": "UL", "trials": 6, "detected": 5, "missed": 1, "late": 0,
                 "not_detected_share": 0.0909, "detection_rate": 0.8333,
                 "mean_rt_ms": 590, "band": "higher" } ],
  "detection_map": [ { "region": "UL", "value": 0.8333, "band": "higher" } ],
  "missed_pattern": { "total_not_detected": 11, "top_regions": ["BL"] },
  "confirmation_results": {
    "regions": [ { "region": "BL", "flagged": true, "confirmation_trials": 4,
                   "detected": 0, "not_detected": 4, "status": "CONFIRMED" } ],
    "control_trials_shown": 4, "control_trials_detected": 3
  },
  "screening": {
    "result": "FURTHER_TESTS_RECOMMENDED",
    "reasons": ["Confirmed reduced detection in Bottom-left"],
    "hemifield": { "upper_rate": 0.8333, "lower_rate": 0.7273, "valid_trials_upper": 18, "valid_trials_lower": 18 },
    "thresholds_provisional": true
  },
  "comparison": null,
  "warnings": []
}
```
- `regions`/`detection_map` always have 8 entries in canonical order; no valid trials ⇒ rate, value, band null. These count `phase = 'main'` trials only.
- `regions[].trials` counts valid main-phase trials only.
- `missed_pattern.top_regions`: region(s) tied for the highest `not_detected_share`, computed from main-phase trials only; empty if `total_not_detected = 0`.
- **[v2.12]** `confirmation_results.regions` lists every region with `flagged = true` (§18.2); unflagged regions are omitted here (they are reported as NOT TESTED by omission — the dashboard shows all 8 regions and fills in NOT TESTED for any region absent from this array). `confirmation_results` itself is `null` when no region was flagged (no confirmation phase ran).
- **[v2.13]** `screening.result` is one of `FURTHER_TESTS_RECOMMENDED` / `NO_FURTHER_TESTS_INDICATED` / `REPEAT_TEST` (§18.5); `screening.reasons` is empty exactly when `result = NO_FURTHER_TESTS_INDICATED`. `screening.hemifield` always reports the computed rates and valid-trial counts, even when `result` was decided by a different rule, so the dashboard and any later audit can see the full picture, not just the triggering reason. `screening.thresholds_provisional` is always `true` in this version (there is no path that makes it `false` until the thresholds are clinically validated — see §18.5). This block is per-eye only; the between-eye/visit result is not part of this JSON (§18.5).
- `total_trials`, `valid_trials`, `detected_trials`, `missed_trials`, `late_trials`, `invalid_trials` and `overall_detection_rate` count **main-phase trials only** (§18.4); confirmation- and control-phase trial counts live only inside `confirmation_results`.
- Scenery and mission-event data appear only inside `quality`; galaxy, mission and rocket appear only inside `gameplay_context`. Neither is a clinical variable, and the dashboard labels `gameplay_context` "Game context (not part of the assessment)".
- The report and dashboard must never infer a diagnosis, disease severity, treatment need, or probability/percentage chance of glaucoma from mission progress, directional detection counts, confirmation status or the screening result itself (§1, §18.5, §20). The screening result is a referral recommendation, nothing more.
- **[v2.6] Numeric rules shared by C# and Python** (so golden fixtures match exactly):
  - Rates are computed from integer counts using exact decimal arithmetic (C# `decimal`, Python `decimal.Decimal`), then rounded to 4 decimal places with **round-half-to-even**.
  - `mean_rt_ms` = sum of detected trials' `reaction_time_ms` ÷ count, exact decimal, rounded to an integer with round-half-to-even. `median_rt_ms` = middle value of the sorted list; for an even count, the mean of the two middle values, rounded the same way.
  - `not_detected_share` rounded like rates.
  - Missing values are JSON `null`, never 0, `NaN` or an empty string.
  - Arrays are always in canonical region order; JSON object key order is not significant.
  - Golden fixtures compare parsed JSON for exact equality (no float tolerance is needed because both sides round the same exact decimals).
- Invariants (unit-tested in both languages), all computed over `phase = 'main'` trials only:
  - `total = detected + missed + late + invalid`
  - `valid_trials = detected + missed + late = Σ regions[].trials`
  - **[v2.12]** `confirmation_results.regions[].confirmation_trials = confirmation_results.regions[].detected + confirmation_results.regions[].not_detected`; every region in `confirmation_results.regions` has `flagged = true`.
  - **[v2.13]** `screening.result = "REPEAT_TEST"` whenever `quality_flag = "invalid"`, or any `confirmation_results.regions[].status = "INCONCLUSIVE"`, or `screening.hemifield.valid_trials_upper < min_trials_per_half`, or `screening.hemifield.valid_trials_lower < min_trials_per_half` — regardless of what rules 2(a)-(c) would otherwise say (§18.5 rule priority). `screening.reasons` is non-empty iff `screening.result != "NO_FURTHER_TESTS_INDICATED"`.
- Rates rounded to 4 decimals in JSON; displayed as whole percent.

### 16.3 Error handling [v2.6]
| Failure | Required behavior |
|---|---|
| Game window loses focus or is minimized | Pause (§7.5); in-flight trial invalid `focus_lost`; log `focus_lost` / `focus_regained`; resume with the next trial after `resume_countdown_seconds` |
| Resolution or display changes | Pause (§7.5); in-flight trial invalid `display_changed`; resume only if the original display and native resolution are back, otherwise end early |
| Clinician presses Esc | Pause + password overlay (§7.5); in-flight trial invalid `clinician_pause`; Resume or Abort |
| Clinician aborts | In-flight trial invalid `manual_abort`; `early_exit = 1`; `status = incomplete` |
| OS suspends the app (sleep) | On wake, treated like a pause; in-flight trial invalid `application_interruption` |
| DB write fails | See §16.4. A record that is written successfully on any retry is stored exactly as captured and **stays valid**. |
| Python analysis fails | `report_status = failed`; "Report generation pending" + Retry; dashboard shows live counts from Trial rows. Never changes session status, quality or mission completion. |
| App crashes or power is lost | See §16.4 |
| Any early exit (abort, crash) | `GameplaySession.mission_status = incomplete`; no unlocks; committed trials kept; patient sees "Mission Ended Early" when the app is still running |
| Galaxy/skin assets fail to load | Detected before Countdown; galaxy hidden and clinician told; patient returns to Galaxy Selection. Never swap scenes mid-session |
| Frame rate below `quality.low_framerate_fps` during a trial | Count in `low_framerate_trials`; trial stays valid; shown descriptively |
| Wrong DB key / corrupt DB | Never overwrite or recreate an existing DB; clear error; point to restore |

### 16.4 Writes, crash recovery and emergency files [v2.6]
**Idempotent writes**
- Every record has a stable identity before it is written: Trial = `(session_id, trial_id)`; SessionEvent and GameplayEvent = `event_uuid` (random UUID created in memory when the event happens).
- All writes go through one background **writer queue** (never on the main thread, so an active trial is never delayed). Each record is written in its own transaction with `INSERT … ON CONFLICT DO NOTHING`, then re-read; if a row with the same identity exists but differs, the first row is kept and an integrity error is logged. Retrying the same record any number of times therefore never creates duplicates.
- A Trial row is written once, at `LOG_TRIAL` (after its window closed). There is no partial trial row.

**Write failures during a session**
1. Retry up to `failure_handling.db_write_max_retries` with `db_retry_backoff_ms`; log `db_write_retry`. Clinician screen shows a neutral "saving…" note; the patient flow continues.
2. If retries are exhausted, the record stays in the queue and is retried during every inter-trial interval.
3. At session end, if anything is still queued: navigation is blocked with "Some results are not saved yet" and two options: **Retry now**, or **Save emergency file**.
4. **Emergency file:** the queued records are written as an encrypted `.cvd` file (§17.3 format, keys derived from the master key) to the data folder and, if chosen, a second folder (e.g. a USB drive). Audit `emergency_dump_created`.
5. If the emergency file also cannot be written: the app stays open with the data in memory, shows "Do not close the app. Results are held in memory.", keeps offering Retry, and asks for confirmation before closing.
6. On the next unlock, any `.cvd` files in the data folder are imported through the same idempotent writer, then moved to `imported/`. Audit `emergency_import`.

**Crash or power loss**
- What survives: every row committed before the crash. Nothing else.
- On the next unlock, any session still `running` triggers a recovery dialog (after importing emergency files):
  - **Mark incomplete:** `status = incomplete`, `early_exit = 1`, `ended_at` = time of the last committed row, SessionEvent `recovered_after_crash`. Committed trials are kept unchanged. The trial that was in progress, and all later planned trials, are **not created** — they are not counted as missed or invalid. The dashboard shows "N of `planned_trial_count` trials recorded before the app closed". Analysis runs; quality is INVALID (early exit). Mission is incomplete. Audit `session_recovered`.
  - **Discard:** `status = discarded`. Data is **kept** (not deleted) but excluded from default lists, comparisons and mission progress; visible under "Discarded sessions". Only the admin delete action (§17.7) removes data. Audit `session_discard`.
- A crashed session is never resumed; a new session is started instead.
- **Never invented:** no trial outcome is ever created that was not observed and committed.

---

## 17. Security and Privacy

### 17.1 Patient profile rules
1. `patient_id` = `CV-` + 6 characters from `23456789ABCDEFGHJKMNPQRSTUVWXYZ`, generated with a **cryptographic** RNG; regenerate on collision.
2. No names, addresses, contact details, dates of birth, or patient free text anywhere (DB, logs, exports, file names).
3. Many sessions per patient. Follow-ups select an existing code from the searchable list.
4. New profile requires explicit "New patient" + confirmation "Create a new patient profile?".
5. Before a session, the clinician confirms the code. Reassigning a session needs explicit confirmation, audit-logged.
6. Deleting a session or a patient history requires typing the patient code.
7. Clinicians keep the code → person mapping outside the system. Reminder shown on New patient.
8. **[v2.12]** **Patient consent** (checkbox + consent form version) required before the first session. The clinician ticks "patient is an adult"; no age or date of birth is stored.
9. **[v2.13]** **Research consent** is a separate, optional checkbox (`research_consent_recorded`), never required to run a session, offered on the same patient-detail screen as patient consent but clearly labelled as separate and optional: "Allow this patient's anonymized data to be used for research, including recording the eventual diagnosis once known." Audit `research_consent_record`.
10. **[v2.13]** **Recording the follow-up outcome** (`follow_up_outcome`, §4): a clinician-only action, available only once `research_consent_recorded = 1`, entered from the patient-detail screen as a plain dropdown (glaucoma confirmed / glaucoma suspect / not glaucoma / other condition / unknown) with a confirmation dialog ("Record the follow-up outcome for this patient? This is entered by a clinician after the eye doctor's own assessment, not by the app."). Audit `outcome_record`. This value is **never shown back to the patient**, never used in any screening result, and is write-mostly: visible only on the patient-detail screen to a clinician who opens it, for correction if entered wrongly (overwrite, not append — only the latest value and its timestamp/author are kept, consistent with §4's other single-value fields).

### 17.2 Threat model and constants
Protect against: a lost or stolen laptop, another Windows user on the same laptop, a bystander opening clinician screens, accidental plaintext leaks (logs, temp files, exports), and accidental data loss.
Not in scope: a compromised Windows account with malware running while the app is unlocked.

`Scripts/Security/SecurityConstants.cs` (compile-time, not config):
- `MasterKeyBytes = 32`
- `Pbkdf2Iterations = 600_000` (PBKDF2-HMAC-SHA256), `SaltBytes = 16`
- `MinPasswordLength = 10`
- `MaxFailedAttempts = 5`, `LockoutBaseSeconds = 300`, doubling per further lock, max 1 hour
- `RecoveryKeyGroups = 6` groups of 5 chars (base32, no ambiguous chars)
- **[v2.7]** `AcceptedPbkdf2Iterations = { 600_000 }`, `MaxBufferedLoginFailures = 200`, `MaxWrappedKeyBytes = 1 KB`, `MaxExportBytes = 512 MB`, `MaxEmergencyFileBytes = 256 MB`

### 17.3 Key hierarchy and the one encryption format [v2.6 — exact, no improvisation]
Claude Code must implement exactly this construction, verified with the shared test vectors. Any deviation needs a spec change first.

**CV-AE1 authenticated encryption** (used for key wrapping, exports and emergency files)
- Keys: a 32-byte encryption key `Ke` and a 32-byte MAC key `Km`.
- IV: 16 bytes from the cryptographic RNG, fresh for every encryption, never reused.
- Encrypt: AES-256-CBC with PKCS#7 padding → `ciphertext`.
- Tag: `HMAC-SHA256(Km, header ‖ IV ‖ ciphertext)`, full 32 bytes.
- Blob: `header ‖ IV ‖ ciphertext ‖ tag`.
- Header: 4-byte magic (`CVK1` wrapped key, `CVX1` export, `CVD1` emergency file), 1 byte format version `0x01`, 1 byte salt length, salt, 4-byte iteration count (unsigned, big-endian; 0 when keys are not password-derived).
- Decrypt: parse and length-check the header; recompute the tag; compare with a constant-time comparison; **only if it matches** decrypt and unpad. Any failure (wrong password, any flipped byte, truncated file, bad padding) returns one generic error, "wrong password or damaged file", and produces no partial output.

**Key derivation**
- From a password or recovery key: `PBKDF2-HMAC-SHA256(UTF-8 of the Unicode-NFC-normalized password, salt = 16 random bytes, iterations = SecurityConstants.Pbkdf2Iterations, dkLen = 64)`; `Ke` = first 32 bytes, `Km` = last 32 bytes.
- From the master key (emergency files): `Ke = HMAC-SHA256(MK, "cv-dump-enc")`, `Km = HMAC-SHA256(MK, "cv-dump-mac")`.

**Master key and keystore**
- **Master key (MK):** 32 random bytes, created at first-run setup; the raw SQLCipher key.
- **Inner keystore** (JSON): per account `username`, `role`, `wrapped_mk` (a `CVK1` blob using that account's password), `disabled`, `failed_attempts`, `locked_until`, `created_at`; keystore-wide `last_seen_utc_ms` [v2.7]; one recovery entry (MK wrapped with the recovery key); a buffer of pre-unlock login failures.
- **Outer layer:** the inner keystore is protected with **Windows DPAPI** (current user) via P/Invoke to `crypt32.dll` and saved as `<data_dir>/keystore.dat`.
- **Login = successful unwrap** (tag check passes).
- **[v2.8] Key zeroing:** the MK, every derived key (`Ke`, `Km`, KEKs), PBKDF2 output buffers and decrypted keystore bytes are held in `byte[]` (never `string`) and cleared with `CryptographicOperations.ZeroMemory` (or `Array.Clear` if unavailable) on lock, idle lock, logout, failed or aborted operations (in `finally` blocks), recovery-key use, and shutdown. The MK hex string sent to Python is built in a `char[]`, written to stdin, and cleared immediately.
- **Limits (documented in `/docs/security.md`):** in managed C# the garbage collector may have copied a buffer before it was cleared, and `PRAGMA key` text passes through the SQLite library's own memory. Zeroing reduces how long keys sit in memory; it cannot guarantee no copy remains. This is why malware on an unlocked machine is outside the threat model (§17.2).
- **Recovery key:** shown once at setup; setup cannot finish until it is re-typed. Using it forces an admin password reset; audit `recovery_key_used`.

**[v2.7] Strict header validation** (identical in C# and Python; all failures give the same generic error and no partial output). Checks run in this order, **before** any key derivation or large allocation:

| Check | `CVK1` (wrapped key) | `CVX1` (export) | `CVD1` (emergency file) |
|---|---|---|---|
| Magic accepted | only where a wrapped key is expected | only by export import / `decrypt_export.py` | only by emergency import |
| Version byte | `0x01` | `0x01` | `0x01` |
| Salt length | exactly 16 | exactly 16 | exactly 0 |
| Iteration count | must be in `SecurityConstants.AcceptedPbkdf2Iterations` (the current value plus any older values listed when the constant is raised) | same | exactly 0 |
| Maximum total size (checked from the file length before reading) | `SecurityConstants.MaxWrappedKeyBytes` (1 KB) | `SecurityConstants.MaxExportBytes` (512 MB) | `SecurityConstants.MaxEmergencyFileBytes` (256 MB) |
| Structure | ciphertext length ≥ 16 and a multiple of 16; total length = header + 16 (IV) + ciphertext + 32 (tag) exactly | same | same |

An attacker-supplied iteration count is never used directly; values outside the accepted list are rejected without running PBKDF2.

**[v2.7] Input normalization before key derivation**
- Passwords: Unicode NFC normalization, no trimming or case change.
- Recovery key: shown as 6 groups of 5 characters separated by hyphens. Before derivation: convert to upper case, remove spaces and hyphens, require exactly 30 characters from the recovery-key alphabet, then use those 30 characters (ASCII) as the PBKDF2 password.

**Shared test vectors** `testdata/crypto_vectors.json`: fixed inputs (password, salt, iterations, IV, plaintext) and the expected blob for each magic. C# and Python (`decrypt_export.py`) must both reproduce and decrypt them exactly. Tamper tests flip one byte in each region (header, IV, ciphertext, tag) and expect the generic failure.
- **[v2.7] Independent vectors:** the expected values are generated with an independent reference (the OpenSSL command-line tool for PBKDF2, AES-256-CBC and HMAC-SHA256), not with the project's own code. The exact OpenSSL commands and version are committed in `testdata/crypto_vectors_README.md`, so agreement between C# and Python cannot hide a shared bug.
- **[v2.7] Extra negative vectors:** wrong magic for the operation, wrong version, wrong salt length, iteration count not in the accepted list, truncated file, oversized file, ciphertext not a multiple of 16, trailing bytes, and empty plaintext (valid: one 16-byte padding block). C# and Python must accept and reject exactly the same set.

### 17.4 First-run setup
No keystore and no DB ⇒ Setup wizard: create admin (password twice) → generate MK → show recovery key → re-type it → create DB with schema → audit `account_create`. If a DB exists without a keystore (or vice versa), **stop with an error**; never create a new key over existing data.

### 17.5 Accounts, roles and authorization
- Roles: **admin** and **clinician**. The patient never logs in and never sees clinician screens.
- **[v2.7] Lockout persistence:**
  - Every failed login updates `failed_attempts` and, if needed, `locked_until` (UTC epoch ms) in the keystore **before** the error is shown. The keystore is saved atomically: write a new file in the same folder, flush it to disk, then replace the old file (Windows `File.Replace`). A crash or restart can never reset a lockout.
  - Clock rollback: the keystore also stores `last_seen_utc_ms`. Lockout expiry is measured against `max(now, last_seen_utc_ms)`, so setting the Windows clock back does not end a lockout early.
  - Unknown usernames get the same generic message and the same PBKDF2 work (with a dummy salt), so the login screen does not reveal which usernames exist. Their failures are counted under one shared `unknown` entry.
  - The pre-unlock failure buffer holds at most `SecurityConstants.MaxBufferedLoginFailures` (200) entries; when full, the oldest are dropped and a `dropped_count` is kept. Both are written to AuditEvent at the next successful unlock.
- **[v2.5] Permission matrix** — enforced in one `Authorization` service that every clinician-screen action calls; buttons a role cannot use are hidden, and the service also refuses the action if called anyway (UI hiding alone is not security). Every allowed or refused sensitive action is audit-logged.

| Action | Clinician | Admin | Extra requirement |
|---|---|---|---|
| Log in, change own password | ✓ | ✓ | |
| View patient list and patient detail | ✓ | ✓ | |
| Create patient, record consent | ✓ | ✓ | confirmation dialog |
| **[v2.13]** Record research consent | ✓ | ✓ | confirmation dialog |
| **[v2.13]** Record follow-up outcome | ✓ | ✓ | research consent recorded; confirmation dialog |
| Start assessment session, lock galaxy | ✓ | ✓ | code confirmed, consent recorded, System Check passed |
| Pause / abort a running patient session | ✓ | ✓ | clinician password re-entered (Esc overlay) |
| View results, session quality, report | ✓ | ✓ | |
| Mark crashed session incomplete / discard | ✓ | ✓ | confirmation |
| Reassign a session to another patient | ✓ | ✓ | confirmation + type the target patient code |
| Encrypted export | ✓ | ✓ | export password entered twice |
| Plaintext export | ✗ | ✓ | warning + type `EXPORT PLAINTEXT` |
| Create backup | ✓ | ✓ | |
| Restore backup | ✗ | ✓ | typed confirmation |
| Delete a session or a patient history | ✗ | ✓ | type the patient code |
| Reset a patient's game progress | ✗ | ✓ | confirmation |
| Create / disable accounts | ✗ | ✓ | cannot disable the last active admin |
| Change display profile (screen size, distance) | ✗ | ✓ | |
| Approve a changed config file | ✗ | ✓ | §17.8 |
| View audit log | ✗ | ✓ | read-only; no edit or delete exists |

- Authorization is checked against the role stored in the keystore entry that unlocked the session; the role cannot be changed from inside a running login.
- New accounts get the current MK wrapped with their password. Disabling removes the wrapped key. Password change re-wraps; MK unchanged.
- **Idle lock:** clinician screens lock after `idle_lock_minutes`; MK stays in memory only if a patient session is running, otherwise it is zeroed. A running patient session is never interrupted.
- Esc during a patient session requires the clinician password.

### 17.6 Data handling rules
- All patient data lives in the encrypted DB only. No temp files, caches, screenshots, or crash dumps containing it. **[v2.7]** Export and backup files are assembled in memory and written directly to their destination; nothing is staged in a temp folder.
- Logs via a `CvLog` wrapper accepting only message-catalog ids + non-identifying parameters (session GUIDs allowed; patient codes, keys, passwords forbidden). Release builds log warnings and errors only.
- Python receives the key on stdin only; its stdout envelope is read into memory and never written to disk.
- No automatic clipboard copying of patient codes.
- `/docs/security.md` recommends BitLocker and a Windows password on the laptop.

### 17.7 Export, backup, deletion, retention [v2.6]
**Export** (clinician-triggered only, from the Results Dashboard or Settings):
- **Encrypted export (default):** choose patient(s)/session(s) → export password (twice, minimum length) → `<timestamp>.cvx`, a `CVX1` blob (§17.3) whose plaintext is a ZIP with `sessions.csv`, `trials.csv`, `events.csv`, `gameplay_sessions.csv`, `gameplay_events.csv`, `reports/<session_id>.json`, `reports/<session_id>.png`, `README.txt` (disclaimer). `analysis/tools/decrypt_export.py` decrypts it. Audit `export_encrypted`.
- **Plaintext export [v2.7 exact]:** admin only.
  1. Warning screen: "This file will NOT be encrypted. Anyone who gets the file can read these assessment records. You are responsible for storing it safely and deleting it when no longer needed."
  2. The admin must pick a destination folder (no default). The app refuses temp folders, the app's own data folder and cloud-synced folders it can detect (OneDrive, Google Drive, Dropbox paths). **[v2.8]** Detection cannot recognize every synced or automatically backed-up location, so the warning and the typed confirmation are **always** shown, even when the folder passes these checks. The warning says so: "This folder may still be synced or backed up by other software."
  3. The admin types `EXPORT PLAINTEXT`.
  4. The ZIP is written directly to that folder. The app never opens it automatically and never keeps a copy.
  5. Audit `export_plaintext` with outcome and counts only (number of patients, sessions) — no patient codes, contents or path.
  6. `/docs/export_howto.md` states the admin's responsibility for protecting and deleting the file.
- Every export includes the §20 disclaimer. File names never contain patient codes.
- **[v2.13]** Every exported `reports/<session_id>.json` already carries that session's own `screening` block (§16.2), unchanged. When an export includes both sessions of a visit (same patient, both eyes, within `screening.<platform>.visit_window_hours`), the export also includes the **visit-level** result, computed by calling the exact same shared function the dashboard uses (§18.5) — never re-derived, never re-worded. Any future printed-report feature does the same.

**Backup / restore**
- A backup folder `cognivision_backup_<timestamp>/` contains: the database copied with a SQLCipher-supported method (online backup or `sqlcipher_export` into a new database with the same MK), and the **portable keystore** = the inner keystore **without** the DPAPI layer.
- Why without DPAPI: DPAPI ties the file to one Windows account on one machine, so a DPAPI-protected backup could never be restored after a laptop failure. The portable keystore is still protected: every copy of the MK inside it is wrapped with a password or the recovery key (PBKDF2, §17.3). Documented in `/docs/security.md`.
- Verify after writing: the backup database opens with the MK and fails without it. Audit `backup_create`.
- **Restore (admin only):** typed confirmation; the current data folder is first moved to `<data_dir>/pre_restore_<timestamp>/`; the portable keystore is unlocked with an admin password or the recovery key; the keystore is then re-protected with DPAPI for the **current** Windows account. This works on the same account, another account, or a new machine. Audit `backup_restore`.
- **[v2.8] Restore protocol with a marker that is never moved:**
  - The marker is `<app_root>/restore_state.json` — **outside** `<data_dir>`, so it is never moved with the data. It records the restore `operation_id`, the backup folder, the pre-restore folder name and the last completed step. It is written atomically (new file, flush, replace) after every step.
  - Steps: (1) verify the backup opens with the unlocked MK; (2) write the marker, step = `started`; (3) rename `<data_dir>` to `<app_root>/pre_restore_<timestamp>/`, step = `moved_aside`; (4) copy the backup into a new `<data_dir>`, step = `copied`; (5) re-protect the keystore with DPAPI for the current account, step = `rekeyed`; (6) open the database and run `PRAGMA cipher_integrity_check` and `PRAGMA integrity_check`, step = `verified`; (7) delete the marker.
  - **On startup, if the marker exists**, the app finishes or undoes the restore before anything else:
    - step `started` → nothing was moved; delete the marker.
    - step `moved_aside`, `copied` or `rekeyed` → delete the partial new `<data_dir>` (if any), rename the pre-restore folder back to `<data_dir>`, delete the marker, and tell the admin the restore was rolled back.
    - step `verified` → the restore succeeded; delete the marker.
  - If a rollback rename fails, the app does not start normally; it shows the exact folder names and points to the manual steps in `/docs/backup_restore_howto.md`.
  - **Test:** force-quit the app after each step (1–7) and restart; each case ends in either the fully restored state or the original state, never a mix.
- **Backup reminder:** the clinician Home screen shows "Last backup: N days ago", highlighted when older than `retention.backup_reminder_days`.

**Deletion (admin only)**
- Patient-history deletion is one transaction: Patient + Sessions + Trials + SessionEvents + GameplaySessions + GameplayEvents + PlayerProgress + SessionReports (cascade). No orphans.
- Session deletion removes its Trials, SessionEvents, GameplaySession, GameplayEvents and SessionReport in one transaction. Unlocks already earned stay in PlayerProgress (`unlocked_by_gameplay_session_id` set to null).
- **[v2.7] What deletion guarantees:**
  - **Guaranteed:** the data is logically deleted. The app can no longer show, analyse or export it, and it is excluded from every new backup.
  - **Best effort:** `secure_delete = ON` overwrites freed database pages, and after every deletion the app runs `PRAGMA wal_checkpoint(TRUNCATE)` so the write-ahead log is folded in and emptied.
  - **Not guaranteed:** old copies can remain in existing backups (until those backup folders are deleted), in Windows file history or restore points, and in SSD storage blocks that the drive has not yet reused. All such leftovers come from the database file and are therefore **encrypted** with the master key; they are not readable without it. The app does not promise forensic-grade erasure.
  - `/docs/deletion_howto.md` explains all of this and how to delete old backup folders.
- Audit rows are kept (pseudonymous code and action only).

**Retention:** Settings lists patients with no session in `retention.review_after_days` for review. Nothing is deleted automatically.

### 17.8 Config integrity [v2.6 exact]
Config files are plain JSON so they are easy to review, but they change what is measured, so they must not change silently.

- **Protected files:** `assessment_laptop.json`, `galaxy_catalog.json`, the display profile, `design_tokens.json`, `forbidden_phrases.json`, `strings/en.json`, `app_settings.json`.
- **[v2.7] One authoritative folder:** the app reads these files only from `<data_dir>/config/` (and `<data_dir>/strings/`, `<data_dir>/profiles/`). On first run, the shipped defaults from `StreamingAssets` are copied there and approved. Files in `StreamingAssets` are never read after setup.
- **[v2.7] Read once, check once, use the same bytes:** each file is read from disk once into memory; the hash is computed on those bytes, and those same bytes are parsed and used. The app never re-reads a file between checking and using it. A running session keeps using its in-memory approved copy until it ends; a file changed during a session only takes effect (after admin approval) for the next session.
- **What is hashed:** the exact bytes of the file as stored on disk (UTF-8), with no normalization. Any byte change, including whitespace, counts as a change.
- **Trusted record:** table `ApprovedConfig` in the encrypted database: `file_name`, `version_no`, `sha256`, full `content`, `approved_by`, `approved_at`. Every approved version is kept.
- **Check:** at app start and at every System Check, each protected file is hashed and compared with its latest approved `sha256`. A mismatch blocks sessions: "A settings file changed outside the app. An admin must review it.", audit `config_tamper_detected`.
- **Approval (admin only):** the app shows a diff between the latest approved version and the new file, computed by parsing both as JSON and listing every changed path (sorted) as `old → new`. The new file must also pass its JSON Schema. Approving stores a new `ApprovedConfig` row; audit `config_change`.
- **[v2.7] Formatting-only changes:** if the hash changed but the parsed diff is empty, the approval screen says "Formatting-only change. No setting values changed." and shows the old and new SHA-256. It still needs approval.
- **[v2.7] Record self-check:** whenever an `ApprovedConfig` row is read, its stored `content` is hashed and must equal its stored `sha256`; a mismatch is treated as a damaged record and blocks sessions until an admin re-approves the current file.
- **Why this is trustworthy:** the approved hashes live inside the encrypted database, which can only be changed by the app after a successful login. Someone who edits a file cannot also update its trusted hash. This is a change detector against a protected record, not a digital signature; an admin can still approve any valid file, and that approval is audited.
- First run: the shipped files are approved during setup by the new admin.
- Each session's `config_snapshot` stores the `sha256` and `version_no` of every protected file used.

---

## 18. One Eye Per Session, Confirmation Retest and Screening Result [v2.12, §18.5 added v2.13]

### 18.1 One eye at a time
- Every assessment and training session tests exactly **one eye**: `Session.eye = left | right`, chosen by the clinician before System Check (§12).
- On System Check the clinician confirms, with a required checkbox, that the other eye is covered with an eye patch. Start is blocked until this is ticked, the same way consent and the response-key check block it (§12).
- A full assessment visit is one session per eye (two separate `Session` rows, same patient, same `started_by` visit in practice but no schema link beyond `patient_id` — they are two ordinary sessions).
- The Results Dashboard shows each eye separately: direction bars, detection map and confirmation results are never combined across eyes, and the dashboard's session list/filters let the clinician see left-eye and right-eye sessions distinctly (§13.4).
- Session Comparison (§13.4, optional), the confirmation logic (§18.2–§18.4) and training region weighting (§19.2) only ever use sessions of the same patient **and** the same eye. A comparison or weighting calculation that would otherwise pick the most recent session of the right eye for a left-eye session simply skips it, exactly as it already skips sessions of a different `scene_limits`/`target_appearance` (§16.1).
- `eye` is on every assessment and training session row, in `config_snapshot` (§3.3), in the report JSON (§16.2) and in every export (§17.7); `config/schema_enums.json` carries the `session_eye` enum.

### 18.2 Confirmation retest (assessment sessions only)
After all main-phase trials (`phase = main`) are logged, before the session is treated as complete:
1. **Flagging.** A region is **flagged** if it has at least `confirmation.trigger_min_not_detected` (default 2) not-detected valid main-phase trials (missed + late, same definition as §9's `not_detected(r)`).
2. **Extra trials.** For each flagged region, add `confirmation.trials_per_region` (default 4) trials in that region with `phase = confirmation`. Also add `confirmation.control_trials` (default 4, total, not per region) trials with `phase = control`, drawn from unflagged regions, so the patient cannot predict from the trial count alone whether a region is being retested. **[v2.12] Edge case: if every region is flagged, there is no unflagged region left to draw a control trial from — add zero control trials in that case** (not a reduced number, not a substitution from a flagged region). The confirmation phase then consists of confirmation trials only; this is reported the same way (§18.4), simply with `control_trials_shown = 0`.
3. **Cap.** The total of confirmation + control trials added is capped at `confirmation.max_extra_trials` (default 24). If flagging more regions than the cap allows, flagged regions are prioritized by **most not-detected main-phase trials first**; ties are broken by canonical region order (UL, U, UR, R, BR, B, BL, L). Control trials are dropped first if the cap is tight, then lowest-priority flagged regions' confirmation trials, always keeping whole regions together (never adding only some of a flagged region's 4 confirmation trials).
4. **Same rules, continued stream.** Confirmation and control trials use the same stimulus ranges and timing as the main phase (same config, same `size_range_deg`/`brightness_range`/`exposure_ms_range`/windows). They draw from **PRNG stream 1, continuing immediately after the main-phase sequence** (§6.1) — the main-phase trials' own parameters are never redrawn or changed by what follows. Confirmation and control trials are shuffled together as one set (not confirmation-then-control) using the same run-repair rule (`max_consecutive_same_region`, §6.3) applied across this whole extra set.
5. **Transition.** A short neutral patient-facing message is shown between the main phase and the confirmation phase (§13.2), but only when at least one extra trial was added; if no region was flagged, the session proceeds straight to Mission Complete exactly as before.
6. **Planned count.** `Session.planned_trial_count` is finalized once (main-phase count, or main-phase count plus the confirmation/control trials actually added after flagging) and is fixed from that point on — an interrupted confirmation trial is not repeated, the same rule as the main phase (§16.4).

### 18.3 Confirmation outcome
For each **flagged** region:
- **CONFIRMED** if at least `confirmation.confirm_min_not_detected` (default 3) of its valid confirmation-phase trials are not detected.
- **NOT CONFIRMED** otherwise, provided at least `confirmation.confirm_min_not_detected` valid confirmation trials exist for that region.
- **INCONCLUSIVE** if fewer valid confirmation trials remain for that region than `confirmation.confirm_min_not_detected` (e.g. several were invalidated by a focus loss).

Unflagged regions are **NOT TESTED** (no confirmation trials were ever generated for them; control trials do not change this — control trials exist only to avoid revealing which regions are flagged, and are never used to confirm or rule out a region).

**The app never says glaucoma is present, absent, worse or better**, in any of these states, on any screen, report or export (§20).

### 18.4 Reporting
- Main-phase statistics (§9: rates, reaction times, detection map, bands, `missed_pattern`, Session Comparison) use **main-phase trials only**, unchanged in shape from pre-v2.12 sessions, so sessions stay comparable over time.
- Confirmation results are a **separate report block**, one entry per region: `region`, `flagged` (bool), `confirmation_trials` (count), `detected`, `not_detected`, `status` (`CONFIRMED` / `NOT_CONFIRMED` / `INCONCLUSIVE` / `NOT_TESTED`). Control-phase trials are reported only as counts (how many were shown, detected) under the confirmation block's summary, never attributed to a specific region's confirmation status.
- The Results Dashboard (§13.4) outlines CONFIRMED regions on the detection map and lists them in plain descriptive words, e.g. "Reduced detection confirmed in Bottom-left (main: 4 of 6 not detected; confirmation: 4 of 4 not detected)." NOT CONFIRMED and INCONCLUSIVE regions are listed only in the confirmation detail table, not called out on the map.
- Session quality (§10) is computed over the whole session (all phases). Mission completion (§2.5) requires every planned trial across main, confirmation and control phases to have been presented.

### 18.5 Screening result [v2.13]

**Purpose.** This is the app's one clinical-facing conclusion: whether the patient should be referred for further testing. It is computed from assessment sessions only (never from training sessions, §19.3) and is never a diagnosis or a probability (§1, §20).

**Per-eye result**, computed from one eye's main-phase statistics (§9) and confirmation results (§18.3):

1. **REPEAT_TEST, checked first (takes priority over everything below), if ANY of:**
   - the session's overall quality (§10) is `invalid`;
   - any flagged region's confirmation status (§18.3) is `INCONCLUSIVE`;
   - either hemifield (defined below) has fewer than `screening.<platform>.min_trials_per_half` (default 12) valid main-phase trials, so rule 2(b) cannot be evaluated.
2. **Otherwise, FURTHER_TESTS_RECOMMENDED if ANY of:**
   - (a) at least one region's confirmation status is `CONFIRMED`;
   - (b) **hemifield difference:** `|upper_rate − lower_rate| ≥ screening.<platform>.hemifield_diff_min` (default 0.25), where `upper_rate` is the main-phase detection rate pooling regions UL, U, UR and `lower_rate` pools BL, B, BR (L and R sit on the horizontal meridian and are excluded from this specific comparison — they still appear everywhere else, §9/§18.4);
   - (c) overall main-phase detection rate `< screening.<platform>.overall_rate_min` (default 0.70).
3. **Otherwise, NO_FURTHER_TESTS_INDICATED.**

**Between-eye check**, only when both eyes of the same patient have an assessment session started within `screening.<platform>.visit_window_hours` (default 24) of each other: if `|left_overall_rate − right_overall_rate| ≥ screening.<platform>.between_eye_diff_min` (default 0.20), this check **recommends further tests** for the visit (independent of what either eye's own per-eye result was).

**Visit result** (shown once both eyes of a visit are available; otherwise the visit result is just that one eye's own result):
1. **FURTHER_TESTS_RECOMMENDED** if either eye's per-eye result is `FURTHER_TESTS_RECOMMENDED`, or the between-eye check triggers.
2. **Otherwise, REPEAT_TEST** if either eye's per-eye result is `REPEAT_TEST`.
3. **Otherwise, NO_FURTHER_TESTS_INDICATED.**

**Reasons.** Every non-`NO_FURTHER_TESTS_INDICATED` result carries the specific rule(s) that triggered it, in plain descriptive language, e.g. "Confirmed reduced detection in Bottom-left", "Lower half weaker than upper half by 32%", "Overall detection rate below screening threshold (62%)", "Right eye and left eye detection rates differ by 28%", "Assessment quality was INVALID", "Not enough valid trials in the upper half to evaluate the hemifield check". These are computed, not freely worded — each maps to exactly one of the rules above (§23 golden fixtures cover every reason string).

**Where the thresholds live.** All of `screening.<platform>.*` (`hemifield_diff_min`, `min_trials_per_half`, `overall_rate_min`, `between_eye_diff_min`, `visit_window_hours`) live in the assessment config, nested per platform (e.g. `screening.laptop_display.*`) so a future `screening.vr_headset.*` block can carry different values (§22, Appendix C.2) without restructuring. They are protected config, approved like every other config value (§17.8), and stored in `config_snapshot`. **Every screening result shown anywhere states: "Screening thresholds are provisional and not clinically validated."** (§20). Record in `DECISIONS.md` that these defaults need review by the project's faculty guides or an eye doctor before any real screening use — they are first-pass engineering values, not derived from any clinical study.

**What this is not.** A screening result is not computed or adjusted by any model; it is pure threshold logic over already-computed, already-stored statistics, run identically in Python and C# against a shared golden fixture (§16.1, §23.1). It never reads `Patient.follow_up_outcome` (§4, §21) — that field exists only for future offline model training, never as an input to this logic.

**Where each part is computed and stored.** The **per-eye** result is computed by `analyze.py` at the same time as the rest of that session's report (§16.1) and stored inside that session's `SessionReport.report_json` under a `screening` block (§16.2) — it is authoritative and never recomputed elsewhere. The **between-eye check and visit-level combination** are a small, pure, stateless function of two already-computed per-eye results and overall rates (no DB access of their own); they are **not stored** anywhere (there is no new "Visit" table) and are instead computed **on demand**, from two already-stored per-eye reports, by **every** place that shows a visit result. This function has both a Python and a C# implementation, tested against one shared golden fixture (§23.1). Computing the visit result on demand (not at either session's analysis time) means it is always current even if a session is later reassigned, discarded or deleted, and it never requires re-analyzing the first eye's session once the second eye's session completes.

**[v2.13] One function, every surface.** The Results Dashboard (§13.4), encrypted/plaintext exports and any printed report (§17.7) **all call this same function** to get the visit result — never a separate copy, never re-derived from raw numbers by export or print code, and never reworded. This guarantees the dashboard, an export taken five minutes later, and a printed report all show the identical visit result and identical reasons for the same two sessions, unless one of the underlying sessions' own stored `screening` block changed (which it never does after generation, §16.1). A test (§23.5) builds one fixture pair of sessions, calls this function once through the dashboard code path and once through the export code path, and asserts byte-for-byte identical `result`, `reasons` and wording in both.

## 19. Rehabilitation Training Sessions [v2.12, restores and adapts the v2.2 Training Mode]

### 19.1 Scope and framing
- `Session.mode = training` is chosen by the clinician before System Check, instead of `assessment`. A session is never both.
- Training sessions use the same gameplay, scene, galaxies and rocket skins as assessment sessions; the difference is entirely in **which trial parameters are drawn and from which region**, and in what the session feeds back into.
- **Wording:** "training session" and "rehabilitation exercises" are allowed, user-facing terms. **Forbidden in all user-visible text:** any claim that training restores, repairs, improves or protects vision, or slows glaucoma (§20 forbidden phrases). Clinician screens that start or show a training session display: "Rehabilitation exercises. Effect on vision has not been established."

### 19.2 Region weighting and per-region levels
- **Weighting source:** the most recent **eligible** assessment session for the same patient, same eye, same platform, with `quality_flag ≠ invalid`. If none exists, all regions are weighted equally (same as assessment).
- **Weight formula:** `weight(r) = 1 − main_phase_detection_rate(r)` from that assessment (null-rate regions, i.e. no valid main-phase trials, use the equal-weight fallback for that region only). A region whose confirmation status is **CONFIRMED** (§18.3) has its weight multiplied by `training.confirmed_region_multiplier` (default 1.5). Every weight is then floored at `training.min_region_weight_fraction` (default 0.05) of the maximum weight, so no region is ever fully excluded from training.
- **Per-region, per-eye difficulty levels** (1–3, `TrainingRegionLevel`, §4): level determines which `training.levels[]` entry's size/brightness/exposure ranges a training trial in that region draws from (level 1 = easiest/largest/brightest/longest, level 3 = hardest). A region with no stored level starts at level 1.
- **Level changes**, evaluated after each training trial in that region: two **consecutive** valid detections → level up (capped at 3); one valid miss or late → level down (floored at 1), resetting the consecutive-detection counter; an invalid trial changes nothing (same rule as §8's exclusion of invalid trials from any statistic).
- **Levels are saved only if the session's overall quality (§10) is not invalid** — an invalid training session's level changes are discarded, matching the same principle as §16.4 ("never invented"/never trusted when the session itself was unreliable).
- Training trial generation never reads an assessment session's config beyond the weighting input above; it never changes the main assessment config, and assessment sessions never read `TrainingRegionLevel` or weighting (§4.1 separation rule).

### 19.3 Reporting, exclusion and mission completion
- Training sessions are **excluded from every assessment statistic, Session Comparison and confirmation calculation** (§9, §18). A training session never runs the main-phase report pipeline (§16) at all; it has its own, separate report.
- **Training report:** trials per region, detections per region, and the level changes that occurred (region, old level, new level, reason). No bands, no "higher/mixed/lower detection" language, no detection map — those are assessment-only presentations tied to the §14.4 band function, which training never uses.
- Training sessions can complete missions and unlock galaxies/rocket skins exactly like assessment sessions (§2.5 rule 2: presenting every planned trial), since progression is already defined to depend only on trial presentation, never on detection performance or on `Session.mode`.
- Quality rules (§10) apply to training sessions exactly as to assessment sessions (same inputs, same thresholds); a training session can be INVALID, WARNING or OK the same way.

## 20. Validation and Language Rules
- **[v2.12] Developer-doc language vs. user-visible language.** This SPEC's own opening paragraph, `DECISIONS.md`, code comments and other developer-facing docs may describe CogniVision informally as "a visual field test made engaging as a space game" — that is accurate shorthand for the people building and configuring it. **None of this app's own user-visible text — screens, reports, exports, the export `README.txt` — may ever call the assessment "a visual field test" or "visual-field testing".** The rule below is about that user-visible text only; the language test (§23.3) enforces it by scanning exactly those surfaces, never SPEC.md or source comments.
- Use one phrase everywhere for the assessment itself, in user-visible text: **"visual-response assessment prototype."** Never "clinical-style visual-field assessment" or "visual field test" for the assessment. **[v2.12]** "Training session" and "rehabilitation exercises" are allowed, but only to name the separate training-mode feature (§19) — never as another name for the assessment phase, and never implying the assessment itself trains or treats anything.
- Not a clinically validated visual-field instrument; not validated against standard automated perimetry. The app never states a diagnosis; the clinician interprets the results (§1).
- Never claim or imply diagnostic accuracy, treatment, restoration of vision, or slowing of disease progression. Never state that a region "needs treatment" or "needs training". **[v2.12]** Specifically forbidden, in any user-visible text (screens, reports, exports): any claim that training/rehabilitation exercises restore, repair, improve or protect vision, or slow glaucoma or any disease progression. The only permitted framing is the fixed clinician-facing sentence: "Rehabilitation exercises. Effect on vision has not been established." (§19.1).
- Descriptive band language only (higher / mixed / lower detection); descriptive confirmation status language only (CONFIRMED / NOT CONFIRMED / INCONCLUSIVE / NOT TESTED, §18.3). **[v2.12]** The app never says glaucoma is present, absent, worse or better, in any band, confirmation status, report or export.
- Exports and printed reports carry: "For research/screening-support use only; not a substitute for clinical visual-field testing."
- **[v2.4]** Never mention glaucoma or any condition in patient screens, mission text, galaxy/rocket names or the Mission Summary. Clinician-facing text may mention glaucoma only in the About/disclaimer text stating that the prototype does not diagnose it, in the clinician-facing training disclaimer above, and **[v2.13]** inside the exact fixed screening-result sentences below (§18.5) — never in any other clinician-facing sentence.
- **[v2.4]** Neither mission completion nor a low regional detection rate (nor, **[v2.12]**, a confirmation status, nor **[v2.13]** a screening result) may be presented as a diagnosis, a sign of disease, or a reason for treatment.
- **[v2.13] Fixed screening-result wording** (clinician screens, reports and exports only — §18.5; never shown on a patient screen). These three sentences are the **only** place the word "glaucoma" may appear outside the About/disclaimer and training-disclaimer text, and they may never be edited, abbreviated, or have their meaning changed by a translation, template substitution, or paraphrase:
  - `FURTHER_TESTS_RECOMMENDED`: "Further eye tests recommended. This screening found reduced detection that should be checked by an eye doctor. Only an eye doctor can diagnose glaucoma."
  - `NO_FURTHER_TESTS_INDICATED`: "This screening did not find a reason for further tests. It cannot rule out glaucoma. Continue regular eye check-ups."
  - `REPEAT_TEST`: "The result is not reliable enough. Please repeat the test."
  - On a `platform = laptop_display` session only, shown underneath any of the three above (never on a future VR session): "The laptop version tests only the central visual field (about 7 degrees). Early glaucoma can start further out and may be missed."
  - Every screening result also shows: "Screening thresholds are provisional and not clinically validated." (§18.5).
- **[v2.13] Still forbidden, even though "glaucoma" now appears in the fixed sentences above:** "glaucoma detected", "you have glaucoma", "no glaucoma", "glaucoma confirmed" (reserved for the clinician-only `follow_up_outcome` field, §4/§21, never user-visible text), any stated or implied probability or percentage chance of having glaucoma, and any treatment claim. `config/forbidden_phrases.json` and the language test (§23.3) are updated to allow exactly the four sentences above (matched verbatim, not just containing "glaucoma") while still failing on every other glaucoma-adjacent phrase in this list.
- Formal clinical validation (comparison against an accepted reference assessment) is a separate future workstream — the further tests a `FURTHER_TESTS_RECOMMENDED` result points to are part of that workstream, performed by the eye doctor, not by this app.

## 21. Out of Scope for this version [v2.13 revised]
**Not built:**
- Clinical diagnosis of any kind: the app never states a diagnosis (§1); that remains the eye doctor's job, informed by the further tests a `FURTHER_TESTS_RECOMMENDED` screening result points to (§18.5).
- Automatic adjustment of **assessment**-phase difficulty based on performance, galaxy or progress; adaptive staircases; region weighting inside the assessment phase; any unvalidated assessment algorithm. **[v2.12]** This restriction applies only to the assessment phase (`Trial.phase`/`Session.mode = assessment`). Region weighting and per-region difficulty levels are explicitly permitted, and built, inside rehabilitation **training** sessions (§19) — a separate mode that never feeds back into, or substitutes for, the assessment.
- Player steering, shooting, combat or obstacle avoidance.
- **[v2.5, VR plan updated v2.13]** **Any hardware:** Bluetooth or USB response buttons, **VR headsets and OpenXR (planned in Appendix C.2 and §22 as the intended final product — not built until the project is told which headset model has arrived)**, head tracking, eye tracking, blink-rate measurement, AI-based monitoring beyond the descriptive statistics in §9/§16/§18/§19.
- VR hand controllers, hand tracking, free locomotion.
- Free exploration sessions without an assessment or training session.
- Multiplayer, online accounts, cloud sync, network features of any kind, multi-device sync.
- Automated clinical interpretation; AI auto-diagnosis. **[v2.13] A glaucoma-likelihood model** (any model that outputs a probability, risk score or likelihood of glaucoma from assessment data) **is explicitly future work, not built now.** `Patient.follow_up_outcome` (§4, §17.1) exists only to let such a model be trained and validated later on clinically labelled data, with research consent; the running app in this version never computes, shows, or is influenced by any such model or score. If built, it must be shown only alongside its own measured accuracy (sensitivity/specificity against a clinical reference), never as a bare number, and remains clinician-facing only, never a replacement for the eye doctor's diagnosis.
- Scores, points, stars, leaderboards or rewards derived from detection performance; large persistent HUD.
- Rocket upgrades that change gameplay (speed, abilities, etc.).
- Cross-hardware comparisons between desktop and VR results; cross-hardware visual-angle generalization.
- Claims of diagnosing glaucoma, restoring vision or slowing disease progression, or any probability/percentage chance of glaucoma (§20); storing personal identifiers, ages or dates of birth.

**Permitted:** laptop full-screen play with the Space bar, multiple galaxies, mission progression, local unlocks, cosmetic rocket skins, procedural scenery variation, mission events outside active trials, galaxy selection, mission briefing and completion screens, one-eye-at-a-time assessment sessions with a same-session confirmation retest of flagged regions (§18), a computed screening result per eye and per visit (§18.5), rehabilitation training sessions with region weighting and per-region difficulty levels (§19), and clinician-entered follow-up-outcome recording for future model training (§4, §17.1), gated on separate research consent.

---

## 22. Build Order [v2.13]

Rules for every step:
- Finish with: compiles with zero warnings in new files; the step's tests pass; the full existing test suite still passes; `tools/check_hardcoding.py` passes; generated files have no drift; manual test instructions in the step report; `DECISIONS.md` updated.
- **[v2.7] Every step report lists:** exact Unity version, Python version, SQLCipher version (from `PRAGMA cipher_version`), `sqlcipher3` and other key package versions, OS version, the exact test commands run, and their pass/fail counts.
- **Compiling is not done.** A step is done only when its exit criteria pass.
- Prove the risky parts first (dependencies, timing, encryption, one end-to-end slice) before building the full game.
- **[v2.12]** Steps 0–8 are already built (pre-v2.12) and are not reopened by this spec change except where a later step explicitly says so. Step numbers 9 onward are **renumbered** from the pre-v2.12 build order to make room for Step 10 (per-eye/adult/confirmation) and Step 14 (rehabilitation training); the mapping is: old 9→9 (unchanged), old 10→11, old 11→12, old 12→13, old 13→15, old 14→16, old 15→17, old 16→18, old 17→19, old 18→20.
- **[v2.13]** No step is renumbered again. Screening (§18.5) is split across two already-existing steps: the **rule computation** (per-eye result, golden-fixture tested) goes into **Step 10**, alongside the confirmation logic it depends on; the **dashboard screening-result card** and the between-eye/visit combination function go into **Step 13**, alongside the rest of the Results Dashboard. A new, not-yet-numbered **VR headset step** is planned (not built) for whenever the project is told a headset has arrived — see the row below and Appendix C.2.

| Step | Build | Exit criteria |
|---|---|---|
| 0 | **Foundation:** Unity 6.3 LTS project (exact patch pinned and recorded) (URP, Linear color space), Input System, TextMeshPro, folder + asmdef layout (Assessment cannot reference Adventure), test assemblies, `.gitignore`, `CLAUDE.md`, `DECISIONS.md`, docs skeleton, Python venv + `requirements.txt`, `config/schemas/`, `schema_enums.json`, `strings/en.json`, `design_tokens.json`, `tools/generate.py`, `tools/check_hardcoding.py` | Empty test suites run in Unity and pytest; asmdef separation test passes; generator drift test passes; hardcoding check passes |
| 1 | **Dependency spike (go / no-go):** (a) SQLCipher in Unity on Windows x64: create an encrypted DB; `PRAGMA cipher_version` returns a value (proves SQLCipher, not plain SQLite, is loaded — a plain SQLite build silently ignores `PRAGMA key`); open with the right key works; wrong key fails; no key fails; plain `sqlite3` cannot read it. (b) Python `sqlcipher3` reads the Unity-created DB with the key given on stdin, fails without it. (c) CV-AE1 test vectors (§17.3), **generated independently with OpenSSL**, pass in C# and Python, including every negative vector. (d) Input System event time base vs `Time.realtimeSinceStartupAsDouble` measured (§7.1). | All four pass in the **actual** Unity Windows x64 build and the **actual** Python package together (one runtime alone is not enough) and are kept as permanent tests. If any fails: **stop**, report, propose an alternative; never substitute another encryption library or fall back to plain SQLite without a spec change |
| 2 | **Config + display + geometry:** load and schema-validate the config, display profile and design tokens; `VisualAngle` geometry (§5.1); FOV, cockpit-window and destination checks (§11.3–11.6) | Geometry unit tests; the five §11.4 test profiles give the expected results and messages |
| 3 | **Assessment core (pure C#):** PCG32 with four streams, scene-seed derivation (§3.4), region allocation, run repair, fixed draw order, stimulus sequence. Uses a JSON test fixture in `Tests/Fixtures/`, never values in code | Determinism, stream-independence and scheduler tests |
| 4 | **Trial state machine:** `IClock`, `IResponseInput`, `KeyboardResponseInput`, `IClinicianControls`, `IHeadTracker` + `NoHeadTracker`, phase-scoped debounce, key-repeat and held-key rules, classification, pause / focus / display-change invalidation (§7–§8) | Every §23.2 timing and classification test passes with FakeClock and fake input events |
| 5 | **Security core:** CV-AE1, PBKDF2, DPAPI P/Invoke, keystore, first-run setup, login, lockout, recovery key, idle lock, `Authorization` service with the §17.5 matrix (minimal UI) | §23.3 security tests for keys, login, lockout and authorization |
| 6 | **Encrypted persistence:** schema + migrations + generated CHECK constraints, repositories, idempotent writer queue, crash recovery, emergency files and import (§16.4), audit log, config integrity + approval (§17.8), patient workflow + consent | Constraint, idempotency, crash-recovery and config-tamper tests |
| 7 | **Scene proof:** base scene, `FixationTarget`, full-screen camera from the display profile, one target rendered per §5.1; post-processing disabled on the gameplay camera | Rendering placement test (±1 px), target luminance consistency test, camera FOV test |
| 8 | **End-to-end vertical slice:** one patient → consent → System Check → full 50-trial session with plain background (no galaxy art yet) → encrypted storage → Python analysis with stdin key → minimal results screen | Happy-path end-to-end test passes; C#/Python golden-fixture parity passes; **[v2.7] failure paths:** wrong DB key passed to Python → exit code 3, report `failed`; Python killed mid-analysis → `failed` + Retry works; malformed or extra stdout output → rejected, `failed`; in every failure case, trials, session status, quality and mission completion are unchanged |
| 9 | **Lunar Frontier environment:** shared cockpit interior with clear window, forward-motion starfield, Moon, fixed target set, Scout skin, catalog with one galaxy; luminance reference | §11.5, §11.6 (incl. raycast), §11.8 pass |
| **10 [v2.12, screening added v2.13]** | **Per-eye sessions, adult wording/consent, confirmation retest, and the screening-result rule.** Must touch: **schema** — migration adding `Session.eye`, `Session.mode` enum widened to include `training` (column added now; the training code path itself is built in Step 14), `Trial.phase`, renaming `Patient.guardian_consent_recorded` → `Patient.patient_consent_recorded`, **[v2.13]** `Patient.research_consent_recorded`/`research_consent_recorded_at`/`follow_up_outcome`/`outcome_recorded_at`/`outcome_recorded_by`; **`schema_enums.json`** — add `session_eye`, `trial_phase`, **[v2.13]** `follow_up_outcome`, `screening_result` (`FURTHER_TESTS_RECOMMENDED`/`NO_FURTHER_TESTS_INDICATED`/`REPEAT_TEST`); rename `gameplay_session_chosen_by` value `child` → `patient`; **scheduler** (`StimulusSequenceGenerator`/region allocator, Step 3's code) — extend to generate confirmation + control trials continuing PRNG stream 1 after the main-phase sequence, per §18.2, capped and prioritized as specified; **trial/session engine** (Step 4/6/8's code) — support a same-session confirmation phase after the main phase, the patient-facing transition message, and the finalized `planned_trial_count`; **report schema/analysis** (`analyze.py`/`ReportStatistics.cs`, Step 8's code) — main-phase-only statistics, new `confirmation_results` block and confirmation-status logic (§18.3), **[v2.13]** new `screening` block and the per-eye result rules (§18.5), reading `screening.<platform>.*` from config; **config/schema** — **[v2.13]** add the `screening.<platform>.*` block and its JSON Schema to `assessment_laptop.json`; **consent code** (`PatientRepository`/consent flow, Step 6's code) — rename the field, add the "patient is an adult" checkbox, remove any age/DOB field, **[v2.13]** add the separate research-consent checkbox and the gated `follow_up_outcome` entry action (clinician-only, confirmation dialog, audit `research_consent_record`/`outcome_record`); **System Check** (data-layer gate today, Step 6/8's code) — add the eye-patch confirmation gate alongside the existing consent gate; **strings** — no `child.*` keys exist yet in committed code (none were built before this step), so there is nothing to rename in string tables yet, but any new string key added in this step uses the `patient.*` prefix, establishing the convention for later UI steps; **[v2.13]** add the four fixed screening sentences (§20) as string-table entries now, even though the dashboard card that displays them is Step 13. Galaxy art, spatial menus and the real patient-facing screens stay out of this step (still Steps 11–12) | §23.2/§23.5 extended with: confirmation-trigger/cap/status tests (unit and golden-fixture); eye-separation tests (comparison and training weighting skip a different-eye session); consent-field-rename regression test; a PlayMode test proving a flagged region actually gets confirmation trials in a live session; **[v2.13]** every §18.5 rule and boundary tested against a shared C#/Python golden fixture (§23.1), including REPEAT_TEST priority and the research-consent gate on `follow_up_outcome` |
| 11 | **Scenery Director:** procedural scenery (rocky, cratered), streams 2–4, pooling, preload before Countdown, GameplayEvent logging | §23.2 scenery and procedural tests |
| 12 | **Patient-facing screens** for one galaxy (§13.2) incl. Mission Ended Early, eye/mode selection and eye-patch confirmation UI (§12, §18.1); sounds | Full patient flow end-to-end on the laptop, including a flagged-region confirmation phase and both session modes selectable |
| **13 [screening dashboard added v2.13]** | **Full analysis + dashboard:** complete `analyze.py`, Results Dashboard (incl. confirmation results and per-eye display, §18.4), Session Quality, Mission Summary card, backup reminder. **[v2.13]** Must also touch: the **screening-result card** (§13.4) reading each session's stored `screening` block; a new pure **between-eye/visit combination function**, implemented and golden-fixture-tested in both C# and Python, reading two sessions' already-stored reports (no new DB table) — called by the dashboard **and** by export (Step 15) through the same shared code, never a separate copy; the laptop-limitation sentence shown only when `platform = laptop_display` | Report invariants, parity, dashboard layout tests; **[v2.13]** screening card renders all three result types plus the no-fellow-eye case; between-eye combination function matches its golden fixture in both languages; laptop sentence appears only on laptop sessions |
| **14 [v2.12]** | **Rehabilitation training.** Must touch: **schema** — `TrainingRegionLevel` table (migration); **`schema_enums.json`** — no new enum needed (`Session.mode` already widened in Step 10); **trial scheduler** — a training-mode trial generator reading region weights (§19.2) and `TrainingRegionLevel`, parallel to (not replacing) the assessment scheduler; **report** — a new, separate Training Report path that never calls `analyze.py`'s assessment pipeline (§19.3); **`forbidden_phrases.json`/language test** (§23.3, Step 6+'s generated checker) — remove "training mode" from the forbidden list, add the forbidden vision-improvement/disease-slowing claim phrases; **strings** — the fixed training disclaimer string and training screen wording; **mission/unlock system** (Step 14-old/now-16's code, if already built, otherwise noted for that step) — confirm training sessions complete missions and unlock content the same as assessment sessions | §23.2/§23.4 extended with: weighting-formula tests (confirmed-region multiplier, floor), level-up/down tests, invalid-session-discards-levels test, training-excluded-from-assessment-statistics test, language test passing with the new forbidden phrases and without "training mode" in the forbidden list |
| 15 | **Data management:** encrypted and plaintext export, `decrypt_export.py`, backup, restore (incl. another Windows account), deletion, retention list, account management. **[v2.13]** Export calls Step 13's shared between-eye/visit combination function when a visit's both-eye sessions are included — never a separate implementation | §23.2 deletion and §23.3 export/backup/restore tests; **[v2.13]** dashboard-vs-export visit-result parity test (§23.5) |
| 16 | **Mission progression:** GameplaySession lifecycle, unlock rules, PlayerProgress, Galaxy Selection, Mission Briefing, intro/outro, unlock display, galaxy lock, reset progress | §23.4 tests |
| 17 | **Rocket skins** | §23.4 cosmetic tests; all skins pass §11.6 and §11.8 |
| 18 | **Additional galaxies** (Crystal Expanse, Ember Nebula, Horizon Reach), scenery categories, mission events | Every galaxy passes §11.5, §11.6, §11.8; §23.4 tests |
| 19 | *(optional)* Session Comparison | Comparison tests |
| 20 | **Polish and final verification:** tutorial, transitions, Region Demonstration (About only), reference-UI details, language test, §14.6 polish rules, privacy notice and terms screens, app icon, splash screen off, `/docs/luminance_report.md`, `/docs/asset_licenses.md` | Full regression + security suites pass; §22.1 release checklist fully ticked |

**[v2.13] Step "VR headset" (planned, not numbered, not built).** This is the intended final product (opening, Appendix C.2) but is deliberately left **unnumbered and unscheduled** here rather than inserted at a fixed position, because inserting it now would force renumbering every later step again, and its actual start date depends entirely on hardware the project does not have yet. When the project is told a specific headset model has arrived, this step is inserted at that point in the sequence (most likely right after Step 20, as a genuinely new platform layered on a finished laptop version, but the person resuming the build decides based on what else is in flight at the time) and built per Appendix C.2: OpenXR rig, the headset display profile (5–25° field, §11), real head tracking (`XRHeadTracker : IHeadTracker`), VR calibration, every §11 check re-run on the headset profile for every galaxy and skin, and `screening.vr_headset.*` thresholds (§18.5) — distinct from, and not assumed equal to, the laptop defaults, since the wider field of view changes what "overall rate" and "hemifield" even mean geometrically. **No VR code, package, or asmdef reference is added until then.**

### 22.1 Release checklist [v2.10]
Nothing is called "ready" or shown to anyone outside the team until every item is ticked in `/docs/release_checklist.md`, each with how it was verified:
- [ ] All automated test suites pass (Unity EditMode, PlayMode, pytest, hardcoding check, language test, security tests).
- [ ] Every button and menu item clicked through manually on every screen; none dead, none placeholder.
- [ ] Every action shows a success or a clear error message (test by forcing each failure).
- [ ] No horizontal scrolling or clipped text on clinician screens at 1366×768, 1920×1080 and 2560×1600, at Windows scaling 100%, 125% and 150%.
- [ ] Patient screens checked at the same resolutions in full-screen.
- [ ] No placeholder text, no emoji, no em dashes, no purple UI gradients, no pill buttons, no fake numbers (automated scans plus a manual pass).
- [ ] App icon present in the window, taskbar and installer; window titles correct.
- [ ] Unity splash screen disabled; no "Made with" badges anywhere.
- [ ] Privacy notice and terms of use screens present, reviewed by the supervisor or institution, versions and dates shown.
- [ ] About screen version, build date and computed copyright year correct.
- [ ] `/docs/asset_licenses.md` lists every asset; no AI-generated images.
- [ ] Textures compressed; build size and cold-start time recorded.
- [ ] Clean install on a second Windows laptop (or a fresh Windows account): first-run setup, one full session, backup, restore on that machine.
- [ ] Spec disclaimer text appears on every report and export.

---

## 23. Tests

### 23.1 Unit tests
PCG32 determinism and four-stream independence; region geometry; scheduler + run repair; FOV, destination body and cockpit checks; galaxy catalog validation; unlock rules; scene-seed derivation; trial classification; quality flag; band function; missed-pattern computation; report generation + invariants; SQLite constraints; keystore wrap/unwrap; lockout; export round-trip. **[v2.12]** Confirmation-trial generation (flagging, cap, prioritization, continued stream-1 draw); confirmation status assignment (CONFIRMED/NOT CONFIRMED/INCONCLUSIVE/NOT TESTED boundary cases at exactly `trigger_min_not_detected` and `confirm_min_not_detected`); training region-weight formula (confirmed-region multiplier, floor, no-prior-assessment fallback); training level transitions.

**Golden fixtures** in `/testdata/`: JSON session descriptions (trials + events + gameplay events + expected summary, quality, bands, missed pattern). **[v2.12]** Fixtures also cover a confirmation phase (main + confirmation + control trials, expected `confirmation_results`) and a training session (expected Training Report, excluded from every assessment fixture comparison). C# and Python tests both build a DB from each fixture and must produce identical results.

### 23.2 Acceptance tests

**Classification** (`exposure_only`, grace 200 ms, timeout 2000 ms; offsets from `stimulus_offset_timestamp`)
| Scenario | Expected |
|---|---|
| Press during exposure | detected, response_validity = valid |
| Press 100 ms after offset | detected |
| Press exactly 200 ms after offset | detected |
| Press 201 ms after offset | late, detected = false |
| No press | missed |
| Press at +2.1 s from onset | stray_press; completed trial unchanged |
| Press during inter-trial delay | stray_press |
| Press while a scenery asteroid is passing [v2.3] | stray_press (counted as during scenery); no trial or GameplayEvent changed |
| Two presses in one trial | first debounced press classifies |
| Late press then another press before timeout | stays late |
| Key-down within 150 ms of the previous one **in the same phase** | discarded (see §23.5 for the cross-phase case) |
| Invalid trial + valid-looking press | invalid, detected = false, excluded |
| `full_timeout_window` press at 1.9 s | detected |
| [v2.5] Any key other than Space during a trial | ignored; trial unaffected |
| [v2.5] Holding Space down through a trial | one press only (no auto-repeat responses) |
| [v2.5] Mouse click during gameplay | ignored; not a response |
| [v2.5] Window loses focus during an active trial | trial invalid (`focus_lost`); session paused; resumes with the next trial after the countdown |
| Press while paused | stray_press, no trial modified |

**Geometry:** U ⇒ angle ∈ [70°, 110°]; UL ⇒ [115°, 155°]; R ⇒ [340°, 360°) ∪ [0°, 20°]; every eccentricity within range; `x_pos`/`y_pos` match §5; target position and apparent size constant for the whole exposure while forward motion runs [v2.3].

**FOV / destination body / cockpit:** full vs half angle handled; oversize config rejected naming the axis and passing max eccentricity; fitting config accepted unchanged; `assessment_laptop.json` passes with the default display profile; the same config with a 25° eccentricity fails with an error naming the vertical axis; a smaller screen (13.3") or shorter distance (35 cm) fails with a clear message; a destination body larger than the central exclusion or brighter than the dimmest target is rejected; cockpit layout whose clear window or raycast blocks any target position is rejected; star streaks or scenery at or above the dimmest target brightness are rejected [v2.4].

**Scheduler:** 50 trials ⇒ each region 6 or 7; no run > 2.

**Scenery [v2.3]:**
- No scenery is visible at any time during an active trial window (PlayMode test over a full seeded session).
- Every scenery pass ends ≥ `clear_before_onset_ms` before the next onset.
- Same seed with scenery enabled vs disabled ⇒ identical Trial stimulus parameters.
- Each scenery pass writes exactly one GameplayEvent; report statistics are identical whether or not GameplayEvent rows exist (delete them in a test DB and re-run analysis).
- **[v2.4]** Same `scene_seed` + versions ⇒ identical scenery sequence (models, materials, scales, rotations, paths, timing).
- **[v2.4]** Changing `scene_seed` ⇒ identical Trial stimulus parameters.
- **[v2.4]** Every procedural value stays inside its configured size, brightness and motion limits over 10,000 seeded draws per galaxy.
- **[v2.4]** No instantiate/destroy/asset load during active trials (PlayMode test hooks allocation and load events); low frame rates are logged and never shift trial timing.
- **[v2.4]** No mission event is visible during an active trial; intro/outro events never overlap Calibration, Countdown or a trial.

**Feedback:** config with `feedback.duration_ms > inter_trial_interval_ms[0]` rejected; feedback never visible at a target onset.

**Report invariants:** both invariants hold for every golden fixture; `missed_pattern` matches hand-computed fixtures.

**Quality:** early exit ⇒ INVALID with zero invalid trials; invalid ratio > 10% ⇒ INVALID regardless of other counts; focus losses > 2 ⇒ WARNING; stray presses > 20 ⇒ WARNING; else OK; zero trials ⇒ INVALID; head movement always reported as "not measured".

**Deletion:** patient deletion removes Patient, Sessions, Trials, SessionEvents, GameplaySessions, GameplayEvents, PlayerProgress, SessionReports in one transaction or nothing; no orphans; `foreign_keys = ON` verified on every connection (Unity and Python). Session deletion keeps earned unlocks.

### 23.3 Security acceptance tests
- Opening `cognivision.db` with plain SQLite (no key) fails ("file is not a database").
- A byte-level search of every file in `<data_dir>` (DB, WAL, keystore, logs) for a known patient code and report text finds nothing in plaintext.
- `keystore.dat` cannot be decrypted by another Windows user (DPAPI) — manual test documented.
- Wrong password 5 times ⇒ locked 300 s; next lockout 600 s; failures appear in AuditEvent after next unlock.
- Correct password unlocks; recovery key unlocks and forces password reset.
- Setup refuses to run when a DB exists without a keystore.
- The analysis launcher's arguments and environment contain no key (unit test on `ProcessStartInfo`).
- Python creates no files (temp working dir stays empty).
- Idle lock triggers on clinician screens and never during a patient session.
- Encrypted export round-trips through `decrypt_export.py`; wrong export password fails the MAC.
- Plaintext export impossible for the clinician role.
- Backup opens with MK, fails without; restore keeps a `pre_restore_` copy.
- Every AuditEvent action produces exactly one audit row when performed.
- Player.log after a full session contains no patient code.
- **[v2.5]** A clinician account calling any admin-only action through the `Authorization` service (not just the UI) is refused and audit-logged.
- **[v2.5]** Editing a config file on disk blocks the next session until an admin approves it; the approval and the diff are audit-logged.
- **[v2.5]** `tools/check_hardcoding.py` passes on the whole codebase.
- **[v2.6] User-facing language test** (replaces the old whole-repo word scan, which flagged developer documentation that explains the rules). Scans only what a user can see: every value in `strings/en.json`, generated report JSON text fields, the export `README.txt` and the detection-map labels. It fails on any phrase in `config/forbidden_phrases.json` (e.g. "diagnos", "abnormal", "normal vision", "defective", "you have glaucoma", "needs treatment", "vision is improving", "visual field test", "disease", "severity"), matched case-insensitively. **[v2.12]** Also fails on any claim that training/rehabilitation exercises restore, repair, improve or protect vision, or slow glaucoma or disease progression (e.g. "improves your vision", "slows glaucoma", "protects your eyesight", "restores vision") — see the full list in `forbidden_phrases.json`. **[v2.12]** "training mode"/"training session"/"rehabilitation exercises" are removed from the forbidden list (§19.1, §20) since they now name a real, permitted feature. String keys under `disclaimer.*` and `about.*` may mention a phrase only inside the approved disclaimer sentences listed in the same file. Source code comments and developer docs are not scanned; code review covers them. **[v2.10]** The same scan also fails on: the em dash character (U+2014); any emoji (Unicode emoji ranges); placeholder text ("lorem ipsum", "TODO", "coming soon", "your text here", "sample text"); and hype words listed in `forbidden_phrases.json` (e.g. "revolutionary", "cutting-edge", "seamless", "unlock your", "next-gen", "empower"). A separate visual check (§22.1) covers purple UI gradients and pill-shaped buttons, and a design-token test asserts `button_radius_px` is at most 12 and no UI token defines a purple gradient.
- **[v2.6] Patient-screen test:** strings used by patient screens (keys under `patient.*`) additionally may not contain scores, percentages, region names or the word "test". **[v2.7]** This covers every patient-visible text: labels, buttons, tooltips, accessibility text, error and pause messages. **[v2.12]** Also fails on any childish address ("Space Explorer", exclamation-heavy phrasing flagged by a fixed list) and on any mention of age, "child" or "guardian".
- **[v2.7] Dynamic and exported text:** text may only be composed from templates in `strings/en.json` with named placeholders. The test renders every template with sample values (including the longest galaxy name and edge-case numbers) and scans the result. It also scans every text field written into exports, printed reports and the export `README.txt`.
- **[v2.4]** PlayerProgress and GameplaySession rows are inside the encrypted DB (byte search finds no galaxy unlocks linked to a readable patient code).
- **[v2.13]** Attempting to set `follow_up_outcome` on a patient with `research_consent_recorded = 0` is refused at the data layer (CHECK constraint) and through the `Authorization`/action path alike; recording research consent first, then the outcome, succeeds and produces exactly one `research_consent_record` and one `outcome_record` AuditEvent row.
- **[v2.12]** A byte-level search of every file in `<data_dir>` for any age or date-of-birth-shaped field finds nothing (none is ever stored, §17.1).
- **[v2.12]** Patient-screen font-size and contrast test: every patient screen's rendered body/heading text is at least `patient_body_font_size_px_min`/`patient_heading_font_size_px_min` at 1080p, and every sampled text/background pair meets WCAG AA (§14.3).

### 23.4 Galaxy, mission and rocket acceptance tests [v2.4]
| Area | Test | Expected |
|---|---|---|
| Unlocking | Complete Lunar Frontier (all trials presented) | Crystal Expanse + Explorer unlocked; `unlocked_content` recorded |
| Unlocking | Complete a mission with 0% detection | Next galaxy still unlocked (completion never depends on performance) |
| Unlocking | Complete a mission whose quality is INVALID only because of focus-loss invalid trials, all trials presented | Next galaxy unlocked |
| Unlocking | Abort or crash mid-mission | `mission_status = incomplete`; nothing unlocked; saved trials preserved |
| Unlocking | Replay an unlocked galaxy | New GameplaySession and Session rows; earlier records unchanged |
| Locked | Try to start a locked galaxy (UI and API) | Refused |
| Cosmetic independence | Same assessment seed with each of the four skins | Identical target size, angular position, brightness, exposure, ITIs and schedule |
| Galaxy independence | Same assessment seed in each of the four galaxies | Identical Trial stimulus parameters |
| Target appearance | Render the same target trial in each galaxy | Target pixel luminance identical within 1% (fixed target set and lighting) |
| Background equivalence | §11.8 for every galaxy × skin × profile | All pass; a deliberately bright test nebula in the field fails and is hidden |
| Data separation | Add, change or delete GameplaySession, GameplayEvent and PlayerProgress rows | Every assessment metric in the report unchanged |
| Persistence | Unlock content, restart the app, unlock DB | Unlocks and selected skin unchanged |
| Catalog validation | Catalog referencing a missing asset or mission | That galaxy hidden with a clinician-visible reason; app still runs |
| Mid-session lock | Attempt to change galaxy or skin after Countdown | Refused |
| Patient wording | String table scan | No detection rates, scores, region names, clinical words or "glaucoma" in patient screens or mission text |
| Mission Summary | Dashboard layout | Mission Summary is a separate labelled card; no band colors; never mixed into assessment cards |

### 23.5 Timing, recovery, display and parity tests [v2.6]
**Timing boundaries** (`exposure_only`, `g = 200`, `T = 2000`; `on`, `off` on the integer-ms session timeline)
| Key-down at | Expected |
|---|---|
| `on − 1` | stray (pre-trial phase) |
| `on` | valid |
| `off + 200` | valid |
| `off + 201` | late |
| `on + 1999` (when `off + 200 < on + 1999`) | late |
| `on + 2000` | stray (window is half-open) |
| Stray at `on − 50`, then key-down at `on + 10` (within `debounce_ms` of the stray) | trial **valid** — debounce does not cross phases |
| Two key-downs 100 ms apart inside one trial | first classifies; second ignored |
| Space held down from before `on` through the whole window | `none` (missed); no stray, no response |
| Space held, released and pressed again at `on + 300` | valid at `on + 300` |
| OS auto-repeat events while held | ignored |
| Space held > `long_hold_ms` | exactly one `key_held_long` event |
| Esc during an active trial | trial invalid `clinician_pause`; next planned trial follows after resume; planned count unchanged |
| Resolution change during a trial | trial invalid `display_changed`; resume only if restored, else session ends early |
| Focus loss during a trial | trial invalid `focus_lost`; `response_validity` keeps the observed value; `detected = 0` |

**Quality boundaries** (defaults): invalid ratio exactly 0.10 → not INVALID; 0.12 → INVALID. Focus losses 2 → OK, 3 → WARNING. Stray presses 20 → OK, 21 → WARNING. Long holds 3 → OK, 4 → WARNING. Zero trials → INVALID. Pause-phase presses are not counted as stray presses for the rule.

**Independence:** a mission with all trials presented and INVALID quality still unlocks the next galaxy; the dashboard shows INVALID prominently. A failed report never changes session status, quality or mission completion.

**Writes and recovery**
- Simulated write failure that succeeds on retry → trial stored once, still valid.
- Writer queue replays the same records twice → no duplicate rows.
- Kill the app during the inter-trial interval after trial 12 is committed → recovery shows 12 trials, no trial 13, `early_exit = 1`, INVALID, mission incomplete; nothing marked missed.
- Kill the app during a write → after restart, no duplicate and no partial row.
- Discard keeps all rows, excluded from lists, comparisons and progression; only admin delete removes them.
- Emergency file: write, restart, import → rows present once; importing the same file again changes nothing; tampered file fails with the generic error.

**Display** — the five §11.4 test profiles; not native resolution → blocked; non-primary display → blocked; Unity horizontal FOV matches the profile within 0.1°.

**Rendering** — gameplay camera has no post-processing (asserted); placement within 1 px; target luminance consistency within 1% in every galaxy.

**Parity** — golden fixtures include half-way rounding cases (e.g. a rate of exactly 0.12345, mean RTs ending in .5, even-count medians) and empty regions; C# and Python output identical parsed JSON.

**Seeds** — `scene_seed` derivation gives the same value in C# and Python for fixed inputs, including `random_seed` values near 2³² and long galaxy ids.

**[v2.12] Eye, confirmation and training**
- A session with 2 regions each having exactly `trigger_min_not_detected` not-detected main-phase trials gets confirmation trials for both regions plus `control_trials` control trials; `planned_trial_count` reflects the total only after they are added.
- **[v2.12]** A fixture where all 8 regions are flagged: zero control trials are added (no unflagged region exists to draw one from); the confirmation phase is confirmation trials only; `confirmation_results.control_trials_shown = 0`; the run-repair rule (§6.3) still applies to the confirmation-only set.
- A session that would flag enough regions to exceed `max_extra_trials` drops the lowest-priority (fewest not-detected) flagged regions first, then control trials, never splitting one region's confirmation trials.
- A region with exactly `confirm_min_not_detected` not-detected confirmation trials is CONFIRMED; one fewer is NOT CONFIRMED; a region with fewer than `confirm_min_not_detected` valid confirmation trials remaining (because some were invalidated) is INCONCLUSIVE; an unflagged region is NOT TESTED.
- Same seed, with and without any region ever flagged (forced via a fixture with no not-detected trials): identical main-phase Trial rows either way.
- A left-eye and a right-eye session for the same patient are never combined by Session Comparison or training region weighting; each uses only same-eye history.
- Training region weight for a region with a CONFIRMED status in the source assessment is exactly `(1 − detection_rate) × confirmed_region_multiplier`, floored at `min_region_weight_fraction` of the maximum region weight.
- Two consecutive valid training detections in a region: level up (capped at 3). One miss or late: level down (floored at 1) and the consecutive counter resets. An invalid trial: level and counter unchanged.
- A training session whose overall quality is INVALID: `TrainingRegionLevel` rows are unchanged after the session, even though trials were presented (mission still completes if all trials were presented, §19.3).
- A training session never appears in an assessment Session Comparison, never contributes to `missed_pattern` or bands, and its own report never contains `detection_map` or `regions`.

**[v2.13] Screening result**
- **REPEAT_TEST priority:** a fixture that would otherwise trigger `FURTHER_TESTS_RECOMMENDED` (e.g. a CONFIRMED region) but whose session quality is `invalid` → `REPEAT_TEST`, not `FURTHER_TESTS_RECOMMENDED`. Same for an INCONCLUSIVE flagged region, and for too few valid trials in either hemifield.
- **Rule (a):** a fixture with exactly one CONFIRMED region and nothing else triggered → `FURTHER_TESTS_RECOMMENDED`, reason mentions that region by name.
- **Rule (b) boundary:** hemifield difference of exactly `hemifield_diff_min` (default 0.25) → triggers; one less → does not (all else held equal); exactly `min_trials_per_half` (default 12) valid trials per half → rule evaluated normally; one fewer in either half → `REPEAT_TEST` instead (not silently skipped).
- **Rule (c) boundary:** overall main-phase detection rate of exactly `overall_rate_min` (default 0.70) → does not trigger (rate must be strictly below); 0.01 below → triggers.
- **NO_FURTHER_TESTS_INDICATED:** a fixture meeting none of the REPEAT_TEST or FURTHER_TESTS_RECOMMENDED conditions → this result, with an empty `reasons` array.
- **Between-eye rule:** two sessions of the same patient, opposite eyes, started within `visit_window_hours` of each other, with overall rates differing by exactly `between_eye_diff_min` (default 0.20) → visit result `FURTHER_TESTS_RECOMMENDED` even when both per-eye results alone were `NO_FURTHER_TESTS_INDICATED`; one less difference → visit result equals whatever the two per-eye results combine to under the normal priority (FURTHER_TESTS_RECOMMENDED > REPEAT_TEST > NO_FURTHER_TESTS_INDICATED). Sessions started further apart than `visit_window_hours` → no between-eye check at all; the visit result is reported as just that one eye's own result.
- **Visit priority:** one eye `FURTHER_TESTS_RECOMMENDED` and the other `NO_FURTHER_TESTS_INDICATED` (between-eye check not triggered) → visit result `FURTHER_TESTS_RECOMMENDED`. One eye `REPEAT_TEST` and the other `NO_FURTHER_TESTS_INDICATED` → visit result `REPEAT_TEST`.
- **Wording test:** the four fixed sentences (§20) appear in `strings/en.json` verbatim, byte-for-byte, and the language test (§23.3) accepts them while still failing on every other glaucoma-adjacent phrase, including "glaucoma confirmed", in any other string.
- **Laptop sentence:** a `platform = laptop_display` session's dashboard shows the laptop-limitation sentence under every screening result; a `platform = vr_headset` fixture (once that platform exists) does not.
- **Golden fixtures:** every rule and boundary above is one shared C#/Python fixture under `/testdata/`, compared for exact equality of `result` and `reasons` (string-for-string, not just the enum).
- **Never an input:** a fixture where `Patient.follow_up_outcome` is set to `glaucoma_confirmed` produces an identical screening result to the same fixture with it `null` — the field is proven to have zero effect on the computed result.
- **[v2.13] Dashboard-vs-export parity:** build one fixture pair of same-patient, opposite-eye sessions within `visit_window_hours`; call the visit-result function once through the dashboard code path and once through the export code path; assert `result`, `reasons` and every sentence of wording are byte-for-byte identical between the two. This is the same function called both times (§18.5), not two implementations that happen to agree.

**[v2.7] Security and consistency**
- Every negative CV-AE1 vector is rejected identically by C# and Python, and an iteration count outside the accepted list is rejected without running PBKDF2 (timing test: rejection returns in under 50 ms).
- Recovery key typed in lower case, with spaces or without hyphens unlocks the same as the canonical form; 29 or 31 characters are rejected.
- Five failed logins, force-kill the app, restart: still locked. Set the Windows clock back an hour during a lockout: still locked. Unknown username: same message and similar response time as a wrong password.
- Login-failure buffer at the limit: oldest dropped, `dropped_count` recorded in the audit log after unlock.
- Simulated audit-insert failure during patient deletion: nothing deleted, action reported as failed.
- Plaintext export to a temp folder, the data folder or a OneDrive folder is refused; the file is never opened automatically; the audit row contains counts only.
- Restore with a simulated failure after the current data was moved aside: original data restored automatically; restore marker removed. Simulated rollback failure: app refuses normal start and shows the manual recovery instructions.
- Delete a patient, then search the DB file and WAL file bytes for that patient's codes: not found in plaintext (all pages are encrypted); WAL is truncated after deletion.
- Whitespace-only edit of a config file: approval screen shows "Formatting-only change" with both hashes. Tampered `ApprovedConfig.content`: sessions blocked.
- Change a protected file after System Check passes, then press START: session does not start; System Check reopens with the reason. Change the file during a session: the session keeps its in-memory copy.
- A key-down at exactly `on` and an onset at the same millisecond: valid. A key-down at exactly `on + T`: stray. A key-down at the same millisecond as Esc: trial invalid `clinician_pause`, key-down is a pause-phase stray.
- A hold that reaches `long_hold_ms` emits `key_held_long` immediately, while still held; a hold paused midway does not count the paused time.

**[v2.8]**
- Config `timeout_ms` values 2000 and 1701 accepted; 1700 and 1500 rejected (with exposure max 1500, grace 200).
- Restore: force-quit after each of the 7 steps, restart; always ends fully restored or fully original.
- File-operation audit: crash after writing an export but before the final audit row → next unlock writes exactly one `file_operation_outcome_unknown` row with the same `operation_id`; retrying a pending final audit row never duplicates it.
- SQLCipher interface: a database created by Unity opens in Python with the raw-key PRAGMA; a passphrase-style key or a connection-string password fails to open it.
- Key zeroing: after lock, logout and a failed login, the test hooks confirm the MK and derived-key buffers are all zeros.

**Generated files and hardcoding** — regenerated enums, string keys and SQL checks match the committed files; `check_hardcoding.py` passes; a deliberately added literal in a test-only copy of a source file makes it fail.

---

## Appendix A — `CLAUDE.md` (put at repo root)

```markdown
# CogniVision — working rules for Claude Code
- The spec is /docs/SPEC.md (v2.13, software-only). Read the relevant section before each change.
- CogniVision is a glaucoma **screening** test, like the visual field screening done at eye-testing centres, made more engaging as a space game. It gives a screening result (further tests recommended / no further tests indicated / repeat the test, SPEC §18.5) — never a diagnosis, never a probability or percentage chance of glaucoma. Only an eye doctor diagnoses glaucoma, after any further tests this screening recommends.
- Users are adults screened or monitored for glaucoma at eye-care centres or clinics, not children, always with a clinician or trained operator. All patient-facing text is calm, respectful and adult (SPEC §13.2) — no childish address, no "Space Explorer"-style exclamations.
- The laptop version is step one; **the final intended product is a VR headset version** (SPEC opening, §22, Appendix C.2) — build everything VR-ready, but do NOT build any VR code (Appendix C: Bluetooth, VR, head tracking) until told which headset model has arrived; only keep IResponseInput / IHeadTracker so it can be added later.
- Every session tests one eye at a time (SPEC §18.1); System Check requires confirming the other eye is patched. Never combine two eyes' statistics except through the explicit between-eye/visit screening rule (SPEC §18.5).
- UI visual target: /docs/ui_reference/. The spec wins where they conflict (SPEC §13.6).
- Build strictly in the order of SPEC §22 (v2.12 renumbering — see the mapping note at the top of §22; v2.13 adds no further renumbering). One step per session. Stop after each step and report:
  what changed, how to test manually, test results, open questions.
- Small, single-file increments. Each change must compile and be testable.
- Pure C# logic with injected IClock / IResponseInput / IRandom / ITrialStore; MonoBehaviours are thin.
- Two systems: Assessment and Adventure. Assessment never references Adventure (asmdef-enforced).
- Galaxies are richer, not harder. Galaxy/mission/rocket never change any stimulus parameter.
- Targets: one fixed asset set + fixed lighting in every galaxy. Galaxy asteroid styles are scenery only.
- Every galaxy and skin must pass the destination, cockpit and background-luminance checks (SPEC §11.5, §11.6, §11.8) or it is hidden.
- Missions complete by presenting all trials, never by detection performance.
- Scenery and mission events only between trials (or intro/outro); streams 2–4 only; GameplaySession/GameplayEvent/PlayerProgress never used for statistics.
- Galaxy content comes from galaxy_catalog.json; no galaxy-specific code branches.
- Assessment-phase difficulty is never adaptive (SPEC §21). Region weighting and per-region difficulty levels exist only inside rehabilitation training sessions (SPEC §19) and never feed back into the assessment.
- A same-session confirmation retest (SPEC §18.2-§18.4) adds trials in flagged regions after the main phase; main-phase statistics always use main-phase trials only, so sessions stay comparable. The screening result (SPEC §18.5) is computed from main-phase statistics plus confirmation results, never from training sessions, never from `Patient.follow_up_outcome`.
- The screening thresholds (`screening.<platform>.*`) are provisional, not clinically validated — every screening result says so (SPEC §20). Never silently tighten, loosen, or otherwise second-guess them; flag anything uncertain and ask.
- `Patient.follow_up_outcome` (SPEC §4, §17.1) is a clinician-entered record for a **future** model, gated on separate research consent. The running app never computes it, never reads it back into any screening result, and never shows it anywhere except that one field.
- No hardcoding (SPEC §0.3): numbers, keys, text, colors, paths and game content come from config, catalog, profile, string table or design_tokens.json. Only SecurityConstants.cs and UnitConstants.cs are fixed in code. tools/check_hardcoding.py must pass.
- Every admin-only action goes through the Authorization service (SPEC §17.5), never UI hiding alone.
- Never UnityEngine.Random / System.Random for stimuli or scenery; use PCG32.
- Never log or write patient codes, keys, passwords or report contents in plaintext anywhere.
- Never weaken encryption or swap libraries silently; stop and ask.
- Unity 6.3 LTS, exact patch pinned in Step 0. One build step per session; stop and wait for review before the next.
- SQLCipher key = raw 32-byte key via PRAGMA key "x'<hex>'" (SPEC §4.1), never a connection-string password.
- Crypto is exactly SPEC §17.3 (CV-AE1) and must pass testdata/crypto_vectors.json in C# and Python. Never improvise crypto details.
- Timing is exactly SPEC §7: one clock, integer ms, half-open active window, phase-scoped debounce.
- Never invent trial outcomes; uncommitted trials after a crash are simply absent (SPEC §16.4).
- Step 1 is a go/no-go dependency spike. If SQLCipher or sqlcipher3 fails, stop and report.
- Record every unspecified choice in /docs/DECISIONS.md.
- Canonical region order: UL, U, UR, R, BR, B, BL, L, everywhere.
- Never claim training restores, repairs, improves or protects vision, or slows glaucoma (SPEC §19.1, §20). The only permitted training disclaimer: "Rehabilitation exercises. Effect on vision has not been established."
- The four fixed screening sentences (SPEC §20) are the only place "glaucoma" appears outside the About/disclaimer and training-disclaimer text. They are copied verbatim, never edited, abbreviated or paraphrased — and never shown on a patient screen.
- Polish rules (SPEC §14.6): no purple UI gradients, no pill buttons, no emoji, no em dashes in user-visible text, no fake data or placeholder text, no vague or hype copy, no AI-generated images, no cursor or scroll gimmicks, every button wired with success and error messages.
- Never claim something works without running it. Report exactly what was tested, how, and what was not tested. If unsure, say so and ask.
- Art direction (SPEC §14.2): patient menus = spatial-style glass panels in the cockpit; gameplay = minimal, no UI in the assessment field; clinician screens = flat minimal bento grid.
- Run EditMode tests and pytest before reporting a step as done.
```

## Appendix B — First prompt to give Claude Code

> Read `/docs/SPEC.md`, `/CLAUDE.md` and the images in `/docs/ui_reference/` fully. Then do **Step 0 only** from SPEC §22, using Unity 6.3 LTS (§2.2). Before writing code, list any part of the spec you find ambiguous, anything in the reference images that conflicts with the spec beyond §13.6, and any library you could not verify (especially SQLCipher for Unity on Windows and `sqlcipher3` for Python), and propose how to resolve each. Stop after Step 0 and report.

## Appendix C — Future hardware milestone (NOT built in this version)

Recorded so the design stays ready for hardware. Claude Code must not implement any of this until the spec is updated to a version that moves it into §22. **[v2.13] C.2 (VR headset) is not merely an optional future milestone — it is the intended final product** (opening paragraph); it stays in this Appendix, unbuilt, only because the project does not yet have a headset. Do not begin any part of C.2 until told which headset model has arrived; until then, §22's unnumbered "VR headset" row is the only trace of it in the build order.

**C.1 Bluetooth response button**
- `BluetoothResponseInput : IResponseInput` (generic Bluetooth HID button via the Input System; a later ESP32 remote using BLE notifications maps to the same event). `response_source = 'bluetooth_remote'` (already allowed by the schema).
- System Check gains "Remote connected" and "Button test press"; battery level if exposed.
- Disconnect mid-session: pause, in-flight trial invalid with a new `invalid_reason = 'bluetooth_disconnect'`, events `bluetooth_disconnect` / `bluetooth_reconnect`, resume from the next trial after a countdown. Requires a schema migration to add these enum values.

**C.2 VR headset — the intended final product [v2.13]**
- Platform `vr_headset` (already allowed by the schema); XR Plugin Management + OpenXR; camera rig swapped for an OpenXR rig; no hand controllers.
- Headset display profile (model, resolution, native and usable FOV, IPD handling, seated rig instructions, wider `cockpit_01` layout with its clear window). Placeholder values marked provisional until a headset is chosen.
- Headset assessment config with the original wider field: eccentricity 5–25°, central exclusion 5°, edge margin 3°, size 0.5–2.0°, destination body max 4.0°. **[v2.13]** This wider field is the whole reason VR is the final product: it covers far more of the peripheral field than the laptop's ~7°, where early glaucoma loss often starts (§20's laptop-limitation sentence).
- Clinician dashboard stays on the laptop; the patient sees only the headset view.
- Headset disconnect/removed: pause, in-flight trial invalid (`headset_disconnect`), resume within a grace period (e.g. 120 s) or mark the session incomplete.
- Re-run every §11 check (FOV, destination body, cockpit, background luminance) per galaxy and skin on the headset profile.
- Headset results are never compared with laptop results.
- **[v2.13]** VR calibration uses C.3's head-hold calibration (below), not the laptop's "press Space when ready" (§11.7), since a seated VR rig can verify head orientation directly.
- **[v2.13]** A separate `screening.vr_headset.*` config block (§18.5) holds its own `hemifield_diff_min`/`min_trials_per_half`/`overall_rate_min`/`between_eye_diff_min`/`visit_window_hours` — never assumed equal to `screening.laptop_display.*`, since the wider field changes the geometry and statistical power of every one of those checks. These values do not exist yet and must not be guessed before real headset data is available.

**C.3 Head tracking**
- `XRHeadTracker : IHeadTracker` fills `head_yaw/pitch/roll` at each onset.
- Calibration becomes a head-hold: proceed once the head stays within a tolerance (e.g. 5°) of centre for a hold time (e.g. 2 s); that orientation becomes calibrated forward.
- Head movement warning per trial when |yaw| or |pitch| exceeds a threshold (e.g. 15°); `Trial.head_warning` filled; quality rule adds `head_movement_warnings > max_head_warnings ⇒ WARNING`.
- Galaxy Selection may add a head-pointed reticle alongside the button.
