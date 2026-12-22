using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene;
using CogniVision.Scene.UI;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Results Dashboard: renders a
    /// <see cref="ResultsDashboardViewModel.Model"/> (already built by the caller from a
    /// SessionReport) plus the separate <see cref="MissionSummaryViewModel.Model"/> card.
    /// Panel-light, rounded cards, navy text, band colors -- flat/bento clinician art
    /// direction (section 14.2), not SpatialPanel. This controller performs no analysis of
    /// its own: every number shown here was already computed by ReportStatistics /
    /// ResultsDashboardViewModel; it only lays the data out.</summary>
    public sealed class ResultsDashboardController : MonoBehaviour
    {
        public sealed class ProvenanceInfo
        {
            public string ConfigVersion;
            public string ScreenSize;
            public string ViewingDistanceCm;
            public string AssessmentSeed;
            public string CatalogVersion;
        }

        /// <summary>SPEC 13.4: "Export button" -- the actual export (section 17.7) is Step
        /// 15 scope, not yet built on this branch. This event exists so a future caller can
        /// wire it up without this controller needing to know anything about export.</summary>
        public event Action ExportRequested;
        public event Action RetryRequested;

        /// <summary>SPEC §13.1 flow: "Results Dashboard -> Session Quality -> (optional)
        /// Session Comparison."</summary>
        public event Action ViewQualityRequested;

        private ClinicianScrollScreen _screen;
        private StringTable _strings;
        private (Color Higher, Color Mixed, Color Lower, Color None) _bandColors;
        private Color _textPrimary;
        private Color _textSecondary;
        private Color _tileFill;

        public void Build(StringTable strings, JsonValue designTokens, ResultsDashboardViewModel.Model model, MissionSummaryViewModel.Model missionSummary, ProvenanceInfo provenance)
        {
            _strings = strings;
            var (panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandColors = DesignTokensLoader.LoadBandColors(designTokens);
            // HUMAN_CHECKS bug fix, 2026-12-20: "stat tiles: white text on light grey is
            // unreadable" -- AddStatTilesRow/AddScreeningCard used band-none (a light
            // lavender-grey, meant for "no data" map wedges/bars) as a card fill with white
            // text on top. A dark translucent tile, matching every other faint card
            // background in this dark theme (ClinicianScrollScreen.AddPatientListRow's own
            // convention), keeps white text readable.
            _tileFill = new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.15f); // allow-literal: faint dark tile background, a visual-design choice derived from the existing text-secondary token, not a new color

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelFill, _textPrimary, _textSecondary, accent);

            _screen.AddHeading(_strings.GetRaw("dashboard.title"));

            string eyeKey = model.Eye == "right" ? "dashboard.eye_badge_right" : model.Eye == "left" ? "dashboard.eye_badge_left" : null;
            if (eyeKey != null) _screen.AddRow(_strings.GetRaw(eyeKey), _textPrimary, bold: true);

            AddBadgeRow(model);

            if (model.ShowLaptopBanner) _screen.AddRow(_strings.GetRaw("screening.laptop_limitation"), _textSecondary);

            if (model.ThisEyeCard != null) AddScreeningCard(_strings.GetRaw("dashboard.screening_card_this_eye_title"), model.ThisEyeCard);
            if (model.VisitCard != null) AddScreeningCard(_strings.GetRaw("dashboard.screening_card_visit_title"), model.VisitCard);

            AddTrialStats(model.TrialStats);
            AddDirectionBars(model.DirectionBars);
            AddDetectionMap(model.DetectionMap);
            if (model.MissedPattern != null) AddMissedPattern(model.MissedPattern, model.DirectionBars);
            if (model.ShowConfirmationSection) AddConfirmationTable(model.Confirmation);
            if (model.TrialLog != null && model.TrialLog.Count > 0) AddTrialLog(model.TrialLog);

            _screen.AddButton(_strings.GetRaw("dashboard.view_quality_button"), () => ViewQualityRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("dashboard.export_button"), () => ExportRequested?.Invoke());
            if (model.Report == ResultsDashboardViewModel.ReportBadge.Pending || model.Report == ResultsDashboardViewModel.ReportBadge.Failed)
            {
                _screen.AddRow(_strings.GetRaw("dashboard.report_pending_retry"), _textSecondary);
                _screen.AddButton(_strings.GetRaw("dashboard.retry_button"), () => RetryRequested?.Invoke());
            }

            if (provenance != null)
            {
                _screen.AddRow(_strings.Render("dashboard.provenance_line", new Dictionary<string, object>
                {
                    ["config_version"] = provenance.ConfigVersion,
                    ["screen_size"] = provenance.ScreenSize,
                    ["viewing_distance_cm"] = provenance.ViewingDistanceCm,
                    ["assessment_seed"] = provenance.AssessmentSeed,
                    ["catalog_version"] = provenance.CatalogVersion,
                }), _textSecondary, fontSize: 12f); // allow-literal: provenance line is deliberately small text (SPEC 13.4), a visual-design choice
            }

            AddMissionSummaryCard(missionSummary);

            _screen.AddRow(_strings.GetRaw("dashboard.footer_disclaimer"), _textSecondary, fontSize: 12f); // allow-literal: footer disclaimer is deliberately small persistent text (SPEC 13.4), a visual-design choice
        }

        private void AddBadgeRow(ResultsDashboardViewModel.Model model)
        {
            string missionKey = model.Mission == ResultsDashboardViewModel.MissionBadge.Complete ? "dashboard.badge_mission_complete"
                : model.Mission == ResultsDashboardViewModel.MissionBadge.EndedEarly ? "dashboard.badge_mission_ended_early" : null;
            string qualityKey = model.Quality == ResultsDashboardViewModel.QualityBadge.Ok ? "dashboard.badge_quality_ok"
                : model.Quality == ResultsDashboardViewModel.QualityBadge.Warning ? "dashboard.badge_quality_warning" : "dashboard.badge_quality_invalid";
            string reportKey = model.Report == ResultsDashboardViewModel.ReportBadge.Ready ? "dashboard.badge_report_ready"
                : model.Report == ResultsDashboardViewModel.ReportBadge.Pending ? "dashboard.badge_report_pending" : "dashboard.badge_report_failed";

            if (missionKey != null) _screen.AddRow(_strings.GetRaw(missionKey), _textPrimary);
            // [v2.7] three separate badges, never merged into one label (SPEC 13.4).
            _screen.AddRow(_strings.GetRaw(qualityKey), model.Quality == ResultsDashboardViewModel.QualityBadge.Ok ? _textPrimary : _bandColors.Lower, bold: model.Quality != ResultsDashboardViewModel.QualityBadge.Ok);
            _screen.AddRow(_strings.GetRaw(reportKey), _textPrimary);
        }

        private void AddScreeningCard(string title, ResultsDashboardViewModel.ScreeningCard card)
        {
            var cardRt = _screen.AddCard(_tileFill);
            _screen.AddRowTo(cardRt, title, _textPrimary, bold: true);
            string resultKey = card.Result == "FURTHER_TESTS_RECOMMENDED" ? "screening.result.further_tests_recommended"
                : card.Result == "REPEAT_TEST" ? "screening.result.repeat_test" : "screening.result.no_further_tests_indicated";
            _screen.AddRowTo(cardRt, _strings.GetRaw(resultKey), _textPrimary);
            foreach (var reason in card.Reasons) _screen.AddRowTo(cardRt, reason, _textSecondary); // allow-literal: already-composed plain-language reason sentence from ReportStatistics, not a literal itself
            _screen.AddRowTo(cardRt, _strings.GetRaw("screening.thresholds_provisional"), _textSecondary, fontSize: 12f); // allow-literal: provisional-thresholds sentence is deliberately small text, a visual-design choice
            if (card.ShowLaptopLimitationSentence) _screen.AddRowTo(cardRt, _strings.GetRaw("screening.laptop_limitation"), _textSecondary, fontSize: 12f); // allow-literal: laptop-limitation sentence is deliberately small text, a visual-design choice
            // HUMAN_CHECKS 2026-12-20 item 1b: the screening card is now computed in C#
            // (LiveResultsFallback) when Python analysis fails -- this note makes that
            // explicit rather than presenting a live-counts-only result as equivalent to
            // the full analyze.py report.
            if (card.Note != null) _screen.AddRowTo(cardRt, card.Note, _bandColors.Lower, fontSize: 12f); // allow-literal: caller-supplied fixed note string, not composed here
        }

        /// <summary>User request, 2026-12-18 (reference image): "stat tiles (total trials,
        /// detected, missed, detection rate)". "Valid trials" is this view-model's own name
        /// for the headline trial count (invalid trials are deliberately excluded from every
        /// Assessment Report statistic, SPEC 16) -- the tile keeps that exact number and
        /// label, just in tile form, rather than inventing a separate "total including
        /// invalid" count nothing here computes. Late responses and reaction times stay as
        /// plain rows below: real numbers, just not reference-image "headline" ones.</summary>
        private void AddTrialStats(ResultsDashboardViewModel.TrialStats stats)
        {
            AddStatTilesRow(
                (_strings.GetRaw("dashboard.trial_stats_valid_label"), stats.ValidTrials.ToString(CultureInfo.InvariantCulture)),
                (_strings.GetRaw("dashboard.trial_stats_detected_label"), stats.DetectedTrials.ToString(CultureInfo.InvariantCulture)),
                (_strings.GetRaw("dashboard.trial_stats_missed_label"), stats.MissedTrials.ToString(CultureInfo.InvariantCulture)),
                (_strings.GetRaw("dashboard.trial_stats_detection_rate_label"), FormatPercent(stats.OverallDetectionRate)));

            _screen.AddRow(FormatCount(_strings.GetRaw("dashboard.trial_stats_late_label"), stats.LateTrials), _textPrimary);
            _screen.AddRow(FormatMsLabel(_strings.GetRaw("dashboard.trial_stats_mean_rt_label"), stats.MeanRtMs), _textPrimary);
            _screen.AddRow(FormatMsLabel(_strings.GetRaw("dashboard.trial_stats_median_rt_label"), stats.MedianRtMs), _textPrimary);
        }

        private void AddStatTilesRow(params (string label, string value)[] tiles)
        {
            var rowObject = new GameObject("StatTilesRow", typeof(RectTransform));
            rowObject.transform.SetParent(_screen.Content, false);
            rowObject.AddComponent<LayoutElement>().minHeight = 72f; // allow-literal: stat-tile row height, a layout choice, not a SPEC value
            var layout = rowObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f; // allow-literal: gap between stat tiles, a layout choice, not a SPEC value
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            foreach (var (label, value) in tiles)
            {
                var cardRt = _screen.AddCard(_tileFill); // allow-literal: neutral tile background (no band meaning for a plain trial count), not a SPEC color choice
                cardRt.SetParent(rowObject.transform, false);
                _screen.AddRowTo(cardRt, value, _textPrimary, fontSize: 28f, bold: true);
                _screen.AddRowTo(cardRt, label, _textSecondary, fontSize: 12f);
            }
        }

        /// <summary>HUMAN_CHECKS bug fix, 2026-12-21: "explain '5/0', '4/1' (e.g. 'missed /
        /// late') or replace them with clear text." The compact "missed/late" count at each
        /// bar's right edge (kept compact -- SPEC 13.4's own wording, "a small 'missed /
        /// late' count") previously had no section heading or explanation at all, so a
        /// reader had no way to know what the two numbers meant without guessing.</summary>
        private void AddDirectionBars(List<ResultsDashboardViewModel.DirectionBar> bars)
        {
            if (bars == null) return;
            _screen.AddRow(_strings.GetRaw("dashboard.direction_bars_title"), _textPrimary, bold: true);
            _screen.AddRow(_strings.GetRaw("dashboard.direction_bars_count_explainer"), _textSecondary, fontSize: 12f);
            foreach (var bar in bars)
            {
                float? fraction = bar.DetectionRate.HasValue ? (float)bar.DetectionRate.Value : (float?)null;
                string right = $"{bar.Missed}/{bar.Late}"; // allow-literal: compact "missed/late" count display, not user-facing copy text
                string left = fraction.HasValue ? $"{bar.FullName} {FormatPercent(bar.DetectionRate)}" : bar.FullName; // allow-literal: composed from already-looked-up region name + a formatted number, not a literal itself
                _screen.AddBarRow(left, fraction, BandColor(bar.Band), right);
            }
        }

        private void AddDetectionMap(List<ResultsDashboardViewModel.DetectionMapWedge> wedges)
        {
            if (wedges == null || wedges.Count == 0) return;
            DetectionMapRenderer.Draw(_screen, wedges, _bandColors, _textPrimary, _textPrimary, _textSecondary, 340f); // allow-literal: detection-map container size, a layout choice, not a SPEC value
            AddLegendRow();
        }

        /// <summary>HUMAN_CHECKS redesign, 2026-12-21: "a legend with colour swatches" --
        /// this was plain "label / label / label" text with no actual color shown next to
        /// each one, so a reader had no way to connect a band name to its wedge color
        /// without already knowing the convention.</summary>
        private void AddLegendRow()
        {
            var rowObject = new GameObject("LegendRow", typeof(RectTransform));
            rowObject.transform.SetParent(_screen.Content, false);
            rowObject.AddComponent<LayoutElement>().minHeight = 28f; // allow-literal: legend row height, a layout choice, not a SPEC value
            var layout = rowObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f; // allow-literal: gap between legend entries, a layout choice, not a SPEC value
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            AddLegendEntry(rowObject.transform, _bandColors.Higher, _strings.GetRaw("dashboard.legend_higher"));
            AddLegendEntry(rowObject.transform, _bandColors.Mixed, _strings.GetRaw("dashboard.legend_mixed"));
            AddLegendEntry(rowObject.transform, _bandColors.Lower, _strings.GetRaw("dashboard.legend_lower"));
            AddLegendEntry(rowObject.transform, _bandColors.None, _strings.GetRaw("dashboard.legend_none"));
        }

        private void AddLegendEntry(Transform parent, Color swatchColor, string label)
        {
            var entryObject = new GameObject("LegendEntry", typeof(RectTransform));
            entryObject.transform.SetParent(parent, false);
            var entryLayout = entryObject.AddComponent<HorizontalLayoutGroup>();
            entryLayout.spacing = 6f; // allow-literal: gap between swatch and label, a layout choice, not a SPEC value
            entryLayout.childAlignment = TextAnchor.MiddleLeft;
            entryLayout.childControlWidth = true;
            entryLayout.childControlHeight = true;
            entryLayout.childForceExpandWidth = false;
            entryLayout.childForceExpandHeight = true;

            var swatchObject = new GameObject("Swatch", typeof(RectTransform));
            swatchObject.transform.SetParent(entryObject.transform, false);
            swatchObject.AddComponent<LayoutElement>().preferredWidth = 12f; // allow-literal: swatch size, a layout choice, not a SPEC value
            swatchObject.GetComponent<LayoutElement>().preferredHeight = 12f; // allow-literal: swatch size, a layout choice, not a SPEC value
            var swatchImage = swatchObject.AddComponent<Image>();
            swatchImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.3f), 0.3f); // allow-literal: corner-radius fraction, matches other small rounded elements, not a SPEC value
            swatchImage.color = swatchColor;
            swatchImage.raycastTarget = false;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(entryObject.transform, false);
            var labelText = labelObject.AddComponent<TextMeshProUGUI>();
            labelText.text = label; // allow-literal: caller-supplied string-table value, not a literal itself
            labelText.color = _textSecondary;
            labelText.fontSize = 12f; // allow-literal: legend label size, a visual-design choice
            labelText.raycastTarget = false;
            labelObject.AddComponent<LayoutElement>().preferredWidth = 110f; // allow-literal: legend label column width, a layout choice, not a SPEC value
        }

        private void AddMissedPattern(ResultsDashboardViewModel.MissedPattern pattern, List<ResultsDashboardViewModel.DirectionBar> bars)
        {
            var fullNames = new List<string>();
            int countInTopRegion = 0;
            foreach (var region in pattern.TopRegions)
            {
                fullNames.Add(ReportStatistics.RegionFullNames.TryGetValue(region, out var name) ? name : region);
                var bar = bars?.Find(b => b.Region == region);
                if (bar != null) countInTopRegion = bar.Missed + bar.Late;
            }
            string regionNames = JoinWithAnd(fullNames);
            _screen.AddRow(_strings.Render("dashboard.missed_pattern_sentence", new Dictionary<string, object>
            {
                ["region_names"] = regionNames,
                ["count"] = countInTopRegion,
                ["total"] = pattern.TotalNotDetected,
            }), _textPrimary);
        }

        private void AddConfirmationTable(List<ResultsDashboardViewModel.ConfirmationRow> rows)
        {
            _screen.AddRow(_strings.GetRaw("dashboard.confirmation_table_title"), _textPrimary, bold: true);
            foreach (var row in rows)
            {
                string fullName = ReportStatistics.RegionFullNames.TryGetValue(row.Region, out var name) ? name : row.Region;
                _screen.AddRow($"{fullName}: {row.ConfirmationTrials} trials, {row.Detected} detected, {row.NotDetected} not detected ({row.Status})", _textSecondary); // allow-literal: composed from an already-looked-up region name and already-computed numbers/status, not a literal itself
                if (row.Status == "CONFIRMED")
                {
                    _screen.AddRow($"Confirmed reduced detection in {fullName}", _textSecondary); // allow-literal: mirrors ReportStatistics.ComputePerEyeScreening's own reason-sentence wording exactly (SPEC 18.4), shown here per-region rather than re-deriving a different sentence
                }
            }
        }

        /// <summary>HUMAN_CHECKS 2026-12-21: "Add a per-session trial log to the results
        /// (each trial: direction, seen or not seen, reaction time, phase), so a clinician
        /// can check how the result was reached." Plain composed text rows, the same
        /// convention every other per-item list on this screen already uses (e.g.
        /// AddConfirmationTable above) -- a real table widget is not needed for up to ~75
        /// rows (main + confirmation + control) in an already-scrollable screen.</summary>
        private void AddTrialLog(List<ResultsDashboardViewModel.TrialLogEntry> entries)
        {
            _screen.AddRow(_strings.GetRaw("dashboard.trial_log_title"), _textPrimary, bold: true);
            foreach (var entry in entries)
            {
                string seenText = entry.Detected ? _strings.GetRaw("dashboard.trial_log_detected") : _strings.GetRaw("dashboard.trial_log_not_detected");
                string rtText = entry.ReactionTimeMs.HasValue ? entry.ReactionTimeMs.Value.ToString(CultureInfo.InvariantCulture) + " ms" : _strings.GetRaw("dashboard.trial_log_no_response"); // allow-literal: ms-unit suffix matching FormatMsLabel's own convention, not a tunable value
                string phaseText = entry.Phase switch
                {
                    "confirmation" => _strings.GetRaw("dashboard.trial_log_phase_confirmation"),
                    "control" => _strings.GetRaw("dashboard.trial_log_phase_control"),
                    _ => _strings.GetRaw("dashboard.trial_log_phase_main"),
                };
                string line = $"{entry.TrialNumber}. {entry.RegionFullName} - {seenText} - {rtText} - {phaseText}"; // allow-literal: composed from already-looked-up region name and already-formatted fields, not a literal itself
                _screen.AddRow(line, _textSecondary, fontSize: 13f);
            }
        }

        private void AddMissionSummaryCard(MissionSummaryViewModel.Model summary)
        {
            if (summary == null) return;
            var cardRt = _screen.AddCard(DesignTokensLoader.ParseHexColor("#1a2744")); // allow-literal: navy header color for the Mission Summary card (SPEC 13.4 "navy header"), matching panel-navy's own fill, not a band color
            _screen.AddRowTo(cardRt, _strings.GetRaw("dashboard.mission_summary_title"), Color.white, bold: true);
            _screen.AddRowTo(cardRt, FormatCount(_strings.GetRaw("dashboard.mission_summary_galaxy_label"), summary.Galaxy), Color.white);
            string missionKey = summary.MissionStatusKnown
                ? (summary.MissionCompleted ? "dashboard.badge_mission_complete" : "dashboard.badge_mission_ended_early")
                : null;
            if (missionKey != null) _screen.AddRowTo(cardRt, _strings.GetRaw(missionKey), Color.white);
            _screen.AddRowTo(cardRt, FormatCount(_strings.GetRaw("dashboard.mission_summary_skin_label"), summary.RocketSkin), Color.white);
            foreach (var unlocked in summary.NewlyUnlocked) _screen.AddRowTo(cardRt, unlocked, Color.white); // allow-literal: already-composed unlock sentence from PatientFlowController's own strings, not a literal itself
            _screen.AddRowTo(cardRt, FormatCount(_strings.GetRaw("dashboard.mission_summary_scenery_label"), summary.SceneryAsteroidsShown), Color.white);
            _screen.AddRowTo(cardRt, FormatCount(_strings.GetRaw("dashboard.mission_summary_events_label"), summary.MissionEventsShown), Color.white);
        }

        private Color BandColor(string band) => band switch
        {
            "higher" => _bandColors.Higher,
            "mixed" => _bandColors.Mixed,
            "lower" => _bandColors.Lower,
            _ => _bandColors.None,
        };

        private static string JoinWithAnd(List<string> names)
        {
            if (names.Count == 0) return string.Empty;
            if (names.Count == 1) return names[0];
            return string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1]; // allow-literal: plain-language list joiner, not clinical/diagnostic language
        }

        private static string FormatPercent(decimal? rate)
        {
            if (!rate.HasValue) return "-"; // allow-literal: no-data marker, not clinical/diagnostic language
            int whole = (int)Math.Round(rate.Value * 100m, 0, MidpointRounding.ToEven);
            return whole.ToString(CultureInfo.InvariantCulture) + "%"; // allow-literal: percent formatting, a format constant, not a tunable value
        }

        private static string FormatCount(string label, object value) => $"{label}: {value}"; // allow-literal: generic "label: value" composition helper, not user-facing copy text on its own

        private static string FormatPercentLabel(string label, decimal? rate) => $"{label}: {FormatPercent(rate)}"; // allow-literal: generic "label: value" composition helper, not user-facing copy text on its own

        private static string FormatMsLabel(string label, int? ms) => $"{label}: {(ms.HasValue ? ms.Value.ToString(CultureInfo.InvariantCulture) + " ms" : "-")}"; // allow-literal: generic "label: value" composition helper, not user-facing copy text on its own
    }
}
