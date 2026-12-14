# Step 20 (partial) — Privacy/terms screens, app icon, splash off, tutorial, language test, asset licences

Milestone A scope only (SPEC.md §22 Step 20 row, partial): "privacy notice and terms
screens," "app icon," "splash screen off," "tutorial," plus the already-built §20 language
test and asset licences kept current. The rest of Step 20 (Region Demonstration, screen
transitions, remaining §14.6 polish, the full §22.1 release checklist) is Milestone B scope
and not attempted here.

## What changed

- **Privacy notice / terms of use screens** (SPEC §14.6: "reachable from Login and Settings
  → About"). The legal text itself already existed in `strings/en.json` (merged from Line 3's
  work into the Step 13 merge, 2026-12-09) and `LegalNoticeContent.BuildPrivacyNotice`/
  `BuildTermsOfUse` already turned it into an ordered paragraph list — neither was reachable
  from any screen. Built one new `LegalNoticeController` (shared for both notices, since the
  content shape is identical) on the standard `ClinicianScrollScreen`; added `PrivacyRequested`/
  `TermsRequested` events and buttons to `LoginController` and `AboutController` (the
  `about.privacy_link`/`about.terms_link` string keys already existed, unused, from the same
  earlier prep work); wired both in `ClinicianAppController`. `ClinicianContact` gained
  `FromJson` (reads `app_settings.json`'s already-scaffolded `clinician_contact` block, empty
  by default — `IsConfigured` correctly falls back to the placeholder-notice string rather
  than a blank contact line). **PROVISIONAL** `LegalNoticeVersion`/`LegalNoticeDate`
  constants ("1" / "2026-12-09", the date this text was written): SPEC requires the app to
  state a version and date for these drafts but names no source for either number.
- **App icon.** Procedurally generated (`app_icon_1024.png`, Pillow script, not committed —
  the PNG output is) matching `design_tokens.json`'s exact `bg-deep-space` gradient and
  `accent-blue` colors, reusing the app's own fixation-target ring+cross as the icon motif
  rather than inventing new iconography. Applied to Player Settings (Standalone, all 8 size
  slots) via a new Editor-only tool, `Assets/CogniVision/Editor/AppIconSetup.cs` (run once
  via `-executeMethod`, so the change lands in `ProjectSettings.asset` through Unity's own
  serialization rather than hand-edited YAML). `docs/asset_licenses.md` updated.
- **Splash screen off** — `ProjectSettings.asset` `m_ShowUnitySplashScreen: 1` → `0`.
- **Tutorial.** The Instructions screen itself was already built in Step 12
  (`PatientFlowController`), gated on `Patient.has_seen_tutorial`, but that column had no
  repository getter/setter and — found during this step's own Step 13b follow-up fix
  (`DECISIONS.md` 2026-12-14) — `ProductionSessionController` never ran `PatientFlowController`
  at all, so the tutorial could never actually be shown in a real session regardless. Both
  are now fixed: `PatientRepository.HasSeenTutorial`/`MarkTutorialSeen` added, and the
  production path genuinely runs Welcome → Galaxy Selection → Mission Briefing →
  [Instructions, if unseen] → Calibration → Countdown before any trial starts. The three
  instruction steps remain text-only (Step 12's own deferral: §14.1's icon asset pipeline
  does not exist) — not re-attempted here, still tracked.
- **§20 language test** — already built (`analysis/tests/test_language.py`,
  `cv_analysis/language_scan.py`); re-run clean against every string this session's work
  added (`clinician_pause.*` and the reused `about.privacy_link`/`terms_link`). Fixed a stale
  doc comment (`STAGING_LEGAL_PATH` described a staging file "pending merge" that was in fact
  already merged into `strings/en.json` on 2026-12-09) — no behavior change, just an
  out-of-date comment.
- **Asset licences** — added the app icon's entry; no other new non-procedural assets were
  introduced this step.

## What I found

Two real gaps found and fixed as part of finishing this step honestly (full story in
`DECISIONS.md` 2026-12-14): `ProductionSessionController` was skipping the entire
patient-facing pre-game flow and the Esc clinician-pause overlay was never wired into the
real shell. Both are prerequisites for an honest "tutorial" and for Milestone A's own
Windows build/E2E test item, so they were fixed as part of this step rather than deferred
further. See that session's commit and the step 13b follow-up decision entry for the full
reasoning — not repeated here.

## Deliberately not built (tracked, not silent)

- Region Demonstration (About screen) — needs an icon asset pipeline that does not exist
  yet (Milestone B / full Step 20).
- Screen transitions, remaining §14.6 polish items, the full §22.1 release checklist —
  Milestone B.
- Instructions screen's three steps as real icons rather than text — same icon-pipeline gap
  as Region Demonstration.
- Esc during the pre-game Welcome/Galaxy Selection/Mission Briefing/Instructions/
  Calibration/Countdown screens (only live once a trial has started) — see DECISIONS.md.
- The patient-facing Confirmation-phase-start transition message in the production path —
  `SessionEngine.ConfirmationPhaseAdded` has no event to hook, see DECISIONS.md.

## How to test manually

1. First-run → create admin → Home → New patient → Start session → System Check → Continue:
   confirm Welcome → Galaxy Selection → Mission Briefing → Instructions (first time only) →
   Calibration → Countdown → gameplay actually plays in that order, not straight to trials.
2. From Login (before signing in) and from Settings → About, click "Privacy notice" and
   "Terms of use": both render the full text, version/date line, and a working Back button.
3. Press Esc mid-session: the password overlay appears over the running gameplay camera;
   wrong password shows the generic error; correct password + Resume continues the same
   session from where it paused (a fresh 3-2-1 countdown, same trial data); correct password
   + "End session early" ends it and returns to Patient detail.
4. A Windows build (not yet produced this step) would show the new rounded-icon app icon in
   the taskbar/title bar and no Unity splash on launch.

## Test results

- EditMode (full suite): 336/336, 0 failed, 0 skipped.
- PlayMode (full suite, run without `-nographics`): 45/45, 0 failed, 0 skipped.
- pytest (incl. the 14 language tests): 128/128, 0 failed, 0 skipped.
- `tools/check_hardcoding.py`: passes.
- Generator drift: none (`tools/generate.py` re-run after the `clinician_pause.*` string
  additions in the Step 13b follow-up).
- Exact versions: Unity 6000.3.27f1, Python (venv at `analysis/.venv`), unchanged this step.

## Open questions for the mentor

None blocking. Remaining before Milestone A closes: the Windows standalone build, a real
end-to-end session test through it, and `docs/DEMO_GUIDE.md` — see `docs/PROGRESS.md`'s
2026-12-14 schedule-risk note for the honest timeline picture at this point.
