namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 14.4: display bands. Mirrors
    /// analysis/cv_analysis/bands.py exactly (section 23.1 golden fixtures).</summary>
    public static class BandAssigner
    {
        public static string AssignBand(decimal? rate, decimal higherMin, decimal mixedMin)
        {
            if (rate == null) return "none";
            if (rate >= higherMin) return "higher";
            if (rate >= mixedMin) return "mixed";
            return "lower";
        }
    }
}
