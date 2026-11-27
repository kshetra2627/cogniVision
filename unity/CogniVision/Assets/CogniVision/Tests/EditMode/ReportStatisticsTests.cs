using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using CogniVision.Core.Json;
using CogniVision.Analysis;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 23.1 golden fixture test: must match Python's
    /// test_metrics.py exactly, both built from testdata/report_fixture_01.json.</summary>
    public class ReportStatisticsTests
    {
        private static string FixturePath =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "report_fixture_01.json"));

        private static JsonValue LoadFixture() => JsonValue.Parse(File.ReadAllText(FixturePath));

        private static List<ReportStatistics.TrialRow> ParseTrials(JsonValue trialsArray)
        {
            var trials = new List<ReportStatistics.TrialRow>();
            foreach (var t in trialsArray.AsArray())
            {
                t.TryGet("reaction_time_ms", out var rt);
                trials.Add(new ReportStatistics.TrialRow
                {
                    Region = Get(t, "region").AsString(),
                    TrialValidity = Get(t, "trial_validity").AsString(),
                    ResponseValidity = Get(t, "response_validity").AsString(),
                    Detected = Get(t, "detected").AsBool(),
                    ReactionTimeMs = (rt != null && rt.Kind == JsonKind.Number) ? (int?)rt.AsNumber() : null,
                });
            }
            return trials;
        }

        private static JsonValue Get(JsonValue parent, string key)
        {
            parent.TryGet(key, out var value);
            return value;
        }

        private static decimal? AsDecimalOrNull(JsonValue value)
        {
            if (value == null || value.Kind != JsonKind.Number) return null;
            return (decimal)value.AsNumber();
        }

        [Test]
        public void GoldenFixture_MatchesHandComputedExpected()
        {
            var fixture = LoadFixture();
            var bands = Get(fixture, "bands");
            decimal higherMin = (decimal)Get(bands, "higher_min").AsNumber();
            decimal mixedMin = (decimal)Get(bands, "mixed_min").AsNumber();

            var trials = ParseTrials(Get(fixture, "trials"));
            var core = ReportStatistics.ComputeReportCore(trials, higherMin, mixedMin);

            var expected = Get(fixture, "expected");
            Assert.That(core.TotalTrials, Is.EqualTo((int)Get(expected, "total_trials").AsNumber()));
            Assert.That(core.ValidTrials, Is.EqualTo((int)Get(expected, "valid_trials").AsNumber()));
            Assert.That(core.DetectedTrials, Is.EqualTo((int)Get(expected, "detected_trials").AsNumber()));
            Assert.That(core.MissedTrials, Is.EqualTo((int)Get(expected, "missed_trials").AsNumber()));
            Assert.That(core.LateTrials, Is.EqualTo((int)Get(expected, "late_trials").AsNumber()));
            Assert.That(core.InvalidTrials, Is.EqualTo((int)Get(expected, "invalid_trials").AsNumber()));
            Assert.That((double)core.OverallDetectionRate.Value, Is.EqualTo(Get(expected, "overall_detection_rate").AsNumber()).Within(1e-9));
            Assert.That(core.MeanRtMs, Is.EqualTo((int)Get(expected, "mean_rt_ms").AsNumber()));
            Assert.That(core.MedianRtMs, Is.EqualTo((int)Get(expected, "median_rt_ms").AsNumber()));

            var expectedMissedPattern = Get(expected, "missed_pattern");
            Assert.That(core.MissedPattern.TotalNotDetected, Is.EqualTo((int)Get(expectedMissedPattern, "total_not_detected").AsNumber()));
            var expectedTopRegions = Get(expectedMissedPattern, "top_regions").AsArray();
            Assert.That(core.MissedPattern.TopRegions.Count, Is.EqualTo(expectedTopRegions.Count));
            for (int i = 0; i < expectedTopRegions.Count; i++)
            {
                Assert.That(core.MissedPattern.TopRegions[i], Is.EqualTo(expectedTopRegions[i].AsString()));
            }

            var expectedRegions = Get(expected, "regions").AsArray();
            Assert.That(core.Regions.Count, Is.EqualTo(expectedRegions.Count));
            for (int i = 0; i < expectedRegions.Count; i++)
            {
                var actual = core.Regions[i];
                var exp = expectedRegions[i];
                Assert.That(actual.Region, Is.EqualTo(Get(exp, "region").AsString()));
                Assert.That(actual.Trials, Is.EqualTo((int)Get(exp, "trials").AsNumber()));
                Assert.That(actual.Detected, Is.EqualTo((int)Get(exp, "detected").AsNumber()));
                Assert.That(actual.Missed, Is.EqualTo((int)Get(exp, "missed").AsNumber()));
                Assert.That(actual.Late, Is.EqualTo((int)Get(exp, "late").AsNumber()));
                Assert.That(actual.Band, Is.EqualTo(Get(exp, "band").AsString()));

                var expRate = AsDecimalOrNull(Get(exp, "detection_rate"));
                Assert.That(actual.DetectionRate, Is.EqualTo(expRate));
                var expShare = AsDecimalOrNull(Get(exp, "not_detected_share"));
                Assert.That(actual.NotDetectedShare, Is.EqualTo(expShare));

                var meanRtField = Get(exp, "mean_rt_ms");
                int? expMeanRt = (meanRtField != null && meanRtField.Kind == JsonKind.Number) ? (int?)meanRtField.AsNumber() : null;
                Assert.That(actual.MeanRtMs, Is.EqualTo(expMeanRt));
            }
        }

        [Test]
        public void Invariants_Hold()
        {
            var fixture = LoadFixture();
            var bands = Get(fixture, "bands");
            decimal higherMin = (decimal)Get(bands, "higher_min").AsNumber();
            decimal mixedMin = (decimal)Get(bands, "mixed_min").AsNumber();
            var trials = ParseTrials(Get(fixture, "trials"));
            var core = ReportStatistics.ComputeReportCore(trials, higherMin, mixedMin);

            Assert.That(core.TotalTrials, Is.EqualTo(core.DetectedTrials + core.MissedTrials + core.LateTrials + core.InvalidTrials));
            Assert.That(core.ValidTrials, Is.EqualTo(core.DetectedTrials + core.MissedTrials + core.LateTrials));

            int regionTrialSum = 0;
            foreach (var r in core.Regions) regionTrialSum += r.Trials;
            Assert.That(core.ValidTrials, Is.EqualTo(regionTrialSum));
        }

        [Test]
        public void NoValidTrials_GivesNullRate_NotZero()
        {
            var trials = new List<ReportStatistics.TrialRow>
            {
                new ReportStatistics.TrialRow { Region = "UL", TrialValidity = "invalid", ResponseValidity = "none", Detected = false, ReactionTimeMs = null },
            };
            var core = ReportStatistics.ComputeReportCore(trials, 0.8m, 0.6m);

            Assert.That(core.OverallDetectionRate, Is.Null);
            Assert.That(core.MeanRtMs, Is.Null);
            Assert.That(core.MedianRtMs, Is.Null);
            foreach (var region in core.Regions)
            {
                if (region.Trials == 0)
                {
                    Assert.That(region.DetectionRate, Is.Null);
                    Assert.That(region.Band, Is.EqualTo("none"));
                }
            }
        }

        [Test]
        public void RoundHalfToEven_MatchesPython()
        {
            Assert.That(ReportStatistics.RoundHalfEven(0.125m, 2), Is.EqualTo(0.12m));
            Assert.That(ReportStatistics.RoundHalfEven(0.135m, 2), Is.EqualTo(0.14m));
        }

        [Test]
        public void QualityFlag_MatchesSpecRule()
        {
            var ok = QualityFlagCalculator.ComputeQualityFlag(
                new QualityFlagCalculator.Inputs { TotalTrials = 50, InvalidTrials = 2, EarlyExit = false, FocusLosses = 2, StrayPresses = 20, LongHolds = 3 },
                0.10m, 2, 20, 3);
            Assert.That(ok, Is.EqualTo("ok"));

            var zeroTrials = QualityFlagCalculator.ComputeQualityFlag(
                new QualityFlagCalculator.Inputs { TotalTrials = 0 }, 0.10m, 2, 20, 3);
            Assert.That(zeroTrials, Is.EqualTo("invalid"));

            var warning = QualityFlagCalculator.ComputeQualityFlag(
                new QualityFlagCalculator.Inputs { TotalTrials = 50, FocusLosses = 3 }, 0.10m, 2, 20, 3);
            Assert.That(warning, Is.EqualTo("warning"));
        }
    }
}
