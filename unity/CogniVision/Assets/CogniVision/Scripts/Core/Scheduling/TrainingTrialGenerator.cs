using System.Collections.Generic;
using CogniVision.Core.Config;
using CogniVision.Core.Constants;
using CogniVision.Core.Random;
using CogniVision.Core.Validation;

namespace CogniVision.Core.Scheduling
{
    /// <summary>SPEC.md section 19.2 training trial generation: sibling of
    /// StimulusSequenceGenerator (same per-trial PRNG-range-draw idiom), but each trial first
    /// draws ITS OWN region via a PCG32-weighted draw (TrainingWeighting.DrawRegion) instead
    /// of using a pre-shuffled fixed-count region order, then draws its stimulus parameters
    /// from that region's CURRENT difficulty level's TrainingConfig range. Pure C#, no DB: the
    /// caller supplies the already-computed region weights and each region's current level
    /// (e.g. from TrainingLevelSessionBuffer.CurrentLevel, read once per trial as training
    /// trials level up/down live during the session -- SPEC 19.2 levels apply "per region,
    /// per eye", trial by trial, not frozen at session start).
    ///
    /// SPEC 19.1: "training sessions use the same gameplay, scene, galaxies and rocket skins
    /// as assessment sessions; the difference is entirely in which trial parameters are drawn
    /// and from which region" -- angle/eccentricity/asteroid/ITI draws below intentionally
    /// mirror StimulusSequenceGenerator.Generate exactly for that reason.</summary>
    public static class TrainingTrialGenerator
    {
        public readonly struct TrainingTrial
        {
            public readonly TrialStimulus Stimulus;
            public readonly int LevelAtDraw;

            public TrainingTrial(TrialStimulus stimulus, int levelAtDraw)
            {
                Stimulus = stimulus;
                LevelAtDraw = levelAtDraw;
            }
        }

        /// <summary>SPEC 19.3: training sessions complete "exactly like assessment sessions"
        /// by presenting every planned trial -- trialCount is the same trial_count/mission
        /// convention the config already drives for assessment sessions, passed in by the
        /// caller (never re-derived differently here).</summary>
        public static List<TrainingTrial> Generate(
            int trialCount,
            System.Func<string, int> currentLevelForRegion,
            Dictionary<string, double> regionWeights,
            TrainingConfig trainingConfig,
            IRandom stream,
            double[] eccentricityRangeDeg,
            double angularJitterDeg,
            int[] interTrialIntervalMsRange,
            System.Func<IRandom, string> asteroidIdDraw)
        {
            var result = new List<TrainingTrial>(trialCount);

            for (int i = 0; i < trialCount; i++)
            {
                string region = TrainingWeighting.DrawRegion(regionWeights, stream);
                int level = currentLevelForRegion(region);
                var range = trainingConfig.ForLevel(level);

                double center = DisplayValidation.RegionCenterDeg[region];
                double angle = Normalize360(stream.UniformFloat((float)(center - angularJitterDeg), (float)(center + angularJitterDeg)));
                double eccentricity = stream.UniformFloat((float)eccentricityRangeDeg[0], (float)eccentricityRangeDeg[1]);
                double size = stream.UniformFloat((float)range.SizeRangeDeg[0], (float)range.SizeRangeDeg[1]);
                double brightness = stream.UniformFloat((float)range.BrightnessRange[0], (float)range.BrightnessRange[1]);
                int exposureMs = stream.UniformInt(range.ExposureMsRange[0], range.ExposureMsRange[1]);
                int iti = stream.UniformInt(interTrialIntervalMsRange[0], interTrialIntervalMsRange[1]);
                string asteroidId = asteroidIdDraw(stream);

                var stimulus = new TrialStimulus(region, angle, eccentricity, size, brightness, exposureMs, iti, asteroidId);
                result.Add(new TrainingTrial(stimulus, level));
            }

            return result;
        }

        private static double Normalize360(double angleDeg)
        {
            double a = angleDeg % UnitConstants.FullTurnDeg;
            if (a < 0) a += UnitConstants.FullTurnDeg;
            return a;
        }
    }
}
