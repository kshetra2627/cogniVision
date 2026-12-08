using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Data.Writer;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 4 Trial table. One row per trial, written once at
    /// LOG_TRIAL, after the trial's window closes (section 16.4) -- there is no partial
    /// trial row, so every field here is required at write time.</summary>
    public sealed class TrialRecord
    {
        public string SessionId;
        public long TrialId;
        public string AsteroidId;
        public string Region;
        public double AngleDeg;
        public double EccentricityDeg;
        public double XPos;
        public double YPos;
        public double SizeDeg;
        public double Brightness;
        public long ExposureMs;
        public long TimeoutMs;
        public long StimulusOnsetTimestamp;
        public long StimulusOffsetTimestamp;
        public long? ResponseTime;
        public long? ReactionTimeMs;
        public string TrialValidity;
        public string InvalidReason;
        public string ResponseValidity;
        public bool Detected;
        public string ResponseSource;

        /// <summary>SPEC 18.2: main / confirmation / control. Defaults to "main" so every
        /// caller written before Step 10 (which only ever logged main-phase trials) keeps
        /// compiling and keeps writing exactly what it always wrote.</summary>
        public string Phase = "main";
    }

    public static class TrialRepository
    {
        private static readonly string[] ConflictColumns = { "session_id", "trial_id" };

        public static IdempotentWriteResult InsertIdempotent(SqliteConnection connection, TrialRecord trial)
        {
            var columns = new Dictionary<string, object>
            {
                ["session_id"] = trial.SessionId,
                ["trial_id"] = trial.TrialId,
                ["asteroid_id"] = trial.AsteroidId,
                ["region"] = trial.Region,
                ["angle_deg"] = trial.AngleDeg,
                ["eccentricity_deg"] = trial.EccentricityDeg,
                ["x_pos"] = trial.XPos,
                ["y_pos"] = trial.YPos,
                ["size_deg"] = trial.SizeDeg,
                ["brightness"] = trial.Brightness,
                ["exposure_ms"] = trial.ExposureMs,
                ["timeout_ms"] = trial.TimeoutMs,
                ["stimulus_onset_timestamp"] = trial.StimulusOnsetTimestamp,
                ["stimulus_offset_timestamp"] = trial.StimulusOffsetTimestamp,
                ["response_time"] = trial.ResponseTime,
                ["reaction_time_ms"] = trial.ReactionTimeMs,
                ["trial_validity"] = trial.TrialValidity,
                ["invalid_reason"] = trial.InvalidReason,
                ["response_validity"] = trial.ResponseValidity,
                ["detected"] = trial.Detected ? 1 : 0,
                ["response_source"] = trial.ResponseSource,
                ["phase"] = trial.Phase,
            };

            return IdempotentWriter.InsertIdempotent(connection, "Trial", ConflictColumns, columns);
        }

        public static long CountCommittedTrials(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return (long)cmd.ExecuteScalar();
        }

        /// <summary>SPEC 16.4 crash recovery: ended_at is the time of the last committed
        /// row. Returns null if no trial was committed before the crash.</summary>
        public static long? FindLastCommittedTimestamp(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT MAX(stimulus_offset_timestamp) FROM Trial WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            var result = cmd.ExecuteScalar();
            return result == null || result is System.DBNull ? (long?)null : System.Convert.ToInt64(result);
        }
    }
}
