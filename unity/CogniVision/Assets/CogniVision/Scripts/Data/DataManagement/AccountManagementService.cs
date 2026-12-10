using System;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.5 "Create / disable accounts" and "Log in, change own
    /// password". "New accounts get the current MK wrapped with their password. Disabling
    /// removes the wrapped key. Password change re-wraps; MK unchanged." Mutates the given
    /// KeystoreData in place; the caller is responsible for persisting it (DPAPI-protect and
    /// atomically write keystore.dat), same separation as KeystoreService's existing
    /// methods.</summary>
    public static class AccountManagementService
    {
        /// <summary>SPEC 17.6: exception messages here are fixed and generic, never echoing
        /// a username -- the caller (UI) that already knows which username it submitted can
        /// show that itself; a generic catch-and-log path must never pick it up implicitly.</summary>
        public sealed class DuplicateUsernameException : Exception
        {
            public DuplicateUsernameException() : base("An account with that name already exists.") { }
        }

        public sealed class PasswordTooShortException : Exception
        {
            public PasswordTooShortException()
                : base($"Password must be at least {SecurityConstants.MinPasswordLength} characters.") { }
        }

        public sealed class LastActiveAdminException : Exception
        {
            public LastActiveAdminException()
                : base("Cannot disable this account: it is the last active admin.") { }
        }

        public sealed class AccountNotFoundException : Exception
        {
            public AccountNotFoundException() : base("No account with that name exists.") { }
        }

        /// <summary>Admin only (SPEC 17.5 permission table).</summary>
        public static void CreateAccount(
            SqliteConnection auditConnection, KeystoreData keystore, byte[] mk,
            string newUsername, string newPassword, Role newRole,
            Role actingRole, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(auditConnection, actingRole, SecureAction.CreateDisableAccounts, actor, nowUtcMs, "account", newUsername);

            if (keystore.FindAccount(newUsername) != null)
            {
                throw new DuplicateUsernameException();
            }
            if (newPassword == null || newPassword.Length < SecurityConstants.MinPasswordLength)
            {
                throw new PasswordTooShortException();
            }

            var wrapped = CryptoCvAe1.WrapMkWithPassword(mk, newPassword, SecurityConstants.Pbkdf2Iterations);
            keystore.Accounts.Add(new AccountEntry
            {
                Username = newUsername,
                Role = newRole,
                WrappedMkHex = ToHex(wrapped),
                CreatedAtUtcMs = nowUtcMs,
            });

            AuditEventRepository.InsertFinalFileOp(auditConnection, Guid.NewGuid().ToString(), null, nowUtcMs, actor, "account_create", "account", newUsername, "success", newRole.ToString());
        }

        /// <summary>Admin only. SPEC 17.5: "cannot disable the last active admin" --
        /// delegated to Authorization.CanDisableAccount, the single place that rule is
        /// implemented (never re-derived here).</summary>
        public static void DisableAccount(
            SqliteConnection auditConnection, KeystoreData keystore, string usernameToDisable,
            Role actingRole, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(auditConnection, actingRole, SecureAction.CreateDisableAccounts, actor, nowUtcMs, "account", usernameToDisable);

            var account = keystore.FindAccount(usernameToDisable);
            if (account == null)
            {
                throw new AccountNotFoundException();
            }
            if (!Authorization.CanDisableAccount(keystore.Accounts, usernameToDisable))
            {
                throw new LastActiveAdminException();
            }

            account.Disabled = true;
            account.WrappedMkHex = null; // SPEC 17.5: "Disabling removes the wrapped key."

            AuditEventRepository.InsertFinalFileOp(auditConnection, Guid.NewGuid().ToString(), null, nowUtcMs, actor, "account_disable", "account", usernameToDisable, "success", null);
        }

        /// <summary>Any logged-in account may change its own password (SPEC 17.5: "Log in,
        /// change own password" has no admin-only extra requirement). mk is the
        /// already-unwrapped master key from this account's current session (password
        /// change re-wraps the SAME mk; the mk itself never changes).</summary>
        public static void ChangeOwnPassword(
            SqliteConnection auditConnection, KeystoreData keystore, byte[] mk,
            string username, string newPassword, Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(auditConnection, role, SecureAction.LoginChangeOwnPassword, actor, nowUtcMs, "account", username);

            var account = keystore.FindAccount(username);
            if (account == null)
            {
                throw new AccountNotFoundException();
            }
            if (newPassword == null || newPassword.Length < SecurityConstants.MinPasswordLength)
            {
                throw new PasswordTooShortException();
            }

            var wrapped = CryptoCvAe1.WrapMkWithPassword(mk, newPassword, SecurityConstants.Pbkdf2Iterations);
            account.WrappedMkHex = ToHex(wrapped);

            AuditEventRepository.InsertFinalFileOp(auditConnection, Guid.NewGuid().ToString(), null, nowUtcMs, actor, "password_change", "account", username, "success", null);
        }

        private static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }
}
