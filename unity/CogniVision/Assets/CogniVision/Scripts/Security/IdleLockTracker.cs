namespace CogniVision.Security
{
    /// <summary>SPEC.md section 17.5: "Idle lock: clinician screens lock after
    /// idle_lock_minutes; MK stays in memory only if a child session is running, otherwise
    /// it is zeroed. A running child session is never interrupted."</summary>
    public sealed class IdleLockTracker
    {
        private readonly long _idleLockThresholdMs;
        private long _lastActivityMs;

        public IdleLockTracker(int idleLockMinutes)
        {
            _idleLockThresholdMs = idleLockMinutes * 60_000L;
        }

        public void RecordActivity(long nowMs)
        {
            _lastActivityMs = nowMs;
        }

        /// <summary>A running child session is never interrupted, regardless of idle time
        /// on clinician screens.</summary>
        public bool ShouldLock(long nowMs, bool childSessionRunning)
        {
            if (childSessionRunning) return false;
            return nowMs - _lastActivityMs >= _idleLockThresholdMs;
        }
    }
}
