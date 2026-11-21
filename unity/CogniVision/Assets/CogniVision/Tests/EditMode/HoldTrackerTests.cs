using NUnit.Framework;
using CogniVision.Assessment;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 7.4 "Long holds" and section 23.5's matching rows.</summary>
    public class HoldTrackerTests
    {
        [Test]
        public void HoldReachingThreshold_EmitsExactlyOnce()
        {
            var tracker = new HoldTracker(thresholdMs: 3000);
            tracker.KeyDown(1000);

            Assert.That(tracker.CheckForLongHold(2999), Is.False); // 1999ms held, not yet
            Assert.That(tracker.CheckForLongHold(4000), Is.True);  // 3000ms held, fires now
            Assert.That(tracker.CheckForLongHold(5000), Is.False); // already emitted, no repeat
        }

        [Test]
        public void HoldFiresImmediatelyAtThreshold_WhileStillHeld()
        {
            var tracker = new HoldTracker(thresholdMs: 3000);
            tracker.KeyDown(1000);
            Assert.That(tracker.CheckForLongHold(4000), Is.True);
            Assert.That(tracker.IsHeld, Is.True); // still held -- event doesn't imply release
        }

        [Test]
        public void PausedDuration_IsExcludedFromHoldLength()
        {
            var tracker = new HoldTracker(thresholdMs: 3000);
            tracker.KeyDown(1000);
            tracker.AddPausedDuration(2000); // 2s of pause doesn't count toward the hold

            // Without excluding the pause, 1000+3000=4000 would already satisfy threshold;
            // with the pause excluded, effective hold at t=4000 is only 4000-1000-2000=1000ms.
            Assert.That(tracker.CheckForLongHold(4000), Is.False);
            Assert.That(tracker.CheckForLongHold(6000), Is.True); // effective hold now 3000ms
        }

        [Test]
        public void ReleaseAndNewKeyDown_ResetsTheHoldTimer()
        {
            var tracker = new HoldTracker(thresholdMs: 3000);
            tracker.KeyDown(1000);
            tracker.KeyUp();
            Assert.That(tracker.IsHeld, Is.False);

            tracker.KeyDown(5000);
            Assert.That(tracker.CheckForLongHold(7999), Is.False); // only 2999ms into the new hold
            Assert.That(tracker.CheckForLongHold(8000), Is.True);
        }
    }
}
