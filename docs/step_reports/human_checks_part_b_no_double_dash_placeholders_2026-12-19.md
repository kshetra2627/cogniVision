# HUMAN_CHECKS Part B item 6 (placeholders) — no "- -" anywhere (2026-12-19)

## What changed

Found the literal "- -" bug: `PatientDetailController`'s session-list row composes
`"{date} - {mode} - {eye} - {status} - quality {quality} - report {status}"`, and a
freshly created session (no quality computed yet) fell back to a bare `"-"` for `quality`,
which read as a doubled dash next to the line's own `" - "` field separators ("quality - -
report ..."). Fixed with a real word, `patient_detail.quality_pending` ("pending"), in
place of the bare dash fallback.

While looking for every instance of this pattern, also replaced two other bare `"-"`
no-data fallbacks with real words, for the same "no placeholder-looking text" reason even
though they were not literally doubled:
- `SessionComparisonController`: a session with no report available now shows "No report
  available for this session." instead of a lone "-" row; a session's galaxy, when not
  recorded, now shows "not recorded" instead of "(-)".
- `ClinicianAppController.ShowSessionQuality`: same "not recorded" fix for a training
  session's galaxy (training sessions have no galaxy; this previously showed "-").

## How to test manually

- Start a fresh assessment session and open Patient detail before it finishes analysis (or
  look at a session whose report genuinely failed): confirm the session row says "quality
  pending", not "quality - -" or anything with a doubled dash.
- Open Session comparison for a session with no report: confirm a real sentence, not a bare
  dash.

## Test results

- New `PatientDetailControllerTests.cs`: `SessionRow_NullQualityFlag_NeverRendersDoubleDash`
  asserts no rendered row contains the literal substring `"- -"`. Regression-proofed:
  temporarily restored the old bare-dash fallback, confirmed this test fails; restored the
  fix, confirmed it passes again.
- `bash tools/run_editmode.sh` — 388/388 passed.
- `bash tools/run_playmode.sh` — 53/53 passed, unaffected.
- `python tools/generate.py --check` — no drift.
- `python tools/check_hardcoding.py` — passed, no hardcoded literals found.
- Not yet tested: a real Windows build (deferred per standing instruction not to touch
  `Builds/` until the user says "done testing").

## Open questions

None.
