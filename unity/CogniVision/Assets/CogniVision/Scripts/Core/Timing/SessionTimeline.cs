using System;
using CogniVision.Core.Constants;

namespace CogniVision.Core.Timing
{
    /// <summary>
    /// SPEC.md section 7.1: "Session timeline in integer milliseconds:
    /// t_ms(x) = floor((x - mono0) * 1000), where mono0 is captured at session start. ...
    /// Fractional milliseconds are always truncated (floor). No other rounding is ever
    /// applied to timing." Also: epoch_ms = epoch0 + t_ms.
    /// </summary>
    public sealed class SessionTimeline
    {
        private readonly double _mono0;
        private readonly long _epoch0Ms;

        public SessionTimeline(double mono0Seconds, long epoch0Ms)
        {
            _mono0 = mono0Seconds;
            _epoch0Ms = epoch0Ms;
        }

        public long ToSessionMs(double monotonicSeconds)
        {
            return (long)Math.Floor((monotonicSeconds - _mono0) * UnitConstants.MillisecondsPerSecond);
        }

        public long ToEpochMs(double monotonicSeconds)
        {
            return _epoch0Ms + ToSessionMs(monotonicSeconds);
        }
    }
}
