using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using CogniVision.Core.Json;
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
    /// restore, export, retention review, change password, about." Scoped to what Step 13b
    /// needs for a working end-to-end demo plus Export (wired 2026-12-17, see DECISIONS.md):
    /// account creation (admin only), create backup, export (encrypted; plaintext admin
    /// only), and a link to About. Display profile editing, restore, retention review and
    /// change-own-password already have real backend/view-model layers (Step 15's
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
        private ClinicianScrollScreen _screen;
        private Color _bandHigher;
        private Color _bandLower;
        private Action _onKeystoreChanged;

        public void Build(
            StringTable strings, JsonValue designTokens, SqliteConnection connection,
            KeystoreData keystore, byte[] mk, string actor, Role role, Action onKeystoreChanged)
        {
            _strings = strings;
            _conn = connection;
            _keystore = keystore;
            _mk = mk;
            _actor = actor;
            _role = role;
            _onKeystoreChanged = onKeystoreChanged;

            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            var bandColors = DesignTokensLoader.LoadBandColors(designTokens);
            _bandHigher = bandColors.Higher;
            _bandLower = bandColors.Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            _screen.AddHeading(_strings.GetRaw("settings.title"));

            if (_role == Role.Admin)
            {
                _screen.AddRow(_strings.GetRaw("settings.accounts_title"), textPrimary, bold: true);
                var newUsernameField = _screen.AddTextField(_strings.GetRaw("settings.new_username_placeholder"));
                var newPasswordField = _screen.AddTextField(_strings.GetRaw("settings.new_password_placeholder"), isPassword: true);
                var createAccountError = _screen.AddRow(string.Empty, _bandLower);
                _screen.AddButton(_strings.GetRaw("settings.create_account_button"), () =>
                {
                    try
                    {
                        AccountManagementService.CreateAccount(_conn, _keystore, _mk, newUsernameField.text, newPasswordField.text, Role.Clinician, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                        _onKeystoreChanged?.Invoke();
                    }
                    catch (Exception e) when (e is AccountManagementService.DuplicateUsernameException || e is AccountManagementService.PasswordTooShortException)
                    {
                        createAccountError.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                    }
                });
            }

            _screen.AddRow(_strings.GetRaw("settings.backup_title"), textPrimary, bold: true);
            var backupStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.create_backup_button"), () =>
            {
                try
                {
                    string keyHex = BitConverter.ToString(_mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value
                    string backupRootDir = Application.persistentDataPath;
                    var outcome = BackupService.CreateBackup(_conn, keyHex, _keystore, backupRootDir, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    if (outcome.Success)
                    {
                        backupStatus.text = _strings.GetRaw("settings.backup_success"); // allow-literal: string-table value, not a literal itself
                        backupStatus.color = _bandHigher;
                    }
                    else
                    {
                        backupStatus.text = outcome.ErrorMessage; // allow-literal: BackupService's own fixed generic message, not composed here
                        backupStatus.color = _bandLower;
                    }
                }
                catch (Exception e)
                {
                    backupStatus.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                    backupStatus.color = _bandLower;
                }
            });

            BuildExportSection(textPrimary);

            _screen.AddButton(_strings.GetRaw("settings.about_button"), () => AboutRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("settings.logout_button"), () => LogoutRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("settings.back_button"), () => BackRequested?.Invoke());
        }

        /// <summary>SPEC 17.7 export, scoped to one patient at a time (typed patient code) --
        /// SPEC's "choose patient(s)/session(s)" is satisfied here by exporting every session
        /// that patient has, the same granularity Patient detail already uses everywhere else
        /// in this codebase to address one patient. Encrypted export is available to any
        /// clinician/admin; plaintext export (its own warning text, typed "EXPORT PLAINTEXT"
        /// confirmation) is rendered only for an admin role -- the real gate is still
        /// AuthorizationGate inside ExportService, this is UI convenience only, same pattern
        /// the Accounts section above already uses.</summary>
        private void BuildExportSection(Color textPrimary)
        {
            var exportViewModel = new ExportSettingsViewModel(_conn, _role, _actor, Application.persistentDataPath);

            _screen.AddRow(_strings.GetRaw("settings.export_title"), textPrimary, bold: true);
            var patientCodeField = _screen.AddTextField(_strings.GetRaw("settings.export_patient_code_placeholder"));
            var destinationField = _screen.AddTextField(_strings.GetRaw("settings.export_destination_placeholder"));

            var passwordField = _screen.AddTextField(_strings.GetRaw("settings.export_password_placeholder"), isPassword: true);
            var passwordConfirmField = _screen.AddTextField(_strings.GetRaw("settings.export_password_confirm_placeholder"), isPassword: true);
            var encryptedStatus = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.export_encrypted_button"), () =>
            {
                var sessionIds = ResolveSessionIdsForExport(patientCodeField.text, encryptedStatus);
                if (sessionIds == null) return;
                var result = exportViewModel.CreateEncryptedExport(sessionIds, passwordField.text, passwordConfirmField.text, destinationField.text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                ShowExportResult(encryptedStatus, result);
            });

            if (_role == Role.Admin)
            {
                _screen.AddRow(_strings.GetRaw("settings.export_plaintext_title"), textPrimary, bold: true);
                _screen.AddRow(_strings.GetRaw("export.plaintext_warning_1"), _bandLower);
                _screen.AddRow(_strings.GetRaw("export.plaintext_warning_2"), _bandLower);
                var typedConfirmationField = _screen.AddTextField(_strings.GetRaw("settings.export_typed_confirmation_placeholder"));
                var plaintextStatus = _screen.AddRow(string.Empty, _bandLower);
                _screen.AddButton(_strings.GetRaw("settings.export_plaintext_button"), () =>
                {
                    var sessionIds = ResolveSessionIdsForExport(patientCodeField.text, plaintextStatus);
                    if (sessionIds == null) return;
                    var result = exportViewModel.CreatePlaintextExport(sessionIds, destinationField.text, typedConfirmationField.text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    ShowExportResult(plaintextStatus, result);
                });
            }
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
    }
}
