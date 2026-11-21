namespace CogniVision.Input
{
    /// <summary>SPEC.md section 2.3/2.5: always null in this version (no head tracking,
    /// camera is fixed). Kept for the future headset (Appendix C -- not built now).</summary>
    public sealed class NoHeadTracker : IHeadTracker
    {
        public (double yaw, double pitch, double roll)? GetHeadOrientation() => null;
    }
}
