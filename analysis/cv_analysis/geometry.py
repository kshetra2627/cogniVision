"""SPEC.md section 5.1 (G1-G7): the one geometry convention for placement, size, FOV checks,
cockpit checks, rendering and tests. Mirrored exactly in
unity/CogniVision/Assets/CogniVision/Scripts/Core/Geometry/VisualAngle.cs. Documented in
/docs/fov_formula.md.

Convention: eye point = camera position. Forward = camera forward axis through fixation.
Right = +x, up = +y, forward = +z.
"""
from __future__ import annotations

import math
from dataclasses import dataclass


@dataclass(frozen=True)
class Vec3:
    x: float
    y: float
    z: float


def target_direction(eccentricity_deg: float, angle_deg: float) -> Vec3:
    """G3: target direction unit vector from eccentricity (radial visual angle) and angle
    (direction around fixation, counter-clockwise from right)."""
    ecc = math.radians(eccentricity_deg)
    angle = math.radians(angle_deg)
    sin_ecc = math.sin(ecc)
    return Vec3(sin_ecc * math.cos(angle), sin_ecc * math.sin(angle), math.cos(ecc))


def target_position(eccentricity_deg: float, angle_deg: float, render_distance_m: float) -> Vec3:
    """G4: target position = render_distance_m * direction."""
    d = target_direction(eccentricity_deg, angle_deg)
    return Vec3(d.x * render_distance_m, d.y * render_distance_m, d.z * render_distance_m)


def bounding_diameter_m(size_deg: float, render_distance_m: float) -> float:
    """G5: bounding circle world diameter for a target of angular diameter size_deg at
    distance render_distance_m. 2 * D * tan(size_deg / 2)."""
    return 2.0 * render_distance_m * math.tan(math.radians(size_deg) / 2.0)


def screen_angles(direction: Vec3) -> tuple[float, float]:
    """G6: screen projection of a direction vector. h = atan(d.x / d.z),
    v = atan(d.y / d.z), both in degrees."""
    h = math.degrees(math.atan(direction.x / direction.z))
    v = math.degrees(math.atan(direction.y / direction.z))
    return h, v


def eccentricity_from_position(position: Vec3) -> float:
    """Round trip: the eccentricity (angle between a position and forward +z) recovered
    from a placed target position."""
    length = math.sqrt(position.x ** 2 + position.y ** 2 + position.z ** 2)
    if length == 0:
        return 0.0
    cos_ecc = max(-1.0, min(1.0, position.z / length))
    return math.degrees(math.acos(cos_ecc))
