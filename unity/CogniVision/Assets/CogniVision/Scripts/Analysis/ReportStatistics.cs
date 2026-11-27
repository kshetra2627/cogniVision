using System;
using System.Collections.Generic;
using System.Linq;

namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 16.2 numeric core (rates, mean/median reaction time,
    /// per-region stats, detection map, missed pattern), mirroring
    /// analysis/cv_analysis/metrics.py exactly so both languages produce byte-identical
    /// results from the same golden fixture (section 23.1). C#'s `decimal` type already
    /// rounds half-to-even via MidpointRounding.ToEven, matching Python's
    /// decimal.ROUND_HALF_EVEN.</summary>
    public static class ReportStatistics
    {
        public static readonly string[] CanonicalRegions = { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };

        public sealed class TrialRow
        {
            public string Region;
            public string TrialValidity; // "valid" / "invalid"
            public string ResponseValidity; // "valid" / "late" / "none"
            public bool Detected;
            public int? ReactionTimeMs;
        }

        public sealed class RegionStats
        {
            public string Region;
            public int Trials;
            public int Detected;
            public int Missed;
            public int Late;
            public decimal? NotDetectedShare;
            public decimal? DetectionRate;
            public int? MeanRtMs;
            public string Band;
        }

        public sealed class DetectionMapEntry
        {
            public string Region;
            public decimal? Value;
            public string Band;
        }

        public sealed class MissedPattern
        {
            public int TotalNotDetected;
            public List<string> TopRegions;
        }

        public sealed class ReportCore
        {
            public int TotalTrials;
            public int ValidTrials;
            public int DetectedTrials;
            public int MissedTrials;
            public int LateTrials;
            public int InvalidTrials;
            public decimal? OverallDetectionRate;
            public int? MeanRtMs;
            public int? MedianRtMs;
            public List<RegionStats> Regions;
            public List<DetectionMapEntry> DetectionMap;
            public MissedPattern MissedPattern;
        }

        public static decimal RoundHalfEven(decimal value, int places) => Math.Round(value, places, MidpointRounding.ToEven);

        public static decimal RoundRate(decimal value) => RoundHalfEven(value, 4); // allow-literal: SPEC 16.2 exact "rounded to 4 decimal places"

        private static decimal? Rate(int numerator, int denominator)
        {
            if (denominator == 0) return null;
            return RoundRate((decimal)numerator / denominator);
        }

        private static int? MeanRt(List<int> values)
        {
            if (values.Count == 0) return null;
            decimal sum = values.Sum(v => (decimal)v);
            decimal mean = sum / values.Count;
            return (int)RoundHalfEven(mean, 0);
        }

        private static int? MedianRt(List<int> values)
        {
            if (values.Count == 0) return null;
            var ordered = values.OrderBy(v => v).ToList();
            int n = ordered.Count;
            int mid = n / 2;
            decimal median = n % 2 == 1
                ? ordered[mid]
                : (ordered[mid - 1] + (decimal)ordered[mid]) / 2m;
            return (int)RoundHalfEven(median, 0);
        }

        public static ReportCore ComputeReportCore(List<TrialRow> trials, decimal bandsHigherMin, decimal bandsMixedMin)
        {
            int total = trials.Count;
            var invalid = trials.Where(t => t.TrialValidity == "invalid").ToList();
            var valid = trials.Where(t => t.TrialValidity == "valid").ToList();
            var detected = valid.Where(t => t.Detected).ToList();
            var missed = valid.Where(t => t.ResponseValidity == "none").ToList();
            var late = valid.Where(t => t.ResponseValidity == "late").ToList();

            var overallRate = Rate(detected.Count, total - invalid.Count);
            var detectedRts = detected.Where(t => t.ReactionTimeMs.HasValue).Select(t => t.ReactionTimeMs.Value).ToList();
            var meanRt = MeanRt(detectedRts);
            var medianRt = MedianRt(detectedRts);

            var regions = new List<RegionStats>();
            var detectionMap = new List<DetectionMapEntry>();
            var notDetectedByRegion = new Dictionary<string, int>();
            int totalNotDetected = 0;

            foreach (var region in CanonicalRegions)
            {
                var regionValid = valid.Where(t => t.Region == region).ToList();
                var regionDetected = regionValid.Where(t => t.Detected).ToList();
                var regionMissed = regionValid.Where(t => t.ResponseValidity == "none").ToList();
                var regionLate = regionValid.Where(t => t.ResponseValidity == "late").ToList();
                int regionNotDetected = regionMissed.Count + regionLate.Count;
                notDetectedByRegion[region] = regionNotDetected;
                totalNotDetected += regionNotDetected;

                var rate = Rate(regionDetected.Count, regionValid.Count);
                var regionRts = regionDetected.Where(t => t.ReactionTimeMs.HasValue).Select(t => t.ReactionTimeMs.Value).ToList();
                var regionMeanRt = MeanRt(regionRts);
                var band = BandAssigner.AssignBand(rate, bandsHigherMin, bandsMixedMin);

                regions.Add(new RegionStats
                {
                    Region = region,
                    Trials = regionValid.Count,
                    Detected = regionDetected.Count,
                    Missed = regionMissed.Count,
                    Late = regionLate.Count,
                    NotDetectedShare = null,
                    DetectionRate = rate,
                    MeanRtMs = regionMeanRt,
                    Band = band,
                });
                detectionMap.Add(new DetectionMapEntry { Region = region, Value = rate, Band = band });
            }

            foreach (var regionStats in regions)
            {
                int notDetected = notDetectedByRegion[regionStats.Region];
                regionStats.NotDetectedShare = totalNotDetected > 0 ? Rate(notDetected, totalNotDetected) : null;
            }

            var topRegions = new List<string>();
            if (totalNotDetected > 0)
            {
                int maxNotDetected = notDetectedByRegion.Values.Max();
                topRegions = CanonicalRegions.Where(r => notDetectedByRegion[r] == maxNotDetected).ToList();
            }

            return new ReportCore
            {
                TotalTrials = total,
                ValidTrials = valid.Count,
                DetectedTrials = detected.Count,
                MissedTrials = missed.Count,
                LateTrials = late.Count,
                InvalidTrials = invalid.Count,
                OverallDetectionRate = overallRate,
                MeanRtMs = meanRt,
                MedianRtMs = medianRt,
                Regions = regions,
                DetectionMap = detectionMap,
                MissedPattern = new MissedPattern { TotalNotDetected = totalNotDetected, TopRegions = topRegions },
            };
        }
    }
}
