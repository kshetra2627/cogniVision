namespace CogniVision.UI.Clinician
{
    /// <summary>SPEC.md section 19.1/19.3 and CLAUDE.md: "Never claim training restores,
    /// repairs, improves or protects vision, or slows glaucoma. The only permitted training
    /// disclaimer: 'Rehabilitation exercises. Effect on vision has not been established.'"
    /// `strings/en.json` has no key for this sentence yet (it currently only has
    /// `screening.*` strings) and that file is claimed by the orchestrator coordinating three
    /// parallel work lines, so this is a local placeholder constant until it exists there.
    ///
    /// TODO(orchestrator): strings/en.json needs key "training.disclaimer" =
    /// "Rehabilitation exercises. Effect on vision has not been established." -- once added,
    /// whatever UI screen shows/starts a training session should read the string table key
    /// instead of this constant, and this file can be deleted.
    ///
    /// This sentence must never be hand-typed a second time anywhere else in training code --
    /// always reference Text from here (see TrainingDisclaimerTests.NoSecondHandTypedCopy for
    /// the regression guard).</summary>
    public static class TrainingDisclaimerText
    {
        public const string Text = "Rehabilitation exercises. Effect on vision has not been established.";
    }
}
