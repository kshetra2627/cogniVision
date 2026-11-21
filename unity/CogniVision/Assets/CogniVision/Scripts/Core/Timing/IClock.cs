namespace CogniVision.Core.Timing
{
    /// <summary>
    /// SPEC.md section 7.1: IClock.MonotonicSeconds = Time.realtimeSinceStartupAsDouble.
    /// Onset, offset and input events all use this time base. The real implementation
    /// (wrapping UnityEngine.Time) lives in the Input assembly, which has engine references;
    /// Core stays engine-free so trial logic is testable without Play mode.
    /// </summary>
    public interface IClock
    {
        double MonotonicSeconds { get; }
    }
}
