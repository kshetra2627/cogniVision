using System;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Legal;
using CogniVision.Core.Strings;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 14.6: "Privacy notice and terms of use are in-app screens
    /// reachable from Login and Settings -> About". Renders a `LegalNoticeContent.Notice`
    /// (built by the caller from either `BuildPrivacyNotice` or `BuildTermsOfUse` -- this
    /// screen does not care which) on the same `ClinicianScrollScreen` scaffold every other
    /// long clinician screen uses. One class for both notices since the content is already a
    /// uniform title/version/paragraph shape; a second nearly-identical class would just
    /// duplicate this rendering.</summary>
    public sealed class LegalNoticeController : MonoBehaviour
    {
        public event Action BackRequested;

        public void Build(StringTable strings, JsonValue designTokens, LegalNoticeContent.Notice notice, string backButtonLabel)
        {
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            var screen = gameObject.AddComponent<ClinicianScrollScreen>();
            screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            screen.AddHeading(notice.Title);
            screen.AddRow(notice.VersionDate, textSecondary);
            foreach (string paragraph in notice.Paragraphs)
            {
                screen.AddRow(paragraph, textPrimary);
            }
            screen.AddButton(backButtonLabel, () => BackRequested?.Invoke());
        }
    }
}
