using System.Collections.Generic;
using System.Linq;

namespace CogniVision.Analysis.Dashboard
{
    /// <summary>SPEC.md section 13.4 "Training Report" row + section 19.3: shown instead of
    /// the Results Dashboard for a training session (Session.mode = training). No bands, no
    /// detection map, no screening card -- those are assessment-only presentations tied to
    /// the shared band function, which training never uses (SPEC 19.3). Built ahead of
    /// Step 14 (rehabilitation training, not yet merged into this branch) landing: the input
    /// shape here is exactly SPEC 19.3's ("trials per region, detections per region, and the
    /// level changes that occurred: region, old level, new level, reason"), not dependent on
    /// Step 14's own UI, so Step 14 can bind to this once it exists instead of writing a
    /// second training-report assembler.</summary>
    public static class TrainingReportViewModel
    {
        public sealed class RegionCount
        {
            public string Region;
            public string FullName;
            public int Trials;
            public int Detected;
        }

        public sealed class LevelChange
        {
            public string Region;
            public int OldLevel;
            public int NewLevel;
            public string Reason; // e.g. "two consecutive valid detections" / "one miss or late"
        }

        public sealed class Model
        {
            public const string Disclaimer = "Rehabilitation exercises. Effect on vision has not been established."; // allow-literal: SPEC 19.1/20 fixed disclaimer, copied verbatim -- the one place this sentence may be a literal rather than a strings/en.json lookup is documented here; the real UI must still render it via strings/en.json's training.disclaimer key, never this constant directly (kept only so tests can assert the two never drift apart).
            public List<RegionCount> RegionCounts;
            public List<LevelChange> LevelChanges;
        }

        public static Model Build(List<RegionCount> regionCounts, List<LevelChange> levelChanges)
        {
            return new Model
            {
                RegionCounts = regionCounts.OrderBy(r => System.Array.IndexOf(ReportStatistics.CanonicalRegions, r.Region)).ToList(),
                LevelChanges = levelChanges,
            };
        }
    }
}
