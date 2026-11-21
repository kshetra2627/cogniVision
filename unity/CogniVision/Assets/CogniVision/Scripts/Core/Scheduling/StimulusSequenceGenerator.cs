using System;
using System.Collections.Generic;
using CogniVision.Core.Constants;
using CogniVision.Core.Random;
using CogniVision.Core.Validation;

namespace CogniVision.Core.Scheduling
{
    /// <summary>
    /// SPEC.md section 6.4: fixed draw order. Pre-generates the whole trial sequence at
    /// session start, entirely from stream 1 (region order shuffle/repair already consumed
    /// stream 1 upstream in RegionAllocator; this class draws, per trial in order: angle,
    /// eccentricity, size, brightness, exposure_ms, inter_trial_interval_ms, asteroid_id).
    /// </summary>
    public static class StimulusSequenceGenerator
    {
        public static List<TrialStimulus> Generate(
            List<string> orderedRegions,
            IRandom stream1,
            double[] eccentricityRangeDeg,
            double[] sizeRangeDeg,
            double[] brightnessRange,
            int[] exposureMsRange,
            int[] interTrialIntervalMsRange,
            double angularJitterDeg)
        {
            var result = new List<TrialStimulus>(orderedRegions.Count);

            foreach (var region in orderedRegions)
            {
                double center = DisplayValidation.RegionCenterDeg[region];
                double angle = stream1.UniformFloat((float)(center - angularJitterDeg), (float)(center + angularJitterDeg));
                angle = Normalize360(angle);

                double eccentricity = stream1.UniformFloat((float)eccentricityRangeDeg[0], (float)eccentricityRangeDeg[1]);
                double size = stream1.UniformFloat((float)sizeRangeDeg[0], (float)sizeRangeDeg[1]);
                double brightness = stream1.UniformFloat((float)brightnessRange[0], (float)brightnessRange[1]);
                int exposureMs = stream1.UniformInt(exposureMsRange[0], exposureMsRange[1]);
                int iti = stream1.UniformInt(interTrialIntervalMsRange[0], interTrialIntervalMsRange[1]);

                int asteroidIndex = stream1.UniformInt(1, UnitConstants.TargetAsteroidVariantCount);
                string asteroidId = $"asteroid_{asteroidIndex:D2}";

                result.Add(new TrialStimulus(region, angle, eccentricity, size, brightness, exposureMs, iti, asteroidId));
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
