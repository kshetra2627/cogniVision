using System.Collections.Generic;
using CogniVision.Analysis;
using CogniVision.Core.Json;

namespace CogniVision.Analysis.Dashboard
{
    /// <summary>SPEC.md section 13.4 Results Dashboard, built as a pure, engine-agnostic
    /// view-model from an already-generated SessionReport.report_json (the exact shape
    /// cv_analysis.report.build_report / analyze.py produces, section 16.2) plus, optionally,
    /// the fellow eye's own already-generated report for the visit-level screening card.
    /// Binding this to an actual bento-grid scene is Step 12/13's remaining UI-wiring work
    /// (not yet possible on this branch: no Login/Settings/Dashboard scene exists here yet --
    /// see docs/step_reports/step_13.md "What I did NOT build").
    ///
    /// [v2.13] "One function, every surface": the screening cards below are produced by
    /// calling <see cref="ReportStatistics.ComputeVisitScreening"/> -- the exact same method
    /// Step 15's export code must call (SPEC 18.5) -- never a second implementation.</summary>
    public static class ResultsDashboardViewModel
    {
        public enum MissionBadge { Complete, EndedEarly, Unknown }
        public enum QualityBadge { Ok, Warning, Invalid }
        public enum ReportBadge { Ready, Pending, Failed }

        public sealed class ScreeningCard
        {
            public string Title; // "this eye" or "this visit"
            public string Result;
            public List<string> Reasons;
            public bool ShowLaptopLimitationSentence;
            /// <summary>HUMAN_CHECKS 2026-12-20: non-null only when this card was computed
            /// in C# from live Trial-row counts (LiveResultsFallback) because Python
            /// analysis failed -- e.g. "Detailed report unavailable; this screening result
            /// was computed from live session counts." Null for a normal report_json-derived
            /// card, which needs no such caveat.</summary>
            public string Note;
        }

        public sealed class DirectionBar
        {
            public string Region;
            public string FullName;
            public decimal? DetectionRate;
            public string Band;
            public int Missed;
            public int Late;
        }

        public sealed class DetectionMapWedge
        {
            public string Region;
            public decimal? Value;
            public string Band;
            public bool Confirmed;
        }

        public sealed class ConfirmationRow
        {
            public string Region;
            public int ConfirmationTrials;
            public int Detected;
            public int NotDetected;
            public string Status;
        }

        public sealed class MissedPattern
        {
            public List<string> TopRegions;
            public int TotalNotDetected;
            public int TopRegionNotDetectedCount;
        }

        public sealed class TrialStats
        {
            public int ValidTrials;
            public int DetectedTrials;
            public int MissedTrials;
            public int LateTrials;
            public decimal? OverallDetectionRate;
            public int? MeanRtMs;
            public int? MedianRtMs;
        }

        /// <summary>HUMAN_CHECKS 2026-12-21: "a per-session trial log (each trial: direction,
        /// seen or not seen, reaction time, phase), so a clinician can check how the result
        /// was reached." Populated by the caller (ClinicianAppController), not by this
        /// view-model's own Build() -- it needs a live database read
        /// (TrialRepository.ListForTrialLog), which report_json never carries and this
        /// otherwise-pure, engine-agnostic view-model has no connection to do itself.</summary>
        public sealed class TrialLogEntry
        {
            public int TrialNumber;
            public string RegionFullName;
            public bool Detected;
            public int? ReactionTimeMs;
            public string Phase;
        }

        public sealed class Model
        {
            public string Eye; // "left" / "right"
            public string Platform;
            public ScreeningCard ThisEyeCard;
            public ScreeningCard VisitCard; // null when no fellow eye exists at all
            public MissionBadge Mission;
            public QualityBadge Quality;
            public ReportBadge Report;
            public TrialStats TrialStats;
            public List<DirectionBar> DirectionBars;
            public List<DetectionMapWedge> DetectionMap;
            public MissedPattern MissedPattern; // null if no not-detected trials
            public List<ConfirmationRow> Confirmation; // null if no region was flagged
            public List<TrialLogEntry> TrialLog; // null until the caller populates it from a live DB read
            public bool ShowLaptopBanner;
            public bool ShowConfirmationSection => Confirmation != null && Confirmation.Count > 0;
        }

        private static JsonValue Get(JsonValue parent, string key)
        {
            if (parent == null) return null;
            parent.TryGet(key, out var value);
            return value;
        }

