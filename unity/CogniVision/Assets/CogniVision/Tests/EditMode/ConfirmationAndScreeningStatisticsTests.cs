using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using CogniVision.Core.Json;
using CogniVision.Analysis;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 23.1 golden fixture tests: must match Python's
    /// test_confirmation.py and test_screening.py exactly, both built from
    /// testdata/confirmation_fixture_01.json and testdata/screening_fixture_01.json.
    /// Only `per_eye_cases` from the screening fixture are covered here --
    /// `visit_cases` test the between-eye/visit-level combination function, which is
    /// explicitly Step 13 scope (SPEC section 22), not Step 10.</summary>
    public class ConfirmationAndScreeningStatisticsTests
    {
        private static string TestDataPath(string fileName) =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", fileName));

        private static JsonValue LoadFixture(string fileName) => JsonValue.Parse(File.ReadAllText(TestDataPath(fileName)));

        private static JsonValue Get(JsonValue parent, string key)
        {
            parent.TryGet(key, out var value);
            return value;
        }

        // ---- confirmation_fixture_01.json ------------------------------------------------

        [Test]
        public void ConfirmationFixture_MatchesHandComputedExpected()
        {
            var fixture = LoadFixture("confirmation_fixture_01.json");
            int confirmMinNotDetected = (int)Get(Get(fixture, "config"), "confirm_min_not_detected").AsNumber();

            var trials = new List<ReportStatistics.ConfirmationTrialRow>();
            foreach (var t in Get(fixture, "confirmation_and_control_trials").AsArray())
            {
                trials.Add(new ReportStatistics.ConfirmationTrialRow
                {
                    Region = Get(t, "region").AsString(),
                    Phase = Get(t, "phase").AsString(),
                    TrialValidity = Get(t, "trial_validity").AsString(),
                    Detected = Get(t, "detected").AsBool(),
                });
            }

            var result = ReportStatistics.ComputeConfirmationResults(trials, confirmMinNotDetected);
            var expected = Get(Get(fixture, "expected"), "confirmation_results");

            Assert.That(result, Is.Not.Null);
            var expectedRegions = Get(expected, "regions").AsArray();
            Assert.That(result.Regions.Count, Is.EqualTo(expectedRegions.Count));
            for (int i = 0; i < expectedRegions.Count; i++)
            {
                var actual = result.Regions[i];
                var exp = expectedRegions[i];
                Assert.That(actual.Region, Is.EqualTo(Get(exp, "region").AsString()));
                Assert.That(actual.Flagged, Is.EqualTo(Get(exp, "flagged").AsBool()));
                Assert.That(actual.ConfirmationTrials, Is.EqualTo((int)Get(exp, "confirmation_trials").AsNumber()));
                Assert.That(actual.Detected, Is.EqualTo((int)Get(exp, "detected").AsNumber()));
                Assert.That(actual.NotDetected, Is.EqualTo((int)Get(exp, "not_detected").AsNumber()));
                Assert.That(actual.Status, Is.EqualTo(Get(exp, "status").AsString()));
            }

            Assert.That(result.ControlTrialsShown, Is.EqualTo((int)Get(expected, "control_trials_shown").AsNumber()));
            Assert.That(result.ControlTrialsDetected, Is.EqualTo((int)Get(expected, "control_trials_detected").AsNumber()));
        }

        [Test]
        public void ConfirmationResults_NullWhenNoConfirmationTrialExists()
        {
            var trials = new List<ReportStatistics.ConfirmationTrialRow>
            {
                new ReportStatistics.ConfirmationTrialRow { Region = "U", Phase = "control", TrialValidity = "valid", Detected = true },
            };
            var result = ReportStatistics.ComputeConfirmationResults(trials, 3);
            Assert.That(result, Is.Null);
        }

        // ---- screening_fixture_01.json: per_eye_cases only -------------------------------
        // visit_cases test compute_visit_screening / the between-eye check, which is Step
        // 13 scope (SPEC section 22: "the dashboard screening-result card and the
        // between-eye/visit combination function go into Step 13"), not implemented here.

        [Test]
        public void ScreeningFixture_PerEyeCases_MatchHandComputedExpected()
        {
            var fixture = LoadFixture("screening_fixture_01.json");
            var thresholds = Get(fixture, "thresholds");
            decimal hemifieldDiffMin = (decimal)Get(thresholds, "hemifield_diff_min").AsNumber();
            int minTrialsPerHalf = (int)Get(thresholds, "min_trials_per_half").AsNumber();
            decimal overallRateMin = (decimal)Get(thresholds, "overall_rate_min").AsNumber();
            decimal minEngagementRate = (decimal)Get(thresholds, "min_engagement_rate").AsNumber();

            var cases = Get(fixture, "per_eye_cases").AsArray();
            foreach (var testCase in cases)
            {
                string caseName = Get(testCase, "case").AsString();
                var input = Get(testCase, "input");

                string qualityFlag = Get(input, "quality_flag").AsString();
                var confirmationStatuses = new List<ReportStatistics.ConfirmationStatusInput>();
                foreach (var c in Get(input, "confirmation_statuses").AsArray())
                {
                    confirmationStatuses.Add(new ReportStatistics.ConfirmationStatusInput
                    {
                        Region = Get(c, "region").AsString(),
                        Status = Get(c, "status").AsString(),
                    });
                }

                decimal? upperRate = AsDecimalOrNull(Get(input, "upper_rate"));
                decimal? lowerRate = AsDecimalOrNull(Get(input, "lower_rate"));
                int validTrialsUpper = (int)Get(input, "valid_trials_upper").AsNumber();
                int validTrialsLower = (int)Get(input, "valid_trials_lower").AsNumber();
                decimal? overallRate = AsDecimalOrNull(Get(input, "overall_rate"));
                int controlTrialsShown = (int)(Get(input, "control_trials_shown")?.AsNumber() ?? 0);
                int controlTrialsDetected = (int)(Get(input, "control_trials_detected")?.AsNumber() ?? 0);

                var result = ReportStatistics.ComputePerEyeScreening(
                    qualityFlag, confirmationStatuses, upperRate, lowerRate,
                    validTrialsUpper, validTrialsLower, overallRate,
                    hemifieldDiffMin, minTrialsPerHalf, overallRateMin,
                    controlTrialsShown, controlTrialsDetected, minEngagementRate);

                var expected = Get(testCase, "expected");
                Assert.That(result.Result, Is.EqualTo(Get(expected, "result").AsString()), $"case: {caseName}");

                var expectedReasons = Get(expected, "reasons").AsArray();
                Assert.That(result.Reasons.Count, Is.EqualTo(expectedReasons.Count), $"case: {caseName}");
                for (int i = 0; i < expectedReasons.Count; i++)
                {
                    Assert.That(result.Reasons[i], Is.EqualTo(expectedReasons[i].AsString()), $"case: {caseName}, reason index {i}");
                }
            }
        }

        private static decimal? AsDecimalOrNull(JsonValue value)
        {
            if (value == null || value.Kind != JsonKind.Number) return null;
            return (decimal)value.AsNumber();
        }

        // ---- screening_fixture_01.json: visit_cases [v2.13, Step 13] ---------------------
        // The between-eye check / visit-level combination function. Must match Python's
        // test_visit_screening_golden_fixture exactly.

        private static ReportStatistics.EyeScreeningResult EyeResultFromJson(JsonValue data)
        {
            if (data == null || data.Kind == JsonKind.Null) return null;
            var reasons = new List<string>();
            foreach (var r in Get(data, "reasons").AsArray()) reasons.Add(r.AsString());
            return new ReportStatistics.EyeScreeningResult
            {
                Result = Get(data, "result").AsString(),
                Reasons = reasons,
                OverallRate = AsDecimalOrNull(Get(data, "overall_rate")),
            };
        }

        [Test]
        public void ScreeningFixture_VisitCases_MatchHandComputedExpected()
        {
            var fixture = LoadFixture("screening_fixture_01.json");
            decimal betweenEyeDiffMin = (decimal)Get(Get(fixture, "thresholds"), "between_eye_diff_min").AsNumber();

            var cases = Get(fixture, "visit_cases").AsArray();
            foreach (var testCase in cases)
            {
                string caseName = Get(testCase, "case").AsString();
                bool withinWindow = Get(testCase, "within_visit_window").AsBool();
                var left = EyeResultFromJson(Get(testCase, "left_eye"));
                var right = EyeResultFromJson(Get(testCase, "right_eye"));

                testCase.TryGet("expected", out var expected);
                if (expected != null)
                {
                    var fromRight = ReportStatistics.ComputeVisitScreening(right, left, withinWindow, betweenEyeDiffMin);
                    Assert.That(fromRight.Result, Is.EqualTo(Get(expected, "result").AsString()), $"case: {caseName}");
                    var expReasons = Get(expected, "reasons").AsArray();
                    Assert.That(fromRight.Reasons.Count, Is.EqualTo(expReasons.Count), $"case: {caseName}");
                    for (int i = 0; i < expReasons.Count; i++)
                        Assert.That(fromRight.Reasons[i], Is.EqualTo(expReasons[i].AsString()), $"case: {caseName}, reason {i}");

                    if (left != null)
                    {
                        var fromLeft = ReportStatistics.ComputeVisitScreening(left, right, withinWindow, betweenEyeDiffMin);
                        Assert.That(fromLeft.Result, Is.EqualTo(Get(expected, "result").AsString()), $"case (symmetry): {caseName}");
                    }
                }
                else
                {
                    var expectedLeft = Get(testCase, "expected_left");
                    var expectedRight = Get(testCase, "expected_right");

                    var resultLeft = ReportStatistics.ComputeVisitScreening(left, right, withinWindow, betweenEyeDiffMin);
                    Assert.That(resultLeft.Result, Is.EqualTo(Get(expectedLeft, "result").AsString()), $"case: {caseName}");

                    var resultRight = ReportStatistics.ComputeVisitScreening(right, left, withinWindow, betweenEyeDiffMin);
                    Assert.That(resultRight.Result, Is.EqualTo(Get(expectedRight, "result").AsString()), $"case: {caseName}");
                }
            }
        }
    }
}
