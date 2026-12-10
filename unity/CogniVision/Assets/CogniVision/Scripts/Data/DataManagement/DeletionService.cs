using System;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 "Deletion (admin only)". The cascade itself is already
    /// structural (Migration0001InitialSchema.cs: Session/Trial/GameplaySession/
    /// GameplayEvent/SessionEvent/SessionReport all carry "ON DELETE CASCADE" to Patient or
    /// Session; PlayerProgress.unlocked_by_gameplay_session_id carries "ON DELETE SET NULL")
    /// -- a single DELETE with foreign_keys=ON does the whole transaction's worth of work.
    /// This service's job is the authorization gate, the typed-code confirmation check,
    /// the audit row, and the SPEC 17.7 "best effort" secure-delete follow-up
    /// (wal_checkpoint TRUNCATE).</summary>
    public static class DeletionService
    {
        /// <summary>SPEC 17.6: exception messages must never carry a patient code (they can
        /// end up in a generic catch-and-log path, unlike a property the caller must
        /// deliberately choose to read) -- the message is fixed and generic; it never echoes
        /// the expected or typed code.</summary>
        public sealed class TypedCodeMismatchException : Exception
        {
            public TypedCodeMismatchException()
                : base("Typed code did not match the patient code.") { }
        }

        /// <summary>SPEC 17.1 item 6 / 17.5: "Deleting a session or a patient history
        /// requires typing the patient code", admin only for the actual delete action (the
        /// SPEC 17.5 permission table restricts DeletePatientOrSession to Admin).</summary>
        public static void DeletePatientHistory(SqliteConnection connection, string patientId, string typedPatientCode, Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(connection, role, SecureAction.DeletePatientOrSession, actor, nowUtcMs, "patient", patientId);

            if (typedPatientCode != patientId)
            {
                throw new TypedCodeMismatchException();
            }

            using (var transaction = connection.BeginTransaction())
            {
                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = "DELETE FROM Patient WHERE patient_id = $id;";
                cmd.Parameters.AddWithValue("$id", patientId);
                cmd.ExecuteNonQuery();

                AuditEventRepository.InsertInTransaction(
                    connection, transaction, Guid.NewGuid().ToString(), null, nowUtcMs, actor,
                    "patient_delete", "patient", patientId, "success", null);

                transaction.Commit();
            }

            RunSecureDeleteFollowUp(connection);
        }

        /// <summary>SPEC 17.1 item 6 / 17.5: session deletion also requires typing the
        /// patient code it belongs to (there is no separate "session code" to type; SPEC
        /// names only the patient code throughout 17.1/17.5).</summary>
        public static void DeleteSession(SqliteConnection connection, string sessionId, string patientId, string typedPatientCode, Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(connection, role, SecureAction.DeletePatientOrSession, actor, nowUtcMs, "session", sessionId);

            if (typedPatientCode != patientId)
            {
                throw new TypedCodeMismatchException();
            }

            using (var transaction = connection.BeginTransaction())
            {
                using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = "DELETE FROM Session WHERE session_id = $id AND patient_id = $patient_id;";
                cmd.Parameters.AddWithValue("$id", sessionId);
                cmd.Parameters.AddWithValue("$patient_id", patientId);
                int rows = cmd.ExecuteNonQuery();
                if (rows == 0)
                {
                    transaction.Rollback();
                    throw new InvalidOperationException("No matching session found for that patient."); // allow-literal: SPEC 17.6, never pair a session id with a patient code in an exception message
                }

                AuditEventRepository.InsertInTransaction(
                    connection, transaction, Guid.NewGuid().ToString(), null, nowUtcMs, actor,
                    "session_delete", "session", sessionId, "success", null);

                transaction.Commit();
            }

            RunSecureDeleteFollowUp(connection);
        }

        /// <summary>SPEC 17.7 "Best effort: secure_delete = ON overwrites freed database
        /// pages, and after every deletion the app runs PRAGMA wal_checkpoint(TRUNCATE) so
        /// the write-ahead log is folded in and emptied." secure_delete is already ON for
        /// every connection (EncryptedConnection.Open); this just runs the checkpoint.</summary>
        private static void RunSecureDeleteFollowUp(SqliteConnection connection)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
            cmd.ExecuteNonQuery();
        }
    }
}
