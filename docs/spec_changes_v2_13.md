# SPEC v2.13 — what changed and why

Plain-language summary of the v2.13 SPEC update. This was a **docs-only** change: no code,
schema migration, or shipped config file was touched (aside from an unrelated, separately
tracked bugfix in `LiveSessionController.cs` — see the end of this file).

## 1. The purpose, restated: a screening test, not a general assessment
CogniVision is now described explicitly as a **glaucoma screening test** — like the visual
field screening done at eye-testing centres — made more engaging as a space game. Users are
adults screened at eye-care centres or clinics, and adults already diagnosed who are
monitored over time, always with a clinician or trained operator. The app still never
diagnoses; only an eye doctor diagnoses glaucoma, informed by whatever further tests a
screening result may recommend (SPEC opening, §1, §20, `CLAUDE.md`).

## 2. A computed screening result (new SPEC §18.5)
Per eye, computed from that eye's main-phase statistics and confirmation results only
(never from training sessions, never influenced by any future diagnosis field):
- **REPEAT_TEST** (checked first, overrides everything else) if the session quality is
  INVALID, any flagged region is INCONCLUSIVE, or either upper/lower hemifield doesn't have
  enough valid trials to judge.
- Otherwise **FURTHER_TESTS_RECOMMENDED** if any region was CONFIRMED, the upper and lower
  hemifields differ by enough, or the overall detection rate is too low.
- Otherwise **NO_FURTHER_TESTS_INDICATED**.

When both eyes were tested in the same visit (within 24 hours by default), a separate
between-eye check can also push the **visit** result to FURTHER_TESTS_RECOMMENDED if the two
eyes' overall rates differ by enough. The visit result is always FURTHER_TESTS_RECOMMENDED >
REPEAT_TEST > NO_FURTHER_TESTS_INDICATED, in that priority order.

Every result carries plain-language reasons ("Confirmed reduced detection in Bottom-left",
"Lower half weaker than upper half by 32%"). All the numeric thresholds live in config, are
explicitly marked provisional (every result says so on screen), and are the same kind of
protected, approved config as everything else — nothing here can change silently.

**Where it's computed:** the per-eye result is computed by `analyze.py` at the same time as
the rest of that session's report and stored in that session's own report. The between-eye
and visit-level combination is a small, separate, pure function (implemented and tested in
both Python and C# against one shared fixture) that the dashboard calls at display time from
two already-stored reports — nothing new is persisted for it.

## 3. Fixed wording (new SPEC §20 rules)
Four sentences, used verbatim, never paraphrased, and never shown on a patient screen:
- Further tests recommended → tells the clinician to send the patient to an eye doctor; says
  only an eye doctor can diagnose glaucoma.
- No further tests indicated → explicitly says this cannot rule out glaucoma; tells the
  clinician to continue regular check-ups.
- Repeat the test → says the result isn't reliable enough.
- A laptop-only addition, shown under any of the three above: the laptop version only
  covers the central visual field and early glaucoma further out may be missed.

Every result also says the thresholds are provisional. These are the only place "glaucoma"
may appear outside the About screen and the training disclaimer; "glaucoma detected", "you
have glaucoma", "no glaucoma", any percentage/probability, and any treatment claim stay
forbidden.

## 4. Dashboard (SPEC §13.4)
A prominent screening-result card sits above the existing mission/quality/report badges —
one card for this eye, and (when the fellow eye was tested within the visit window) a second
card for the combined visit result. Never merged with the three status badges.

## 5. Preparing for a future AI model — not built now (SPEC §4, §17.1, §21)
New, entirely optional fields a clinician can fill in later: the eventual diagnosis
(`follow_up_outcome`: confirmed / suspect / not glaucoma / other / unknown), who recorded it
and when. This requires its own separate research-consent checkbox — without it, the field
can't even be entered. It's included in encrypted exports so a future model could someday be
trained and validated against real outcomes. The running app never computes this field,
never reads it back into any screening result, and never shows it anywhere except that one
field on the patient-detail screen. A future "glaucoma-likelihood model" is explicitly listed
as out-of-scope future work (§21), to be shown only alongside its own measured accuracy if it
is ever built.

## 6. VR readiness (SPEC opening, §22, Appendix C.2)
The SPEC now says plainly that the laptop version is the first build target and VR is the
intended final product, because a headset can cover far more of the peripheral field (where
early glaucoma often starts) than the laptop's ~7°. A "VR headset" row is noted in the build
order as planned but deliberately **not numbered and not scheduled**, so adding it later
doesn't force yet another renumbering of every step after it. Appendix C.2 is fleshed out
with VR-specific screening thresholds (`screening.vr_headset.*`, expected to differ from the
laptop defaults) and a note that VR calibration uses the existing head-hold design (Appendix
C.3), not the laptop's "press Space when ready" flow. **No VR code is written until the
project names a specific headset model that has arrived.**

## 7. Build order (SPEC §22)
No steps were renumbered this time. Screening is split across two already-existing steps:
- **Step 10** (per-eye/confirmation step): the per-eye screening **rule computation**
  (`analyze.py`/`ReportStatistics.cs`), the new config block, and the new Patient/consent/
  outcome-recording schema and UI actions.
- **Step 13** (dashboard step): the **screening-result card** and the between-eye/visit
  combination function.

## 8. Consistency checks performed
- No leftover sentence claims the app gives no screening result or that screening is out of
  scope.
- All 4 JSON examples in the SPEC parse as valid JSON (checked with a script).
- Every `§` cross-reference in the document resolves to an existing section or subsection
  (checked by extracting every reference and every heading and diffing them).
- `tools/check_hardcoding.py` and `tools/generate.py --check` still pass (nothing code-level
  was touched by this update).

## 9. Open questions
- The screening thresholds (hemifield difference, overall-rate minimum, between-eye
  difference, visit window, minimum trials per half) are first-pass engineering values, not
  derived from any clinical study. SPEC §18.5 flags this explicitly and `DECISIONS.md`
  records that they need review by the project's faculty guides or an eye doctor before any
  real screening use.
- The exact `screening.vr_headset.*` values don't exist yet and are explicitly left
  unguessed (Appendix C.2) until real headset data is available.
- The fixed screening sentences and the laptop-limitation sentence are drafted here in
  plain English; like the rest of the privacy/consent/disclaimer text, they are drafts for
  review by the project supervisor or institution before real use, same status as the
  existing privacy-notice text (§14.6).

## Separately tracked: an unrelated bugfix in progress
While this SPEC update was being written, a real runtime bug was found and partially fixed
in `LiveSessionController.cs` (a test-only `DebugConfigFileNameOverride` field that could
silently resolve to an empty string after a domain reload, causing the live Step 8 scene to
fail with "Access to the path ... is denied" when trying to read the StreamingAssets/config
folder as if it were a file). The fix (switching the null-check to `string.IsNullOrEmpty`
and marking the field `[NonSerialized]`) is made but **not yet committed or verified** —
that is unrelated to this SPEC change and is still pending confirmation that pressing Play
in the Editor now works correctly.
