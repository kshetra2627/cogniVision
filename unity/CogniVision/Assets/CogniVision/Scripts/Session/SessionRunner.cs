using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Assessment;
using CogniVision.Core.Constants;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;
using CogniVision.Data.Repositories;

namespace CogniVision.Session
{
    /// <summary>Headless session driver for SPEC.md Step 8's end-to-end vertical slice: runs
    /// a full trial sequence through the real classification logic (TrialClassifier, shared
    /// with the live Update-loop) and the real idempotent writer (TrialRepository), without
    /// needing a scene, real wall-clock time, or live Input System events. The live,
    /// frame-by-frame MonoBehaviour that drives this from actual key presses and actual
    /// elapsed time belongs with the child-facing screens (Step 11) and galaxy content
    /// (Steps 9-10), which is when a scene exists to attach it to -- the same deferral
    /// pattern as Steps 4 and 5. This class is the reusable "model" layer that MonoBehaviour
    /// will eventually call into.</summary>
    public static class SessionRunner
    {
        /// <summary>SPEC 18.2: bundles everything RunHeadlessSession needs to generate and
        /// run the confirmation + control phase after the main phase, continuing PRNG
        /// stream 1 from the exact point the caller's main-phase stimulus generation left
        /// it (Stream1 must be the same IRandom instance used to build `stimuli`, never a
        /// freshly-seeded one). Passing null to RunHeadlessSession's `confirmation`
        /// parameter skips this entirely -- existing callers that do not pass it keep
        /// behaving exactly as before Step 10.</summary>
        public sealed class ConfirmationContext
        {
            public IReadOnlyList<string> CanonicalRegions;
            public IRandom Stream1;
            public double[] EccentricityRangeDeg;
            public double[] SizeRangeDeg;
            public double[] BrightnessRange;
            public int[] ExposureMsRange;
            public int[] InterTrialIntervalMsRange;
            public double AngularJitterDeg;
            public int TriggerMinNotDetected;
            public int TrialsPerRegion;
            public int ControlTrialsTotal;
            public int MaxExtraTrials;
            public int MaxConsecutiveSameRegion;
            public int MaxReshuffleAttempts;
        }

        /// <summary>responseOffsetMsForTrial(trialIndex) returns the press time measured
        /// from stimulus onset, or null for no press at all, for each 0-based trial index
        /// across the WHOLE session (main phase, then confirmation/control if any were
        /// added -- the index keeps counting past stimuli.Count).</summary>
        public static void RunHeadlessSession(
            SqliteConnection connection,
            string patientId,
            string sessionId,
            string eye,
            string displayProfileId,
            string configSnapshotJson,
            string startedByUsername,
            long startedAtUtcMs,
            List<TrialStimulus> stimuli,
            ResponseWindowMode mode,
            long responseGraceMs,
            long timeoutMs,
            double eccentricityRangeMaxDeg,
            Func<int, long?> responseOffsetMsForTrial,
            ConfirmationContext confirmation = null)
        {
            SessionRepository.Create(
                connection, sessionId, patientId, "assessment", eye, "laptop_display", true,
                startedAtUtcMs, configSnapshotJson, displayProfileId, startedByUsername, stimuli.Count);

            long t = startedAtUtcMs;
            var notDetectedByRegion = new Dictionary<string, int>();

            for (int i = 0; i < stimuli.Count; i++)
            {
                t = RunOneTrial(
                    connection, sessionId, stimuli[i], i, t, "main", mode, responseGraceMs, timeoutMs,
                    eccentricityRangeMaxDeg, responseOffsetMsForTrial, notDetectedByRegion);
            }

            int totalTrialCount = stimuli.Count;

            if (confirmation != null)
            {
                var plan = ConfirmationScheduler.Plan(
                    notDetectedByRegion, confirmation.CanonicalRegions, confirmation.TriggerMinNotDetected,
                    confirmation.TrialsPerRegion, confirmation.ControlTrialsTotal, confirmation.MaxExtraTrials,
                    confirmation.MaxConsecutiveSameRegion, confirmation.MaxReshuffleAttempts, confirmation.Stream1);

                if (plan.OrderedRegions.Count > 0)
                {
                    var extraStimuli = StimulusSequenceGenerator.Generate(
                        plan.OrderedRegions, confirmation.Stream1, confirmation.EccentricityRangeDeg,
                        confirmation.SizeRangeDeg, confirmation.BrightnessRange, confirmation.ExposureMsRange,
                        confirmation.InterTrialIntervalMsRange, confirmation.AngularJitterDeg);

                    for (int i = 0; i < extraStimuli.Count; i++)
                    {
                        string phase = plan.PhaseByRegion[extraStimuli[i].Region];
                        t = RunOneTrial(
                            connection, sessionId, extraStimuli[i], stimuli.Count + i, t, phase, mode,
                            responseGraceMs, timeoutMs, eccentricityRangeMaxDeg, responseOffsetMsForTrial, null);
                    }

                    totalTrialCount += extraStimuli.Count;
                    SessionRepository.FinalizePlannedTrialCount(connection, sessionId, totalTrialCount);
                }
            }

            SessionRepository.Complete(connection, sessionId, t, "ok", earlyExit: false);
        }

