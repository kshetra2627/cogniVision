using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Data.Writer;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 4 GameplayEvent. Non-assessment scenery/mission events only
    /// -- never used for any assessment statistic (section 4.1 separation rule). This table
    /// has no UNIQUE identity column of its own in SPEC's data model, so (unlike Trial/
    /// SessionEvent/AuditEvent) it is written as a plain idempotent-by-construction insert:
    /// the writer queue gives every in-memory event a UUID purely for de-duplication before
    /// it reaches this repository (not persisted as a column, since SPEC does not define
    /// one), so a retried write is detected and skipped by the queue layer, not the DB.</summary>
    public sealed class GameplayEventRecord
    {
        public string GameplaySessionId;
        public string SessionId;
        public string EventType;
        public string EventRef;
        public string Direction;
        public string Outcome;
        public string Phase;
        public long EventTimestamp;
        public long? PrecedingTrialId;
    }

    public static class GameplayEventRepository
    {
        public static void Insert(SqliteConnection connection, GameplayEventRecord record)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO GameplayEvent (gameplay_session_id, session_id, event_type, event_ref, direction,
                            outcome, phase, event_timestamp, preceding_trial_id)
VALUES ($gameplay_session_id, $session_id, $event_type, $event_ref, $direction,
        $outcome, $phase, $event_timestamp, $preceding_trial_id);";
            var p = cmd.Parameters;
            p.AddWithValue("$gameplay_session_id", record.GameplaySessionId);
            p.AddWithValue("$session_id", record.SessionId);
            p.AddWithValue("$event_type", record.EventType);
            p.AddWithValue("$event_ref", (object)record.EventRef ?? System.DBNull.Value);
            p.AddWithValue("$direction", (object)record.Direction ?? System.DBNull.Value);
            p.AddWithValue("$outcome", record.Outcome);
            p.AddWithValue("$phase", record.Phase);
            p.AddWithValue("$event_timestamp", record.EventTimestamp);
            p.AddWithValue("$preceding_trial_id", (object)record.PrecedingTrialId ?? System.DBNull.Value);
            cmd.ExecuteNonQuery();
        }
    }
}
