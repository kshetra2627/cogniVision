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

        /// <summary>SPEC 16.4/16.3: "Python analysis fails... dashboard shows live counts
        /// from Trial rows." Only the fields that feed that live-counts computation
        /// (CogniVision.Analysis.ReportStatistics.ComputeReportCore, in the Session layer
        /// that can see both this assembly and Analysis) -- every other TrialRecord field
        /// stays at its default, since this is a read path, not a write one.</summary>
        public static List<TrialRecord> ListForLiveStats(SqliteConnection connection, string sessionId)
        {
            var result = new List<TrialRecord>();
            using var cmd = connection.CreateCommand();
            // HUMAN_CHECKS bug fix, 2026-12-20: phase was missing entirely, so
            // LiveResultsFallback could not tell main-phase trials from confirmation/control
            // trials and was feeding every one of them into ComputeReportCore together --
            // SPEC 18.4 requires main-phase statistics to use main-phase trials only.
            cmd.CommandText = "SELECT region, trial_validity, response_validity, detected, reaction_time_ms, phase FROM Trial WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new TrialRecord
                {
                    Region = reader.GetString(0),
                    TrialValidity = reader.GetString(1),
                    ResponseValidity = reader.GetString(2),
                    Detected = reader.GetInt64(3) == 1, // allow-literal: SQLite stores the detected CHECK(0,1) column as an integer, not a tunable value
                    ReactionTimeMs = reader.IsDBNull(4) ? (long?)null : reader.GetInt64(4), // allow-literal: SELECT column ordinal, not a tunable value
                    Phase = reader.GetString(5), // allow-literal: SELECT column ordinal, not a tunable value
                });
            }
            return result;
        }

        public sealed class TrialLogRow
        {
            public long TrialId;
            public string Region;
            public bool Detected;
            public long? ReactionTimeMs;
            public string Phase;
        }

        /// <summary>HUMAN_CHECKS 2026-12-21: "a per-session trial log (each trial: direction,
        /// seen or not seen, reaction time, phase), so a clinician can check how the result
        /// was reached." Ordered by trial_id so the log reads in the order trials actually
        /// ran -- SessionReport.report_json never carried a per-trial list at all (only
        /// aggregated region/detection-map stats), so this reads straight from Trial rows
        /// regardless of whether analysis succeeded, the same pattern LiveResultsFallback
        /// already uses for live counts.</summary>
        public static List<TrialLogRow> ListForTrialLog(SqliteConnection connection, string sessionId)
        {
            var result = new List<TrialLogRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT trial_id, region, detected, reaction_time_ms, phase FROM Trial WHERE session_id = $session_id ORDER BY trial_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new TrialLogRow
                {
                    TrialId = reader.GetInt64(0),
                    Region = reader.GetString(1),
                    Detected = reader.GetInt64(2) == 1, // allow-literal: SQLite stores the detected CHECK(0,1) column as an integer, not a tunable value
                    ReactionTimeMs = reader.IsDBNull(3) ? (long?)null : reader.GetInt64(3), // allow-literal: SELECT column ordinal, not a tunable value
                    Phase = reader.GetString(4), // allow-literal: SELECT column ordinal, not a tunable value
                });
            }
            return result;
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
