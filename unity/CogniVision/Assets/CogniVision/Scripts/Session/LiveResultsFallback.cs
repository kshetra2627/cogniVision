using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Data.Repositories;

namespace CogniVision.Session
{
    /// <summary>SPEC.md section 16.3/16.4: "Python analysis fails -> report_status = failed;
    /// 'Report generation pending' + Retry; dashboard shows live counts from Trial rows.
    /// Never changes session status, quality or mission completion." Builds a
    /// ResultsDashboardViewModel.Model directly from Session/Trial rows via
    /// ReportStatistics.ComputeReportCore -- the exact same pure C# statistics engine
    /// analyze.py's own metrics.py mirrors byte-for-byte (SPEC 23.1) -- instead of parsing a
    /// report_json that was never generated. Lives in CogniVision.Session (not
    /// CogniVision.Data, where TrialRepository/SessionRepository live, or
    /// CogniVision.Analysis, where ResultsDashboardViewModel lives) because it needs both,
    /// the same layering ExportVisitScreeningAugmenter/MissionUnlockService already use for
    /// an analogous problem. Deliberately never computes the screening result cards (eye/
    /// visit "further tests recommended" etc.) -- those need the full report's own
    /// provenance (config version, seed) that a live-counts fallback has no business
    /// inventing; the dashboard shows Report = Failed with Retry instead, exactly as SPEC
    /// already specifies for this case.</summary>
    public static class LiveResultsFallback
    {
        public static ResultsDashboardViewModel.Model BuildModel(SqliteConnection connection, string sessionId)
        {
            var context = SessionRepository.GetContextForQuality(connection, sessionId);
            if (context == null) return null;

            var configRoot = JsonValue.Parse(context.ConfigSnapshot).AsObject()["config"];
            var bands = configRoot.AsObject()["bands"].AsObject();
            decimal bandsHigherMin = (decimal)bands["higher_min"].AsNumber();
            decimal bandsMixedMin = (decimal)bands["mixed_min"].AsNumber();

            var trialRows = TrialRepository.ListForLiveStats(connection, sessionId)
                .Select(t => new ReportStatistics.TrialRow
                {
                    Region = t.Region,
                    TrialValidity = t.TrialValidity,
                    ResponseValidity = t.ResponseValidity,
                    Detected = t.Detected,
                    ReactionTimeMs = t.ReactionTimeMs.HasValue ? (int?)t.ReactionTimeMs.Value : null,
                })
                .ToList();
            var core = ReportStatistics.ComputeReportCore(trialRows, bandsHigherMin, bandsMixedMin);

            return new ResultsDashboardViewModel.Model
            {
                Eye = context.Eye,
                Platform = context.Platform,
                ThisEyeCard = null,
                VisitCard = null,
                Mission = context.EarlyExit ? ResultsDashboardViewModel.MissionBadge.EndedEarly : ResultsDashboardViewModel.MissionBadge.Complete,
                Quality = ResultsDashboardViewModel.ParseQuality(context.QualityFlag),
                Report = ResultsDashboardViewModel.ReportBadge.Failed,
                ShowLaptopBanner = context.Platform == "laptop_display",
                TrialStats = new ResultsDashboardViewModel.TrialStats
                {
                    ValidTrials = core.ValidTrials,
                    DetectedTrials = core.DetectedTrials,
                    MissedTrials = core.MissedTrials,
                    LateTrials = core.LateTrials,
                    OverallDetectionRate = core.OverallDetectionRate,
                    MeanRtMs = core.MeanRtMs,
                    MedianRtMs = core.MedianRtMs,
                },
                DirectionBars = core.Regions.Select(r => new ResultsDashboardViewModel.DirectionBar
                {
                    Region = r.Region,
                    FullName = ReportStatistics.RegionFullNames.TryGetValue(r.Region, out var name) ? name : r.Region,
                    DetectionRate = r.DetectionRate,
                    Band = r.Band,
                    Missed = r.Missed,
                    Late = r.Late,
                }).ToList(),
                DetectionMap = core.DetectionMap.Select(d => new ResultsDashboardViewModel.DetectionMapWedge
                {
                    Region = d.Region,
                    Value = d.Value,
                    Band = d.Band,
                    Confirmed = false, // allow-literal: confirmation-phase results live only in the real report_json, never recomputed here
                }).ToList(),
                MissedPattern = core.MissedPattern == null || core.MissedPattern.TotalNotDetected == 0 ? null : new ResultsDashboardViewModel.MissedPattern
                {
                    TopRegions = core.MissedPattern.TopRegions,
                    TotalNotDetected = core.MissedPattern.TotalNotDetected,
                    TopRegionNotDetectedCount = 0, // allow-literal: matches ResultsDashboardViewModel.BuildMissedPattern's own convention -- the caller renders the exact per-region count from DirectionBars instead
                },
                Confirmation = null, // allow-literal: confirmation-phase per-region outcomes live only in the real report_json
            };
        }
    }
}
