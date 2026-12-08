using System;
using System.Collections.Generic;
using System.Linq;
using CogniVision.Core.Random;

namespace CogniVision.Core.Scheduling
{
    /// <summary>SPEC.md section 18.2: builds the confirmation + control trial region draws
    /// for the same-session confirmation retest, after main-phase flagging. Continues PRNG
    /// stream 1 (the caller passes the same IRandom instance already used for the
    /// main-phase region order / stimulus draws, immediately after it) -- this class never
    /// creates its own IRandom instance. Region allocation for control trials reuses
    /// RegionAllocator.AllocateCounts (section 6.2's even-spread formula, restricted to
    /// unflagged regions) and the final shuffle + run-repair reuses
    /// RegionAllocator.BuildOrderedList (section 6.3), exactly the same rules the main
    /// phase already uses, applied to this whole extra set.</summary>
    public static class ConfirmationScheduler
    {
        public sealed class ExtraTrialPlan
        {
            /// <summary>Final set of regions that get confirmation trials, after flagging
            /// and (if the cap bound) prioritization/dropping. Empty when no region was
            /// flagged -- the whole confirmation phase is then a no-op.</summary>
            public List<string> FlaggedRegions = new List<string>();

            /// <summary>The shuffled, run-repaired region draws for every extra trial
            /// (confirmation and control mixed, per SPEC 18.2 step 4). Empty when no region
            /// was flagged.</summary>
            public List<string> OrderedRegions = new List<string>();

            /// <summary>region -> "confirmation" or "control", for every region present in
            /// OrderedRegions. Flagged and unflagged regions never overlap, so this is
            /// unambiguous per region.</summary>
            public Dictionary<string, string> PhaseByRegion = new Dictionary<string, string>();

            public int ControlTrialsAdded;
        }

        /// <summary>SPEC 18.2 steps 1-4. `mainPhaseNotDetectedByRegion` must contain every
        /// canonical region (missing entries are treated as 0 not-detected).</summary>
        public static ExtraTrialPlan Plan(
            IReadOnlyDictionary<string, int> mainPhaseNotDetectedByRegion,
            IReadOnlyList<string> canonicalRegions,
            int triggerMinNotDetected,
            int trialsPerRegion,
            int controlTrialsTotal,
            int maxExtraTrials,
            int maxConsecutiveSameRegion,
            int maxReshuffleAttempts,
            IRandom stream1)
        {
            var canonicalIndex = new Dictionary<string, int>();
            for (int i = 0; i < canonicalRegions.Count; i++) canonicalIndex[canonicalRegions[i]] = i;

            int NotDetectedCount(string r) => mainPhaseNotDetectedByRegion.TryGetValue(r, out var c) ? c : 0;

            // Step 1: flagging.
            var flagged = canonicalRegions.Where(r => NotDetectedCount(r) >= triggerMinNotDetected).ToList();
            if (flagged.Count == 0) return new ExtraTrialPlan();

            // Step 3: priority order for capping -- most not-detected first, ties broken by
            // canonical region order.
            var priorityOrder = flagged
                .OrderByDescending(NotDetectedCount)
                .ThenBy(r => canonicalIndex[r])
                .ToList();

            var unflagged = canonicalRegions.Where(r => !flagged.Contains(r)).ToList();

            // Step 2 edge case: no unflagged region left means zero control trials, not a
            // reduced number and never substituted from a flagged region.
            int controlCount = unflagged.Count == 0 ? 0 : controlTrialsTotal;

            // Step 3: cap. Control trials are dropped first (partially, if that is enough);
            // only if that still does not fit are whole flagged regions dropped, lowest
            // priority first, keeping whole regions together.
            var keptFlagged = new List<string>(priorityOrder);
            int neededForFlagged = keptFlagged.Count * trialsPerRegion;
            if (neededForFlagged > maxExtraTrials)
            {
                controlCount = 0;
                while (keptFlagged.Count > 0 && keptFlagged.Count * trialsPerRegion > maxExtraTrials)
                {
                    keptFlagged.RemoveAt(keptFlagged.Count - 1); // lowest priority = last in priorityOrder
                }
            }
            else
            {
                controlCount = Math.Min(controlCount, maxExtraTrials - neededForFlagged);
            }

            var finalFlagged = keptFlagged.OrderBy(r => canonicalIndex[r]).ToList();

            // Control region draws: even spread among unflagged regions (section 6.2's
            // formula), so the patient cannot predict from the trial count alone whether a
            // region is being retested.
            var combinedCounts = new Dictionary<string, int>();
            foreach (var r in canonicalRegions) combinedCounts[r] = 0;
            foreach (var r in finalFlagged) combinedCounts[r] = trialsPerRegion;

            if (controlCount > 0 && unflagged.Count > 0)
            {
                var controlCounts = RegionAllocator.AllocateCounts(controlCount, unflagged, stream1);
                foreach (var r in unflagged) combinedCounts[r] += controlCounts[r];
            }

            var orderedRegions = RegionAllocator.BuildOrderedList(
                combinedCounts, canonicalRegions, stream1, maxConsecutiveSameRegion, maxReshuffleAttempts);

            var phaseByRegion = new Dictionary<string, string>();
            foreach (var r in finalFlagged) phaseByRegion[r] = "confirmation";
            foreach (var r in unflagged) if (combinedCounts[r] > 0) phaseByRegion[r] = "control";

            return new ExtraTrialPlan
            {
                FlaggedRegions = finalFlagged,
                OrderedRegions = orderedRegions,
                PhaseByRegion = phaseByRegion,
                ControlTrialsAdded = orderedRegions.Count - finalFlagged.Sum(r => combinedCounts[r]),
            };
        }
    }
}
