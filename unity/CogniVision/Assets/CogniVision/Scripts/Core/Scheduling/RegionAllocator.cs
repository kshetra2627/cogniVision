using System;
using System.Collections.Generic;
using CogniVision.Core.Random;

namespace CogniVision.Core.Scheduling
{
    /// <summary>SPEC.md sections 6.2 (region allocation) and 6.3 (order + run repair).</summary>
    public static class RegionAllocator
    {
        /// <summary>SPEC 6.2: base = trial_count / 8, extra = trial_count % 8; the extra
        /// regions that get +1 are the first `extra` of the canonical list shuffled with the
        /// PRNG. Max difference between any two regions is at most 1.</summary>
        public static Dictionary<string, int> AllocateCounts(int trialCount, IReadOnlyList<string> canonicalRegions, IRandom rng)
        {
            int baseCount = trialCount / canonicalRegions.Count;
            int extra = trialCount % canonicalRegions.Count;

            var counts = new Dictionary<string, int>();
            foreach (var r in canonicalRegions) counts[r] = baseCount;

            var shuffled = new List<string>(canonicalRegions);
            rng.Shuffle(shuffled);
            for (int i = 0; i < extra; i++) counts[shuffled[i]]++;

            return counts;
        }

        /// <summary>SPEC 6.3: build the region list from counts (canonical order), shuffle,
        /// then run-repair so no run exceeds maxConsecutiveSameRegion. Up to 100 reshuffle
        /// attempts; throws if still impossible (SPEC: "reject the config").</summary>
        public static List<string> BuildOrderedList(
            Dictionary<string, int> counts, IReadOnlyList<string> canonicalRegions,
            IRandom rng, int maxConsecutiveSameRegion, int maxReshuffleAttempts)
        {
            var list = new List<string>();
            foreach (var r in canonicalRegions)
            {
                for (int i = 0; i < counts[r]; i++) list.Add(r);
            }

            rng.Shuffle(list);

            for (int attempt = 0; attempt < maxReshuffleAttempts; attempt++)
            {
                if (TryRepair(list, maxConsecutiveSameRegion)) return list;
                rng.Shuffle(list);
            }

            throw new InvalidOperationException(
                $"Could not satisfy max_consecutive_same_region={maxConsecutiveSameRegion} after {maxReshuffleAttempts} attempts.");
        }

        private static bool TryRepair(List<string> list, int maxConsecutiveSameRegion)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (RunLengthAt(list, i) <= maxConsecutiveSameRegion) continue;

                bool fixedHere = false;
                for (int j = i + 1; j < list.Count; j++)
                {
                    if (list[j] == list[i]) continue;

                    (list[i], list[j]) = (list[j], list[i]);
                    if (RunLengthAt(list, i) <= maxConsecutiveSameRegion && RunLengthAt(list, j) <= maxConsecutiveSameRegion)
                    {
                        fixedHere = true;
                        break;
                    }
                    (list[i], list[j]) = (list[j], list[i]); // revert
                }

                if (!fixedHere) return false;
            }
            return true;
        }

        private static int RunLengthAt(List<string> list, int idx)
        {
            string v = list[idx];
            int start = idx;
            while (start > 0 && list[start - 1] == v) start--;
            int end = idx;
            while (end < list.Count - 1 && list[end + 1] == v) end++;
            return end - start + 1;
        }
    }
}
