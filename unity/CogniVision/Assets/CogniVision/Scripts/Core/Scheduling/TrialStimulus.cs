namespace CogniVision.Core.Scheduling
{
    /// <summary>One trial's stimulus parameters, drawn in the SPEC.md section 6.4 fixed
    /// draw order. Pure data -- no Unity types, so it is identically representable and
    /// comparable in both C# and Python tests.</summary>
    public readonly struct TrialStimulus
    {
        public readonly string Region;
        public readonly double AngleDeg;
        public readonly double EccentricityDeg;
        public readonly double SizeDeg;
        public readonly double Brightness;
        public readonly int ExposureMs;
        public readonly int InterTrialIntervalMs;
        public readonly string AsteroidId;

        public TrialStimulus(string region, double angleDeg, double eccentricityDeg, double sizeDeg,
            double brightness, int exposureMs, int interTrialIntervalMs, string asteroidId)
        {
            Region = region;
            AngleDeg = angleDeg;
            EccentricityDeg = eccentricityDeg;
            SizeDeg = sizeDeg;
            Brightness = brightness;
            ExposureMs = exposureMs;
            InterTrialIntervalMs = interTrialIntervalMs;
            AsteroidId = asteroidId;
        }
    }
}
