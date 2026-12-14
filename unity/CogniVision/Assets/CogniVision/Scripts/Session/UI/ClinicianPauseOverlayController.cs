using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;
using CogniVision.Security;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 7.5: "Esc is allowed at any time during the patient flow. It
    /// opens the password overlay and pauses the session immediately." A small modal that
    /// renders on top of the running session's own camera (BuildAsScreenSpaceOverlay, see
    /// ClinicianScrollScreen) rather than replacing the whole screen -- the session underneath
    /// stays paused but alive so Resume can continue it exactly where it left off.
    /// `KeystoreService.TryLogin` re-verifies the already-logged-in clinician's own password
    /// (same generic-error/lockout rules as the real Login screen); this overlay never
    /// bypasses that check for either Resume or Abort.</summary>
    public sealed class ClinicianPauseOverlayController : MonoBehaviour
    {
        public event Action ResumeRequested;
        public event Action AbortRequested;

        private StringTable _strings;
        private KeystoreData _keystore;
        private string _username;
        private Func<long> _nowUtcMs;

        private ClinicianScrollScreen _screen;
        private Color _bandLower;
        private TMPro.TMP_InputField _passwordField;
        private TMPro.TextMeshProUGUI _errorText;

        public void Build(StringTable strings, JsonValue designTokens, KeystoreData keystore, string username, Func<long> nowUtcMs)
        {
            _strings = strings;
            _keystore = keystore;
            _username = username;
            _nowUtcMs = nowUtcMs;

            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.BuildAsScreenSpaceOverlay(panelLightFill, textPrimary, textSecondary, accent, cardWidthPx: 480f, cardHeightPx: 320f); // allow-literal: modal card size, a layout choice, not a SPEC value
            Rebuild();
        }

        private void Rebuild()
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("clinician_pause.title"));
            _passwordField = _screen.AddTextField(_strings.GetRaw("clinician_pause.password_placeholder"), isPassword: true);
            _errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("clinician_pause.resume_button"), () => OnSubmit(isAbort: false));
            _screen.AddButton(_strings.GetRaw("clinician_pause.abort_button"), () => OnSubmit(isAbort: true));
        }

        private void OnSubmit(bool isAbort)
        {
            var result = KeystoreService.TryLogin(_keystore, _username, _passwordField.text, _nowUtcMs());
            if (!result.Success)
            {
                _errorText.text = result.GenericErrorMessage; // allow-literal: KeystoreService's own fixed generic message, not composed here
                return;
            }

            if (isAbort) AbortRequested?.Invoke();
            else ResumeRequested?.Invoke();
        }
    }
}
