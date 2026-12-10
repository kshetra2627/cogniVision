using System;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 13.4/17.5 "Reassign a session to another patient (confirmation
    /// + type the target patient code)". Both clinician and admin may reassign (SPEC 17.5
    /// permission table) -- unlike deletion, which is admin-only.</summary>
    public static class SessionReassignmentService
    {
        /// <summary>SPEC 17.6: no patient code in the message (a generic catch-and-log path
        /// could echo it); the typed confirmation's whole point is defeated if the exception
        /// itself hands back the code it expected.</summary>
        public sealed class TypedCodeMismatchException : Exception
        {
            public TypedCodeMismatchException()
                : base("Typed code did not match the target patient code.") { }
        }

        public sealed class TargetPatientNotFoundException : Exception
        {
            public TargetPatientNotFoundException()
                : base("Target patient does not exist.") { }
        }

        /// <summary>SPEC 17.6: never pairs a session id with a patient code in the message.</summary>
        public sealed class SessionNotFoundException : Exception
        {
            public SessionNotFoundException()
                : base("No matching session found for that patient.") { }
        }

        public static void Reassign(
            SqliteConnection connection, string sessionId, string currentPatientId, string targetPatientId,
            string typedTargetPatientCode, Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(connection, role, SecureAction.ReassignSession, actor, nowUtcMs, "session", sessionId);

            if (typedTargetPatientCode != targetPatientId)
            {
                throw new TypedCodeMismatchException();
            }
            if (!PatientRepository.Exists(connection, targetPatientId))
            {
                throw new TargetPatientNotFoundException();
            }

            using (var transaction = connection.BeginTransaction())
            {
                using (var cmd = connection.CreateCommand())
                {
                    cmd.Transaction = transaction;
                    cmd.CommandText = "UPDATE Session SET patient_id = $new_patient_id WHERE session_id = $session_id AND patient_id = $old_patient_id;";
                    cmd.Parameters.AddWithValue("$new_patient_id", targetPatientId);
                    cmd.Parameters.AddWithValue("$session_id", sessionId);
                    cmd.Parameters.AddWithValue("$old_patient_id", currentPatientId);
                    int rows = cmd.ExecuteNonQuery();
                    if (rows == 0)
                    {
                        transaction.Rollback();
                        throw new SessionNotFoundException();
                    }
                }

                AuditEventRepository.InsertInTransaction(
                    connection, transaction, Guid.NewGuid().ToString(), null, nowUtcMs, actor,
                    "session_reassign", "session", sessionId, "success", null);

                transaction.Commit();
            }
        }
    }
}
