using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.DataManagement;

namespace CogniVision.UI.Clinician
{
    /// <summary>
    /// SPEC.md section 22 Step 15 row and section 17.5-17.8: clinician Settings screens
    /// (accounts, backup/restore, export, retention review, change password). This worktree
    /// does not yet have the Step 12/13 clinician Canvas/TMP scaffolding (that UI
    /// infrastructure is being built on a different parallel branch and does not exist here
    /// yet), and strings/en.json -- the project's user-visible string table -- currently has
    /// no "settings.*" entries at all and is a shared file this worktree must not edit (see
    /// docs/DECISIONS.md and the Step 15 report for the full reasoning). So these classes are
    /// deliberately the LOGIC layer only: every button/confirmation/typed-field a real
    /// Settings screen needs, fully wired through CogniVision.Data.DataManagement and
    /// Authorization, fully unit-testable without a scene -- ready for a Canvas/TMP view to
    /// bind to at merge time. Each action never does its own authorization check beyond
    /// what the underlying DataManagement service already enforces (CLAUDE.md: "every
    /// admin-only action goes through the Authorization service, never UI hiding alone") --
    /// these view models do not duplicate or weaken that gate, they just surface its result.
    /// </summary>
    public static class SettingsScreenStrings
    {
        // Real export.plaintext_warning_1/warning_2 keys now exist in strings/en.json
        // (wired directly by SettingsController, not through this re-export layer) --
        // the two placeholder constants that used to stand in for them (and
        // ExportService.PlaintextWarningText/PlaintextAlwaysShownWarningText, which they
        // re-exported) are removed as dead code now that nothing reads them.

        // TODO(orchestrator): needs strings/en.json key "settings.restore.confirm_prompt"
        public const string RestoreConfirmPrompt =
            "Restoring will replace all current data with the chosen backup. The current data is moved aside, not deleted, in case something goes wrong. Type RESTORE to continue."; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md

        public const string RestoreTypedConfirmationPhrase = "RESTORE"; // allow-literal: PROVISIONAL placeholder typed phrase (SPEC 17.5 says "typed confirmation" for restore but does not pin the exact phrase the way it pins "EXPORT PLAINTEXT" -- see DECISIONS.md)

        // TODO(orchestrator): needs strings/en.json key "settings.deletion.confirm_prompt"
        public const string DeletionConfirmPrompt = "Type the patient code to confirm deletion. This cannot be undone from inside the app."; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md

        // TODO(orchestrator): needs strings/en.json key "settings.account_disable.last_admin"
        public const string LastActiveAdminRefusalText = "This is the last active admin account and cannot be disabled."; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md

        // TODO(orchestrator): needs strings/en.json key "settings.retention.review_heading"
        public const string RetentionReviewHeading = "Patients to review (no recent session)"; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md

        // TODO(orchestrator): needs strings/en.json key "settings.backup.reminder" with a
        // {days} template parameter, matching the {file}/{reason} template convention
        // already used by strings/en.json's bootstrap.config_load_error key.
        public const string BackupReminderTemplate = "Last backup: {days} days ago"; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md

        public const string NoBackupYetText = "No backup has been created yet."; // allow-literal: PROVISIONAL placeholder, see DECISIONS.md
    }

    public sealed class ActionResult
    {
        public bool Success;
        public string Message;
        public static ActionResult Ok(string message = null) => new ActionResult { Success = true, Message = message };
        public static ActionResult Fail(string message) => new ActionResult { Success = false, Message = message };
    }

    /// <summary>Settings > Accounts.</summary>
    public sealed class AccountsSettingsViewModel
    {
        private readonly SqliteConnection _connection;
        private readonly KeystoreData _keystore;
        private readonly Role _actingRole;
        private readonly string _actor;

        public AccountsSettingsViewModel(SqliteConnection connection, KeystoreData keystore, Role actingRole, string actor)
        {
            _connection = connection;
            _keystore = keystore;
            _actingRole = actingRole;
            _actor = actor;
        }

        public IReadOnlyList<AccountEntry> Accounts => _keystore.Accounts;

        public ActionResult CreateAccount(byte[] currentMk, string newUsername, string newPassword, Role newRole, long nowUtcMs)
        {
            try
            {
                AccountManagementService.CreateAccount(_connection, _keystore, currentMk, newUsername, newPassword, newRole, _actingRole, _actor, nowUtcMs);
                return ActionResult.Ok();
            }
            catch (Exception e)
            {
                return ActionResult.Fail(e.Message);
            }
        }

        public ActionResult DisableAccount(string username, long nowUtcMs)
        {
            try
            {
                AccountManagementService.DisableAccount(_connection, _keystore, username, _actingRole, _actor, nowUtcMs);
                return ActionResult.Ok();
            }
            catch (AccountManagementService.LastActiveAdminException)
            {
                return ActionResult.Fail(SettingsScreenStrings.LastActiveAdminRefusalText);
            }
            catch (Exception e)
            {
                return ActionResult.Fail(e.Message);
            }
        }
    }

    /// <summary>Settings > Change password.</summary>
    public sealed class ChangePasswordViewModel
    {
        private readonly SqliteConnection _connection;
        private readonly KeystoreData _keystore;
        private readonly Role _role;
        private readonly string _username;

        public ChangePasswordViewModel(SqliteConnection connection, KeystoreData keystore, Role role, string username)
        {
            _connection = connection;
            _keystore = keystore;
            _role = role;
            _username = username;
        }