        private static decimal? AsDecimalOrNull(JsonValue value) =>
            (value == null || value.Kind != JsonKind.Number) ? (decimal?)null : (decimal)value.AsNumber();

        private static string AsStringOrNull(JsonValue value) =>
            (value == null || value.Kind != JsonKind.String) ? null : value.AsString();

        private static ReportStatistics.EyeScreeningResult ReadEyeScreening(JsonValue report)
        {
            var screening = Get(report, "screening");
            if (screening == null || screening.Kind == JsonKind.Null) return null;

            var reasons = new List<string>();
            foreach (var r in Get(screening, "reasons").AsArray()) reasons.Add(r.AsString());

            return new ReportStatistics.EyeScreeningResult
            {
                Result = Get(screening, "result").AsString(),
                Reasons = reasons,
                OverallRate = AsDecimalOrNull(Get(report, "overall_detection_rate")),
            };
        }

        /// <summary>Builds the two screening cards (SPEC 13.4): "this eye" always, "visit"
        /// only when a fellow-eye report is supplied. `withinVisitWindow` must already have
        /// been decided by the caller by comparing the two sessions' start times against
        /// `screening.&lt;platform&gt;.visit_window_hours` -- this view-model does no date math
        /// of its own, matching SPEC 18.5's "no DB access of their own" rule for the
        /// underlying combination function.</summary>
        private static (ScreeningCard thisEye, ScreeningCard visit) BuildScreeningCards(
            JsonValue thisEyeReport, JsonValue fellowEyeReport, bool withinVisitWindow, decimal betweenEyeDiffMin, string platform)
        {
            var thisEyeResult = ReadEyeScreening(thisEyeReport);
            if (thisEyeResult == null) return (null, null);

            bool laptop = platform == "laptop_display";
            var thisEyeCard = new ScreeningCard
            {
                Title = "this_eye",
                Result = thisEyeResult.Result,
                Reasons = thisEyeResult.Reasons,
                ShowLaptopLimitationSentence = laptop,
            };

            if (fellowEyeReport == null) return (thisEyeCard, null);

            var fellowEyeResult = ReadEyeScreening(fellowEyeReport);
            if (fellowEyeResult == null) return (thisEyeCard, null);

            var visitResult = ReportStatistics.ComputeVisitScreening(thisEyeResult, fellowEyeResult, withinVisitWindow, betweenEyeDiffMin);
            var visitCard = new ScreeningCard
            {
                Title = "visit",
                Result = visitResult.Result,
                Reasons = visitResult.Reasons,
                ShowLaptopLimitationSentence = laptop,
            };
            return (thisEyeCard, visitCard);
        }

        public static Model Build(
            JsonValue report,
            JsonValue fellowEyeReport,
            bool withinVisitWindow,
            decimal betweenEyeDiffMin,
            bool missionCompleted,
            bool missionStatusKnown,
            bool reportFailed)
        {
            string platform = AsStringOrNull(Get(report, "platform"));
            var (thisEyeCard, visitCard) = BuildScreeningCards(report, fellowEyeReport, withinVisitWindow, betweenEyeDiffMin, platform);

            var model = new Model
            {
                Eye = AsStringOrNull(Get(report, "eye")),
                Platform = platform,
                ThisEyeCard = thisEyeCard,
                VisitCard = visitCard,
                Mission = missionStatusKnown ? (missionCompleted ? MissionBadge.Complete : MissionBadge.EndedEarly) : MissionBadge.Unknown,
                Quality = ParseQuality(AsStringOrNull(Get(report, "quality_flag"))),
                Report = reportFailed ? ReportBadge.Failed : ReportBadge.Ready,
                ShowLaptopBanner = platform == "laptop_display",
                TrialStats = new TrialStats
                {
                    ValidTrials = (int)(Get(report, "valid_trials")?.AsNumber() ?? 0),
                    DetectedTrials = (int)(Get(report, "detected_trials")?.AsNumber() ?? 0),
                    MissedTrials = (int)(Get(report, "missed_trials")?.AsNumber() ?? 0),
                    LateTrials = (int)(Get(report, "late_trials")?.AsNumber() ?? 0),
                    OverallDetectionRate = AsDecimalOrNull(Get(report, "overall_detection_rate")),
                    MeanRtMs = Get(report, "mean_rt_ms")?.Kind == JsonKind.Number ? (int?)Get(report, "mean_rt_ms").AsNumber() : null,
                    MedianRtMs = Get(report, "median_rt_ms")?.Kind == JsonKind.Number ? (int?)Get(report, "median_rt_ms").AsNumber() : null,
                },
                DirectionBars = BuildDirectionBars(Get(report, "regions")),
                DetectionMap = BuildDetectionMap(Get(report, "detection_map"), Get(report, "confirmation_results")),
                MissedPattern = BuildMissedPattern(Get(report, "missed_pattern")),
                Confirmation = BuildConfirmation(Get(report, "confirmation_results")),
            };
            return model;
        }

