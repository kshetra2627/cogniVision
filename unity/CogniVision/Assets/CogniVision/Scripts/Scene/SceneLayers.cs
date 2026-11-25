namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: the fixation target must always render on top of
    /// everything else (destination body, cockpit, scenery). Render-queue/ZTest tricks on a
    /// single camera are not a reliable way to guarantee this under URP's opaque/transparent
    /// pass bucketing; the standard, reliable mechanism is a dedicated Unity layer rendered
    /// by a second "overlay" camera that clears depth and draws after the main camera
    /// (see FixationOverlayCameraSetup). This is a Unity built-in layer index (0-31), not a
    /// SPEC-tunable value.</summary>
    public static class SceneLayers
    {
        public const int FixationLayer = 31; // allow-literal: Unity built-in layer index, not a SPEC-tunable value
    }
}
