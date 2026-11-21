using NUnit.Framework;
using CogniVision.Core.Timing;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 7.1: t_ms(x) = floor((x - mono0) * 1000); epoch_ms = epoch0 + t_ms.</summary>
    public class SessionTimelineTests
    {
        [Test]
        public void ToSessionMs_FloorsFractionalMilliseconds()
        {
            var timeline = new SessionTimeline(mono0Seconds: 10.0, epoch0Ms: 0);
            // 10.0019999s -> 1.9999ms elapsed -> floor to 1ms, never rounds up to 2.
            Assert.That(timeline.ToSessionMs(10.0019999), Is.EqualTo(1));
        }

        [Test]
        public void ToSessionMs_AtMono0_IsZero()
        {
            var timeline = new SessionTimeline(mono0Seconds: 5.0, epoch0Ms: 1000);
            Assert.That(timeline.ToSessionMs(5.0), Is.EqualTo(0));
        }

        [Test]
        public void ToEpochMs_AddsEpoch0ToSessionMs()
        {
            var timeline = new SessionTimeline(mono0Seconds: 5.0, epoch0Ms: 1_700_000_000_000);
            Assert.That(timeline.ToEpochMs(5.123), Is.EqualTo(1_700_000_000_123));
        }

        [Test]
        public void UsesFakeClockForDeterministicTesting()
        {
            var clock = new FakeClock(startSeconds: 100.0);
            var timeline = new SessionTimeline(mono0Seconds: 100.0, epoch0Ms: 0);

            clock.AdvanceSeconds(0.5);
            Assert.That(timeline.ToSessionMs(clock.MonotonicSeconds), Is.EqualTo(500));
        }
    }
}
