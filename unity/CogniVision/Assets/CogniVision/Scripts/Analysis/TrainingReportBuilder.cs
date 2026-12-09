using System;
using System.Collections.Generic;
using System.Linq;
using CogniVision.Core.Scheduling;

namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 19.3: the SEPARATE rehabilitation-training report shape --
    /// "trials per region, detections per region, and the level changes that occurred
    /// (region, old level, new level, reason). No bands, no 'higher/mixed/lower detection'
    /// language, no detection map -- those are assessment-only presentations tied to the
    /// section 14.4 band function, which training never uses." Mirrors the pure-C#
    /// static-class style of ReportStatistics.cs, but is intentionally NOT ReportStatistics:
    /// do not call BandAssigner or build a detection map from this file. If a future change
    /// wants bands/detection-map language for training, that is a SPEC change, not a
    /// refactor -- read section 19.3 again first.</summary>
    public static class TrainingReportBuilder
    {
        public static readonly string[] CanonicalRegions = { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };

        public sealed class TrainingTrialRow
        {
            public string Region;
            public string TrialValidity; // "valid" / "invalid"
            public string ResponseValidity; // "valid" / "late" / "none"
            public bool Detected;
        }

        public sealed class TrainingRegionCount
        {
            public string Region;
            public int Trials;
            public int Detected;
            public int Missed;
            public int Late;
        }

        public sealed class TrainingLevelChangeOut
        {
            public string Region;
            public int OldLevel;
            public int NewLevel;
            public string Reason;
        }

        public sealed class TrainingReportCore
        {
            public int TotalTrials;
            public int ValidTrials;
            public int InvalidTrials;
            public List<TrainingRegionCount> Regions;
            public List<TrainingLevelChangeOut> LevelChanges;
        }

        public static TrainingReportCore ComputeTrainingReportCore(
            List<TrainingTrialRow> trials, IReadOnlyList<TrainingLevelChangeRecord> levelChanges)
        {
            int total = trials.Count;
            var valid = trials.Where(t => t.TrialValidity == "valid").ToList();
            var invalid = trials.Where(t => t.TrialValidity == "invalid").ToList();

            var regions = new List<TrainingRegionCount>();
            foreach (var region in CanonicalRegions)
            {
                var regionValid = valid.Where(t => t.Region == region).ToList();
                regions.Add(new TrainingRegionCount
                {
                    Region = region,
                    Trials = regionValid.Count,
                    Detected = regionValid.Count(t => t.Detected),
                    Missed = regionValid.Count(t => t.ResponseValidity == "none"),
                    Late = regionValid.Count(t => t.ResponseValidity == "late"),
                });
            }

            var levelChangesOut = (levelChanges ?? Array.Empty<TrainingLevelChangeRecord>())
                .Select(c => new TrainingLevelChangeOut { Region = c.Region, OldLevel = c.OldLevel, NewLevel = c.NewLevel, Reason = c.Reason })
                .ToList();

            return new TrainingReportCore
            {
                TotalTrials = total,
                ValidTrials = valid.Count,
                InvalidTrials = invalid.Count,
                Regions = regions,
                LevelChanges = levelChangesOut,
            };
        }
    }
}
