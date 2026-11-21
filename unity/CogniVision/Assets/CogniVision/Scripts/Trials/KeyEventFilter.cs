namespace CogniVision.Assessment
{
    /// <summary>
    /// SPEC.md section 7.4: key handling and phase-scoped debounce. Only true key-down edge
    /// transitions should be passed to RegisterKeyDown (OS auto-repeat suppression happens
    /// upstream, in the concrete input source, since detecting a repeat vs. a genuine new
    /// press is an OS/Input-System-level concern, not something this pure filter can see).
    /// "A held key never counts for a later trial": because this filter is only ever told
    /// about genuine down-edges, a key held continuously across a phase change produces no
    /// new edge event at all, so it is naturally never registered for the new phase -- no
    /// special-case code needed, demonstrated directly in KeyEventFilterTests.
    /// </summary>
    public sealed class KeyEventFilter
    {
        private readonly long _debounceMs;
        private long? _lastEligiblePressMsInPhase;
        private bool _keyCurrentlyHeld;

        public KeyEventFilter(long debounceMs)
        {
            _debounceMs = debounceMs;
        }

        /// <summary>Debounce state resets at every phase change (SPEC 7.4), so the first
        /// key-down at or after onset is always eligible even if a stray press happened
        /// just before onset (debounce never crosses phases).</summary>
        public void SetPhase()
        {
            _lastEligiblePressMsInPhase = null;
        }

        /// <summary>Call only for a genuine key-down edge transition. Returns true if the
        /// press is eligible (not debounced); false if discarded.</summary>
        public bool RegisterKeyDown(long tMs)
        {
            _keyCurrentlyHeld = true;

            if (_lastEligiblePressMsInPhase.HasValue && tMs - _lastEligiblePressMsInPhase.Value < _debounceMs)
            {
                return false;
            }

            _lastEligiblePressMsInPhase = tMs;
            return true;
        }

        public void RegisterKeyUp()
        {
            _keyCurrentlyHeld = false;
        }

        public bool IsKeyCurrentlyHeld => _keyCurrentlyHeld;
    }
}
