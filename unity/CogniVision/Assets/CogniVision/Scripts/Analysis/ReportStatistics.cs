using System;
using System.Collections.Generic;
using System.Globalization;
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

        // ---- SPEC 18.2-18.4 confirmation retest reporting -------------------------------
        // Mirrors analysis/cv_analysis/confirmation.py's compute_confirmation_results
        // exactly (section 23.1). Flagging is not re-derived from a threshold here: a
        // region is flagged exactly when it has at least one phase = "confirmation" trial
        // logged for this session -- that is what "flagged" operationally means by the
        // time analysis runs (the scheduler already decided which regions got confirmation
        // trials, per section 18.2; re-deriving it here from main-phase counts could only
        // ever disagree with what actually happened).

        public sealed class ConfirmationTrialRow
        {
            public string Region;
            public string Phase; // "confirmation" or "control"
            public string TrialValidity; // "valid" / "invalid"
            public bool Detected;
        }

        public sealed class ConfirmationRegionResult
        {
            public string Region;
            public bool Flagged;
            public int ConfirmationTrials;
            public int Detected;
            public int NotDetected;
            public string Status; // CONFIRMED / NOT_CONFIRMED / INCONCLUSIVE
        }

        public sealed class ConfirmationResults
        {
            public List<ConfirmationRegionResult> Regions;
            public int ControlTrialsShown;
            public int ControlTrialsDetected;
        }

        /// <summary>Returns null when no confirmation-phase trial exists at all (SPEC 16.2:
        /// "confirmation_results itself is null when no region was flagged").</summary>
        public static ConfirmationResults ComputeConfirmationResults(List<ConfirmationTrialRow> trials, int confirmMinNotDetected)
        {
            var confirmationTrials = trials.Where(t => t.Phase == "confirmation").ToList();
            var controlTrials = trials.Where(t => t.Phase == "control").ToList();

            if (confirmationTrials.Count == 0) return null;

            var flaggedRegions = confirmationTrials
                .Select(t => t.Region)
                .Distinct()
                .OrderBy(r => Array.IndexOf(CanonicalRegions, r))
                .ToList();

            var regionsOut = new List<ConfirmationRegionResult>();
            foreach (var region in flaggedRegions)
            {
                var regionTrials = confirmationTrials.Where(t => t.Region == region).ToList();
                var valid = regionTrials.Where(t => t.TrialValidity == "valid").ToList();
                int detected = valid.Count(t => t.Detected);
                int notDetected = valid.Count - detected;

                string status;
                if (valid.Count < confirmMinNotDetected) status = "INCONCLUSIVE";
                else if (notDetected >= confirmMinNotDetected) status = "CONFIRMED";
                else status = "NOT_CONFIRMED";

                regionsOut.Add(new ConfirmationRegionResult
                {
                    Region = region,
                    Flagged = true,
                    ConfirmationTrials = valid.Count,
                    Detected = detected,
                    NotDetected = notDetected,
                    Status = status,
                });
            }

            return new ConfirmationResults
            {
                Regions = regionsOut,
                ControlTrialsShown = controlTrials.Count,
                ControlTrialsDetected = controlTrials.Count(t => t.Detected),
            };
        }

        // ---- SPEC 18.5 per-eye screening result -------------------------------------------
        // Mirrors analysis/cv_analysis/screening.py's compute_per_eye_screening exactly
        // (section 23.1), including the reason strings verbatim and the ordering convention
        // fixed by testdata/screening_fixture_01.json's "reason_ordering_convention". The
        // between-eye check and visit-level combination are explicitly Step 13 scope (SPEC
        // section 22) and are not implemented here.

        public static readonly IReadOnlyDictionary<string, string> RegionFullNames = new Dictionary<string, string>
        {
            ["UL"] = "Upper-left", ["U"] = "Upper", ["UR"] = "Upper-right", ["R"] = "Right",
            ["BR"] = "Bottom-right", ["B"] = "Bottom", ["BL"] = "Bottom-left", ["L"] = "Left",
        };

        public sealed class ConfirmationStatusInput
        {
            public string Region;
            public string Status; // CONFIRMED / NOT_CONFIRMED / INCONCLUSIVE / NOT_TESTED
        }

        public sealed class PerEyeScreeningResult
        {
            public string Result; // FURTHER_TESTS_RECOMMENDED / NO_FURTHER_TESTS_INDICATED / REPEAT_TEST
            public List<string> Reasons;
        }

        private static string FormatPercent(decimal value)
        {
            // Decimal.ROUND_HALF_EVEN parity: round to nearest integer percent, no decimal point.
            decimal whole = Math.Round(value * 100m, 0, MidpointRounding.ToEven);
            return ((int)whole).ToString(CultureInfo.InvariantCulture);
        }

        public static PerEyeScreeningResult ComputePerEyeScreening(
            string qualityFlag,
            List<ConfirmationStatusInput> confirmationStatuses,
            decimal? upperRate,
            decimal? lowerRate,
            int validTrialsUpper,
            int validTrialsLower,
            decimal? overallRate,
            decimal hemifieldDiffMin,
            int minTrialsPerHalf,
            decimal overallRateMin,
            int controlTrialsShown = 0,
            int controlTrialsDetected = 0,
            decimal minEngagementRate = 0.05m) // allow-literal: PROVISIONAL default, see DECISIONS.md -- mirrors screening.py's own default
        {
            var reasons = new List<string>();

            // Rule 1 (SPEC 18.5): REPEAT_TEST, checked first, takes priority over everything below.
            if (qualityFlag == "invalid") reasons.Add("Assessment quality was INVALID");

            var inconclusiveRegions = confirmationStatuses
                .Where(c => c.Status == "INCONCLUSIVE")
                .Select(c => c.Region)
                .OrderBy(r => Array.IndexOf(CanonicalRegions, r))
                .ToList();
            foreach (var region in inconclusiveRegions)
            {
                reasons.Add($"Confirmation result for {RegionFullNames[region]} was inconclusive");
            }

            if (validTrialsUpper < minTrialsPerHalf) reasons.Add("Not enough valid trials in the upper half to evaluate the hemifield check");
            if (validTrialsLower < minTrialsPerHalf) reasons.Add("Not enough valid trials in the lower half to evaluate the hemifield check");

            // PROVISIONAL rule, HUMAN_CHECKS 2026-12-20 (DECISIONS.md): SPEC 18.5 has no rule
            // for near-zero engagement. "A person who never responds can't be told apart
            // from total field loss" -- an overall detection rate at or below
            // minEngagementRate, or every control trial missed (control trials are drawn
            // from unflagged regions specifically because an attentive patient should
            // detect them easily), is too unreliable to call a result either way.
            if (overallRate.HasValue && overallRate.Value <= minEngagementRate)
            {
                reasons.Add($"Almost no responses were detected ({FormatPercent(overallRate.Value)}%); too unreliable to distinguish from a genuine total field loss");
            }
            if (controlTrialsShown > 0 && controlTrialsDetected == 0)
            {
                reasons.Add("Every control trial (an easy, unflagged region) was missed; the result is not reliable");
            }

            if (reasons.Count > 0) return new PerEyeScreeningResult { Result = "REPEAT_TEST", Reasons = reasons };

            // Rule 2 (SPEC 18.5): otherwise FURTHER_TESTS_RECOMMENDED if any sub-rule trips.
            var confirmedRegions = confirmationStatuses
                .Where(c => c.Status == "CONFIRMED")
                .Select(c => c.Region)
                .OrderBy(r => Array.IndexOf(CanonicalRegions, r))
                .ToList();
            foreach (var region in confirmedRegions)
            {
                reasons.Add($"Confirmed reduced detection in {RegionFullNames[region]}");
            }

            if (upperRate.HasValue && lowerRate.HasValue)
            {
                decimal hemiDiff = Math.Abs(upperRate.Value - lowerRate.Value);
                if (hemiDiff >= hemifieldDiffMin)
                {
                    string pct = FormatPercent(hemiDiff);
                    reasons.Add(lowerRate.Value < upperRate.Value
                        ? $"Lower half weaker than upper half by {pct}%"
                        : $"Upper half weaker than lower half by {pct}%");
                }
            }

            if (overallRate.HasValue && overallRate.Value < overallRateMin)
            {
                reasons.Add($"Overall detection rate below screening threshold ({FormatPercent(overallRate.Value)}%)");
            }

            if (reasons.Count > 0) return new PerEyeScreeningResult { Result = "FURTHER_TESTS_RECOMMENDED", Reasons = reasons };

            // Rule 3: otherwise NO_FURTHER_TESTS_INDICATED.
            return new PerEyeScreeningResult { Result = "NO_FURTHER_TESTS_INDICATED", Reasons = new List<string>() };
        }

        // ---- SPEC 18.5 between-eye check + visit-level combination [v2.13, Step 13] -------
        // Mirrors analysis/cv_analysis/screening.py's compute_visit_screening exactly
        // (section 23.1). [v2.13] "One function, every surface": the Results Dashboard and
        // export code paths both call THIS method to get a visit result -- never a separate
        // copy, never re-derived from raw numbers, never reworded (SPEC 18.5).

        public sealed class EyeScreeningResult
        {
            public string Result; // FURTHER_TESTS_RECOMMENDED / NO_FURTHER_TESTS_INDICATED / REPEAT_TEST
            public List<string> Reasons;
            public decimal? OverallRate;
        }

        /// <summary>Called once per eye, from that eye's perspective: <paramref name="thisEyeResult"/>
        /// is the eye whose card/row is being shown; <paramref name="fellowEyeResult"/> is the other
        /// eye's already-computed per-eye result, or null if no fellow-eye session exists at all.
        /// When there is no fellow eye, or the two sessions were not started within
        /// `visit_window_hours` of each other, the visit result is just this eye's own result
        /// (SPEC 18.5) -- no between-eye check runs. Otherwise the combined visit result follows
        /// the fixed priority: FURTHER_TESTS_RECOMMENDED (either eye, or the between-eye rate
        /// difference) beats REPEAT_TEST (either eye) beats NO_FURTHER_TESTS_INDICATED.</summary>
        public static EyeScreeningResult ComputeVisitScreening(
            EyeScreeningResult thisEyeResult,
            EyeScreeningResult fellowEyeResult,
            bool withinVisitWindow,
            decimal betweenEyeDiffMin)
        {
            if (fellowEyeResult == null || !withinVisitWindow)
            {
                return new EyeScreeningResult { Result = thisEyeResult.Result, Reasons = new List<string>(thisEyeResult.Reasons) };
            }

            var recommendedReasons = new List<string>();
            if (thisEyeResult.Result == "FURTHER_TESTS_RECOMMENDED") recommendedReasons.AddRange(thisEyeResult.Reasons);
            if (fellowEyeResult.Result == "FURTHER_TESTS_RECOMMENDED") recommendedReasons.AddRange(fellowEyeResult.Reasons);

            if (thisEyeResult.OverallRate.HasValue && fellowEyeResult.OverallRate.HasValue)
            {
                decimal diff = Math.Abs(thisEyeResult.OverallRate.Value - fellowEyeResult.OverallRate.Value);
                if (diff >= betweenEyeDiffMin)
                {
                    recommendedReasons.Add($"Right eye and left eye detection rates differ by {FormatPercent(diff)}%");
                }
            }

            if (recommendedReasons.Count > 0) return new EyeScreeningResult { Result = "FURTHER_TESTS_RECOMMENDED", Reasons = recommendedReasons };

            var repeatReasons = new List<string>();
            if (thisEyeResult.Result == "REPEAT_TEST") repeatReasons.AddRange(thisEyeResult.Reasons);
            if (fellowEyeResult.Result == "REPEAT_TEST") repeatReasons.AddRange(fellowEyeResult.Reasons);
            if (repeatReasons.Count > 0) return new EyeScreeningResult { Result = "REPEAT_TEST", Reasons = repeatReasons };

            return new EyeScreeningResult { Result = "NO_FURTHER_TESTS_INDICATED", Reasons = new List<string>() };
        }
    }
}
