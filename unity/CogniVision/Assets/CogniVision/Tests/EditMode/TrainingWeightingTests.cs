using System.Collections.Generic;
using NUnit.Framework;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.2 region-weight formula (section 22 Step 14 exit criteria
    /// item e), and PCG32-driven weighted draw (item f).</summary>
    public class TrainingWeightingTests
    {
        private static TrainingWeighting.RegionInput Input(string region, double? rate, string status = null) =>
            new TrainingWeighting.RegionInput { Region = region, DetectionRate = rate, ConfirmationStatus = status };

        [Test]
        public void NoEligiblePriorSession_AllRegionsWeightedEqually()
        {
            var weights = TrainingWeighting.EqualWeights();
            foreach (var region in TrainingWeighting.CanonicalRegions)
            {
                Assert.That(weights[region], Is.EqualTo(1.0));
            }
        }

        [Test]
        public void WeightFormula_IsOneMinusDetectionRate()
        {
            var inputs = new List<TrainingWeighting.RegionInput>
            {
                Input("UL", 0.9), Input("U", 0.5), Input("UR", 0.0), Input("R", 1.0),
                Input("BR", 0.9), Input("B", 0.9), Input("BL", 0.9), Input("L", 0.9),
            };
            var weights = TrainingWeighting.ComputeWeights(inputs, confirmedRegionMultiplier: 1.5, minRegionWeightFraction: 0.05);

            Assert.That(weights["UL"], Is.EqualTo(0.1).Within(1e-9));
            Assert.That(weights["U"], Is.EqualTo(0.5).Within(1e-9));
            Assert.That(weights["UR"], Is.EqualTo(1.0).Within(1e-9));
            // R's raw weight (0.0) floors to 0.05 * max(1.0) = 0.05.
            Assert.That(weights["R"], Is.EqualTo(0.05).Within(1e-9));
        }

        [Test]
        public void NullRateRegion_UsesEqualWeightFallbackOfOne()
        {
            var inputs = new List<TrainingWeighting.RegionInput>
            {
                Input("UL", null), Input("U", 0.9), Input("UR", 0.9), Input("R", 0.9),
                Input("BR", 0.9), Input("B", 0.9), Input("BL", 0.9), Input("L", 0.9),
            };
            var weights = TrainingWeighting.ComputeWeights(inputs, confirmedRegionMultiplier: 1.5, minRegionWeightFraction: 0.05);

            Assert.That(weights["UL"], Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void ConfirmedRegion_WeightMultipliedByConfiguredMultiplier()
        {
            var inputs = new List<TrainingWeighting.RegionInput>
            {
                Input("UL", 0.5, "CONFIRMED"), Input("U", 0.9), Input("UR", 0.9), Input("R", 0.9),
                Input("BR", 0.9), Input("B", 0.9), Input("BL", 0.9), Input("L", 0.9),
            };
            var weights = TrainingWeighting.ComputeWeights(inputs, confirmedRegionMultiplier: 1.5, minRegionWeightFraction: 0.05);

            // 0.5 raw * 1.5 multiplier = 0.75.
            Assert.That(weights["UL"], Is.EqualTo(0.75).Within(1e-9));
        }

        [Test]
        public void EveryWeight_FlooredAtMinFractionOfMax()
        {
            var inputs = new List<TrainingWeighting.RegionInput>
            {
                Input("UL", 1.0), // raw weight 0.0
                Input("U", 0.0), Input("UR", 0.0), Input("R", 0.0),
                Input("BR", 0.0), Input("B", 0.0), Input("BL", 0.0), Input("L", 0.0),
            };
            var weights = TrainingWeighting.ComputeWeights(inputs, confirmedRegionMultiplier: 1.5, minRegionWeightFraction: 0.05);

            // max weight is 1.0 (the seven regions at rate 0.0); floor = 0.05.
            Assert.That(weights["UL"], Is.EqualTo(0.05).Within(1e-9));
            Assert.That(weights["U"], Is.EqualTo(1.0).Within(1e-9));
        }

        [Test]
        public void DrawRegion_IsPcg32Driven_SameSeedSameSequence()
        {
            var weights = TrainingWeighting.EqualWeights();
            var a = new Pcg32(777, 5);
            var b = new Pcg32(777, 5);

            var seqA = new List<string>();
            var seqB = new List<string>();
            for (int i = 0; i < 50; i++)
            {
                seqA.Add(TrainingWeighting.DrawRegion(weights, a));
                seqB.Add(TrainingWeighting.DrawRegion(weights, b));
            }

            Assert.That(seqA, Is.EqualTo(seqB));
        }

        [Test]
        public void DrawRegion_NeverDrawsAZeroWeightRegion()
        {
            var weights = new Dictionary<string, double>();
            foreach (var r in TrainingWeighting.CanonicalRegions) weights[r] = 0.0;
            weights["U"] = 1.0;

            var rng = new Pcg32(123, 5);
            for (int i = 0; i < 200; i++)
            {
                Assert.That(TrainingWeighting.DrawRegion(weights, rng), Is.EqualTo("U"));
            }
        }
    }
}
