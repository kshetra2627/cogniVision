using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 18.2 unit tests: flagging, extra-trial generation, the
    /// max_extra_trials cap and its prioritization/dropping rules. Direct unit tests, no
    /// fixture file needed (same style as SchedulerTests.cs for RegionAllocator).</summary>
    public class ConfirmationSchedulerTests
    {
        private static readonly string[] CanonicalRegions = { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };

        [Test]
        public void NoRegionFlagged_ReturnsEmptyPlan()
        {
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            var rng = new Pcg32(1, 1);

            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 24, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            Assert.That(plan.FlaggedRegions, Is.Empty);
            Assert.That(plan.OrderedRegions, Is.Empty);
        }

        [Test]
        public void OneRegionFlagged_AddsTrialsPerRegionConfirmationPlusControlTrials()
        {
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            notDetected["BL"] = 3;
            var rng = new Pcg32(7, 1);

            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 24, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            Assert.That(plan.FlaggedRegions, Is.EqualTo(new[] { "BL" }));
            Assert.That(plan.OrderedRegions.Count(r => r == "BL"), Is.EqualTo(4));
            Assert.That(plan.OrderedRegions.Count(r => r != "BL"), Is.EqualTo(4)); // control trials
            Assert.That(plan.OrderedRegions.Count, Is.EqualTo(8));
            foreach (var r in plan.OrderedRegions.Where(r => r != "BL"))
            {
                Assert.That(plan.PhaseByRegion[r], Is.EqualTo("control"));
            }
            Assert.That(plan.PhaseByRegion["BL"], Is.EqualTo("confirmation"));
        }

        [Test]
        public void EveryRegionFlagged_AddsZeroControlTrials()
        {
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 5);
            var rng = new Pcg32(11, 1);

            // 8 regions * 4 trials_per_region = 32 > default cap (24), so raise the cap
            // here to isolate the "every region flagged -> zero control" rule from capping.
            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 100, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            Assert.That(plan.FlaggedRegions.Count, Is.EqualTo(8));
            Assert.That(plan.OrderedRegions.Count, Is.EqualTo(32)); // 8 * 4, no control trials added
            Assert.That(plan.PhaseByRegion.Values, Is.All.EqualTo("confirmation"));
        }

        [Test]
        public void CapTight_DropsControlTrialsFirst_BeforeAnyFlaggedRegion()
        {
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            notDetected["BL"] = 6; // single flagged region, needs 4 confirmation trials
            var rng = new Pcg32(21, 1);

            // Cap only allows 4 confirmation + 2 control (not the full default 4 control).
            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 6, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            Assert.That(plan.FlaggedRegions, Is.EqualTo(new[] { "BL" }));
            Assert.That(plan.OrderedRegions.Count(r => r == "BL"), Is.EqualTo(4));
            Assert.That(plan.OrderedRegions.Count, Is.EqualTo(6)); // 4 confirmation + 2 control (dropped from 4)
        }

        [Test]
        public void CapTight_DropsLowestPriorityFlaggedRegionsFirst_KeepingWholeRegionsTogether()
        {
            // Three flagged regions, each would need 4 confirmation trials = 12, but the
            // cap only allows 8 (two regions' worth). BL has the most not-detected (highest
            // priority), U the next, UL the least (lowest priority, dropped first). No
            // control trials should survive either, since even two full regions already
            // use the whole cap.
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            notDetected["UL"] = 2; // lowest priority among the flagged (fewest not-detected)
            notDetected["U"] = 3;
            notDetected["BL"] = 6; // highest priority (most not-detected)
            var rng = new Pcg32(33, 1);

            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 8, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            // Canonical order of the surviving two regions is U (index 1) before BL (index 6).
            Assert.That(plan.FlaggedRegions, Is.EqualTo(new[] { "U", "BL" }));
            Assert.That(plan.OrderedRegions.Count, Is.EqualTo(8));
            Assert.That(plan.OrderedRegions.Count(r => r == "U"), Is.EqualTo(4));
            Assert.That(plan.OrderedRegions.Count(r => r == "BL"), Is.EqualTo(4));
            Assert.That(plan.OrderedRegions.Any(r => r == "UL"), Is.False);
        }

        [Test]
        public void TiesInNotDetectedCount_BrokenByCanonicalRegionOrder()
        {
            // UL and R both have the same not-detected count (3). UL comes first in
            // canonical order (UL, U, UR, R, ...), so UL is higher priority and survives
            // the cap; R is dropped first.
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            notDetected["UL"] = 3;
            notDetected["R"] = 3;
            var rng = new Pcg32(55, 1);

            // maxConsecutiveSameRegion is deliberately generous (4) here: with
            // controlTrialsTotal=0 and only one surviving flagged region, the extra set is
            // four trials of the same region, which run-repair could never satisfy under a
            // tight max_consecutive_same_region=2 -- that is a separate, already-covered
            // concern (RunRepair_NoRunExceedsMaxConsecutiveSameRegion), not what this test
            // is checking (tie-break priority).
            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 0, maxExtraTrials: 4, maxConsecutiveSameRegion: 4,
                maxReshuffleAttempts: 100, stream1: rng);

            Assert.That(plan.FlaggedRegions, Is.EqualTo(new[] { "UL" }));
        }

        [Test]
        public void RunRepair_NoRunExceedsMaxConsecutiveSameRegion()
        {
            var notDetected = CanonicalRegions.ToDictionary(r => r, r => 0);
            notDetected["BL"] = 6;
            notDetected["UR"] = 4;
            var rng = new Pcg32(99, 1);

            var plan = ConfirmationScheduler.Plan(
                notDetected, CanonicalRegions, triggerMinNotDetected: 2, trialsPerRegion: 4,
                controlTrialsTotal: 4, maxExtraTrials: 24, maxConsecutiveSameRegion: 2,
                maxReshuffleAttempts: 100, stream1: rng);

            int run = 1;
            for (int i = 1; i < plan.OrderedRegions.Count; i++)
            {
                run = plan.OrderedRegions[i] == plan.OrderedRegions[i - 1] ? run + 1 : 1;
                Assert.That(run, Is.LessThanOrEqualTo(2));
            }
        }
    }
}
