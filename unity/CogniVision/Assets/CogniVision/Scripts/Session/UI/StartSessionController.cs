using System;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Patient detail "Start session" action and section
    /// 13.1 flow: "choose session mode (assessment/training) and eye (left/right)." The
    /// eye-patch tick itself lives on System Check (section 12), not here -- this screen
    /// only chooses what System Check needs to show at the top ("Session: assessment |
    /// training -- Eye under test: left | right").</summary>
    public sealed class StartSessionController : MonoBehaviour
    {
        public sealed class Selection
        {
            public string Eye; // "left" / "right"
            public string Mode; // "assessment" / "training"
        }

        public event Action<Selection> ContinueRequested;

        private ClinicianScrollScreen _screen;
        private Toggle _leftToggle;
        private Toggle _rightToggle;
        private Toggle _assessmentToggle;
        private Toggle _trainingToggle;

        public void Build(StringTable strings, JsonValue designTokens)
        {
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            _screen.AddHeading(strings.GetRaw("start_session.title"));

            _screen.AddRow(strings.GetRaw("start_session.eye_label"), textPrimary, bold: true);
            var eyeGroup = gameObject.AddComponent<ToggleGroup>();
            _leftToggle = _screen.AddToggleRow(strings.GetRaw("start_session.left_option"));
            _leftToggle.group = eyeGroup;
            _rightToggle = _screen.AddToggleRow(strings.GetRaw("start_session.right_option"));
            _rightToggle.group = eyeGroup;
            _leftToggle.isOn = true;

            _screen.AddRow(strings.GetRaw("start_session.mode_label"), textPrimary, bold: true);
            var modeGroup = gameObject.AddComponent<ToggleGroup>();
            _assessmentToggle = _screen.AddToggleRow(strings.GetRaw("start_session.assessment_option"));
            _assessmentToggle.group = modeGroup;
            _trainingToggle = _screen.AddToggleRow(strings.GetRaw("start_session.training_option"));
            _trainingToggle.group = modeGroup;
            _assessmentToggle.isOn = true;

            _screen.AddButton(strings.GetRaw("start_session.continue_button"), OnContinueClicked);
        }

        private void OnContinueClicked()
        {
            ContinueRequested?.Invoke(new Selection
            {
                Eye = _rightToggle.isOn ? "right" : "left",
                Mode = _trainingToggle.isOn ? "training" : "assessment",
            });
        }
    }
}
