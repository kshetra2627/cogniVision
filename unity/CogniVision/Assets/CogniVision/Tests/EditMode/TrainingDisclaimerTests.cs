using System.IO;
using NUnit.Framework;
using UnityEngine;
using CogniVision.UI.Clinician;

namespace CogniVision.Tests.EditMode
{
    /// <summary>CLAUDE.md / SPEC.md section 19.1/20: the only permitted training-effect
    /// sentence is "Rehabilitation exercises. Effect on vision has not been established."
    /// -- a byte-for-byte regression guard, plus a scan proving no second, differently
    /// worded, hand-typed copy of a vision-effect claim exists anywhere in the training
    /// code this step added.</summary>
    public class TrainingDisclaimerTests
    {
        private const string ExactSpecSentence = "Rehabilitation exercises. Effect on vision has not been established.";

        [Test]
        public void Constant_MatchesSpecSentence_ByteForByte()
        {
            Assert.That(TrainingDisclaimerText.Text, Is.EqualTo(ExactSpecSentence));
        }

        [Test]
        public void NoSecondHandTypedCopy_OfAVisionEffectClaim_InTrainingFiles()
        {
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            string scriptsRoot = Path.Combine(repoRoot, "unity", "CogniVision", "Assets", "CogniVision", "Scripts");

            string[] trainingFiles =
            {
                Path.Combine(scriptsRoot, "Core", "Scheduling", "TrainingWeighting.cs"),
                Path.Combine(scriptsRoot, "Core", "Scheduling", "TrainingLevelService.cs"),
                Path.Combine(scriptsRoot, "Core", "Scheduling", "TrainingTrialGenerator.cs"),
                Path.Combine(scriptsRoot, "Core", "Config", "TrainingConfig.cs"),
                Path.Combine(scriptsRoot, "Analysis", "TrainingReportBuilder.cs"),
                Path.Combine(scriptsRoot, "Data", "Repositories", "TrainingRegionLevelRepository.cs"),
                Path.Combine(scriptsRoot, "Data", "Repositories", "TrainingLevelSessionBuffer.cs"),
            };

            foreach (var path in trainingFiles)
            {
                Assert.That(File.Exists(path), $"expected file to exist: {path}");
                string text = File.ReadAllText(path);

                // Any of these words outside TrainingDisclaimerText.cs itself would be a
                // hand-typed second copy of a vision-effect claim -- forbidden by CLAUDE.md:
                // "Never claim training restores, repairs, improves or protects vision, or
                // slows glaucoma."
                Assert.That(text, Does.Not.Contain("restores vision"));
                Assert.That(text, Does.Not.Contain("repairs vision"));
                Assert.That(text, Does.Not.Contain("improves vision"));
                Assert.That(text, Does.Not.Contain("protects vision"));
                Assert.That(text, Does.Not.Contain("slows glaucoma"));
                Assert.That(text, Does.Not.Contain("Rehabilitation exercises. Effect on vision"),
                    $"{path} hand-types the disclaimer sentence instead of referencing TrainingDisclaimerText.Text.");
            }
        }
    }
}
