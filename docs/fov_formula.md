# FOV, Visual Angle and Cockpit/Destination Validation Formulas

The one geometry convention used for placement, size, FOV checks, cockpit checks,
rendering and tests (SPEC.md section 5.1, G1-G7). Implemented in
`Scripts/Core/Geometry/VisualAngle.cs` (C#) and `analysis/cv_analysis/geometry.py`
(Python), kept in exact agreement and both tested against the same cases
(`Tests/EditMode/VisualAngleTests.cs`, `analysis/tests/test_geometry.py`).

## Convention

- **Eye point** = camera position. **Forward** = the camera's forward axis through the
  fixation target. Right = +x, up = +y, forward = +z.
- **`eccentricity_deg`** is the radial visual angle: the angle between the forward axis and
  the line from the eye to the target's centre.
- **`angle_deg`** is the direction of that offset around fixation, measured
  counter-clockwise from the right (0 deg = right, 90 deg = up, 180 deg = left, 270 deg = down).

## Formulas

- **Target direction** (unit vector):
  `d = ( sin(ecc)*cos(angle), sin(ecc)*sin(angle), cos(ecc) )`
- **Target position**: `P = D * d`, where `D` = `render_distance_m` from the display
  profile. Every target centre is the same distance `D` from the eye.
- **Bounding diameter**: a target with angular diameter `size_deg` at distance `D` has
  world bounding-circle diameter `2 * D * tan(size_deg / 2)`. The silhouette radius must be
  measured in the asset pipeline and the mesh scaled so the bounding circle, not the mesh
  bounds, matches.
- **Screen projection**: a direction `d` lands at horizontal screen angle
  `h = atan(d.x / d.z)` and vertical screen angle `v = atan(d.y / d.z)`. A target of
  angular radius `r = size_deg / 2` around `d` has outermost extents `|h| + r` and `|v| + r`.

## FOV validation (SPEC section 11.4)

```
halfH = atan((width_cm / 2) / viewing_distance_cm)
halfV = atan((height_cm / 2) / viewing_distance_cm)
E = eccentricity_range_deg[1]
r = size_range_deg[1] / 2
m = edge_margin_deg
for each region centre c, for theta in {c - jitter, c + jitter} union {0,90,180,270 inside that interval}:
    h = atan(tan(E) * |cos theta|)
    v = atan(tan(E) * |sin theta|)
    require h + r + m <= halfH
    require v + r + m <= halfV
```
On failure, the message names the limiting axis and the largest eccentricity that would
fit on that axis: `E_max = atan( tan(half - r - m) / c_max )`, rounded down to 0.1 deg,
where `c_max` is the largest `|cos theta|` (horizontal) or `|sin theta|` (vertical) among
the candidates. Implemented in `Scripts/Core/Validation/DisplayValidation.cs`
(`CheckFov`), proven against the five required test profiles in SPEC 11.4's table
(`DisplayValidationTests.cs`).

## Cockpit clear-window check (SPEC section 11.6, math part)

Same candidates, `h`, `v` as the FOV check, compared against the cockpit's declared clear
window instead of the screen half-angles:
```
h + r + m <= (cos theta >= 0 ? right_deg : left_deg)
v + r + m <= (sin theta >= 0 ? up_deg : down_deg)
```
Implemented as `CheckCockpitWindow`. The PlayMode raycast half of this check (rendering the
real cockpit and firing rays at a grid of target positions) is deferred to the step that
first builds real cockpit geometry (SPEC section 22 step 9), since it needs assets that do
not exist yet.

## Destination body check (SPEC section 11.5, numeric part)

```
diameter_deg / 2 + clearance_deg <= central_exclusion_deg
diameter_deg <= max_diameter_deg
brightness <= max_brightness
```
Implemented as `CheckDestinationBody`. The measured-peak-luminance half of this check (SPEC
section 11.8's rendering method) is deferred to the step that first builds a real galaxy
environment (SPEC section 22 step 9), since it needs a rendered scene that does not exist
yet.

## Required geometry unit tests (SPEC section 5.1)

All implemented and passing in `VisualAngleTests.cs` / `test_geometry.py`:
`ecc = 0` points straight ahead; cardinal directions at `ecc = 5 deg` give the expected
signs and a 5 deg screen angle; the 45 deg diagonal gives equal `h` and `v`; a 1 deg target at
10 m has the expected bounding diameter; placing a target and recovering its eccentricity
round-trips to within 1e-9. The PlayMode pixel-rendering test is deferred alongside the
cockpit raycast test above, for the same reason (needs a real rendered scene).
