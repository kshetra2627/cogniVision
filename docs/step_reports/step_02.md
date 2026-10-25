# Step 2 — Config + Display + Geometry

Date: 2026-10-25

## What was built

- **`Scripts/Core/Json/JsonValue.cs`**: a minimal, dependency-free generic JSON parser
  (object/array/string/number/bool/null tree), needed because Core has no engine references
  and no third-party JSON package is used — `JsonSchemaValidator` must walk an arbitrary
  schema tree, which Unity's typed `JsonUtility` can't do.
- **`Scripts/Core/Json/JsonSchemaValidator.cs`**: a JSON Schema (draft-07 subset) validator
  covering everything CogniVision's schemas actually use (`type`, `required`, `properties`,
  `additionalProperties`, `patternProperties`, `enum`, `const`, `items`, `minItems`/
  `maxItems`, `minimum`/`maximum`/`exclusiveMinimum`/`exclusiveMaximum`).
- **`Scripts/Core/Config/ConfigLoader.cs`**: engine-agnostic (takes raw text, not a file
  path) loader that parses a config and its schema, validates, and throws
  `ConfigValidationException` naming the file and the first failing key/path — satisfying
  SPEC §0.3's "a clinician-facing message naming the file and key."
- **`Scripts/Core/Config/AssessmentConfigRules.cs`**: the one cross-field rule a JSON Schema
  can't express — `timeout_ms` vs `exposure_ms_range[1] + response_grace_ms` (SPEC §3.3).
- **`Scripts/Core/Geometry/VisualAngle.cs`** + **`analysis/cv_analysis/geometry.py`**: the
  SPEC §5.1 G1-G7 geometry convention (target direction, position, bounding diameter, screen
  projection, round-trip eccentricity), implemented in both languages.
- **`Scripts/Core/Validation/DisplayValidation.cs`**: SPEC §11.4 FOV validation, §11.6
  cockpit clear-window check (math part), §11.3 aspect-ratio check, §11.5 destination-body
  check (numeric part) — all pure functions over config/profile values.
- **`Scripts/Core/Constants/UnitConstants.cs`** + **`analysis/cv_analysis/units.py`**: degree/
  radian conversion, the canonical region-centre angles from SPEC §5.1's table, axis angles
  and full-turn constant used by the FOV/cockpit candidate-generation algorithm, and the FOV
  message's rounding precision — per SPEC §0.3, these are compile-time unit/mathematical
  constants, excluded from `check_hardcoding.py` like `SecurityConstants.cs`.
- **Config files + schemas**: `config/assessment_laptop.json` (verbatim from SPEC §3.1) +
  `assessment_laptop.schema.json`; `profiles/laptop_display_default.json` (verbatim from
  SPEC §11.3) + `display_profile.schema.json`.
- **`docs/fov_formula.md`** filled in per SPEC §5.1 G7's requirement.

## What was deferred, and why

SPEC §11.5's destination-body **measured peak luminance** (needs a rendered galaxy) and
§11.6's cockpit **raycast test** (needs real cockpit geometry) both require 3D content that
doesn't exist until step 9 (Lunar Frontier environment). Step 2's own exit criteria only
requires the geometry unit tests and the five §11.4 test profiles, which don't depend on
that content — the numeric/structural halves of §11.5/§11.6 are implemented and tested now;
their rendering halves are explicitly left for step 9, noted in `fov_formula.md` and here
rather than faked or skipped silently.

## Exact test commands and results

```
"...\Unity.exe" -batchmode -nographics -projectPath "...\CogniVision" -runTests -testPlatform EditMode ...
  → 69/69 passed, 0 failed (34 from Steps 0-1 + 8 DisplayValidationTests + 6 VisualAngleTests
    + 12 ConfigLoaderTests + ... all new Step 2 tests)

"...\Unity.exe" -batchmode -nographics -projectPath "...\CogniVision" -runTests -testPlatform PlayMode ...
  → 3/5 passed, 0 failed, 2 skipped (same pre-existing Unity package "unstable" skips as Step 1)

analysis/.venv/Scripts/python.exe -m pytest -v   (run from analysis/)
  → 45/45 passed (added: 11 test_geometry.py cases)

python tools/generate.py --check   → no drift
python tools/check_hardcoding.py   → passed, 0 findings (2 documented allow-literal exceptions
  for the JSON \uXXXX 4-hex-digit escape, which is a protocol constant, not a tunable value)
```

## Checker fix made along the way

`check_hardcoding.py`'s allowed-literal check compared the literal's exact source text
against a string set (`{"0","1","-1","2","0.5"}`), so `2.0` didn't match the already-allowed
`2`. Fixed to parse the literal as a float and compare by value against
`{0.0, 1.0, -1.0, 2.0, 0.5}`. Recorded in `DECISIONS.md`.

## What I did NOT test

- §11.5 measured peak luminance and §11.8's rendering method — deferred to step 9 (above).
- §11.6 cockpit raycast — deferred to step 9 (above).
- The FOV/cockpit PlayMode pixel-rendering test from SPEC §5.1's "Required geometry unit
  tests" list — also needs a rendered scene, deferred alongside the above.
- Full JSON Schema draft-07 feature coverage (e.g. `$ref`, `oneOf`/`anyOf`/`allOf`,
  `format`, regex `pattern` on strings beyond `patternProperties` key matching) — only the
  subset CogniVision's own schemas actually use is implemented. If a later schema needs a
  feature not yet supported, `JsonSchemaValidator` will need extending then.
- Performance of the JSON parser/validator on large files — not a concern at current config
  sizes, not benchmarked.

## Manual checks

None for this step — all new logic is pure C#/Python, verified by EditMode/pytest. Nothing
renders yet, so there's nothing to look at in the Editor.

Committing and continuing autonomously to Step 3.
