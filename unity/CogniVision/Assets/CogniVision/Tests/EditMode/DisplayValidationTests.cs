using NUnit.Framework;
using CogniVision.Core.Validation;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 11.4 "Required test profiles" table, using the section 3.1
    /// default config values: eccentricity_range_deg[1]=7, size_range_deg[1]=1.0 (r=0.5),
    /// edge_margin_deg=2, angular_jitter_deg=20.</summary>
    public class DisplayValidationTests
    {
        private const double EccMax = 7.0;
        private const double SizeMax = 1.0;
        private const double EdgeMargin = 2.0;
        private const double Jitter = 20.0;

        [TestCase(29.4, 16.6, 40.0, TestName = "Small_13_3in_Passes")]
        [TestCase(34.5, 19.4, 50.0, TestName = "Typical_15_6in_Passes")]
        [TestCase(38.2, 21.5, 60.0, TestName = "Large_17_3in_Passes")]
        public void FovCheck_PassingProfiles(double widthCm, double heightCm, double distanceCm)
        {
            var result = DisplayValidation.CheckFov(widthCm, heightCm, distanceCm, EccMax, SizeMax, EdgeMargin, Jitter);
            Assert.That(result.Passed, Is.True, result.FailureMessage);
        }

        [Test]
        public void FovCheck_Small13_3in_Far_FailsVerticalWithExpectedMessage()
        {
            var result = DisplayValidation.CheckFov(29.4, 16.6, 60.0, EccMax, SizeMax, EdgeMargin, Jitter);
            Assert.That(result.Passed, Is.False);
            Assert.That(result.FailureMessage, Does.Contain("vertical"));
            Assert.That(result.FailureMessage, Does.Contain("5.3"));
        }

        [Test]
        public void AspectRatioCheck_Mismatch_Fails()
        {
            var result = DisplayValidation.CheckAspectRatio(34.5, 25.0, 1920, 1080, 0.02);
            Assert.That(result.Passed, Is.False);
            Assert.That(result.FailureMessage, Does.Contain("aspect"));
        }

        [Test]
        public void AspectRatioCheck_Matching_Passes()
        {
            // 34.5/19.4 physical aspect close to a standard 16:9 pixel aspect.
            var result = DisplayValidation.CheckAspectRatio(34.5, 19.4, 1920, 1080, 0.02);
            Assert.That(result.Passed, Is.True, result.FailureMessage);
        }

        [Test]
        public void CockpitWindowCheck_TypicalProfile_Passes()
        {
            // laptop_display_default.json cockpit_window values (Step 9 visual-quality pass,
            // 2026-12-03: shrunk from 18.5/10.5 to just above the ~9.5-degree minimum the
            // assessment field actually needs, so the cockpit frame is visible -- see
            // DECISIONS.md).
            var result = DisplayValidation.CheckCockpitWindow(10.5, 10.5, 9.7, 9.7, EccMax, SizeMax, EdgeMargin, Jitter);
            Assert.That(result.Passed, Is.True, result.FailureMessage);
        }

        [Test]
        public void CockpitWindowCheck_TooNarrow_Fails()
        {
            var result = DisplayValidation.CheckCockpitWindow(2.0, 2.0, 2.0, 2.0, EccMax, SizeMax, EdgeMargin, Jitter);
            Assert.That(result.Passed, Is.False);
        }

        [Test]
        public void DestinationBodyCheck_WithinLimits_Passes()
        {
            // central_exclusion_deg=2, scene_limits.destination_body: max_diameter_deg=2.5, max_brightness=0.25, clearance_deg=0.5
            var result = DisplayValidation.CheckDestinationBody(
                diameterDeg: 2.0, brightness: 0.2,
                centralExclusionDeg: 2.0, clearanceDeg: 0.5, maxDiameterDeg: 2.5, maxBrightness: 0.25);
            Assert.That(result.Passed, Is.True, result.FailureMessage);
        }

        [Test]
        public void DestinationBodyCheck_TooLargeForCentralExclusion_Fails()
        {
            var result = DisplayValidation.CheckDestinationBody(
                diameterDeg: 3.5, brightness: 0.2,
                centralExclusionDeg: 2.0, clearanceDeg: 0.5, maxDiameterDeg: 2.5, maxBrightness: 0.25);
            Assert.That(result.Passed, Is.False);
        }

        [Test]
        public void DestinationBodyCheck_TooBright_Fails()
        {
            var result = DisplayValidation.CheckDestinationBody(
                diameterDeg: 2.0, brightness: 0.3,
                centralExclusionDeg: 2.0, clearanceDeg: 0.5, maxDiameterDeg: 2.5, maxBrightness: 0.25);
            Assert.That(result.Passed, Is.False);
        }
    }
}
