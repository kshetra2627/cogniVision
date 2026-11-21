namespace CogniVision.Assessment
{
    /// <summary>
    /// SPEC.md sections 7.3 (windows) and 8 (classification). Pure function over the
    /// session-timeline integer-millisecond values already computed by SessionTimeline --
    /// this class performs no clock reads of its own, so it is testable with plain values
    /// (SPEC 7.1: "Tests use a FakeClock advanced manually, and fake input events with
    /// explicit timestamps").
    /// </summary>
    public static class TrialClassifier
    {
        /// <summary>
        /// on/off/g/T are all in integer ms on the session timeline (SPEC 7.3).
        /// firstEligiblePressMs is the first key-down that survived phase-scoped debounce
        /// and the held-key rule (KeyEventFilter) during this trial's active window, or
        /// null if none. Any later eligible press in the same active window is ignored by
        /// the caller before this is invoked (SPEC 8 "First-response rule": later
        /// key-downs in the same window are ignored, not stray presses).
        /// </summary>
        public static ResponseValidity Classify(
            ResponseWindowMode mode, long on, long off, long g, long timeoutMs, long? firstEligiblePressMs)
        {
            if (!firstEligiblePressMs.HasValue) return ResponseValidity.None;

            long t = firstEligiblePressMs.Value;
            long activeWindowEnd = on + timeoutMs; // half-open: t == activeWindowEnd is NOT in the window

            // A press outside the active window was never this trial's response; the
            // caller is responsible for routing it as a stray press to the surrounding
            // phase instead. Treat it as "no response" for this trial.
            if (t < on || t >= activeWindowEnd) return ResponseValidity.None;

            if (mode == ResponseWindowMode.FullTimeoutWindow)
            {
                // SPEC 7.3: Valid = on <= t < on+T (the whole active window); no late window.
                return ResponseValidity.Valid;
            }

            // exposure_only: Valid = on <= t <= off+g (inclusive); Late = off+g < t < on+T.
            long validUpperBoundInclusive = off + g;
            return t <= validUpperBoundInclusive ? ResponseValidity.Valid : ResponseValidity.Late;
        }

        /// <summary>SPEC 8 "Detected": trial_validity == valid AND a classifying response
        /// exists AND it falls inside the valid window.</summary>
        public static bool IsDetected(TrialValidity trialValidity, ResponseValidity responseValidity)
        {
            return trialValidity == TrialValidity.Valid && responseValidity == ResponseValidity.Valid;
        }

        /// <summary>SPEC 8 "Trial validity": on an invalid trial, detected is always 0,
        /// regardless of the observed response_validity (kept for debugging only).</summary>
        public static bool IsValidTrial(TrialValidity trialValidity) => trialValidity == TrialValidity.Valid;
    }
}
