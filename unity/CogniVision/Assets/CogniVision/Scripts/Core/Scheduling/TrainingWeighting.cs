using System;
using System.Collections.Generic;
using System.Linq;

namespace CogniVision.Core.Scheduling
{
    /// <summary>SPEC.md section 19.2 region weight formula for rehabilitation training
    /// sessions. Pure C#, no DB/engine access -- the caller is responsible for finding "the
    /// most recent eligible assessment session for the same patient, same eye, same platform,
    /// with quality_flag != invalid" and reading that session's stored report_json; this class
    /// only turns the resulting per-region rates/statuses into a weighted-draw distribution.
    ///
    /// PROVISIONAL - needs mentor review (see docs/DECISIONS.md): the "equal-weight fallback"
    /// SPEC names for a null-rate region, and for the whole-session no-eligible-prior-session
    /// case, is defined here as weight = 1.0 in both cases -- the most natural reading of
    /// "equal weight" (every region equally likely before any CONFIRMED multiplier/floor is
    /// applied), and it keeps the formula internally consistent: weight(r) = 1 - rate(r) is
    /// already exactly 1.0 for rate(r) = 0, so using 1.0 for "no rate at all" extends the same
    /// formula rather than inventing a second rule.</summary>
    public static class TrainingWeighting
    {
        public static readonly string[] CanonicalRegions = { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };

        private const double EqualWeightFallback = 1.0; // allow-literal: PROVISIONAL, see DECISIONS.md and the class doc comment above

        public sealed class RegionInput
        {
            public string Region;

            /// <summary>Main-phase detection rate for this region from the most recent
            /// eligible assessment session, or null if that session had no valid main-phase
            /// trials in this region (SPEC 19.2 "null-rate regions").</summary>
            public double? DetectionRate;

            /// <summary>Confirmation status for this region from that same session, or null
            /// / NOT_TESTED if none applies.</summary>
            public string ConfirmationStatus; // "CONFIRMED" / "NOT_CONFIRMED" / "INCONCLUSIVE" / "NOT_TESTED" / null
        }

        /// <summary>SPEC 19.2: "If none exists, all regions are weighted equally (same as
        /// assessment)." Call this when no eligible prior assessment session was found at all.</summary>
        public static Dictionary<string, double> EqualWeights(IReadOnlyList<string> canonicalRegions = null)
        {
            canonicalRegions ??= CanonicalRegions;
            var result = new Dictionary<string, double>();
            foreach (var r in canonicalRegions) result[r] = EqualWeightFallback;
            return result;
        }

        /// <summary>SPEC 19.2 full formula: weight(r) = 1 - rate(r) (null rate -> equal-weight
        /// fallback for that region only); CONFIRMED regions multiplied by
        /// confirmedRegionMultiplier; every weight then floored at
        /// minRegionWeightFraction * max(weight across all regions).</summary>
        public static Dictionary<string, double> ComputeWeights(
            IReadOnlyList<RegionInput> regions, double confirmedRegionMultiplier, double minRegionWeightFraction)
        {
            if (regions == null || regions.Count == 0) return EqualWeights();

            var weights = new Dictionary<string, double>();
            foreach (var r in regions)
            {
                double weight = r.DetectionRate.HasValue ? 1.0 - r.DetectionRate.Value : EqualWeightFallback;
                if (r.ConfirmationStatus == "CONFIRMED") weight *= confirmedRegionMultiplier;
                weights[r.Region] = weight;
            }

            double maxWeight = weights.Values.Max();
            double floor = minRegionWeightFraction * maxWeight;

            foreach (var region in weights.Keys.ToList())
            {
                if (weights[region] < floor) weights[region] = floor;
            }

            return weights;
        }

        /// <summary>Cumulative-weight PCG32 draw (same idiom as RegionAllocator/
        /// StimulusSequenceGenerator's use of IRandom): one draw in canonical region order,
        /// never UnityEngine.Random/System.Random.</summary>
        public static string DrawRegion(Dictionary<string, double> weights, CogniVision.Core.Random.IRandom rng, IReadOnlyList<string> canonicalRegions = null)
        {
            canonicalRegions ??= CanonicalRegions;
            double total = 0;
            foreach (var r in canonicalRegions) total += weights.TryGetValue(r, out var w) ? w : 0;

            double draw = rng.NextDouble() * total;
            double cumulative = 0;
            foreach (var r in canonicalRegions)
            {
                cumulative += weights.TryGetValue(r, out var w) ? w : 0;
                if (draw < cumulative) return r;
            }
            return canonicalRegions[canonicalRegions.Count - 1]; // allow-literal: floating-point edge case fallback, not a tunable value
        }
    }
}
