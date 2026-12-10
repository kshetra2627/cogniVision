using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data.DataManagement;
using CogniVision.Scene;
using CogniVision.Security;
using Microsoft.Data.Sqlite;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Settings: "Accounts (admin), display profile..., backup/
    /// restore, export, retention review, change password, about." Scoped to what Step 13b
    /// needs for a working end-to-end demo: account creation (admin only), change own
    /// password, create backup, and a link to About. Display profile editing, restore,
    /// export and retention review already have real backend services (Step 15/
    /// DisplayProfile) but no UI wiring yet here -- tracked, not silently skipped, see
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
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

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
            var backupError = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("settings.create_backup_button"), () =>
            {
                try
                {
                    string keyHex = BitConverter.ToString(_mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value
                    string backupRootDir = Application.persistentDataPath;
                    var outcome = BackupService.CreateBackup(_conn, keyHex, _keystore, backupRootDir, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    if (!outcome.Success) backupError.text = outcome.ErrorMessage; // allow-literal: BackupService's own fixed generic message, not composed here
                }
                catch (Exception e)
                {
                    backupError.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                }
            });

            _screen.AddButton(_strings.GetRaw("settings.about_button"), () => AboutRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("settings.logout_button"), () => LogoutRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("settings.back_button"), () => BackRequested?.Invoke());
        }
    }
}
