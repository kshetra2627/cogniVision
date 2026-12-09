using System;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.5: "one Authorization service that every clinician-screen
    /// action calls... the service also refuses the action if called anyway... Every allowed
    /// or refused sensitive action is audit-logged." CogniVision.Security cannot reference
    /// CogniVision.Data (Data already references Security; a reverse reference would be
    /// circular), so the combined check-audit-throw helper for every Step 15 data-management
    /// action lives here instead, on the Data side, where AuditEventRepository is
    /// available.</summary>
    public static class AuthorizationGate
    {
        /// <summary>Throws AuthorizationDeniedException (and writes an "authorization_denied"
        /// audit row first) if role cannot perform action; otherwise returns normally.</summary>
        public static void Require(SqliteConnection connection, Role role, SecureAction action, string actor, long nowUtcMs, string targetType, string targetId)
        {
            if (Authorization.IsAllowed(role, action))
            {
                return;
            }

            AuditEventRepository.InsertFinalFileOp(
                connection, Guid.NewGuid().ToString(), null, nowUtcMs, actor,
                "authorization_denied", targetType, targetId, "failure", action.ToString());

            throw new AuthorizationDeniedException(role, action);
        }
    }
}
