namespace CogniVision.Core.Config
{
    /// <summary>
    /// SPEC.md section 3.3 cross-field validation rules that a JSON Schema alone cannot
    /// express (schema validation in ConfigLoader runs first; these run after).
    /// </summary>
    public static class AssessmentConfigRules
    {
        /// <summary>
        /// timeout_ms is the total response window measured from stimulus onset. It must be
        /// strictly greater than exposure_ms_range[1] + response_grace_ms, so the valid
        /// window always ends before the active window does.
        /// </summary>
        public static bool IsTimeoutValid(int timeoutMs, int exposureMsRangeMax, int responseGraceMs)
        {
            return timeoutMs > exposureMsRangeMax + responseGraceMs;
        }
    }
}