        private static long RunOneTrial(
            SqliteConnection connection, string sessionId, TrialStimulus stim, int trialIndex, long t,
            string phase, ResponseWindowMode mode, long responseGraceMs, long timeoutMs,
            double eccentricityRangeMaxDeg, Func<int, long?> responseOffsetMsForTrial,
            Dictionary<string, int> notDetectedByRegion)
        {
            long onset = t;
            long offset = onset + stim.ExposureMs;

            long? offsetFromOnset = responseOffsetMsForTrial(trialIndex);
            long? absolutePress = offsetFromOnset.HasValue ? onset + offsetFromOnset.Value : (long?)null;

            var responseValidity = TrialClassifier.Classify(mode, onset, offset, responseGraceMs, timeoutMs, absolutePress);
            bool detected = TrialClassifier.IsDetected(TrialValidity.Valid, responseValidity);
            int? reactionTimeMs = detected ? (int?)(absolutePress.Value - onset) : null;

            if (notDetectedByRegion != null && !detected)
            {
                notDetectedByRegion[stim.Region] = notDetectedByRegion.TryGetValue(stim.Region, out var c) ? c + 1 : 1;
            }

            double xPos = stim.EccentricityDeg * Math.Cos(stim.AngleDeg * UnitConstants.DegToRad) / eccentricityRangeMaxDeg;
            double yPos = stim.EccentricityDeg * Math.Sin(stim.AngleDeg * UnitConstants.DegToRad) / eccentricityRangeMaxDeg;

            var record = new TrialRecord
            {
                SessionId = sessionId,
                TrialId = trialIndex + 1,
                AsteroidId = stim.AsteroidId,
                Region = stim.Region,
                AngleDeg = stim.AngleDeg,
                EccentricityDeg = stim.EccentricityDeg,
                XPos = xPos,
                YPos = yPos,
                SizeDeg = stim.SizeDeg,
                Brightness = stim.Brightness,
                ExposureMs = stim.ExposureMs,
                TimeoutMs = timeoutMs,
                StimulusOnsetTimestamp = onset,
                StimulusOffsetTimestamp = offset,
                ResponseTime = absolutePress,
                ReactionTimeMs = reactionTimeMs,
                TrialValidity = "valid",
                InvalidReason = null,
                ResponseValidity = ResponseValidityToString(responseValidity),
                Detected = detected,
                ResponseSource = "keyboard",
                Phase = phase,
            };
            TrialRepository.InsertIdempotent(connection, record);

            return offset + stim.InterTrialIntervalMs;
        }

        private static string ResponseValidityToString(ResponseValidity v)
        {
            switch (v)
            {
                case ResponseValidity.Valid: return "valid";
                case ResponseValidity.Late: return "late";
                default: return "none";
            }
        }
    }
}