        /// <summary>Public: also used by LiveResultsFallback.cs (SPEC 16.3/16.4 "Python
        /// analysis fails... dashboard shows live counts from Trial rows"), which builds a
        /// Model directly from Session/Trial rows instead of a report_json, and needs the
        /// exact same flag-to-badge mapping, never a second implementation.</summary>
        public static QualityBadge ParseQuality(string flag)
        {
            switch (flag)
            {
                case "warning": return QualityBadge.Warning;
                case "invalid": return QualityBadge.Invalid;
                default: return QualityBadge.Ok;
            }
        }

        private static List<DirectionBar> BuildDirectionBars(JsonValue regions)
        {
            var bars = new List<DirectionBar>();
            if (regions == null) return bars;
            foreach (var r in regions.AsArray())
            {
                bars.Add(new DirectionBar
                {
                    Region = Get(r, "region").AsString(),
                    FullName = ReportStatistics.RegionFullNames.TryGetValue(Get(r, "region").AsString(), out var name) ? name : Get(r, "region").AsString(),
                    DetectionRate = AsDecimalOrNull(Get(r, "detection_rate")),
                    Band = AsStringOrNull(Get(r, "band")),
                    Missed = (int)(Get(r, "missed")?.AsNumber() ?? 0),
                    Late = (int)(Get(r, "late")?.AsNumber() ?? 0),
                });
            }
            return bars;
        }

        private static List<DetectionMapWedge> BuildDetectionMap(JsonValue detectionMap, JsonValue confirmationResults)
        {
            var confirmedRegions = new HashSet<string>();
            if (confirmationResults != null && confirmationResults.Kind == JsonKind.Object)
            {
                foreach (var r in Get(confirmationResults, "regions").AsArray())
                {
                    if (Get(r, "status").AsString() == "CONFIRMED")
                    {
                        confirmedRegions.Add(Get(r, "region").AsString());
                    }
                }
            }

            var wedges = new List<DetectionMapWedge>();
            if (detectionMap == null) return wedges;
            foreach (var entry in detectionMap.AsArray())
            {
                string region = Get(entry, "region").AsString();
                wedges.Add(new DetectionMapWedge
                {
                    Region = region,
                    Value = AsDecimalOrNull(Get(entry, "value")),
                    Band = AsStringOrNull(Get(entry, "band")),
                    Confirmed = confirmedRegions.Contains(region),
                });
            }
            return wedges;
        }

        private static MissedPattern BuildMissedPattern(JsonValue missedPattern)
        {
            if (missedPattern == null) return null;
            int total = (int)(Get(missedPattern, "total_not_detected")?.AsNumber() ?? 0);
            if (total == 0) return null;

            var topRegions = new List<string>();
            foreach (var r in Get(missedPattern, "top_regions").AsArray()) topRegions.Add(r.AsString());

            return new MissedPattern
            {
                TopRegions = topRegions,
                TotalNotDetected = total,
                TopRegionNotDetectedCount = 0, // caller renders the exact count per region from `regions` if needed for the sentence
            };
        }

        private static List<ConfirmationRow> BuildConfirmation(JsonValue confirmationResults)
        {
            if (confirmationResults == null || confirmationResults.Kind != JsonKind.Object) return null;
            var rows = new List<ConfirmationRow>();
            foreach (var r in Get(confirmationResults, "regions").AsArray())
            {
                rows.Add(new ConfirmationRow
                {
                    Region = Get(r, "region").AsString(),
                    ConfirmationTrials = (int)(Get(r, "confirmation_trials")?.AsNumber() ?? 0),
                    Detected = (int)(Get(r, "detected")?.AsNumber() ?? 0),
                    NotDetected = (int)(Get(r, "not_detected")?.AsNumber() ?? 0),
                    Status = AsStringOrNull(Get(r, "status")),
                });
            }
            return rows;
        }
    }
}
