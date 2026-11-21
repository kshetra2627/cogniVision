using System.Collections.Generic;

namespace CogniVision.Security
{
    /// <summary>SPEC.md section 17.5 permission-matrix actions.</summary>
    public enum SecureAction
    {
        LoginChangeOwnPassword,
        ViewPatientListAndDetail,
        CreatePatientRecordConsent,
        StartSessionLockGalaxy,
        PauseAbortRunningSession,
        ViewResultsQualityReport,
        MarkIncompleteOrDiscard,
        ReassignSession,
        EncryptedExport,
        PlaintextExport,
        CreateBackup,
        RestoreBackup,
        DeletePatientOrSession,
        ResetPlayerProgress,
        CreateDisableAccounts,
        ChangeDisplayProfile,
        ApproveConfigFile,
        ViewAuditLog,
    }

    /// <summary>
    /// SPEC.md section 17.5: "one Authorization service that every clinician-screen action
    /// calls; buttons a role cannot use are hidden, and the service also refuses the action
    /// if called anyway (UI hiding alone is not security)." The permission matrix exactly
    /// as the SPEC table states it. Audit-logging every allowed/refused action is a Step 6
    /// concern (needs the AuditEvent table, which doesn't exist until the persistence layer
    /// is built); this service is the enforcement logic itself.
    /// </summary>
    public static class Authorization
    {
        private static readonly HashSet<SecureAction> ClinicianAllowed = new HashSet<SecureAction>
        {
            SecureAction.LoginChangeOwnPassword,
            SecureAction.ViewPatientListAndDetail,
            SecureAction.CreatePatientRecordConsent,
            SecureAction.StartSessionLockGalaxy,
            SecureAction.PauseAbortRunningSession,
            SecureAction.ViewResultsQualityReport,
            SecureAction.MarkIncompleteOrDiscard,
            SecureAction.ReassignSession,
            SecureAction.EncryptedExport,
            SecureAction.CreateBackup,
        };

        // Admin-only actions, per the SPEC table (everything ClinicianAllowed covers is
        // also allowed for Admin).
        private static readonly HashSet<SecureAction> AdminOnly = new HashSet<SecureAction>
        {
            SecureAction.PlaintextExport,
            SecureAction.RestoreBackup,
            SecureAction.DeletePatientOrSession,
            SecureAction.ResetPlayerProgress,
            SecureAction.CreateDisableAccounts,
            SecureAction.ChangeDisplayProfile,
            SecureAction.ApproveConfigFile,
            SecureAction.ViewAuditLog,
        };

        public static bool IsAllowed(Role role, SecureAction action)
        {
            if (role == Role.Admin)
            {
                return ClinicianAllowed.Contains(action) || AdminOnly.Contains(action);
            }
            return ClinicianAllowed.Contains(action);
        }

        /// <summary>
        /// SPEC 17.5: "Create / disable accounts: cannot disable the last active admin."
        /// </summary>
        public static bool CanDisableAccount(IReadOnlyList<AccountEntry> accounts, string usernameToDisable)
        {
            var target = FindByUsername(accounts, usernameToDisable);
            if (target == null || target.Disabled) return false;
            if (target.Role != Role.Admin) return true;

            int activeAdmins = 0;
            foreach (var a in accounts)
            {
                if (a.Role == Role.Admin && !a.Disabled) activeAdmins++;
            }
            return activeAdmins > 1; // disabling this one must still leave at least one active admin
        }

        private static AccountEntry FindByUsername(IReadOnlyList<AccountEntry> accounts, string username)
        {
            foreach (var a in accounts)
            {
                if (a.Username == username) return a;
            }
            return null;
        }
    }
}
