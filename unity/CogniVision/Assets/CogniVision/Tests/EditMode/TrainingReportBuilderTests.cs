using System.Collections.Generic;
using NUnit.Framework;
using CogniVision.Analysis;
using CogniVision.Core.Scheduling;
using static CogniVision.Analysis.TrainingReportBuilder;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.3: the training report's trials/detections-per-region and
    /// level-changes shape, and the explicit absence of bands/detection-map language.</summary>
    public class TrainingReportBuilderTests
    {
        private static TrainingTrialRow Row(string region, string validity, string responseValidity, bool detected) =>
            new TrainingTrialRow { Region = region, TrialValidity = validity, ResponseValidity = responseValidity, Detected = detected };

        [Test]
        public void CountsTrialsAndDetectionsPerRegion()
        {
            var trials = new List<TrainingTrialRow>
            {
                Row("UL", "valid", "valid", true),
                Row("UL", "valid", "none", false),
                Row("UL", "valid", "late", false),
                Row("U", "invalid", "none", false),
            };

            var core = ComputeTrainingReportCore(trials, new List<TrainingLevelChangeRecord>());

            Assert.That(core.TotalTrials, Is.EqualTo(4));
            Assert.That(core.ValidTrials, Is.EqualTo(3));
            Assert.That(core.InvalidTrials, Is.EqualTo(1));

            var ul = core.Regions.Find(r => r.Region == "UL");
            Assert.That(ul.Trials, Is.EqualTo(3));
            Assert.That(ul.Detected, Is.EqualTo(1));
            Assert.That(ul.Missed, Is.EqualTo(1));
            Assert.That(ul.Late, Is.EqualTo(1));

            var u = core.Regions.Find(r => r.Region == "U");
            Assert.That(u.Trials, Is.EqualTo(0), "the invalid trial must not count toward U's region stats");
        }

        [Test]
        public void IncludesAllCanonicalRegions_EvenWithNoTrials()
        {
            var core = ComputeTrainingReportCore(new List<TrainingTrialRow>(), new List<TrainingLevelChangeRecord>());
            Assert.That(core.Regions.Count, Is.EqualTo(8));
            CollectionAssert.AreEqual(new[] { "UL", "U", "UR", "R", "BR", "B", "BL", "L" },
                core.Regions.ConvertAll(r => r.Region));
        }

        [Test]
        public void CarriesLevelChanges_RegionOldNewReason()
        {
            var changes = new List<TrainingLevelChangeRecord>
            {
                new TrainingLevelChangeRecord("UL", 1, 2, "two consecutive valid detections"),
                new TrainingLevelChangeRecord("U", 2, 1, "missed trial"),
            };

            var core = ComputeTrainingReportCore(new List<TrainingTrialRow>(), changes);

            Assert.That(core.LevelChanges.Count, Is.EqualTo(2));
            Assert.That(core.LevelChanges[0].Region, Is.EqualTo("UL"));
            Assert.That(core.LevelChanges[0].OldLevel, Is.EqualTo(1));
            Assert.That(core.LevelChanges[0].NewLevel, Is.EqualTo(2));
            Assert.That(core.LevelChanges[0].Reason, Is.EqualTo("two consecutive valid detections"));
        }

        [Test]
        public void TrainingReportCore_HasNoBandOrDetectionMapProperty()
        {
            // SPEC 19.3: "No bands, no detection map" -- enforced structurally: the training
            // report type must never grow a "Band"/"DetectionMap" field. Reflection guard so
            // a future edit that re-adds one fails this test immediately.
            var type = typeof(TrainingReportCore);
            Assert.That(type.GetProperty("Band"), Is.Null);
            Assert.That(type.GetField("Band"), Is.Null);
            Assert.That(type.GetProperty("DetectionMap"), Is.Null);
            Assert.That(type.GetField("DetectionMap"), Is.Null);

            var regionType = typeof(TrainingRegionCount);
            Assert.That(regionType.GetField("Band"), Is.Null);
        }
    }
}
