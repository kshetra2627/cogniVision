# SPEC v2.12 — what changed and why

Plain-language summary of the v2.12 SPEC update. This was a **docs-only** change: no code,
schema migration, or shipped config file was touched. Steps 0–8 remain built and committed
exactly as before.

## 1. What the product is, now stated explicitly (SPEC opening, §1, §20)
CogniVision is a visual field test for glaucoma, made more engaging as a space game.
Clinicians use it as one input when assessing and monitoring adult patients who are
suspected of having glaucoma or are already diagnosed, plus rehabilitation exercises for
those patients. The app never states a diagnosis; the clinician interprets the results.
The game layer never changes a test result.

## 2. Adult users, not children (throughout the document)
- Every reference to "child"/"the child" that meant the person using the app is now
  "patient"/"the patient" — about 56 places across screens, section titles, the data model,
  tests and `CLAUDE.md`.
- String-key convention for future UI work: `child.*` → `patient.*` (no `child.*` keys existed
  in committed code yet, so there was nothing to migrate — this only sets the convention for
  Step 12, which builds the real patient-facing screens).
- Tone is calm, respectful and adult: no childish exclamations or "Space Explorer"-style
  address. Example: "Great job, Space Explorer!" → "Mission complete. Well done." (SPEC §13.2).
- Consent is the **patient's own** consent: `Patient.guardian_consent_recorded` is renamed to
  `patient_consent_recorded`; the clinician ticks "patient is an adult" instead of recording
  any age or date of birth, which is never stored (SPEC §4, §17.1).
- Readability for older adults: new design tokens set minimum text sizes for patient screens
  (28px body / 40px headings at 1080p) and require WCAG AA contrast on every patient screen,
  not just spatial-UI panels (SPEC §14.3).
- The space game itself — galaxies, unlocks, rocket skins — is unchanged; it stays as calm
  engagement around the assessment.
- **Open question carried over, not resolved by this change:** the existing timing defaults
  (exposure, grace period, timeout, inter-trial interval) were not re-derived for an older
  adult population. SPEC §3.1 now flags this as provisional and asks for supervisor review
  before clinical use.

## 3. Confirmation retest for flagged regions (new SPEC §18, assessment sessions only)
After the main set of trials, any region with at least 2 not-detected trials (configurable)
is **flagged**. Flagged regions get 4 more trials each, plus a handful of trials in
unflagged regions so the patient can't tell which regions are being re-checked. These extra
trials are capped (24 by default) and use the exact same stimulus settings and random-number
stream as the main trials — nothing about the main trials changes.

Each flagged region ends up CONFIRMED, NOT CONFIRMED, or INCONCLUSIVE (too few valid retest
trials); unflagged regions are NOT TESTED. The dashboard shows confirmed regions outlined on
the detection map with a plain sentence like "Reduced detection confirmed in Bottom-left
(main: 4 of 6 not detected; confirmation: 4 of 4 not detected)." The app never says glaucoma
is present, absent, worse or better — confirmation status describes detection in this test
only.

Crucially, every existing statistic (detection rate, reaction time, the detection map, the
missed-response pattern, session comparisons) is computed from the **original main-phase
trials only**, so a session run under v2.12 is still directly comparable to one run before it.

## 4. One eye at a time (new SPEC §18.1)
Every session — assessment or training — now tests one eye, chosen by the clinician before
System Check. The clinician must also confirm, with a required checkbox, that the other eye
is covered with an eye patch. A full visit is two sessions (one per eye). The dashboard,
session comparisons and the training region-weighting calculation all keep the two eyes
completely separate — nothing is ever combined across eyes.

## 5. Rehabilitation training sessions (new SPEC §19, restores and adapts the old v2.2
Training Mode)
A clinician can start a **training session** instead of an assessment session. Training
sessions use the patient's most recent assessment (same eye) to weight regions that detected
poorly more heavily, and track a 1–3 difficulty level per region that goes up after two good
detections in a row and down after a miss. This makes repeat play more engaging and
potentially more useful as an exercise, but:
- Training sessions are **completely excluded** from every assessment statistic, comparison
  and confirmation calculation. They have their own separate report (trials and detections
  per region, level changes) with no bands, no detection map, no "higher/mixed/lower
  detection" language.
- The wording "training session" and "rehabilitation exercises" is allowed. It is **forbidden**
  anywhere in the app to claim training restores, repairs, improves or protects vision, or
  slows glaucoma. The fixed, permitted framing is: "Rehabilitation exercises. Effect on
  vision has not been established."
- Training sessions can still complete missions and unlock galaxies, the same as assessment
  sessions, since that was already defined to depend only on presenting all planned trials.

## 6. Build order (SPEC §22)
Steps 0–8 are unchanged and already built. Two new steps are inserted:
- **New Step 10** (right after Step 9): per-eye sessions, the adult wording/consent changes
  to already-built code, and the confirmation retest engine/persistence/analysis. Lists
  exactly which existing Step 3/4/6/8 code (scheduler, trial table, consent flow, report
  pipeline, schema_enums) it must change.
- **New Step 14** (right after the dashboard step): rehabilitation training — the new
  `TrainingRegionLevel` table, the training trial generator, the separate training report,
  and the forbidden-phrases/language-test updates.

Every step after old Step 9 shifts by one or two numbers; the exact mapping is recorded at
the top of SPEC §22 and in `DECISIONS.md`, since any earlier note referencing an old step
number (e.g. "Step 11 must use the real login path") now refers to a different step number
under the new order.

## 7. Questions, and how each was resolved (2026-11-27 follow-up)

Resolved directly in this SPEC:
- **Wording conflict** between the opening ("a visual field test") and §20 (which forbids
  that exact phrase in user-visible text): §20 now states explicitly that SPEC.md's own
  developer-facing framing and user-visible app text are different things — only the latter
  is restricted to "visual-response assessment prototype". The opening paragraph and the
  intro sentence (which used to say the prototype "does not provide personalized vision
  training", directly contradicting the new §19 training feature) are both reworded.
- **Confirmation edge case — every region flagged:** §18.2 now states explicitly that when
  there is no unflagged region left, zero control trials are added (not a reduced number,
  not a substitution), with a matching test added to §23.5.
- **Privacy/terms adult framing:** §14.6 now explicitly lists "no age or date of birth" and
  "consent is the adult patient's own, never a guardian's" as required content for that
  screen, so the draft written in Step 20 (when that screen is actually built) starts from
  the right framing instead of needing a later rewrite pass.

**Not resolved — genuinely need the user's or project supervisor's input, not a judgment
call I can make:**
- The assessment timing defaults (`exposure_ms_range`, `response_grace_ms`, `timeout_ms`,
  `inter_trial_interval_ms`, SPEC §3.1) were tuned without adult/older-population validation.
  I have no clinical basis to pick different numbers, so SPEC §3.1 keeps the existing
  defaults flagged as provisional rather than guessing new ones.
- The confirmation-phase and training config defaults (`trigger_min_not_detected`,
  `trials_per_region`, `control_trials`, `max_extra_trials`, `confirm_min_not_detected`,
  the training level ranges) are first-pass engineering values with the same status —
  plausible, not clinically validated. Same reasoning: not something I should decide
  unilaterally.

Both remaining items need the project supervisor (or whoever owns the clinical protocol)
to review the numeric defaults before any clinical use; nothing in the current build is
blocked by this, since all these values already live in config, not code.
