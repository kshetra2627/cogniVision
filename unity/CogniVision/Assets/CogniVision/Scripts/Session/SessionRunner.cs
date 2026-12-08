using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Assessment;
using CogniVision.Core.Constants;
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
        /// <summary>responseOffsetMsForTrial(trialIndex) returns the press time measured
        /// from stimulus onset, or null for no press at all, for each 0-based trial index.</summary>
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
            Func<int, long?> responseOffsetMsForTrial)
        {
            SessionRepository.Create(
                connection, sessionId, patientId, "assessment", eye, "laptop_display",
                startedAtUtcMs, configSnapshotJson, displayProfileId, startedByUsername, stimuli.Count);

            long t = startedAtUtcMs;

            for (int i = 0; i < stimuli.Count; i++)
            {
                var stim = stimuli[i];
                long onset = t;
                long offset = onset + stim.ExposureMs;

                long? offsetFromOnset = responseOffsetMsForTrial(i);
                long? absolutePress = offsetFromOnset.HasValue ? onset + offsetFromOnset.Value : (long?)null;

                var responseValidity = TrialClassifier.Classify(mode, onset, offset, responseGraceMs, timeoutMs, absolutePress);
                bool detected = TrialClassifier.IsDetected(TrialValidity.Valid, responseValidity);
                int? reactionTimeMs = detected ? (int?)(absolutePress.Value - onset) : null;

                double xPos = stim.EccentricityDeg * Math.Cos(stim.AngleDeg * UnitConstants.DegToRad) / eccentricityRangeMaxDeg;
                double yPos = stim.EccentricityDeg * Math.Sin(stim.AngleDeg * UnitConstants.DegToRad) / eccentricityRangeMaxDeg;

                var record = new TrialRecord
                {
                    SessionId = sessionId,
                    TrialId = i + 1,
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
                };
                TrialRepository.InsertIdempotent(connection, record);

                t = offset + stim.InterTrialIntervalMs;
            }

            SessionRepository.Complete(connection, sessionId, t, "ok", earlyExit: false);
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
