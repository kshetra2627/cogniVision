using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 4 AuditEvent and the [v2.7]/[v2.8] write-failure rules.
    /// audit_uuid is created in memory before the first attempt, so any retry of the same
    /// logical row (the DB-action pattern, or the file-operation final row) can never create
    /// a duplicate -- enforced by the UNIQUE constraint, same idempotent-insert pattern as
    /// Trial/SessionEvent (see IdempotentWriter), but AuditEvent additionally supports being
    /// written inside the caller's own transaction (for the "audit row in the same
    /// transaction as the change" rule).</summary>
    public static class AuditEventRepository
    {
        /// <summary>[v2.7] "Database actions... write the audit row in the same
        /// transaction as the change. If the audit insert fails, the whole transaction
        /// rolls back." Caller passes its own open transaction.</summary>
        public static void InsertInTransaction(
            SqliteConnection connection, SqliteTransaction transaction, string auditUuid,
            string operationId, long timestamp, string actor, string action,
            string targetType, string targetId, string outcome, string detail)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = @"
INSERT INTO AuditEvent (audit_uuid, operation_id, timestamp, actor, action, target_type, target_id, outcome, detail)
VALUES ($audit_uuid, $operation_id, $timestamp, $actor, $action, $target_type, $target_id, $outcome, $detail)
ON CONFLICT(audit_uuid) DO NOTHING;";
            var p = cmd.Parameters;
            p.AddWithValue("$audit_uuid", auditUuid);
            p.AddWithValue("$operation_id", (object)operationId ?? System.DBNull.Value);
            p.AddWithValue("$timestamp", timestamp);
            p.AddWithValue("$actor", actor);
            p.AddWithValue("$action", action);
            p.AddWithValue("$target_type", (object)targetType ?? System.DBNull.Value);
            p.AddWithValue("$target_id", (object)targetId ?? System.DBNull.Value);
            p.AddWithValue("$outcome", outcome);
            p.AddWithValue("$detail", (object)detail ?? System.DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        /// <summary>[v2.8] File-operation step 1: the "…_started" row, its own transaction.
        /// If this commit fails, the caller must not do the file work (the operation never
        /// started).</summary>
        public static void InsertStartedFileOp(
            SqliteConnection connection, string startedAuditUuid, string operationId,
            long timestamp, string actor, string startedAction, string targetType, string targetId)
        {
            using var transaction = connection.BeginTransaction();
            InsertInTransaction(connection, transaction, startedAuditUuid, operationId, timestamp, actor, startedAction, targetType, targetId, "success", null);
            transaction.Commit();
        }

        /// <summary>[v2.8] File-operation step 3: the final row, same operation_id, its own
        /// audit_uuid created before the first attempt (per the caller) so a retry of this
        /// exact call can never duplicate it.</summary>
        public static void InsertFinalFileOp(
            SqliteConnection connection, string finalAuditUuid, string operationId,
            long timestamp, string actor, string finalAction, string targetType, string targetId, string outcome, string detail)
        {
            using var transaction = connection.BeginTransaction();
            InsertInTransaction(connection, transaction, finalAuditUuid, operationId, timestamp, actor, finalAction, targetType, targetId, outcome, detail);
            transaction.Commit();
        }

        /// <summary>[v2.8] "Crash between steps 2 and 3": at the next unlock, find every
        /// operation_id with a started row and no row with a different audit_uuid under the
        /// same operation_id -- i.e. the started row is the only row for that operation.</summary>
        public static List<string> FindUnfinishedFileOperationIds(SqliteConnection connection)
        {
            var ids = new List<string>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT operation_id FROM AuditEvent
WHERE operation_id IS NOT NULL
GROUP BY operation_id
HAVING COUNT(*) = 1;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                ids.Add(reader.GetString(0));
            }
            return ids;
        }

        public static void InsertFileOperationOutcomeUnknown(SqliteConnection connection, string auditUuid, string operationId, long timestamp, string actor)
        {
            using var transaction = connection.BeginTransaction();
            InsertInTransaction(connection, transaction, auditUuid, operationId, timestamp, actor, "file_operation_outcome_unknown", null, null, "failure", null);
            transaction.Commit();
        }

        public static int CountForOperation(SqliteConnection connection, string operationId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM AuditEvent WHERE operation_id = $operation_id;";
            cmd.Parameters.AddWithValue("$operation_id", operationId);
            return System.Convert.ToInt32(cmd.ExecuteScalar());
        }

        /// <summary>SPEC 17.7 "Backup reminder: the clinician Home screen shows 'Last
        /// backup: N days ago'." There is no separate "last backup" column anywhere in the
        /// schema; the audit log is already the authoritative, append-only record of every
        /// successful backup_create, so this reads it from there instead of adding a new
        /// mutable field that could drift out of sync with what actually happened. Returns
        /// null if no successful action of this type has ever been recorded.</summary>
        public static long? GetLatestSuccessTimestampForAction(SqliteConnection connection, string action)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT MAX(timestamp) FROM AuditEvent WHERE action = $action AND outcome = 'success';";
            cmd.Parameters.AddWithValue("$action", action);
            var result = cmd.ExecuteScalar();
            return result == null || result is System.DBNull ? (long?)null : System.Convert.ToInt64(result);
        }
    }
}
