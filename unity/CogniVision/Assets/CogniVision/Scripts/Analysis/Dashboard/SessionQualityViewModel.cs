using System.Collections.Generic;
using System.Linq;

namespace CogniVision.Analysis.Dashboard
{
    /// <summary>SPEC.md section 13.4 Session Quality screen. [v2.12]: counted across ALL
    /// trial phases (main, confirmation, control) -- unlike the Assessment Report's
    /// statistics, which are deliberately main-phase-only (SPEC 18.4). Pure, engine-agnostic
    /// aggregator over already-logged Trial/SessionEvent-shaped rows, exactly like
    /// ReportStatistics.ComputeReportCore, so it is unit-testable without a database. Reuses
    /// QualityFlagCalculator for the OK/WARNING/INVALID flag itself -- never reimplements the
    /// threshold rule (SPEC 10, "one shared function").</summary>
    public static class SessionQualityViewModel
    {
        public sealed class TrialRow
        {
            public string Phase; // "main" / "confirmation" / "control"
            public string TrialValidity; // "valid" / "invalid"
            public string InvalidReason; // e.g. "focus_lost", "clinician_pause", "display_changed"; null if valid
            public bool LowFrameRate;
        }

        public sealed class EventRow
        {
            public string EventType; // "stray_press" / "focus_loss" / "key_held_long"
            public bool DuringScenery;
            public bool DuringMissionEvent;
        }

        public sealed class InvalidTrialReasonCount
        {
            public string Reason;
            public int Count;
        }

        public sealed class Model
        {
            public string HeadMovement = "not measured"; // SPEC 15: always this, never computed
            public bool EarlyExit;
            public int TotalTrials;
            public int InvalidTrials;
            public List<InvalidTrialReasonCount> InvalidTrialReasons;
            public int StrayPressesTotal;
            public int StrayPressesDuringScenery;
            public int StrayPressesDuringMissionEvent;
            public int FocusLosses;
            public int LongHolds;
            public int LowFrameRateTrials;
            public int SceneryAsteroidsShown;
            public string Galaxy;
            public string QualityFlag; // "ok" / "warning" / "invalid"
        }

        public static Model Build(
            List<TrialRow> trials,
            List<EventRow> events,
            bool earlyExit,
            int sceneryAsteroidsShown,
            string galaxy,
            decimal maxInvalidRatio,
            int maxFocusLosses,
            int maxStrayPresses,
            int maxLongHolds)
        {
            int total = trials.Count;
            int invalid = trials.Count(t => t.TrialValidity == "invalid");
            int lowFrameRate = trials.Count(t => t.LowFrameRate);

            var reasonCounts = trials
                .Where(t => t.TrialValidity == "invalid" && t.InvalidReason != null)
                .GroupBy(t => t.InvalidReason)
                .Select(g => new InvalidTrialReasonCount { Reason = g.Key, Count = g.Count() })
                .OrderBy(r => r.Reason)
                .ToList();

            int strayTotal = events.Count(e => e.EventType == "stray_press");
            int strayScenery = events.Count(e => e.EventType == "stray_press" && e.DuringScenery);
            int strayMissionEvent = events.Count(e => e.EventType == "stray_press" && e.DuringMissionEvent);
            int focusLosses = events.Count(e => e.EventType == "focus_loss");
            int longHolds = events.Count(e => e.EventType == "key_held_long");

            string qualityFlag = QualityFlagCalculator.ComputeQualityFlag(
                new QualityFlagCalculator.Inputs
                {
                    TotalTrials = total,
                    InvalidTrials = invalid,
                    EarlyExit = earlyExit,
                    FocusLosses = focusLosses,
                    StrayPresses = strayTotal,
                    LongHolds = longHolds,
                },
                maxInvalidRatio, maxFocusLosses, maxStrayPresses, maxLongHolds);

            return new Model
            {
                EarlyExit = earlyExit,
                TotalTrials = total,
                InvalidTrials = invalid,
                InvalidTrialReasons = reasonCounts,
                StrayPressesTotal = strayTotal,
                StrayPressesDuringScenery = strayScenery,
                StrayPressesDuringMissionEvent = strayMissionEvent,
                FocusLosses = focusLosses,
                LongHolds = longHolds,
                LowFrameRateTrials = lowFrameRate,
                SceneryAsteroidsShown = sceneryAsteroidsShown,
                Galaxy = galaxy,
                QualityFlag = qualityFlag,
            };
        }
    }
}
