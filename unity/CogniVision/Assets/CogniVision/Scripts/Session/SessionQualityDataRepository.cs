using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis.Dashboard;

namespace CogniVision.Session
{
    /// <summary>SPEC.md section 13.4 Session Quality screen: fetches and shapes real Trial/
    /// SessionEvent rows into `SessionQualityViewModel.TrialRow`/`EventRow` -- the screen
    /// itself (`SessionQualityController`, Step 13) and its aggregator
    /// (`SessionQualityViewModel`, Step 13) already existed but nothing ever actually queried
    /// the database for them (the screen was never reachable at all -- found while building
    /// Step 19, see DECISIONS.md). Lives in `CogniVision.Session`, not `CogniVision.Data.
    /// Repositories` with every other repository, because it needs `CogniVision.Analysis`'s
    /// `SessionQualityViewModel` row types -- `CogniVision.Data` cannot reference
    /// `CogniVision.Analysis` (Analysis already depends on Data, so that would be circular),
    /// the same constraint `ExportVisitScreeningAugmenter` (Step 15) already worked around the
    /// same way.</summary>
    public static class SessionQualityDataRepository
    {
        /// <summary>SPEC §10/§13.4: "LowFrameRate" per trial has no stored data anywhere --
        /// no frame-rate measurement exists in the trial engine today (tracked, not invented
        /// here; see DECISIONS.md). Always false until that measurement exists.</summary>
        public static List<SessionQualityViewModel.TrialRow> ListTrialsForQuality(SqliteConnection connection, string sessionId)
        {
            var result = new List<SessionQualityViewModel.TrialRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT phase, trial_validity, invalid_reason FROM Trial WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new SessionQualityViewModel.TrialRow
                {
                    Phase = reader.GetString(0),
                    TrialValidity = reader.GetString(1),
                    InvalidReason = reader.IsDBNull(2) ? null : reader.GetString(2),
                    LowFrameRate = false,
                });
            }
            return result;
        }

        /// <summary>SPEC §13.4 "stray presses (scenery N, mission event N)": a stray_press/
        /// focus_lost/key_held_long SessionEvent counts as "during scenery" if its timestamp
        /// falls inside a completed scenery pass's own window. GameplayEvent only stores each
        /// pass's completion timestamp (its EndMs), not a start/duration column, so the
        /// window is reconstructed from the session's own stored `pass_duration_ms`
        /// (SceneryDirector always uses a fixed, config-driven duration, never a random one --
        /// this reconstruction is exact, not an approximation). "During mission event" is
        /// always false: mission events (SPEC §5.5) do not exist yet (Step 16 scope).</summary>
        public static List<SessionQualityViewModel.EventRow> ListEventsForQuality(SqliteConnection connection, string sessionId, long sceneryPassDurationMs)
        {
            var result = new List<SessionQualityViewModel.EventRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT event_type, timestamp FROM SessionEvent WHERE session_id = $session_id AND event_type IN ('stray_press', 'focus_lost', 'key_held_long');";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string eventType = reader.GetString(0);
                long timestamp = reader.GetInt64(1);
                result.Add(new SessionQualityViewModel.EventRow
                {
                    EventType = eventType,
                    DuringScenery = eventType == "stray_press" && IsDuringASceneryPass(connection, sessionId, timestamp, sceneryPassDurationMs),
                    DuringMissionEvent = false,
                });
            }
            return result;
        }

        private static bool IsDuringASceneryPass(SqliteConnection connection, string sessionId, long timestamp, long passDurationMs)
        {
            // A completed pass's window is [EndMs - passDurationMs, EndMs] (GameplayEvent only
            // stores EndMs). "timestamp is inside that window" rearranges to
            // "timestamp <= EndMs <= timestamp + passDurationMs".
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT COUNT(*) FROM GameplayEvent
WHERE session_id = $session_id AND event_type = 'scenery_asteroid'
  AND event_timestamp >= $timestamp AND event_timestamp <= $window_end;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.Parameters.AddWithValue("$timestamp", timestamp);
            cmd.Parameters.AddWithValue("$window_end", timestamp + passDurationMs);
            return System.Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
    }
}
