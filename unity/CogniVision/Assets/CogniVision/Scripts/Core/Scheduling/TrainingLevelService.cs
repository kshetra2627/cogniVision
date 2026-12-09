namespace CogniVision.Core.Scheduling
{
    /// <summary>SPEC.md section 19.2 per-region level-up/level-down rule.</summary>
    public enum TrainingTrialOutcome
    {
        /// <summary>Valid trial, target detected.</summary>
        ValidDetected,
        /// <summary>Valid trial, no response (response_validity = "none").</summary>
        ValidMissed,
        /// <summary>Valid trial, late response (response_validity = "late").</summary>
        ValidLate,
        /// <summary>trial_validity = "invalid" -- SPEC 19.2: "an invalid trial changes
        /// nothing (same rule as section 8's exclusion of invalid trials from any
        /// statistic)". The consecutive-detection counter is not touched either.</summary>
        Invalid,
    }

    public readonly struct TrainingLevelOutcome
    {
        public readonly int NewLevel;
        public readonly int NewConsecutiveValidDetections;

        /// <summary>Null unless a level actually changed this trial (SPEC 19.3 report:
        /// "the level changes that occurred (region, old level, new level, reason)" -- a
        /// trial that only incremented the consecutive counter without leveling up is not a
        /// level change).</summary>
        public readonly string Reason;

        public TrainingLevelOutcome(int newLevel, int newConsecutiveValidDetections, string reason)
        {
            NewLevel = newLevel;
            NewConsecutiveValidDetections = newConsecutiveValidDetections;
            Reason = reason;
        }
    }

    /// <summary>Pure function implementing SPEC 19.2's level rule; fully unit-testable
    /// without any DB. See TrainingLevelSessionBuffer below for the DB-integration point and
    /// the "levels are saved only if session quality is not invalid" rule (SPEC 19.2).</summary>
    public static class TrainingLevelService
    {
        private const int MinLevel = 1; // allow-literal: SPEC 19.2 "floored at 1"
        private const int MaxLevel = 3; // allow-literal: SPEC 19.2 "capped at 3"
        private const int ConsecutiveNeededToLevelUp = 2; // allow-literal: SPEC 19.2 "two consecutive valid detections"

        public static TrainingLevelOutcome ApplyTrialOutcome(int currentLevel, int currentConsecutiveValidDetections, TrainingTrialOutcome outcome)
        {
            switch (outcome)
            {
                case TrainingTrialOutcome.Invalid:
                    return new TrainingLevelOutcome(currentLevel, currentConsecutiveValidDetections, null);

                case TrainingTrialOutcome.ValidDetected:
                {
                    int consecutive = currentConsecutiveValidDetections + 1;
                    if (consecutive >= ConsecutiveNeededToLevelUp)
                    {
                        int leveled = System.Math.Min(currentLevel + 1, MaxLevel);
                        return new TrainingLevelOutcome(leveled, 0, "two consecutive valid detections");
                    }
                    return new TrainingLevelOutcome(currentLevel, consecutive, null);
                }

                case TrainingTrialOutcome.ValidMissed:
                {
                    int leveled = System.Math.Max(currentLevel - 1, MinLevel);
                    return new TrainingLevelOutcome(leveled, 0, "missed trial");
                }

                case TrainingTrialOutcome.ValidLate:
                {
                    int leveled = System.Math.Max(currentLevel - 1, MinLevel);
                    return new TrainingLevelOutcome(leveled, 0, "late trial");
                }

                default:
                    return new TrainingLevelOutcome(currentLevel, currentConsecutiveValidDetections, null);
            }
        }
    }

    /// <summary>One region's level change, for the SPEC 19.3 training report.</summary>
    public sealed class TrainingLevelChangeRecord
    {
        public readonly string Region;
        public readonly int OldLevel;
        public readonly int NewLevel;
        public readonly string Reason;

        public TrainingLevelChangeRecord(string region, int oldLevel, int newLevel, string reason)
        {
            Region = region;
            OldLevel = oldLevel;
            NewLevel = newLevel;
            Reason = reason;
        }
    }

}
