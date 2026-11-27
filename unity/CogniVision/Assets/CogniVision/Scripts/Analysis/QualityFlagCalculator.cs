namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 10: Session Quality. Unity computes quality_flag at session
    /// end; Python recomputes it independently; they must agree (golden fixtures, section
    /// 23.1). Mirrors analysis/cv_analysis/quality.py exactly.</summary>
    public static class QualityFlagCalculator
    {
        public struct Inputs
        {
            public int TotalTrials;
            public int InvalidTrials;
            public bool EarlyExit;
            public int FocusLosses;
            public int StrayPresses;
            public int LongHolds;
        }

        public static string ComputeQualityFlag(
            Inputs inputs, decimal maxInvalidRatio, int maxFocusLosses, int maxStrayPresses, int maxLongHolds)
        {
            if (inputs.TotalTrials == 0 || inputs.EarlyExit) return "invalid";

            decimal invalidRatio = (decimal)inputs.InvalidTrials / inputs.TotalTrials;
            if (invalidRatio > maxInvalidRatio) return "invalid";

            if (inputs.FocusLosses > maxFocusLosses
                || inputs.StrayPresses > maxStrayPresses
                || inputs.LongHolds > maxLongHolds)
            {
                return "warning";
            }

            return "ok";
        }
    }
}
