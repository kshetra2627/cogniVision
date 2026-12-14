using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;
using CogniVision.Security;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 17.5: "Log in... with lockout and recovery key flow."
    /// `KeystoreService.TryLogin`/`UseRecoveryKey` already implement every rule (generic
    /// message for unknown/locked accounts, dummy PBKDF2 work, lockout persistence) -- this
    /// screen only calls them and shows the result. Doubles as the idle-lock re-entry screen
    /// (SPEC 17.5): the caller passes the same already-loaded KeystoreData either way.</summary>
    public sealed class LoginController : MonoBehaviour
    {
        public sealed class Result
        {
            public Role Role;
            public byte[] Mk;
            public string Username;
        }

        public event Action<Result> Completed;
        public event Action PrivacyRequested;
        public event Action TermsRequested;

        private StringTable _strings;
        private KeystoreData _keystore;
        private Func<long> _nowUtcMs;

        private ClinicianScrollScreen _screen;
        private Color _bandLower;
        private Color _textSecondary;

        private TMPro.TMP_InputField _usernameField;
        private TMPro.TMP_InputField _passwordField;
        private TMPro.TMP_InputField _recoveryKeyField;
        private TMPro.TextMeshProUGUI _errorText;
        private bool _showingRecoveryKeyEntry;

        public void Build(StringTable strings, JsonValue designTokens, KeystoreData keystore, Func<long> nowUtcMs)
        {
            _strings = strings;
            _keystore = keystore;
            _nowUtcMs = nowUtcMs;

            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelLightFill, textPrimary, _textSecondary, accent);
            BuildPasswordStage();
        }

        private void BuildPasswordStage()
        {
            _showingRecoveryKeyEntry = false;
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("login.title"));
            _usernameField = _screen.AddTextField(_strings.GetRaw("login.username_placeholder"));
            _passwordField = _screen.AddTextField(_strings.GetRaw("login.password_placeholder"), isPassword: true);
            _errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("login.sign_in_button"), OnSignInClicked);
            _screen.AddButton(_strings.GetRaw("login.use_recovery_key_link"), BuildRecoveryKeyStage);
            _screen.AddButton(_strings.GetRaw("about.privacy_link"), () => PrivacyRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("about.terms_link"), () => TermsRequested?.Invoke());
        }

        private void BuildRecoveryKeyStage()
        {
            _showingRecoveryKeyEntry = true;
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("login.title"));
            _recoveryKeyField = _screen.AddTextField(_strings.GetRaw("login.recovery_key_placeholder"));
            _errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("login.recovery_key_submit_button"), OnRecoveryKeySubmitted);
        }

        private void OnSignInClicked()
        {
            var result = KeystoreService.TryLogin(_keystore, _usernameField.text, _passwordField.text, _nowUtcMs());
            if (!result.Success)
            {
                _errorText.text = result.GenericErrorMessage; // allow-literal: KeystoreService's own fixed generic message, not composed here
                return;
            }
            Completed?.Invoke(new Result { Role = result.Role.Value, Mk = result.Mk, Username = _usernameField.text });
        }

        /// <summary>SPEC 17.3: "Using [the recovery key] forces an admin password reset."
        /// This screen only unlocks the MK; the forced reset itself happens on the Settings
        /// screen's change-password flow once logged in (not duplicated here).</summary>
        private void OnRecoveryKeySubmitted()
        {
            try
            {
                byte[] mk = KeystoreService.UseRecoveryKey(_keystore, _recoveryKeyField.text);
                Completed?.Invoke(new Result { Role = Role.Admin, Mk = mk, Username = null });
            }
            catch (RecoveryKey.InvalidRecoveryKeyException)
            {
                _errorText.text = "Incorrect recovery key."; // allow-literal: PROVISIONAL inline validation text, no dedicated string-table key yet, see DECISIONS.md
            }
            catch (CryptoCvAe1.CvAe1Exception e)
            {
                _errorText.text = e.Message; // allow-literal: CryptoCvAe1's own fixed generic message, not composed here
            }
        }

        public bool DebugIsShowingRecoveryKeyEntry => _showingRecoveryKeyEntry;
    }
}
