"""SPEC.md section 5.1 "Required geometry unit tests", Python mirror of VisualAngleTests.cs."""
import math

import pytest

from cv_analysis import geometry as geo

TOL = 1e-9


def test_zero_eccentricity_points_straight_ahead():
    d = geo.target_direction(0, 0)
    assert d.x == pytest.approx(0, abs=TOL)
    assert d.y == pytest.approx(0, abs=TOL)
    assert d.z == pytest.approx(1, abs=TOL)

    p = geo.target_position(0, 0, 10.0)
    assert p.x == pytest.approx(0, abs=TOL)
    assert p.y == pytest.approx(0, abs=TOL)
    assert p.z == pytest.approx(10.0, abs=TOL)


@pytest.mark.parametrize("angle_deg", [0.0, 90.0, 180.0, 270.0])
def test_cardinal_directions_at_5deg(angle_deg):
    ecc = 5.0
    d = geo.target_direction(ecc, angle_deg)
    h, v = geo.screen_angles(d)

    if angle_deg == 0:
        assert d.x > 0
        assert d.y == pytest.approx(0, abs=TOL)
        assert h == pytest.approx(ecc, abs=1e-6)
        assert v == pytest.approx(0, abs=1e-6)
    elif angle_deg == 90:
        assert d.x == pytest.approx(0, abs=TOL)
        assert d.y > 0
        assert h == pytest.approx(0, abs=1e-6)
        assert v == pytest.approx(ecc, abs=1e-6)
    elif angle_deg == 180:
        assert d.x < 0
        assert d.y == pytest.approx(0, abs=TOL)
        assert h == pytest.approx(-ecc, abs=1e-6)
        assert v == pytest.approx(0, abs=1e-6)
    elif angle_deg == 270:
        assert d.x == pytest.approx(0, abs=TOL)
        assert d.y < 0
        assert h == pytest.approx(0, abs=1e-6)
        assert v == pytest.approx(-ecc, abs=1e-6)


def test_diagonal_45deg_at_5deg_gives_equal_h_and_v():
    ecc = 5.0
    d = geo.target_direction(ecc, 45.0)
    h, v = geo.screen_angles(d)
    expected = math.degrees(math.atan(math.tan(math.radians(ecc)) * math.cos(math.radians(45.0))))
    assert h == pytest.approx(expected, abs=1e-9)
    assert v == pytest.approx(expected, abs=1e-9)


def test_target_diameter_1deg_at_10m():
    diameter = geo.bounding_diameter_m(1.0, 10.0)
    expected = 2.0 * 10.0 * math.tan(math.radians(0.5))
    assert diameter == pytest.approx(expected, abs=1e-9)


@pytest.mark.parametrize("ecc_deg,angle_deg", [(0.0, 0.0), (5.0, 0.0), (5.0, 45.0), (5.0, 137.0), (7.0, 260.0)])
def test_round_trip_eccentricity(ecc_deg, angle_deg):
    p = geo.target_position(ecc_deg, angle_deg, 10.0)
    recovered = geo.eccentricity_from_position(p)
    assert recovered == pytest.approx(ecc_deg, abs=1e-9)
