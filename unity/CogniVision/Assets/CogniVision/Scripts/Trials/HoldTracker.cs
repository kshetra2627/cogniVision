namespace CogniVision.Assessment
{
    /// <summary>
    /// SPEC.md section 7.4 "Long holds [v2.7 exact]": a key_held_long SessionEvent fires at
    /// the moment a hold reaches quality.long_hold_ms (not at release), once per hold. Holds
    /// are only timed in the trial and inter_trial phases; time spent paused does not count.
    /// A hold paused midway does not count the paused time (SPEC 23.5).
    /// </summary>
    public sealed class HoldTracker
    {
        private readonly long _thresholdMs;
        private long? _holdStartMs;
        private long _pausedDurationMs;
        private bool _eventAlreadyEmitted;

        public HoldTracker(long thresholdMs)
        {
            _thresholdMs = thresholdMs;
        }

        public void KeyDown(long tMs)
        {
            _holdStartMs = tMs;
            _pausedDurationMs = 0;
            _eventAlreadyEmitted = false;
        }

        public void KeyUp()
        {
            _holdStartMs = null;
        }

        /// <summary>Call with the duration (ms) the session was paused while this key was
        /// held; that time is excluded from the hold-length calculation.</summary>
        public void AddPausedDuration(long durationMs)
        {
            _pausedDurationMs += durationMs;
        }

        /// <summary>Call with the current session-ms time while the key is held and the
        /// session is not paused. Returns true exactly once per hold, the first time the
        /// (paused-time-excluded) hold length reaches the threshold.</summary>
        public bool CheckForLongHold(long nowMs)
        {
            if (!_holdStartMs.HasValue || _eventAlreadyEmitted) return false;

            long effectiveHoldMs = nowMs - _holdStartMs.Value - _pausedDurationMs;
            if (effectiveHoldMs >= _thresholdMs)
            {
                _eventAlreadyEmitted = true;
                return true;
            }
            return false;
        }

        public bool IsHeld => _holdStartMs.HasValue;
    }
}
