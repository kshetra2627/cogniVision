namespace CogniVision.UI.Clinician
{
    /// <summary>SPEC.md section 19.1/19.3 and CLAUDE.md: "Never claim training restores,
    /// repairs, improves or protects vision, or slows glaucoma. The only permitted training
    /// disclaimer: 'Rehabilitation exercises. Effect on vision has not been established.'"
    /// `strings/en.json` gained this exact sentence under `training_report.disclaimer` in
    /// Step 13 (used by `TrainingReportController`) -- this constant is kept only as a
    /// byte-for-byte regression guard (`TrainingDisclaimerTests`) and for any training-mode
    /// code that still has no UI/string-table access of its own; any screen that can read
    /// the string table should use the real key, never this constant.
    ///
    /// This sentence must never be hand-typed a second time anywhere else in training code --
    /// always reference Text from here (see TrainingDisclaimerTests.NoSecondHandTypedCopy for
    /// the regression guard).</summary>
    public static class TrainingDisclaimerText
    {
        public const string Text = "Rehabilitation exercises. Effect on vision has not been established.";
    }
}
