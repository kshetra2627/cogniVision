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

        /// <summary>SPEC 3.3 [v2.3]: "scenery_asteroids.pass_duration_ms + clear_before_onset_ms
        /// &gt; inter_trial_interval_ms[1] (scenery could never fit; reject so the setting
        /// isn't silently useless)." Checked against the inter-trial-interval range's own
        /// maximum, since that is the best case for fitting a pass in.</summary>
        public static bool IsSceneryPassDurationValid(int passDurationMs, int clearBeforeOnsetMs, int interTrialIntervalMsMax)
        {
            return passDurationMs + clearBeforeOnsetMs <= interTrialIntervalMsMax;
        }

        /// <summary>SPEC 3.3 [v2.4]: "star_streak_max_brightness, destination_body.max_brightness
        /// or scenery_asteroids.max_brightness &gt;= brightness_range[0] (decorative light must
        /// stay dimmer than the dimmest target)" is a reject condition -- so this returns true
        /// (valid) only when every decorative brightness is strictly below the dimmest
        /// target.</summary>
        public static bool IsDecorativeBrightnessValid(double starStreakMaxBrightness, double destinationBodyMaxBrightness, double sceneryMaxBrightness, double brightnessRangeMin)
        {
            return starStreakMaxBrightness < brightnessRangeMin
                && destinationBodyMaxBrightness < brightnessRangeMin
                && sceneryMaxBrightness < brightnessRangeMin;
        }
    }
}
