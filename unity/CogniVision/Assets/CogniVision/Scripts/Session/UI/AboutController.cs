using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Settings -> About: "version, disclaimer, Region
    /// Demonstration." Region Demonstration itself stays Step 20 scope (needs an icon
    /// asset pipeline that does not exist yet, see DECISIONS.md "Step 12").</summary>
    public sealed class AboutController : MonoBehaviour
    {
        public event Action BackRequested;
        public event Action PrivacyRequested;
        public event Action TermsRequested;

        public void Build(StringTable strings, JsonValue designTokens, string appVersion, string buildDate)
        {
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            var screen = gameObject.AddComponent<ClinicianScrollScreen>();
            screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            screen.AddHeading(strings.GetRaw("about.title"));
            screen.AddRow($"{strings.GetRaw("about.version_label")}: {appVersion}", textPrimary); // allow-literal: "label: value" composition of an already-looked-up label and the app's own version string, not a literal itself
            screen.AddRow($"{strings.GetRaw("about.build_date_label")}: {buildDate}", textPrimary); // allow-literal: "label: value" composition, see above
            screen.AddRow(strings.GetRaw("about.non_diagnostic_disclaimer"), textSecondary);
            screen.AddButton(strings.GetRaw("about.privacy_link"), () => PrivacyRequested?.Invoke());
            screen.AddButton(strings.GetRaw("about.terms_link"), () => TermsRequested?.Invoke());
            screen.AddButton(strings.GetRaw("patient_detail.back_button"), () => BackRequested?.Invoke());
        }
    }
}
