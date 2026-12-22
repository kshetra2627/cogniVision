using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 22 quality rule 2: real 1920x1080 screenshots of the Step 13
    /// Results Dashboard, Session Quality and Training Report screens, captured and actually
    /// looked at before calling the step done -- the same discipline that caught two real
    /// bugs in Step 12 (DECISIONS.md). Uses ClinicianScrollScreen's own dedicated
    /// ScreenSpaceCamera (RenderCamera) with the same manual camera-to-RenderTexture
    /// technique as every other screenshot test (ScreenCapture's WaitForEndOfFrame API does
    /// not work in batchmode).</summary>
    public class Step13ScreenshotCapture
    {
        private const int Width = 1920;
        private const int Height = 1080;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static StringTable LoadStringTable(string folder, string file) =>
            StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static void CaptureCameraToPng(Camera camera, string path)
        {
            var rt = new RenderTexture(Width, Height, 24);
            var previousTarget = camera.targetTexture;
            var previousRect = camera.pixelRect;

            camera.targetTexture = rt;
            camera.pixelRect = new Rect(0, 0, Width, Height);

            RenderTexture.active = rt;
            camera.Render();

            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());

            Object.Destroy(tex);
            RenderTexture.active = null;
            camera.targetTexture = previousTarget;
            camera.pixelRect = previousRect;
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static JsonValue SampleReport()
        {
            return JsonValue.Parse(@"{
                ""platform"": ""laptop_display"", ""eye"": ""left"", ""quality_flag"": ""ok"",
                ""total_trials"": 16, ""valid_trials"": 15, ""detected_trials"": 10, ""missed_trials"": 3,
                ""late_trials"": 2, ""invalid_trials"": 1, ""overall_detection_rate"": 0.6667,
                ""mean_rt_ms"": 545, ""median_rt_ms"": 525,
                ""regions"": [
                    { ""region"": ""UL"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 1, ""late"": 0 },
                    { ""region"": ""U"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 },
                    { ""region"": ""UR"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 0, ""late"": 1 },
                    { ""region"": ""R"",  ""detection_rate"": 0.0, ""band"": ""lower"", ""missed"": 2, ""late"": 0 },
                    { ""region"": ""BR"", ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 },
                    { ""region"": ""B"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 },
                    { ""region"": ""BL"", ""detection_rate"": 0.5, ""band"": ""lower"", ""missed"": 0, ""late"": 1 },
                    { ""region"": ""L"",  ""detection_rate"": 1.0, ""band"": ""higher"", ""missed"": 0, ""late"": 0 }
                ],
                ""detection_map"": [
                    { ""region"": ""UL"", ""value"": 0.5, ""band"": ""lower"" },
                    { ""region"": ""U"",  ""value"": 1.0, ""band"": ""higher"" },
                    { ""region"": ""UR"", ""value"": 0.5, ""band"": ""lower"" },
                    { ""region"": ""R"",  ""value"": 0.0, ""band"": ""lower"" },
                    { ""region"": ""BR"", ""value"": 1.0, ""band"": ""higher"" },
                    { ""region"": ""B"",  ""value"": 1.0, ""band"": ""higher"" },
                    { ""region"": ""BL"", ""value"": 0.5, ""band"": ""lower"" },
                    { ""region"": ""L"",  ""value"": 1.0, ""band"": ""higher"" }
                ],
                ""missed_pattern"": { ""total_not_detected"": 5, ""top_regions"": [""R""] },
                ""confirmation_results"": {
                    ""regions"": [
                        { ""region"": ""R"", ""flagged"": true, ""confirmation_trials"": 4, ""detected"": 0, ""not_detected"": 4, ""status"": ""CONFIRMED"" }
                    ],
                    ""control_trials_shown"": 2, ""control_trials_detected"": 2
                },
                ""screening"": { ""result"": ""FURTHER_TESTS_RECOMMENDED"", ""reasons"": [""Confirmed reduced detection in Right""] }
            }");
        }

        [UnityTest]
        public IEnumerator CaptureResultsDashboard()
        {
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");

            var model = ResultsDashboardViewModel.Build(SampleReport(), null, withinVisitWindow: false, betweenEyeDiffMin: 0.15m,
                missionCompleted: true, missionStatusKnown: true, reportFailed: false);
            // HUMAN_CHECKS 2026-12-21: "a per-session trial log" -- normally populated by
            // ClinicianAppController from a live DB read (TrialRepository.ListForTrialLog),
            // not by this pure view-model's own Build(); a representative sample here lets
            // this screenshot actually show the new section.
            model.TrialLog = new List<ResultsDashboardViewModel.TrialLogEntry>
            {
                new ResultsDashboardViewModel.TrialLogEntry { TrialNumber = 1, RegionFullName = "Upper-left", Detected = true, ReactionTimeMs = 420, Phase = "main" },
                new ResultsDashboardViewModel.TrialLogEntry { TrialNumber = 2, RegionFullName = "Upper", Detected = false, ReactionTimeMs = null, Phase = "main" },
                new ResultsDashboardViewModel.TrialLogEntry { TrialNumber = 3, RegionFullName = "Right", Detected = true, ReactionTimeMs = 610, Phase = "confirmation" },
            };
            var missionSummary = MissionSummaryViewModel.Build("lunar_frontier", true, true, "explorer",
                new List<string> { "New galaxy unlocked: Crystal Expanse.", "New ship: Explorer." }, sceneryAsteroidsShown: 12, missionEventsShown: 3);
            var provenance = new ResultsDashboardController.ProvenanceInfo
            {
                ConfigVersion = "1.0", ScreenSize = "15.6in", ViewingDistanceCm = "60", AssessmentSeed = "42", CatalogVersion = "1.0",
            };

            var dashboardObject = new GameObject("ResultsDashboard");
            var dashboard = dashboardObject.AddComponent<ResultsDashboardController>();
            dashboard.Build(strings, designTokens, model, missionSummary, provenance);
            var screen = dashboardObject.GetComponent<ClinicianScrollScreen>();

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_13");
            Directory.CreateDirectory(outDir);

            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, Path.Combine(outDir, "results_dashboard.png"));
            }
            finally
            {
                Object.DestroyImmediate(dashboardObject);
            }
        }

        [UnityTest]
        public IEnumerator CaptureSessionQuality()
        {
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");

            var trials = new List<SessionQualityViewModel.TrialRow>
            {
                new SessionQualityViewModel.TrialRow { Phase = "main", TrialValidity = "valid" },
                new SessionQualityViewModel.TrialRow { Phase = "main", TrialValidity = "invalid", InvalidReason = "focus_lost" },
            };
            var events = new List<SessionQualityViewModel.EventRow>
            {
                new SessionQualityViewModel.EventRow { EventType = "stray_press", DuringScenery = true },
                new SessionQualityViewModel.EventRow { EventType = "focus_loss" },
            };
            var model = SessionQualityViewModel.Build(trials, events, earlyExit: false, sceneryAsteroidsShown: 7, galaxy: "lunar_frontier",
                maxInvalidRatio: 0.5m, maxFocusLosses: 5, maxStrayPresses: 10, maxLongHolds: 5);

            var qualityObject = new GameObject("SessionQuality");
            var controller = qualityObject.AddComponent<SessionQualityController>();
            controller.Build(strings, designTokens, model, showCompareButton: false);
            var screen = qualityObject.GetComponent<ClinicianScrollScreen>();

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_13");
            Directory.CreateDirectory(outDir);

            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, Path.Combine(outDir, "session_quality.png"));
            }
            finally
            {
                Object.DestroyImmediate(qualityObject);
            }
        }

        [UnityTest]
        public IEnumerator CaptureTrainingReport()
        {
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");

            var counts = new List<TrainingReportViewModel.RegionCount>
            {
                new TrainingReportViewModel.RegionCount { Region = "L", FullName = "Left", Trials = 6, Detected = 4 },
                new TrainingReportViewModel.RegionCount { Region = "U", FullName = "Upper", Trials = 6, Detected = 6 },
            };
            var changes = new List<TrainingReportViewModel.LevelChange>
            {
                new TrainingReportViewModel.LevelChange { Region = "L", OldLevel = 1, NewLevel = 2, Reason = "two consecutive valid detections" },
            };
            var model = TrainingReportViewModel.Build(counts, changes);
            var missionSummary = MissionSummaryViewModel.Build("lunar_frontier", true, true, "explorer", new List<string>(), sceneryAsteroidsShown: 5, missionEventsShown: 1);

            var reportObject = new GameObject("TrainingReport");
            var controller = reportObject.AddComponent<TrainingReportController>();
            controller.Build(strings, designTokens, model, missionSummary);
            var screen = reportObject.GetComponent<ClinicianScrollScreen>();

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_13");
            Directory.CreateDirectory(outDir);

            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, Path.Combine(outDir, "training_report.png"));
            }
            finally
            {
                Object.DestroyImmediate(reportObject);
            }
        }
    }
}
