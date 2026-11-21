namespace CogniVision.Core.Timing
{
    /// <summary>SPEC.md section 7.1: "Tests use a FakeClock advanced manually."</summary>
    public sealed class FakeClock : IClock
    {
        public double MonotonicSeconds { get; private set; }

        public FakeClock(double startSeconds = 0.0)
        {
            MonotonicSeconds = startSeconds;
        }

        public void AdvanceSeconds(double deltaSeconds)
        {
            MonotonicSeconds += deltaSeconds;
        }

        public void SetSeconds(double seconds)
        {
            MonotonicSeconds = seconds;
        }
    }
}
