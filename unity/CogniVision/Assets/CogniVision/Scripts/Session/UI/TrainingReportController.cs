using System.Collections.Generic;
using UnityEngine;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4/19.3 Training Report: shown instead of the Results
    /// Dashboard for a training session. No bands, no detection map, no screening card
    /// (section 19.3) -- this controller renders only trials/detections per region and
    /// level changes, plus the Mission Summary card (same as the Results Dashboard).</summary>
    public sealed class TrainingReportController : MonoBehaviour
    {
        public void Build(StringTable strings, JsonValue designTokens, TrainingReportViewModel.Model model, MissionSummaryViewModel.Model missionSummary)
        {
            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            var textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            var screen = gameObject.AddComponent<ClinicianScrollScreen>();
            screen.Build(panelLightFill, textPrimary, textSecondary, accent);

            screen.AddHeading(strings.GetRaw("training_report.title"));
            screen.AddRow(strings.GetRaw("training_report.disclaimer"), textSecondary);

            foreach (var region in model.RegionCounts)
            {
                screen.AddRow($"{region.FullName}: {region.Detected} / {region.Trials}", textPrimary); // allow-literal: "region name: detected / trials" composition of an already-looked-up region name and already-computed numbers, not user-facing copy text on its own
            }

            if (model.LevelChanges == null || model.LevelChanges.Count == 0)
            {
                screen.AddRow(strings.GetRaw("training_report.no_level_changes"), textSecondary);
            }
            else
            {
                foreach (var change in model.LevelChanges)
                {
                    string region = ReportStatistics.RegionFullNames.TryGetValue(change.Region, out var name) ? name : change.Region;
                    screen.AddRow(strings.Render("training_report.level_change_sentence", new Dictionary<string, object>
                    {
                        ["region"] = region,
                        ["old_level"] = change.OldLevel,
                        ["new_level"] = change.NewLevel,
                        ["reason"] = change.Reason,
                    }), textPrimary);
                }
            }

            if (missionSummary != null)
            {
                var cardRt = screen.AddCard(DesignTokensLoader.ParseHexColor("#1a2744")); // allow-literal: navy header color for the Mission Summary card (SPEC 13.4 "navy header"), matching panel-navy's own fill, not a band color
                screen.AddRowTo(cardRt, strings.GetRaw("dashboard.mission_summary_title"), Color.white, bold: true);
                screen.AddRowTo(cardRt, $"{strings.GetRaw("dashboard.mission_summary_galaxy_label")}: {missionSummary.Galaxy}", Color.white); // allow-literal: "label: value" composition, see other callers of this pattern
                string missionKey = missionSummary.MissionStatusKnown
                    ? (missionSummary.MissionCompleted ? "dashboard.badge_mission_complete" : "dashboard.badge_mission_ended_early")
                    : null;
                if (missionKey != null) screen.AddRowTo(cardRt, strings.GetRaw(missionKey), Color.white);
                screen.AddRowTo(cardRt, $"{strings.GetRaw("dashboard.mission_summary_skin_label")}: {missionSummary.RocketSkin}", Color.white); // allow-literal: "label: value" composition, see other callers of this pattern
                foreach (var unlocked in missionSummary.NewlyUnlocked) screen.AddRowTo(cardRt, unlocked, Color.white); // allow-literal: already-composed unlock sentence from PatientFlowController's own strings, not a literal itself
                screen.AddRowTo(cardRt, $"{strings.GetRaw("dashboard.mission_summary_scenery_label")}: {missionSummary.SceneryAsteroidsShown}", Color.white); // allow-literal: "label: value" composition, see other callers of this pattern
                screen.AddRowTo(cardRt, $"{strings.GetRaw("dashboard.mission_summary_events_label")}: {missionSummary.MissionEventsShown}", Color.white); // allow-literal: "label: value" composition, see other callers of this pattern
            }

            screen.AddRow(strings.GetRaw("dashboard.footer_disclaimer"), textSecondary, fontSize: 12f); // allow-literal: footer disclaimer is deliberately small persistent text (SPEC 13.4), a visual-design choice
        }
    }
}
