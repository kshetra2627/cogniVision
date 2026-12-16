using System;
using UnityEngine;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Session Quality screen: renders an already-built
    /// <see cref="SessionQualityViewModel.Model"/>. Descriptive only, counted across all
    /// trial phases (section 10) -- this controller performs no aggregation of its own.
    /// SPEC §13.1 flow: "Results Dashboard -> Session Quality -> (optional) Session
    /// Comparison" -- `showCompareButton` is the caller's own eligibility decision (assessment
    /// session, at least one comparable prior session exists; SPEC "Never offered for a
    /// training session").</summary>
    public sealed class SessionQualityController : MonoBehaviour
    {
        public event Action BackRequested;
        public event Action CompareRequested;

        public void Build(StringTable strings, JsonValue designTokens, SessionQualityViewModel.Model model, bool showCompareButton)
        {
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            var screen = gameObject.AddComponent<ClinicianScrollScreen>();
            screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            screen.AddHeading(strings.GetRaw("session_quality.title"));
            screen.AddRow(strings.GetRaw("session_quality.head_movement_not_measured"), textSecondary);
            screen.AddRow(strings.GetRaw(model.EarlyExit ? "session_quality.early_exit_yes" : "session_quality.early_exit_no"), textPrimary);

            screen.AddRow($"{strings.GetRaw("session_quality.invalid_trials_label")}: {model.InvalidTrials} / {model.TotalTrials}", textPrimary); // allow-literal: "label: n / n" composition of already-looked-up label and already-computed numbers, not user-facing copy text on its own
            foreach (var reason in model.InvalidTrialReasons)
            {
                screen.AddRow($"  {reason.Reason}: {reason.Count}", textSecondary); // allow-literal: indented "reason: count" breakdown row, composed from an internal reason code and an already-computed number, not user-facing copy text on its own
            }

            screen.AddRow($"{strings.GetRaw("session_quality.stray_presses_label")}: {model.StrayPressesTotal} (scenery {model.StrayPressesDuringScenery}, mission event {model.StrayPressesDuringMissionEvent})", textPrimary); // allow-literal: composed from an already-looked-up label and already-computed numbers, not user-facing copy text on its own
            screen.AddRow($"{strings.GetRaw("session_quality.focus_losses_label")}: {model.FocusLosses}", textPrimary); // allow-literal: "label: n" composition, see above
            screen.AddRow($"{strings.GetRaw("session_quality.low_frame_rate_label")}: {model.LowFrameRateTrials}", textPrimary); // allow-literal: "label: n" composition, see above
            screen.AddRow($"{strings.GetRaw("session_quality.scenery_asteroids_label")}: {model.SceneryAsteroidsShown}", textPrimary); // allow-literal: "label: n" composition, see above
            screen.AddRow($"{strings.GetRaw("session_quality.galaxy_label")}: {model.Galaxy}", textPrimary); // allow-literal: "label: value" composition, see above

            string qualityKey = model.QualityFlag == "invalid" ? "dashboard.badge_quality_invalid"
                : model.QualityFlag == "warning" ? "dashboard.badge_quality_warning" : "dashboard.badge_quality_ok";
            screen.AddRow(strings.GetRaw(qualityKey), textPrimary, bold: true);

            screen.AddRow(strings.GetRaw("dashboard.footer_disclaimer"), textSecondary, fontSize: 12f); // allow-literal: footer disclaimer is deliberately small persistent text (SPEC 13.4), a visual-design choice

            if (showCompareButton)
            {
                screen.AddButton(strings.GetRaw("session_quality.compare_button"), () => CompareRequested?.Invoke());
            }
            screen.AddButton(strings.GetRaw("session_quality.back_button"), () => BackRequested?.Invoke());
        }
    }
}
