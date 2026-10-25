using System;
using CogniVision.Core.Constants;

namespace CogniVision.Core.Geometry
{
    /// <summary>
    /// A pure 3D vector, independent of UnityEngine (Core is engine-free -- see SPEC.md
    /// section 0.1 rule 9: trial/geometry logic is plain C# so it can be unit-tested without
    /// Play mode).
    /// </summary>
    public readonly struct Vec3
    {
        public readonly double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
    }

    /// <summary>
    /// SPEC.md section 5.1 (G1-G7): the one geometry convention for placement, size, FOV
    /// checks, cockpit checks, rendering and tests. Mirrored exactly in
    /// analysis/cv_analysis/geometry.py. Documented in /docs/fov_formula.md.
    ///
    /// Convention: eye point = camera position. Forward = camera forward axis through
    /// fixation. Right = +x, up = +y, forward = +z. All angles are in degrees unless noted;
    /// internal math uses radians.
    /// </summary>
    public static class VisualAngle
    {
        private const double DegToRad = UnitConstants.DegToRad;
        private const double RadToDeg = UnitConstants.RadToDeg;

        /// <summary>G3: target direction unit vector from eccentricity (radial visual angle)
        /// and angle (direction around fixation, counter-clockwise from right).</summary>
        public static Vec3 TargetDirection(double eccentricityDeg, double angleDeg)
        {
            double ecc = eccentricityDeg * DegToRad;
            double angle = angleDeg * DegToRad;
            double sinEcc = Math.Sin(ecc);
            return new Vec3(
                sinEcc * Math.Cos(angle),
                sinEcc * Math.Sin(angle),
                Math.Cos(ecc));
        }

        /// <summary>G4: target position = renderDistanceM * direction. Every target centre is
        /// the same distance D from the eye.</summary>
        public static Vec3 TargetPosition(double eccentricityDeg, double angleDeg, double renderDistanceM)
        {
            var d = TargetDirection(eccentricityDeg, angleDeg);
            return new Vec3(d.X * renderDistanceM, d.Y * renderDistanceM, d.Z * renderDistanceM);
        }

        /// <summary>G5: bounding circle world diameter for a target of angular diameter
        /// sizeDeg at distance renderDistanceM. 2 * D * tan(sizeDeg / 2).</summary>
        public static double BoundingDiameterM(double sizeDeg, double renderDistanceM)
        {
            return 2.0 * renderDistanceM * Math.Tan((sizeDeg * DegToRad) / 2.0);
        }

        /// <summary>G6: screen projection of a direction vector. h = atan(d.x / d.z),
        /// v = atan(d.y / d.z), both in degrees.</summary>
        public static (double hDeg, double vDeg) ScreenAngles(Vec3 direction)
        {
            double h = Math.Atan(direction.X / direction.Z) * RadToDeg;
            double v = Math.Atan(direction.Y / direction.Z) * RadToDeg;
            return (h, v);
        }

        /// <summary>Round trip: the eccentricity (angle between a position and forward +z)
        /// recovered from a placed target position. Used by the round-trip test (SPEC 5.1).</summary>
        public static double EccentricityFromPosition(Vec3 position)
        {
            double length = Math.Sqrt(position.X * position.X + position.Y * position.Y + position.Z * position.Z);
            if (length == 0) return 0;
            double cosEcc = position.Z / length;
            cosEcc = Math.Max(-1.0, Math.Min(1.0, cosEcc));
            return Math.Acos(cosEcc) * RadToDeg;
        }
    }
}