        public ActionResult ChangePassword(byte[] mk, string newPassword, string newPasswordConfirm, long nowUtcMs)
        {
            if (newPassword != newPasswordConfirm)
            {
                return ActionResult.Fail("The two passwords did not match.");
            }
            try
            {
                AccountManagementService.ChangeOwnPassword(_connection, _keystore, mk, _username, newPassword, _role, _username, nowUtcMs);
                return ActionResult.Ok();
            }
            catch (Exception e)
            {
                return ActionResult.Fail(e.Message);
            }
        }
    }

    /// <summary>Settings > Backup / restore.</summary>
    public sealed class BackupRestoreSettingsViewModel
    {
        private readonly SqliteConnection _connection;
        private readonly string _keyHex;
        private readonly KeystoreData _keystore;
        private readonly Role _role;
        private readonly string _actor;

        public BackupRestoreSettingsViewModel(SqliteConnection connection, string keyHex, KeystoreData keystore, Role role, string actor)
        {
            _connection = connection;
            _keyHex = keyHex;
            _keystore = keystore;
            _role = role;
            _actor = actor;
        }

        public (ActionResult result, string backupFolderPath) CreateBackup(string backupRootDir, long nowUtcMs)
        {
            var outcome = BackupService.CreateBackup(_connection, _keyHex, _keystore, backupRootDir, _role, _actor, nowUtcMs);
            return outcome.Success
                ? (ActionResult.Ok(), outcome.BackupFolderPath)
                : (ActionResult.Fail(outcome.ErrorMessage), null);
        }

        /// <summary>Caller must have already confirmed with the exact typed phrase per
        /// SettingsScreenStrings.RestoreTypedConfirmationPhrase before calling this -- this
        /// method re-checks it anyway (defense in depth, same pattern as every other
        /// typed-confirmation gate in this codebase).</summary>
        public ActionResult RestoreBackup(string appRootDir, string dataDir, string backupFolderPath, string adminUsername, string unlockPasswordOrRecoveryKey, bool isRecoveryKey, string typedConfirmation, long nowUtcMs)
        {
            if (typedConfirmation != SettingsScreenStrings.RestoreTypedConfirmationPhrase)
            {
                return ActionResult.Fail("Typed confirmation did not match.");
            }

            var outcome = RestoreService.Execute(appRootDir, dataDir, backupFolderPath, adminUsername, unlockPasswordOrRecoveryKey, isRecoveryKey, _role, _connection, _actor, nowUtcMs);
            return outcome.Success ? ActionResult.Ok() : ActionResult.Fail($"{outcome.ErrorMessage} (failed at step: {outcome.FailedAtStep})");
        }

        public string BackupReminderText(long nowUtcMs)
        {
            int? days = RetentionService.DaysSinceLastBackup(_connection, nowUtcMs);
            return days.HasValue
                ? SettingsScreenStrings.BackupReminderTemplate.Replace("{days}", days.Value.ToString())
                : SettingsScreenStrings.NoBackupYetText;
        }
    }

    /// <summary>Settings > Export.</summary>
    public sealed class ExportSettingsViewModel
    {
        private readonly SqliteConnection _connection;
        private readonly Role _role;
        private readonly string _actor;
        private readonly string _appDataDir;

        public ExportSettingsViewModel(SqliteConnection connection, Role role, string actor, string appDataDir)
        {
            _connection = connection;
            _role = role;
            _actor = actor;
            _appDataDir = appDataDir;
        }

        // ExportService.CreateEncryptedExport/CreatePlaintextExport throw their password/
        // confirmation-mismatch exceptions BEFORE their own internal try block starts (so
        // those specific failures are never wrapped in an ExportOutcome), unlike every other
        // DataManagement service this view-model layer wraps. Caught here, matching the
        // try/catch-to-ActionResult.Fail pattern every sibling view-model above already uses,
        // so a caller never needs its own try/catch to get a success/error message.
        public ActionResult CreateEncryptedExport(IReadOnlyList<string> sessionIds, string password, string passwordConfirm, string destinationFolder, long nowUtcMs)
        {
            try
            {
                var outcome = ExportService.CreateEncryptedExport(_connection, _role, sessionIds, password, passwordConfirm, destinationFolder, _actor, nowUtcMs);
                return outcome.Success ? ActionResult.Ok(outcome.FilePath) : ActionResult.Fail(outcome.ErrorMessage);
            }
            catch (Exception e)
            {
                return ActionResult.Fail(e.Message);
            }
        }

        public ActionResult CreatePlaintextExport(IReadOnlyList<string> sessionIds, string destinationFolder, string typedConfirmation, long nowUtcMs)
        {
            try
            {
                var outcome = ExportService.CreatePlaintextExport(_connection, _role, sessionIds, destinationFolder, _appDataDir, typedConfirmation, _actor, nowUtcMs);
                return outcome.Success ? ActionResult.Ok(outcome.FilePath) : ActionResult.Fail(outcome.ErrorMessage);
            }
            catch (Exception e)
            {
                return ActionResult.Fail(e.Message);
            }
        }
    }

    /// <summary>Settings > Retention review.</summary>
    public sealed class RetentionSettingsViewModel
    {
        private readonly SqliteConnection _connection;

        public RetentionSettingsViewModel(SqliteConnection connection)
        {
            _connection = connection;
        }

        public IReadOnlyList<RetentionService.PatientForReview> PatientsForReview(int reviewAfterDays, long nowUtcMs)
        {
            return RetentionService.ListPatientsForReview(_connection, reviewAfterDays, nowUtcMs);
        }
    }
}
