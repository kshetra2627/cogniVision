using System.Collections.Generic;
using NUnit.Framework;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 13.4/22 Step 13: proves the three Dashboard view-models
    /// (merged from the 2026-12-08/09 parallel-worktree build) actually turn a realistic
    /// report_json shape -- matching analysis/cv_analysis/report.py's build_report output
    /// field-for-field -- into the model the UI controllers render. No Unity scene/GameObject
    /// involved; pure data-shape tests.</summary>
    public class DashboardViewModelTests
    {
        private static JsonValue Report()
        {
            string json = $@"{{
                ""platform"": ""laptop_display"",
                ""eye"": ""left"",
                ""quality_flag"": ""ok"",
                ""total_trials"": 16,
                ""valid_trials"": 15,
                ""detected_trials"": 10,
                ""missed_trials"": 3,
                ""late_trials"": 2,
                ""invalid_trials"": 1,
                ""overall_detection_rate"": 0.6667,
                ""mean_rt_ms"": 545,
                ""median_rt_ms"": 525,
                ""regions"": [
                    {{ ""region"": ""UL"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 1, ""late"": 0 }},
                    {{ ""region"": ""U"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 }},
                    {{ ""region"": ""UR"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 0, ""late"": 1 }},
                    {{ ""region"": ""R"",  ""detection_rate"": 0.0, ""band"": ""lower"", ""missed"": 2, ""late"": 0 }},
                    {{ ""region"": ""BR"", ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 }},
                    {{ ""region"": ""B"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 }},
                    {{ ""region"": ""BL"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 0, ""late"": 1 }},
                    {{ ""region"": ""L"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 }}
                ],
                ""detection_map"": [
                    {{ ""region"": ""UL"", ""value"": 0.5, ""band"": ""lower"" }},
                    {{ ""region"": ""U"",  ""value"": 1.0, ""band"": ""higher"" }},
                    {{ ""region"": ""UR"", ""value"": 0.5, ""band"": ""lower"" }},
                    {{ ""region"": ""R"",  ""value"": 0.0, ""band"": ""lower"" }},
                    {{ ""region"": ""BR"", ""value"": 1.0, ""band"": ""higher"" }},
                    {{ ""region"": ""B"",  ""value"": 1.0, ""band"": ""higher"" }},
                    {{ ""region"": ""BL"", ""value"": 0.5, ""band"": ""lower"" }},
                    {{ ""region"": ""L"",  ""value"": 1.0, ""band"": ""higher"" }}
                ],
                ""missed_pattern"": {{ ""total_not_detected"": 5, ""top_regions"": [""R""] }},
                ""confirmation_results"": null,
                ""screening"": {{ ""result"": ""NO_FURTHER_TESTS_INDICATED"", ""reasons"": [] }}
            }}";
            return JsonValue.Parse(json);
        }

        [Test]
        public void Build_WithoutFellowEye_HasOnlyThisEyeCard()
        {
            var model = ResultsDashboardViewModel.Build(Report(), null, withinVisitWindow: false, betweenEyeDiffMin: 0.15m,
                missionCompleted: true, missionStatusKnown: true, reportFailed: false);

            Assert.That(model.ThisEyeCard, Is.Not.Null);
            Assert.That(model.ThisEyeCard.Result, Is.EqualTo("NO_FURTHER_TESTS_INDICATED"));
            Assert.That(model.VisitCard, Is.Null);
            Assert.That(model.Eye, Is.EqualTo("left"));
            Assert.That(model.Mission, Is.EqualTo(ResultsDashboardViewModel.MissionBadge.Complete));
            Assert.That(model.Quality, Is.EqualTo(ResultsDashboardViewModel.QualityBadge.Ok));
            Assert.That(model.Report, Is.EqualTo(ResultsDashboardViewModel.ReportBadge.Ready));
            Assert.That(model.ShowLaptopBanner, Is.True);
            Assert.That(model.DirectionBars.Count, Is.EqualTo(8));
            Assert.That(model.DetectionMap.Count, Is.EqualTo(8));
            Assert.That(model.MissedPattern.TopRegions, Is.EqualTo(new List<string> { "R" }));
            Assert.That(model.ShowConfirmationSection, Is.False);
        }

        [Test]
        public void Build_WithFellowEyeWithinWindow_ComputesRealVisitCardViaComputeVisitScreening()
        {
            var thisEye = Report();
            var fellow = JsonValue.Parse(@"{
                ""platform"": ""laptop_display"", ""eye"": ""right"", ""quality_flag"": ""ok"",
                ""total_trials"": 10, ""valid_trials"": 10, ""detected_trials"": 2, ""missed_trials"": 8,
                ""late_trials"": 0, ""invalid_trials"": 0, ""overall_detection_rate"": 0.2,
                ""mean_rt_ms"": 500, ""median_rt_ms"": 500,
                ""regions"": [], ""detection_map"": [], ""missed_pattern"": null,
                ""confirmation_results"": null,
                ""screening"": { ""result"": ""NO_FURTHER_TESTS_INDICATED"", ""reasons"": [] }
            }");

            var model = ResultsDashboardViewModel.Build(thisEye, fellow, withinVisitWindow: true, betweenEyeDiffMin: 0.15m,
                missionCompleted: true, missionStatusKnown: true, reportFailed: false);

            // 0.6667 vs 0.2 differ by far more than 0.15 -> FURTHER_TESTS_RECOMMENDED via the
            // real ComputeVisitScreening between-eye check (SPEC 18.5), never re-derived here.
            Assert.That(model.VisitCard, Is.Not.Null);
            Assert.That(model.VisitCard.Result, Is.EqualTo("FURTHER_TESTS_RECOMMENDED"));
            Assert.That(model.VisitCard.Reasons, Has.Some.Contains("differ by"));
        }

        [Test]
        public void Build_ReportFailed_SetsReportBadgeFailed()
        {
            var model = ResultsDashboardViewModel.Build(Report(), null, false, 0.15m, false, true, reportFailed: true);
            Assert.That(model.Report, Is.EqualTo(ResultsDashboardViewModel.ReportBadge.Failed));
            Assert.That(model.Mission, Is.EqualTo(ResultsDashboardViewModel.MissionBadge.EndedEarly));
        }

        [Test]
        public void Build_MissionStatusUnknown_SetsMissionBadgeUnknown()
        {
            var model = ResultsDashboardViewModel.Build(Report(), null, false, 0.15m, false, missionStatusKnown: false, reportFailed: false);
            Assert.That(model.Mission, Is.EqualTo(ResultsDashboardViewModel.MissionBadge.Unknown));
        }

        [Test]
        public void Build_WithConfirmationResults_PopulatesConfirmationRows()
        {
            var report = JsonValue.Parse(@"{
                ""platform"": ""vr_headset"", ""eye"": ""right"", ""quality_flag"": ""warning"",
                ""total_trials"": 5, ""valid_trials"": 5, ""detected_trials"": 3, ""missed_trials"": 2,
                ""late_trials"": 0, ""invalid_trials"": 0, ""overall_detection_rate"": 0.6,
                ""mean_rt_ms"": 400, ""median_rt_ms"": 400,
                ""regions"": [], ""detection_map"": [],
                ""missed_pattern"": null,
                ""confirmation_results"": {
                    ""regions"": [
                        { ""region"": ""BR"", ""flagged"": true, ""confirmation_trials"": 4, ""detected"": 0, ""not_detected"": 4, ""status"": ""CONFIRMED"" }
                    ],
                    ""control_trials_shown"": 2, ""control_trials_detected"": 2
                },
                ""screening"": { ""result"": ""FURTHER_TESTS_RECOMMENDED"", ""reasons"": [""Confirmed reduced detection in Bottom-right""] }
            }");

            var model = ResultsDashboardViewModel.Build(report, null, false, 0.15m, true, true, false);
            Assert.That(model.ShowConfirmationSection, Is.True);
            Assert.That(model.Confirmation.Count, Is.EqualTo(1));
            Assert.That(model.Confirmation[0].Region, Is.EqualTo("BR"));
            Assert.That(model.Confirmation[0].Status, Is.EqualTo("CONFIRMED"));
        }

        [Test]
        public void SessionQuality_Build_CountsAcrossAllPhases()
        {
            var trials = new List<SessionQualityViewModel.TrialRow>
            {
                new SessionQualityViewModel.TrialRow { Phase = "main", TrialValidity = "valid" },
                new SessionQualityViewModel.TrialRow { Phase = "main", TrialValidity = "invalid", InvalidReason = "focus_lost" },
                new SessionQualityViewModel.TrialRow { Phase = "confirmation", TrialValidity = "invalid", InvalidReason = "focus_lost" },
                new SessionQualityViewModel.TrialRow { Phase = "control", TrialValidity = "valid" },
            };
            var events = new List<SessionQualityViewModel.EventRow>
            {
                new SessionQualityViewModel.EventRow { EventType = "stray_press", DuringScenery = true },
                new SessionQualityViewModel.EventRow { EventType = "focus_loss" },
            };

            var model = SessionQualityViewModel.Build(trials, events, earlyExit: false, sceneryAsteroidsShown: 7, galaxy: "lunar_frontier",
                maxInvalidRatio: 0.5m, maxFocusLosses: 5, maxStrayPresses: 10, maxLongHolds: 5);

            Assert.That(model.TotalTrials, Is.EqualTo(4));
            Assert.That(model.InvalidTrials, Is.EqualTo(2));
            Assert.That(model.InvalidTrialReasons.Count, Is.EqualTo(1));
            Assert.That(model.InvalidTrialReasons[0].Count, Is.EqualTo(2));
            Assert.That(model.StrayPressesDuringScenery, Is.EqualTo(1));
            Assert.That(model.FocusLosses, Is.EqualTo(1));
            Assert.That(model.QualityFlag, Is.EqualTo("ok"));
        }

        [Test]
        public void TrainingReport_Build_OrdersRegionsCanonically()
        {
            var counts = new List<TrainingReportViewModel.RegionCount>
            {
                new TrainingReportViewModel.RegionCount { Region = "L", FullName = "Left", Trials = 3, Detected = 2 },
                new TrainingReportViewModel.RegionCount { Region = "U", FullName = "Upper", Trials = 4, Detected = 4 },
            };
            var changes = new List<TrainingReportViewModel.LevelChange>
            {
                new TrainingReportViewModel.LevelChange { Region = "L", OldLevel = 1, NewLevel = 2, Reason = "two consecutive valid detections" },
            };

            var model = TrainingReportViewModel.Build(counts, changes);

            Assert.That(model.RegionCounts[0].Region, Is.EqualTo("U"));
            Assert.That(model.RegionCounts[1].Region, Is.EqualTo("L"));
            Assert.That(model.LevelChanges.Count, Is.EqualTo(1));
        }

        [Test]
        public void MissionSummary_Build_PassesFieldsThroughUnchanged()
        {
            var unlocked = new List<string> { "New galaxy unlocked: Crystal Expanse." };
            var model = MissionSummaryViewModel.Build("lunar_frontier", true, true, "explorer", unlocked, sceneryAsteroidsShown: 12, missionEventsShown: 3);

            Assert.That(model.Galaxy, Is.EqualTo("lunar_frontier"));
            Assert.That(model.MissionCompleted, Is.True);
            Assert.That(model.RocketSkin, Is.EqualTo("explorer"));
            Assert.That(model.NewlyUnlocked, Is.EqualTo(unlocked));
            Assert.That(model.SceneryAsteroidsShown, Is.EqualTo(12));
            Assert.That(model.MissionEventsShown, Is.EqualTo(3));
        }
    }
}
