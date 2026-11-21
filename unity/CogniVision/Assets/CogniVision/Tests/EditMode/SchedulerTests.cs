using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// SPEC.md section 22 Step 3 exit criteria: scheduler tests. Uses the JSON fixture in
    /// Tests/Fixtures/ (SPEC 0.3: "Temporary test fixtures ... live in Tests/Fixtures/ as
    /// JSON files ... production code never contains config values, even temporarily").
    /// </summary>
    public class SchedulerTests
    {
        private static readonly string[] CanonicalRegions = { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };

        private static JsonValue LoadFixture()
        {
            var path = Path.Combine(Application.dataPath, "CogniVision", "Tests", "Fixtures", "scheduler_test_config.json");
            return JsonValue.Parse(File.ReadAllText(path));
        }

        private static int TrialCount(JsonValue fixture) => (int)fixture.AsObject()["trial_count"].AsNumber();
        private static int MaxConsecutive(JsonValue fixture) => (int)fixture.AsObject()["max_consecutive_same_region"].AsNumber();
        private static int MaxReshuffleAttempts(JsonValue fixture) => (int)fixture.AsObject()["max_reshuffle_attempts"].AsNumber();

        [Test]
        public void RegionAllocation_50Trials_EachRegion6Or7()
        {
            var fixture = LoadFixture();
            var rng = new Pcg32(123, 1);
            var counts = RegionAllocator.AllocateCounts(TrialCount(fixture), CanonicalRegions, rng);

            Assert.That(counts.Values.Sum(), Is.EqualTo(TrialCount(fixture)));
            foreach (var count in counts.Values)
            {
                Assert.That(count, Is.InRange(6, 7));
            }
        }

        [Test]
        public void OrderedList_NoRunExceedsMaxConsecutive_AcrossManySeeds()
        {
            var fixture = LoadFixture();
            for (uint seed = 0; seed < 50; seed++)
            {
                var rng = new Pcg32(seed, 1);
                var counts = RegionAllocator.AllocateCounts(TrialCount(fixture), CanonicalRegions, rng);
                var ordered = RegionAllocator.BuildOrderedList(counts, CanonicalRegions, rng, MaxConsecutive(fixture), MaxReshuffleAttempts(fixture));

                Assert.That(ordered.Count, Is.EqualTo(TrialCount(fixture)));
                AssertNoRunExceeds(ordered, MaxConsecutive(fixture), seed);
            }
        }

        private static void AssertNoRunExceeds(List<string> ordered, int maxConsecutive, uint seed)
        {
            int run = 1;
            for (int i = 1; i < ordered.Count; i++)
            {
                run = ordered[i] == ordered[i - 1] ? run + 1 : 1;
                Assert.That(run, Is.LessThanOrEqualTo(maxConsecutive), $"seed={seed}, run of {run} at index {i}");
            }
        }

        [Test]
        public void FullSequence_SameSeed_IsFullyDeterministic()
        {
            var fixture = LoadFixture();
            var seqA = GenerateFullSequence(fixture, 555);
            var seqB = GenerateFullSequence(fixture, 555);

            Assert.That(seqA.Count, Is.EqualTo(seqB.Count));
            for (int i = 0; i < seqA.Count; i++)
            {
                Assert.That(seqA[i].Region, Is.EqualTo(seqB[i].Region));
                Assert.That(seqA[i].AngleDeg, Is.EqualTo(seqB[i].AngleDeg));
                Assert.That(seqA[i].EccentricityDeg, Is.EqualTo(seqB[i].EccentricityDeg));
                Assert.That(seqA[i].SizeDeg, Is.EqualTo(seqB[i].SizeDeg));
                Assert.That(seqA[i].Brightness, Is.EqualTo(seqB[i].Brightness));
                Assert.That(seqA[i].ExposureMs, Is.EqualTo(seqB[i].ExposureMs));
                Assert.That(seqA[i].InterTrialIntervalMs, Is.EqualTo(seqB[i].InterTrialIntervalMs));
                Assert.That(seqA[i].AsteroidId, Is.EqualTo(seqB[i].AsteroidId));
            }
        }

        [Test]
        public void StimulusValues_StayWithinConfiguredRanges()
        {
            var fixture = LoadFixture();
            var seq = GenerateFullSequence(fixture, 777);

            var eccRange = fixture.AsObject()["eccentricity_range_deg"].AsArray();
            var sizeRange = fixture.AsObject()["size_range_deg"].AsArray();
            var brightnessRange = fixture.AsObject()["brightness_range"].AsArray();
            var exposureRange = fixture.AsObject()["exposure_ms_range"].AsArray();
            var itiRange = fixture.AsObject()["inter_trial_interval_ms"].AsArray();

            foreach (var t in seq)
            {
                Assert.That(t.EccentricityDeg, Is.InRange(eccRange[0].AsNumber(), eccRange[1].AsNumber()));
                Assert.That(t.SizeDeg, Is.InRange(sizeRange[0].AsNumber(), sizeRange[1].AsNumber()));
                Assert.That(t.Brightness, Is.InRange(brightnessRange[0].AsNumber(), brightnessRange[1].AsNumber()));
                Assert.That(t.ExposureMs, Is.InRange((int)exposureRange[0].AsNumber(), (int)exposureRange[1].AsNumber()));
                Assert.That(t.InterTrialIntervalMs, Is.InRange((int)itiRange[0].AsNumber(), (int)itiRange[1].AsNumber()));
                Assert.That(t.AngleDeg, Is.InRange(0.0, 360.0));
                StringAssert.StartsWith("asteroid_0", t.AsteroidId);
            }
        }

        [Test]
        public void SceneSeed_DiffersPerGalaxy_ButStream1NeverTakesGalaxyAsInput()
        {
            // SPEC 6.1: "Changing galaxy, rocket skin or scene_seed never changes any
            // stream-1 value." Stream 1 (region order, stimulus values) is constructed from
            // random_seed alone -- StimulusSequenceGenerator and RegionAllocator have no
            // galaxy_id parameter at all, so this holds by construction. What does vary with
            // galaxy is scene_seed (streams 2-4), confirmed different per galaxy here.
            const uint randomSeed = 4242;
            long sceneSeedA = SceneSeed.Derive(randomSeed, "lunar_frontier");
            long sceneSeedB = SceneSeed.Derive(randomSeed, "crystal_expanse");
            Assert.That(sceneSeedA, Is.Not.EqualTo(sceneSeedB));
        }

        private static List<TrialStimulus> GenerateFullSequence(JsonValue fixture, uint seed)
        {
            var rng = new Pcg32(seed, 1);
            var counts = RegionAllocator.AllocateCounts(TrialCount(fixture), CanonicalRegions, rng);
            var ordered = RegionAllocator.BuildOrderedList(counts, CanonicalRegions, rng, MaxConsecutive(fixture), MaxReshuffleAttempts(fixture));

            var eccRange = fixture.AsObject()["eccentricity_range_deg"].AsArray();
            var sizeRange = fixture.AsObject()["size_range_deg"].AsArray();
            var brightnessRange = fixture.AsObject()["brightness_range"].AsArray();
            var exposureRange = fixture.AsObject()["exposure_ms_range"].AsArray();
            var itiRange = fixture.AsObject()["inter_trial_interval_ms"].AsArray();
            double jitter = fixture.AsObject()["angular_jitter_deg"].AsNumber();

            return StimulusSequenceGenerator.Generate(
                ordered, rng,
                new[] { eccRange[0].AsNumber(), eccRange[1].AsNumber() },
                new[] { sizeRange[0].AsNumber(), sizeRange[1].AsNumber() },
                new[] { brightnessRange[0].AsNumber(), brightnessRange[1].AsNumber() },
                new[] { (int)exposureRange[0].AsNumber(), (int)exposureRange[1].AsNumber() },
                new[] { (int)itiRange[0].AsNumber(), (int)itiRange[1].AsNumber() },
                jitter);
        }
    }
}
