using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.2's last bullet and section 21: "Training trial
    /// generation never reads an assessment session's config beyond the weighting input
    /// above; it never changes the main assessment config, and assessment sessions never
    /// read TrainingRegionLevel or weighting (section 4.1 separation rule)." Text-based
    /// source scan, matching AsmdefSeparationTests.cs's existing style of enforcing
    /// architectural separation by an actual test rather than review alone -- reflection alone
    /// cannot prove this because the training and assessment-only files mostly live in the
    /// same assemblies (CogniVision.Core / CogniVision.Analysis / CogniVision.Data).</summary>
    public class TrainingSeparationTests
    {
        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static string ScriptsRoot =>
            Path.Combine(RepoRoot, "unity", "CogniVision", "Assets", "CogniVision", "Scripts");

        private static string AnalysisRoot => Path.Combine(RepoRoot, "analysis");

        private static readonly string[] AssessmentOnlyCSharpFiles =
        {
            "Analysis/ReportStatistics.cs",
            "Analysis/QualityFlagCalculator.cs",
            "Core/Scheduling/ConfirmationScheduler.cs",
            "Core/Scheduling/RegionAllocator.cs",
            "Core/Scheduling/StimulusSequenceGenerator.cs",
        };

        private static readonly string[] AssessmentOnlyPythonFiles =
        {
            "cv_analysis/metrics.py",
            "cv_analysis/confirmation.py",
            "cv_analysis/screening.py",
            "cv_analysis/scheduler.py",
        };

        private static readonly string[] ForbiddenTrainingSymbols =
        {
            "TrainingRegionLevel", "TrainingWeighting", "TrainingLevelService", "TrainingTrialGenerator",
        };

        [Test]
        public void AssessmentOnlyCSharpFiles_NeverReferenceTrainingTypes()
        {
            foreach (var relativePath in AssessmentOnlyCSharpFiles)
            {
                string path = Path.Combine(ScriptsRoot, relativePath);
                Assert.That(File.Exists(path), $"expected file to exist: {path}");
                string text = File.ReadAllText(path);

                foreach (var symbol in ForbiddenTrainingSymbols)
                {
                    Assert.That(text, Does.Not.Contain(symbol),
                        $"{relativePath} must never reference {symbol} (SPEC 19.2/21 separation rule).");
                }
            }
        }

        [Test]
        public void AssessmentOnlyPythonFiles_NeverReferenceTrainingTypes()
        {
            foreach (var relativePath in AssessmentOnlyPythonFiles)
            {
                string path = Path.Combine(AnalysisRoot, relativePath);
                Assert.That(File.Exists(path), $"expected file to exist: {path}");
                string text = File.ReadAllText(path);

                Assert.That(text, Does.Not.Contain("training_region_level"),
                    $"{relativePath} must never reference training_region_level (SPEC 19.2/21 separation rule).");
            }
        }

        [Test]
        public void TrainingReportBuilder_NeverCallsBandAssigner()
        {
            // "BandAssigner" may appear in an explanatory comment (this file's own doc
            // comment warns against calling it); what must never appear is an actual call
            // ("BandAssigner." for a static member access, or "BandAssigner(").
            string path = Path.Combine(ScriptsRoot, "Analysis", "TrainingReportBuilder.cs");
            string text = File.ReadAllText(path);

            Assert.That(text, Does.Not.Contain("BandAssigner."),
                "SPEC 19.3: training reports have no bands -- TrainingReportBuilder must never call BandAssigner.");
            Assert.That(text, Does.Not.Contain("BandAssigner("),
                "SPEC 19.3: training reports have no bands -- TrainingReportBuilder must never call BandAssigner.");
        }

        [Test]
        public void TrainingTrialGenerator_NeverReferencesSessionReportOrConfirmation()
        {
            // SPEC 19.2: training trial generation "never reads an assessment session's
            // config beyond the weighting input" -- it must not reach into
            // SessionReportRepository/confirmation types directly; weighting inputs are
            // precomputed by the caller and passed in as plain data.
            string path = Path.Combine(ScriptsRoot, "Core", "Scheduling", "TrainingTrialGenerator.cs");
            string text = File.ReadAllText(path);

            Assert.That(text, Does.Not.Contain("SessionReportRepository"));
            Assert.That(text, Does.Not.Contain("ConfirmationScheduler"));
        }
    }
}
