using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Legal;
using CogniVision.Core.Strings;
using CogniVision.Data.DataManagement;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using CogniVision.Security;
using CogniVision.UI.Clinician;
using Microsoft.Data.Sqlite;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Settings: "Accounts (admin), display profile..., backup/
    /// restore, export, retention review, change password, about." Sectioned into Accounts,
    /// Backup & restore, Export, Organisation contact (admin), About/Logout/Back -- HUMAN_CHECKS
    /// 2026-12-19 found the previous single flat list "too long, Back cut off" and asked for
    /// clear sections plus the still-missing pieces (Restore, account list/disable, role
    /// choice, confirm password, editable clinician contact). Display profile editing and
    /// retention review still have real backend/view-model layers (Step 15's
    /// SettingsViewModels.cs) but no UI wiring yet here -- tracked, not silently skipped, see
    /// DECISIONS.md.</summary>
    public sealed class SettingsController : MonoBehaviour
    {
        public event Action AboutRequested;
        public event Action LogoutRequested;
        public event Action BackRequested;

        private StringTable _strings;
        private SqliteConnection _conn;
        private KeystoreData _keystore;
        private byte[] _mk;
        private string _actor;
        private Role _role;
        private string _appRootDir;
        private string _dataDir;
        private string _appSettingsFilePath;
        private ClinicianContact _clinicianContact;
        private Action<ClinicianContact> _onClinicianContactChanged;
        private ClinicianScrollScreen _screen;
        private Color _textPrimary;
        private Color _textSecondary;
        private Color _bandHigher;
        private Color _bandLower;
        private Action _onKeystoreChanged;

        public void Build(
            StringTable strings, JsonValue designTokens, SqliteConnection connection,
            KeystoreData keystore, byte[] mk, string actor, Role role, Action onKeystoreChanged,
            string appRootDir, string dataDir, string appSettingsFilePath,
            ClinicianContact clinicianContact, Action<ClinicianContact> onClinicianContactChanged)
        {
            _strings = strings;
            _conn = connection;
            _keystore = keystore;
            _mk = mk;
            _actor = actor;
            _role = role;
            _onKeystoreChanged = onKeystoreChanged;
            _appRootDir = appRootDir;
            _dataDir = dataDir;
            _appSettingsFilePath = appSettingsFilePath;
            _clinicianContact = clinicianContact;
            _onClinicianContactChanged = onClinicianContactChanged;

            var (panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            var bandColors = DesignTokensLoader.LoadBandColors(designTokens);
            _bandHigher = bandColors.Higher;
            _bandLower = bandColors.Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelFill, _textPrimary, _textSecondary, accent);

            _screen.AddHeading(_strings.GetRaw("settings.title"));

            if (_role == Role.Admin)
            {
                BuildAccountsSection();
            }

            BuildBackupRestoreSection();
            BuildExportSection();

            if (_role == Role.Admin)
            {
                BuildContactSection();
            }

            _screen.AddHeading(_strings.GetRaw("about.title"));
            _screen.AddButton(_strings.GetRaw("settings.about_button"), () => AboutRequested?.Invoke());
            _screen.AddSecondaryButton(_strings.GetRaw("settings.logout_button"), () => LogoutRequested?.Invoke());
            _screen.AddSecondaryButton(_strings.GetRaw("settings.back_button"), () => BackRequested?.Invoke());
        }

        /// <summary>HUMAN_CHECKS 2026-12-19: "Accounts needs confirm password + role choice +
        /// account list with disable." New-account role is a toggle (admin vs clinician,
        /// SPEC 17.5's only two roles) rather than a full radio-group widget -- a single
        /// checkbox answers the one yes/no question this needs.</summary>
        private void BuildAccountsSection()
        {
            _screen.AddHeading(_strings.GetRaw("settings.accounts_title"));
            var newUsernameField = _screen.AddTextField(_strings.GetRaw("settings.new_username_placeholder"));
            var newPasswordField = _screen.AddTextField(_strings.GetRaw("settings.new_password_placeholder"), isPassword: true);
            var newPasswordConfirmField = _screen.AddTextField(_strings.GetRaw("settings.new_password_confirm_placeholder"), isPassword: true);
            var adminToggle = _screen.AddToggleRow(_strings.GetRaw("settings.new_account_admin_toggle"));
            var createAccountError = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.create_account_button"), () =>
            {
                if (newPasswordField.text != newPasswordConfirmField.text)
                {
                    createAccountError.text = _strings.GetRaw("settings.password_mismatch"); // allow-literal: string-table value, not a literal itself
                    return;
                }
                try
                {
                    Role newRole = adminToggle.isOn ? Role.Admin : Role.Clinician;
                    AccountManagementService.CreateAccount(_conn, _keystore, _mk, newUsernameField.text, newPasswordField.text, newRole, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    _onKeystoreChanged?.Invoke();
                    Rebuild();
                }
                catch (Exception e) when (e is AccountManagementService.DuplicateUsernameException || e is AccountManagementService.PasswordTooShortException)
                {
                    createAccountError.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                }
            });

            _screen.AddRow(_strings.GetRaw("settings.accounts_list_title"), _textPrimary, bold: true);
            foreach (var account in _keystore.Accounts)
            {
                string roleLabel = account.Role == Role.Admin ? _strings.GetRaw("settings.account_role_admin_label") : _strings.GetRaw("settings.account_role_clinician_label");
                string disabledSuffix = account.Disabled ? _strings.GetRaw("settings.account_disabled_suffix") : string.Empty;
                _screen.AddRow($"{account.Username} - {roleLabel}{disabledSuffix}", _textPrimary); // allow-literal: composed from already-computed account fields, not a literal itself
                if (!account.Disabled)
                {
                    string username = account.Username; // captured per-iteration for the closure below
                    _screen.AddSecondaryButton(_strings.GetRaw("settings.disable_account_button"), () =>
                    {
                        try
                        {
                            AccountManagementService.DisableAccount(_conn, _keystore, username, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                            _onKeystoreChanged?.Invoke();
                            Rebuild();
                        }
                        catch (AccountManagementService.LastActiveAdminException)
                        {
                            createAccountError.text = SettingsScreenStrings.LastActiveAdminRefusalText; // allow-literal: existing PROVISIONAL placeholder constant, not composed here
                        }
                    });
                }
            }
        }

        /// <summary>HUMAN_CHECKS 2026-12-19: "Restore missing (add with typed confirmation)."
        /// BackupRestoreSettingsViewModel.RestoreBackup already re-checks the typed phrase
        /// itself (defense in depth), so this UI only needs to collect the fields SPEC 17.5
        /// restore needs: which backup, which admin account unlocks it, and the typed
        /// confirmation.</summary>
        private void BuildBackupRestoreSection()
        {
            _screen.AddHeading(_strings.GetRaw("settings.backup_title"));
            var backupStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.create_backup_button"), () =>
            {
                try
                {
                    string keyHex = BitConverter.ToString(_mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value
                    var viewModel = new BackupRestoreSettingsViewModel(_conn, keyHex, _keystore, _role, _actor);
                    var (result, _) = viewModel.CreateBackup(Application.persistentDataPath, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    backupStatus.text = result.Success ? _strings.GetRaw("settings.backup_success") : result.Message; // allow-literal: string-table value or the service's own fixed generic message, not composed here
                    backupStatus.color = result.Success ? _bandHigher : _bandLower;
                }
                catch (Exception e)
                {
                    backupStatus.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                    backupStatus.color = _bandLower;
                }
            });

            if (_role != Role.Admin) return;

            _screen.AddRow(_strings.GetRaw("settings.restore_title"), _textPrimary, bold: true);
            var folderField = _screen.AddTextField(_strings.GetRaw("settings.restore_folder_placeholder"));
            var adminUsernameField = _screen.AddTextField(_strings.GetRaw("settings.restore_admin_username_placeholder"));
            var unlockField = _screen.AddTextField(_strings.GetRaw("settings.restore_password_placeholder"), isPassword: true);
            var recoveryKeyToggle = _screen.AddToggleRow(_strings.GetRaw("settings.restore_recovery_key_toggle"));
            var restoreConfirmField = _screen.AddTextField(_strings.GetRaw("settings.restore_confirm_placeholder"));
            var restoreStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddDangerButton(_strings.GetRaw("settings.restore_button"), _bandLower, () =>
            {
                try
                {
                    string keyHex = BitConverter.ToString(_mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value
                    var viewModel = new BackupRestoreSettingsViewModel(_conn, keyHex, _keystore, _role, _actor);
                    var result = viewModel.RestoreBackup(_appRootDir, _dataDir, folderField.text, adminUsernameField.text, unlockField.text, recoveryKeyToggle.isOn, restoreConfirmField.text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    restoreStatus.text = result.Success ? _strings.GetRaw("settings.restore_success") : result.Message; // allow-literal: string-table value or the service's own fixed generic message, not composed here
                    restoreStatus.color = result.Success ? _bandHigher : _bandLower;
                }
                catch (Exception e)
                {
                    restoreStatus.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                    restoreStatus.color = _bandLower;
                }
            });
        }

        /// <summary>SPEC 17.7 export, scoped to one patient at a time (typed patient code) --
        /// SPEC's "choose patient(s)/session(s)" is satisfied here by exporting every session
        /// that patient has, the same granularity Patient detail already uses everywhere else
        /// in this codebase to address one patient. HUMAN_CHECKS 2026-12-19: "Export needs a
        /// folder picker or validated path" -- Unity's standalone Player has no built-in
        /// native folder-picker dialog without a third-party plugin, so the destination field
        /// is pre-filled with a sensible default under this install's own data folder and
        /// validated (non-blank) before either export button does anything, instead of
        /// surfacing a raw exception for an empty path. "'Export (plaintext)' must use the
        /// same red danger style as Delete" -- AddDangerButton instead of AddButton.</summary>
        private void BuildExportSection()
        {
            var exportViewModel = new ExportSettingsViewModel(_conn, _role, _actor, Application.persistentDataPath);
            string defaultExportDir = Path.Combine(Application.persistentDataPath, "Exports"); // allow-literal: sensible default export destination under this install's own data folder, a UX convenience default, not a SPEC value

            _screen.AddHeading(_strings.GetRaw("settings.export_title"));
            var patientCodeField = _screen.AddTextField(_strings.GetRaw("settings.export_patient_code_placeholder"));
            var destinationField = _screen.AddTextField(_strings.GetRaw("settings.export_destination_placeholder"));
            destinationField.text = defaultExportDir; // allow-literal: pre-filling with an already-computed default path, not a literal itself

            var passwordField = _screen.AddTextField(_strings.GetRaw("settings.export_password_placeholder"), isPassword: true);
            var passwordConfirmField = _screen.AddTextField(_strings.GetRaw("settings.export_password_confirm_placeholder"), isPassword: true);
            var encryptedStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.export_encrypted_button"), () =>
            {
                if (!ValidateDestination(destinationField.text, encryptedStatus)) return;
                var sessionIds = ResolveSessionIdsForExport(patientCodeField.text, encryptedStatus);
                if (sessionIds == null) return;
                var result = exportViewModel.CreateEncryptedExport(sessionIds, passwordField.text, passwordConfirmField.text, destinationField.text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                ShowExportResult(encryptedStatus, result);
            });

            if (_role == Role.Admin)
            {
                _screen.AddRow(_strings.GetRaw("settings.export_plaintext_title"), _textPrimary, bold: true);
                _screen.AddRow(_strings.GetRaw("export.plaintext_warning_1"), _bandLower);
                _screen.AddRow(_strings.GetRaw("export.plaintext_warning_2"), _bandLower);
                var typedConfirmationField = _screen.AddTextField(_strings.GetRaw("settings.export_typed_confirmation_placeholder"));
                var plaintextStatus = _screen.AddRow(string.Empty, _bandLower);
                _screen.AddDangerButton(_strings.GetRaw("settings.export_plaintext_button"), _bandLower, () =>
                {
                    if (!ValidateDestination(destinationField.text, plaintextStatus)) return;
                    var sessionIds = ResolveSessionIdsForExport(patientCodeField.text, plaintextStatus);
                    if (sessionIds == null) return;
                    var result = exportViewModel.CreatePlaintextExport(sessionIds, destinationField.text, typedConfirmationField.text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    ShowExportResult(plaintextStatus, result);
                });
            }
        }

        private bool ValidateDestination(string destinationFolder, TextMeshProUGUI statusRow)
        {
            if (!string.IsNullOrWhiteSpace(destinationFolder)) return true;
            statusRow.text = _strings.GetRaw("settings.export_destination_required"); // allow-literal: string-table value, not a literal itself
            statusRow.color = _bandLower;
            return false;
        }

        private List<string> ResolveSessionIdsForExport(string patientCode, TextMeshProUGUI statusRow)
        {
            if (string.IsNullOrWhiteSpace(patientCode) || !PatientRepository.Exists(_conn, patientCode))
            {
                statusRow.text = _strings.GetRaw("settings.export_patient_not_found"); // allow-literal: string-table value, not a literal itself
                statusRow.color = _bandLower;
                return null;
            }

            var sessionIds = SessionRepository.ListForPatient(_conn, patientCode).Select(s => s.SessionId).ToList();
            if (sessionIds.Count == 0)
            {
                statusRow.text = _strings.GetRaw("settings.export_no_sessions"); // allow-literal: string-table value, not a literal itself
                statusRow.color = _bandLower;
                return null;
            }

            return sessionIds;
        }

        private void ShowExportResult(TextMeshProUGUI statusRow, ActionResult result)
        {
            if (result.Success)
            {
                statusRow.text = _strings.Render("settings.export_success", new Dictionary<string, object> { { "path", result.Message } }); // allow-literal: string-table template rendered with the real file path, not a literal itself
                statusRow.color = _bandHigher;
            }
            else
            {
                statusRow.text = result.Message; // allow-literal: ExportSettingsViewModel's own fixed generic message, not composed here
                statusRow.color = _bandLower;
            }
        }

        /// <summary>HUMAN_CHECKS 2026-12-19: "clinician contact details must be editable by an
        /// admin somewhere obvious." app_settings.json's clinician_contact object was
        /// previously set-once at install time with no in-app way to change it.</summary>
        private void BuildContactSection()
        {
            _screen.AddHeading(_strings.GetRaw("settings.contact_title"));
            var organisationField = _screen.AddTextField(_strings.GetRaw("settings.contact_organisation_placeholder"));
            organisationField.text = _clinicianContact.OrganisationName; // allow-literal: pre-filling with the already-loaded current contact value, not a literal itself
            var contactNameField = _screen.AddTextField(_strings.GetRaw("settings.contact_name_placeholder"));
            contactNameField.text = _clinicianContact.ContactName; // allow-literal: pre-filling with the already-loaded current contact value, not a literal itself
            var emailField = _screen.AddTextField(_strings.GetRaw("settings.contact_email_placeholder"));
            emailField.text = _clinicianContact.Email; // allow-literal: pre-filling with the already-loaded current contact value, not a literal itself
            var phoneField = _screen.AddTextField(_strings.GetRaw("settings.contact_phone_placeholder"));
            phoneField.text = _clinicianContact.Phone; // allow-literal: pre-filling with the already-loaded current contact value, not a literal itself
            var contactStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.contact_save_button"), () =>
            {
                try
                {
                    var updated = ClinicianContactSettingsService.UpdateClinicianContact(
                        _conn, _appSettingsFilePath, organisationField.text, contactNameField.text, emailField.text, phoneField.text,
                        _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    _clinicianContact = updated;
                    _onClinicianContactChanged?.Invoke(updated);
                    contactStatus.text = _strings.GetRaw("settings.contact_saved_message"); // allow-literal: string-table value, not a literal itself
                    contactStatus.color = _bandHigher;
                }
                catch (Exception e)
                {
                    contactStatus.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                    contactStatus.color = _bandLower;
                }
            });
        }

        private void Rebuild()
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("settings.title"));

            if (_role == Role.Admin)
            {
                BuildAccountsSection();
            }

            BuildBackupRestoreSection();
            BuildExportSection();

            if (_role == Role.Admin)
            {
                BuildContactSection();
            }

            _screen.AddHeading(_strings.GetRaw("about.title"));
            _screen.AddButton(_strings.GetRaw("settings.about_button"), () => AboutRequested?.Invoke());
            _screen.AddSecondaryButton(_strings.GetRaw("settings.logout_button"), () => LogoutRequested?.Invoke());
            _screen.AddSecondaryButton(_strings.GetRaw("settings.back_button"), () => BackRequested?.Invoke());
        }
    }
}
