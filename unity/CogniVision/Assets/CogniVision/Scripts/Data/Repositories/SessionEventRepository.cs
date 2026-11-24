using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Data.Writer;

namespace CogniVision.Data.Repositories
{
    public sealed class SessionEventRecord
    {
        public string EventUuid; // SPEC 16.4: created in memory when the event happens
        public string SessionId;
        public long Timestamp;
        public string Phase;
        public string EventType;
    }

    public static class SessionEventRepository
    {
        private static readonly string[] ConflictColumns = { "event_uuid" };

        public static IdempotentWriteResult InsertIdempotent(SqliteConnection connection, SessionEventRecord record)
        {
            var columns = new Dictionary<string, object>
            {
                ["event_uuid"] = record.EventUuid,
                ["session_id"] = record.SessionId,
                ["timestamp"] = record.Timestamp,
                ["phase"] = record.Phase,
                ["event_type"] = record.EventType,
            };

            return IdempotentWriter.InsertIdempotent(connection, "SessionEvent", ConflictColumns, columns);
        }
    }
}
