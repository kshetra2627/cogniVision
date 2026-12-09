using NUnit.Framework;
using CogniVision.Core.Scheduling;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.2 level-up/level-down rule, every combination
    /// (section 22 Step 14 exit criteria item c).</summary>
    public class TrainingLevelServiceTests
    {
        [Test]
        public void FirstValidDetection_DoesNotLevelUp_OnlyIncrementsCounter()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(1, 0, TrainingTrialOutcome.ValidDetected);
            Assert.That(result.NewLevel, Is.EqualTo(1));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(1));
            Assert.That(result.Reason, Is.Null);
        }

        [Test]
        public void TwoConsecutiveValidDetections_LevelsUp_AndResetsCounter()
        {
            var first = TrainingLevelService.ApplyTrialOutcome(1, 0, TrainingTrialOutcome.ValidDetected);
            var second = TrainingLevelService.ApplyTrialOutcome(first.NewLevel, first.NewConsecutiveValidDetections, TrainingTrialOutcome.ValidDetected);

            Assert.That(second.NewLevel, Is.EqualTo(2));
            Assert.That(second.NewConsecutiveValidDetections, Is.EqualTo(0));
            Assert.That(second.Reason, Is.EqualTo("two consecutive valid detections"));
        }

        [Test]
        public void LevelCannotExceed3_EvenWithMoreConsecutiveDetections()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(3, 1, TrainingTrialOutcome.ValidDetected);
            Assert.That(result.NewLevel, Is.EqualTo(3));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(0));
            Assert.That(result.Reason, Is.EqualTo("two consecutive valid detections"));
        }

        [Test]
        public void ValidMiss_LevelsDown_AndResetsCounter()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(2, 1, TrainingTrialOutcome.ValidMissed);
            Assert.That(result.NewLevel, Is.EqualTo(1));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(0));
            Assert.That(result.Reason, Is.EqualTo("missed trial"));
        }

        [Test]
        public void ValidLate_LevelsDown_AndResetsCounter()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(2, 1, TrainingTrialOutcome.ValidLate);
            Assert.That(result.NewLevel, Is.EqualTo(1));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(0));
            Assert.That(result.Reason, Is.EqualTo("late trial"));
        }

        [Test]
        public void LevelCannotGoBelow1()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(1, 0, TrainingTrialOutcome.ValidMissed);
            Assert.That(result.NewLevel, Is.EqualTo(1));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(0));
        }

        [Test]
        public void InvalidTrial_ChangesNothing_IncludingCounter()
        {
            var result = TrainingLevelService.ApplyTrialOutcome(2, 1, TrainingTrialOutcome.Invalid);
            Assert.That(result.NewLevel, Is.EqualTo(2));
            Assert.That(result.NewConsecutiveValidDetections, Is.EqualTo(1));
            Assert.That(result.Reason, Is.Null);
        }

        [Test]
        public void MissAfterOneValidDetection_ResetsCounter_LevelsDownAnyway()
        {
            var first = TrainingLevelService.ApplyTrialOutcome(2, 0, TrainingTrialOutcome.ValidDetected);
            var second = TrainingLevelService.ApplyTrialOutcome(first.NewLevel, first.NewConsecutiveValidDetections, TrainingTrialOutcome.ValidMissed);

            Assert.That(second.NewLevel, Is.EqualTo(1));
            Assert.That(second.NewConsecutiveValidDetections, Is.EqualTo(0));
        }
    }
}
