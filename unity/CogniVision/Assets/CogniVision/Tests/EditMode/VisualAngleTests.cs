using System;
using NUnit.Framework;
using CogniVision.Core.Geometry;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 5.1 "Required geometry unit tests".</summary>
    public class VisualAngleTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void ZeroEccentricity_PointsStraightAhead()
        {
            var d = VisualAngle.TargetDirection(0, 0);
            Assert.That(d.X, Is.EqualTo(0).Within(Tolerance));
            Assert.That(d.Y, Is.EqualTo(0).Within(Tolerance));
            Assert.That(d.Z, Is.EqualTo(1).Within(Tolerance));

            var p = VisualAngle.TargetPosition(0, 0, 10.0);
            Assert.That(p.X, Is.EqualTo(0).Within(Tolerance));
            Assert.That(p.Y, Is.EqualTo(0).Within(Tolerance));
            Assert.That(p.Z, Is.EqualTo(10.0).Within(Tolerance));
        }

        [TestCase(0.0)]
        [TestCase(90.0)]
        [TestCase(180.0)]
        [TestCase(270.0)]
        public void CardinalDirections_At5Deg_GiveExpectedSignsAndScreenAngle(double angleDeg)
        {
            const double ecc = 5.0;
            var d = VisualAngle.TargetDirection(ecc, angleDeg);
            var (h, v) = VisualAngle.ScreenAngles(d);

            switch ((int)angleDeg)
            {
                case 0: // right
                    Assert.That(d.X, Is.GreaterThan(0));
                    Assert.That(d.Y, Is.EqualTo(0).Within(Tolerance));
                    Assert.That(h, Is.EqualTo(ecc).Within(1e-6));
                    Assert.That(v, Is.EqualTo(0).Within(1e-6));
                    break;
                case 90: // up
                    Assert.That(d.X, Is.EqualTo(0).Within(Tolerance));
                    Assert.That(d.Y, Is.GreaterThan(0));
                    Assert.That(h, Is.EqualTo(0).Within(1e-6));
                    Assert.That(v, Is.EqualTo(ecc).Within(1e-6));
                    break;
                case 180: // left
                    Assert.That(d.X, Is.LessThan(0));
                    Assert.That(d.Y, Is.EqualTo(0).Within(Tolerance));
                    Assert.That(h, Is.EqualTo(-ecc).Within(1e-6));
                    Assert.That(v, Is.EqualTo(0).Within(1e-6));
                    break;
                case 270: // down
                    Assert.That(d.X, Is.EqualTo(0).Within(Tolerance));
                    Assert.That(d.Y, Is.LessThan(0));
                    Assert.That(h, Is.EqualTo(0).Within(1e-6));
                    Assert.That(v, Is.EqualTo(-ecc).Within(1e-6));
                    break;
            }
        }

        [Test]
        public void Diagonal45Deg_At5Deg_GivesEqualHAndV()
        {
            const double ecc = 5.0;
            var d = VisualAngle.TargetDirection(ecc, 45.0);
            var (h, v) = VisualAngle.ScreenAngles(d);

            double expected = Math.Atan(Math.Tan(ecc * Math.PI / 180.0) * Math.Cos(45.0 * Math.PI / 180.0)) * 180.0 / Math.PI;

            Assert.That(h, Is.EqualTo(expected).Within(1e-9));
            Assert.That(v, Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void TargetDiameter_1DegAt10m_MatchesFormula()
        {
            double diameter = VisualAngle.BoundingDiameterM(1.0, 10.0);
            double expected = 2.0 * 10.0 * Math.Tan(0.5 * Math.PI / 180.0);
            Assert.That(diameter, Is.EqualTo(expected).Within(1e-9));
        }

        [TestCase(0.0, 0.0)]
        [TestCase(5.0, 0.0)]
        [TestCase(5.0, 45.0)]
        [TestCase(5.0, 137.0)]
        [TestCase(7.0, 260.0)]
        public void RoundTrip_PlacingAndRecoveringEccentricity_MatchesOriginal(double eccDeg, double angleDeg)
        {
            var p = VisualAngle.TargetPosition(eccDeg, angleDeg, 10.0);
            double recovered = VisualAngle.EccentricityFromPosition(p);
            Assert.That(recovered, Is.EqualTo(eccDeg).Within(1e-9));
        }
    }
}
