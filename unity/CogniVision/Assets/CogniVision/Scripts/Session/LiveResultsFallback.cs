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
    /// an analogous problem.
    ///
    /// HUMAN_CHECKS 2026-12-20 item 1b: "the screening result card must ALWAYS show on a
    /// completed assessment, computed in C# if Python fails, with a note 'Detailed report
    /// unavailable'." Supersedes this class's earlier design (DECISIONS.md, same date),
    /// which deliberately left the screening/confirmation cards out of this fallback --
    /// explicit user instruction now requires them, using the same
    /// ReportStatistics.ComputePerEyeScreening/ComputeConfirmationResults every other
    /// surface uses, over live Trial rows instead of a generated report_json. The
    /// between-eye/visit-level card is still left to the caller (ClinicianAppController),
    /// exactly like the normal report_json path already does.</summary>
    public static class LiveResultsFallback
    {
        private const string FallbackNote = "Detailed report unavailable; this screening result was computed from live session counts, not the full analysis report."; // allow-literal: fixed fallback-disclosure sentence, not composed here

        public static ResultsDashboardViewModel.Model BuildModel(SqliteConnection connection, string sessionId)
        {
            var context = SessionRepository.GetContextForQuality(connection, sessionId);
            if (context == null) return null;

            var configRoot = JsonValue.Parse(context.ConfigSnapshot).AsObject()["config"];
            var bands = configRoot.AsObject()["bands"].AsObject();
            decimal bandsHigherMin = (decimal)bands["higher_min"].AsNumber();
            decimal bandsMixedMin = (decimal)bands["mixed_min"].AsNumber();

            var allTrials = TrialRepository.ListForLiveStats(connection, sessionId);
            // SPEC 18.4: main-phase statistics use main-phase trials only.
            var mainTrialRows = allTrials
                .Where(t => t.Phase == "main")
                .Select(t => new ReportStatistics.TrialRow
                {
                    Region = t.Region,
                    TrialValidity = t.TrialValidity,
                    ResponseValidity = t.ResponseValidity,
                    Detected = t.Detected,
                    ReactionTimeMs = t.ReactionTimeMs.HasValue ? (int?)t.ReactionTimeMs.Value : null,
                })
                .ToList();
            var core = ReportStatistics.ComputeReportCore(mainTrialRows, bandsHigherMin, bandsMixedMin);

            ResultsDashboardViewModel.ScreeningCard thisEyeCard = null;
            List<ResultsDashboardViewModel.ConfirmationRow> confirmationRows = null;

            // Same eye-not-recorded / config-missing guards report.py's build_report uses
            // (SPEC 18.5 only computes screening for assessment sessions with a known eye).
            if (context.Mode == "assessment" && context.Eye != "not_recorded"
                && configRoot.TryGet("confirmation", out var confirmationConfigValue)
                && configRoot.TryGet("screening", out var screeningConfigValue)
                && screeningConfigValue.TryGet(context.Platform, out var platformThresholdsValue))
            {
                int confirmMinNotDetected = (int)confirmationConfigValue.AsObject()["confirm_min_not_detected"].AsNumber();
                var confirmationTrialRows = allTrials
                    .Where(t => t.Phase == "confirmation" || t.Phase == "control")
                    .Select(t => new ReportStatistics.ConfirmationTrialRow
                    {
                        Region = t.Region,
                        Phase = t.Phase,
                        TrialValidity = t.TrialValidity,
                        Detected = t.Detected,
                    })
                    .ToList();
                var confirmation = ReportStatistics.ComputeConfirmationResults(confirmationTrialRows, confirmMinNotDetected);

                var confirmationStatuses = confirmation == null
                    ? new List<ReportStatistics.ConfirmationStatusInput>()
                    : confirmation.Regions.Select(r => new ReportStatistics.ConfirmationStatusInput { Region = r.Region, Status = r.Status }).ToList();

                var (upperRate, validUpper) = HemifieldRateAndCount(core.Regions, UpperHemifieldRegions);
                var (lowerRate, validLower) = HemifieldRateAndCount(core.Regions, LowerHemifieldRegions);

                decimal minEngagementRate = platformThresholdsValue.TryGet("min_engagement_rate", out var minEngagementRateValue)
                    ? (decimal)minEngagementRateValue.AsNumber() : 0.05m; // allow-literal: PROVISIONAL default, see DECISIONS.md -- matches screening.py's own default for a config_snapshot predating this field

                var perEye = ReportStatistics.ComputePerEyeScreening(
                    qualityFlag: context.QualityFlag,
                    confirmationStatuses: confirmationStatuses,
                    upperRate: upperRate,
                    lowerRate: lowerRate,
                    validTrialsUpper: validUpper,
                    validTrialsLower: validLower,
                    overallRate: core.OverallDetectionRate,
                    hemifieldDiffMin: (decimal)platformThresholdsValue.AsObject()["hemifield_diff_min"].AsNumber(),
                    minTrialsPerHalf: (int)platformThresholdsValue.AsObject()["min_trials_per_half"].AsNumber(),
                    overallRateMin: (decimal)platformThresholdsValue.AsObject()["overall_rate_min"].AsNumber(),
                    controlTrialsShown: confirmation?.ControlTrialsShown ?? 0,
                    controlTrialsDetected: confirmation?.ControlTrialsDetected ?? 0,
                    minEngagementRate: minEngagementRate);

                thisEyeCard = new ResultsDashboardViewModel.ScreeningCard
                {
                    Title = "this_eye",
                    Result = perEye.Result,
                    Reasons = perEye.Reasons,
                    ShowLaptopLimitationSentence = context.Platform == "laptop_display",
                    Note = FallbackNote,
                };

                if (confirmation != null)
                {
                    confirmationRows = confirmation.Regions.Select(r => new ResultsDashboardViewModel.ConfirmationRow
                    {
                        Region = r.Region,
                        ConfirmationTrials = r.ConfirmationTrials,
                        Detected = r.Detected,
                        NotDetected = r.NotDetected,
                        Status = r.Status,
                    }).ToList();
                }
            }

            return new ResultsDashboardViewModel.Model
            {
                Eye = context.Eye,
                Platform = context.Platform,
                ThisEyeCard = thisEyeCard,
                VisitCard = null, // allow-literal: the between-eye/visit check needs the fellow eye's own stored report_json, which this fallback has no business recomputing live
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
                    Confirmed = false, // allow-literal: per-region CONFIRMED/NOT_CONFIRMED status is shown in the Confirmation table below instead; the map wedge coloring itself is unaffected
                }).ToList(),
                MissedPattern = core.MissedPattern == null || core.MissedPattern.TotalNotDetected == 0 ? null : new ResultsDashboardViewModel.MissedPattern
                {
                    TopRegions = core.MissedPattern.TopRegions,
                    TotalNotDetected = core.MissedPattern.TotalNotDetected,
                    TopRegionNotDetectedCount = 0, // allow-literal: matches ResultsDashboardViewModel.BuildMissedPattern's own convention -- the caller renders the exact per-region count from DirectionBars instead
                },
                Confirmation = confirmationRows,
            };
        }

        // SPEC 18.5: upper pools UL/U/UR, lower pools BL/B/BR; L and R sit on the horizontal
        // meridian and are excluded from this specific comparison. Mirrors report.py's own
        // _hemifield_rate_and_count exactly.
        private static readonly string[] UpperHemifieldRegions = { "UL", "U", "UR" };
        private static readonly string[] LowerHemifieldRegions = { "BL", "B", "BR" };

        private static (decimal? rate, int validTrials) HemifieldRateAndCount(List<ReportStatistics.RegionStats> regions, string[] regionSet)
        {
            int detected = regions.Where(r => regionSet.Contains(r.Region)).Sum(r => r.Detected);
            int valid = regions.Where(r => regionSet.Contains(r.Region)).Sum(r => r.Trials);
            decimal? rate = valid > 0 ? ReportStatistics.RoundRate((decimal)detected / valid) : (decimal?)null;
            return (rate, valid);
        }
    }
}
