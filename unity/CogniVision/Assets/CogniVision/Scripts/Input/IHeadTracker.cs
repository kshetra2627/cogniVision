namespace CogniVision.Input
{
    /// <summary>SPEC.md section 2.3: returns head yaw/pitch/roll or null. The only
    /// implementation in this version is NoHeadTracker (always null); the camera is fixed.</summary>
    public interface IHeadTracker
    {
        (double yaw, double pitch, double roll)? GetHeadOrientation();
    }
}
