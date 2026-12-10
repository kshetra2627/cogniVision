using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;
using CogniVision.Security;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 17.4 "First-run setup": "No keystore and no DB -> Setup
    /// wizard: create admin (password twice) -> generate MK -> show recovery key -> re-type
    /// it -> create DB with schema -> audit account_create." Two in-place stages on the same
    /// `ClinicianScrollScreen` (ClearContent/rebuild) rather than two separate screens --
    /// this wizard has exactly two steps and never needs to go back to the first.</summary>
    public sealed class FirstRunSetupController : MonoBehaviour
    {
        public sealed class Result
        {
            public string Username;
            public KeystoreData Keystore;
            public byte[] Mk;
        }

        public event Action<Result> Completed;

        private StringTable _strings;
        private ClinicianScrollScreen _screen;
        private Color _textSecondary;
        private Color _bandLower;

        private TMPro.TMP_InputField _usernameField;
        private TMPro.TMP_InputField _passwordField;
        private TMPro.TMP_InputField _passwordConfirmField;
        private TMPro.TextMeshProUGUI _errorText;

        private string _pendingUsername;
        private KeystoreData _pendingKeystore;
        private byte[] _pendingMk;
        private string _recoveryKeyPlaintext;

        public void Build(StringTable strings, JsonValue designTokens)
        {
            _strings = strings;
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            var bandColors = DesignTokensLoader.LoadBandColors(designTokens);
            _bandLower = bandColors.Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelLightFill, textPrimary, _textSecondary, accent);
            BuildStage1();
        }

        private void BuildStage1()
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("firstrun.title"));
            _usernameField = _screen.AddTextField(_strings.GetRaw("firstrun.username_placeholder"));
            _passwordField = _screen.AddTextField(_strings.GetRaw("firstrun.password_placeholder"), isPassword: true);
            _passwordConfirmField = _screen.AddTextField(_strings.GetRaw("firstrun.password_confirm_placeholder"), isPassword: true);
            _errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("firstrun.create_button"), OnCreateClicked);
        }

        private void OnCreateClicked()
        {
            string username = _usernameField.text;
            string password = _passwordField.text;
            string confirm = _passwordConfirmField.text;

            if (password != confirm)
            {
                _errorText.text = "Passwords do not match."; // allow-literal: PROVISIONAL inline validation text, no dedicated string-table key yet, see DECISIONS.md
                return;
            }

            try
            {
                var (keystore, mk, recoveryPlaintext) = KeystoreService.CreateFirstRun(username, password, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                _pendingUsername = username;
                _pendingKeystore = keystore;
                _pendingMk = mk;
                _recoveryKeyPlaintext = recoveryPlaintext;
                BuildStage2();
            }
            catch (ArgumentException e)
            {
                _errorText.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
            }
        }

        private void BuildStage2()
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("firstrun.recovery_key_title"));
            _screen.AddRow(_recoveryKeyPlaintext, Color.black, fontSize: 28f, bold: true, align: TMPro.TextAlignmentOptions.Center);
            _screen.AddRow(_strings.GetRaw("firstrun.recovery_key_instruction"), _textSecondary);
            var retypeField = _screen.AddTextField(_strings.GetRaw("firstrun.recovery_key_retype_placeholder"));
            _errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("firstrun.confirm_button"), () => OnRetypeConfirmed(retypeField.text));
        }

        private void OnRetypeConfirmed(string typed)
        {
            try
            {
                if (RecoveryKey.Normalize(typed) != RecoveryKey.Normalize(_recoveryKeyPlaintext))
                {
                    _errorText.text = _strings.GetRaw("firstrun.mismatch_error"); // allow-literal: string-table value, not a literal itself
                    return;
                }
            }
            catch (RecoveryKey.InvalidRecoveryKeyException)
            {
                _errorText.text = _strings.GetRaw("firstrun.mismatch_error"); // allow-literal: string-table value, not a literal itself
                return;
            }

            Completed?.Invoke(new Result { Username = _pendingUsername, Keystore = _pendingKeystore, Mk = _pendingMk });
        }
    }
}
