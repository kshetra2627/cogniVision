using Microsoft.Data.Sqlite;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.Recovery
{
    /// <summary>SPEC.md section 16.4: on the next unlock, every session still `running`
    /// triggers a recovery dialog. These two methods implement the two choices the
    /// clinician is offered; deciding which one and showing the dialog is a later UI step --
    /// this is the data-layer half the exit criteria need (no trial outcome is ever
    /// invented, per "Never invented").</summary>
    public static class CrashRecoveryService
    {
        /// <summary>"Mark incomplete": status, early_exit, ended_at = time of the last
        /// committed row (or the session's own started_at if no trial was ever committed).
        /// Committed trials are kept unchanged; nothing later is created.</summary>
        public static void MarkIncomplete(SqliteConnection connection, string sessionId, string recoveryEventUuid, long nowUtcMs)
        {
            long? lastCommitted = TrialRepository.FindLastCommittedTimestamp(connection, sessionId);
            long endedAt = lastCommitted ?? SessionRepository.GetStartedAt(connection, sessionId);

            SessionRepository.MarkIncompleteAfterCrash(connection, sessionId, endedAt);

            SessionEventRepository.InsertIdempotent(connection, new SessionEventRecord
            {
                EventUuid = recoveryEventUuid,
                SessionId = sessionId,
                Timestamp = nowUtcMs,
                Phase = "paused",
                EventType = "recovered_after_crash",
            });
        }

        /// <summary>"Discard": status = discarded. Data is kept, not deleted; only the
        /// admin delete action removes it.</summary>
        public static void Discard(SqliteConnection connection, string sessionId)
        {
            SessionRepository.Discard(connection, sessionId);
        }
    }
}
