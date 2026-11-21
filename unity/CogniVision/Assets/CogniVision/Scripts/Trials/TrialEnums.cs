namespace CogniVision.Assessment
{
    /// <summary>SPEC.md section 3.1 response_window_mode.</summary>
    public enum ResponseWindowMode
    {
        ExposureOnly,
        FullTimeoutWindow,
    }

    /// <summary>SPEC.md section 8: response_validity.</summary>
    public enum ResponseValidity
    {
        Valid,
        Late,
        None,
    }

    /// <summary>SPEC.md section 8: trial_validity.</summary>
    public enum TrialValidity
    {
        Valid,
        Invalid,
    }

    /// <summary>SPEC.md section 8: invalid_reason (required iff trial_validity == Invalid).</summary>
    public enum InvalidReason
    {
        FocusLost,
        DisplayChanged,
        ClinicianPause,
        ApplicationInterruption,
        ManualAbort,
    }

    /// <summary>SPEC.md section 7.4: debounce is scoped to a phase.</summary>
    public enum SessionPhase
    {
        PreFirstTrial,
        Trial,
        InterTrial,
        Paused,
    }
}
