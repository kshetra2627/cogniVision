"""SPEC.md section 0.3: unit conversions and mathematical constants (1000 ms per s,
degrees<->radians, pi). Deliberately compile-time, excluded from check_hardcoding.py.
Mirrored in
unity/CogniVision/Assets/CogniVision/Scripts/Core/Constants/UnitConstants.cs.
"""
import math

MILLISECONDS_PER_SECOND = 1000

# SPEC.md section 5.1 R1/G6: each of the 8 canonical regions spans a 45-degree sector.
REGION_SECTOR_DEG = 45.0

# Full turn, used for angle wraparound.
FULL_TURN_DEG = 360.0

# Axis angles (right/up/left/down).
AXIS_ANGLES_DEG = (0.0, 90.0, 180.0, 270.0)

# SPEC.md section 5.1 table: canonical region center angles, counter-clockwise from right.
REGION_CENTER_UL = 135.0
REGION_CENTER_U = 90.0
REGION_CENTER_UR = 45.0
REGION_CENTER_R = 0.0
REGION_CENTER_BR = 315.0
REGION_CENTER_B = 270.0
REGION_CENTER_BL = 225.0
REGION_CENTER_L = 180.0

# SPEC.md section 11.4: the failing-eccentricity message is rounded down to this precision.
FOV_MESSAGE_ROUNDING_STEPS_PER_DEGREE = 10.0

PI = math.pi
