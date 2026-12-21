using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data.Repositories;
using CogniVision.Scene;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4: "Session Comparison (optional): two assessment sessions
    /// of the same patient, same eye, same platform, quality != invalid, same scene_limits
    /// and target_appearance, comparing main-phase statistics only: table (Detection rate,
    /// Mean RT) + two mini detection maps; galaxies shown as context. Label: 'Descriptive
    /// comparison only. It does not adjust for configuration differences.' Never offered for
    /// a training session." Reached only from Session Quality, and only when
    /// `SessionComparisonRepository.FindComparableSessions` found at least one candidate
    /// (SessionQualityController's own `showCompareButton`).
    ///
    /// Two-stage screen on one `ClinicianScrollScreen` (same `ClearContent()` pattern
    /// `FirstRunSetupController` uses): stage 1 picks which prior session to compare against,
    /// stage 2 shows the comparison itself. Every number shown is read straight from each
    /// session's own already-stored report (`ResultsDashboardViewModel.Build`, same
    /// construction Results Dashboard itself uses) -- this controller computes nothing new.</summary>
    public sealed class SessionComparisonController : MonoBehaviour
    {
        public event Action BackRequested;

        private ClinicianScrollScreen _screen;
        private StringTable _strings;
        private (Color Higher, Color Mixed, Color Lower, Color None) _bandColors;
        private Color _tileFill;
        private Color _textPrimary;
        private Color _textSecondary;
        private SqliteConnection _conn;
        private string _sessionId;
        private List<SessionComparisonRepository.ComparableSessionRow> _candidates;

        public void Build(StringTable strings, JsonValue designTokens, SqliteConnection conn, string sessionId, List<SessionComparisonRepository.ComparableSessionRow> candidates)
        {
            _strings = strings;
            var (panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandColors = DesignTokensLoader.LoadBandColors(designTokens);
            // HUMAN_CHECKS bug fix, 2026-12-21: same low-contrast bug fixed on the Results
            // Dashboard's stat tiles/screening card -- band-none (a light lavender-grey, meant
            // for "no data" map wedges/bars) with white text on top is genuinely hard to read.
            _tileFill = new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.15f); // allow-literal: faint dark tile background, a visual-design choice derived from the existing text-secondary token, not a new color
            _conn = conn;
            _sessionId = sessionId;
            _candidates = candidates;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelFill, _textPrimary, _textSecondary, accent);

            BuildPickerStage();
        }

        private void BuildPickerStage()
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("comparison.title"));

            if (_candidates == null || _candidates.Count == 0)
            {
                _screen.AddRow(_strings.GetRaw("comparison.no_eligible_sessions"), _textSecondary);
            }
            else
            {
                _screen.AddRow(_strings.GetRaw("comparison.pick_a_session"), _textPrimary);
                foreach (var candidate in _candidates)
                {
                    string label = $"{_strings.GetRaw("comparison.session_label")} {FormatDate(candidate.StartedAt)} ({candidate.GalaxyId ?? _strings.GetRaw("comparison.galaxy_not_recorded")})"; // allow-literal: composed from an already-looked-up label and already-computed date/galaxy, not user-facing copy text on its own
                    _screen.AddButton(label, () => BuildComparisonStage(candidate));
                }
            }

            _screen.AddButton(_strings.GetRaw("comparison.back_button"), () => BackRequested?.Invoke());
        }

        private void BuildComparisonStage(SessionComparisonRepository.ComparableSessionRow prior)
        {
            _screen.ClearContent();
            _screen.AddHeading(_strings.GetRaw("comparison.title"));
            _screen.AddRow(_strings.GetRaw("comparison.disclaimer"), _textSecondary);

            AddSessionSection(_strings.GetRaw("comparison.this_session_heading"), _sessionId);
            AddSessionSection(_strings.GetRaw("comparison.prior_session_heading"), prior.SessionId);

            _screen.AddButton(_strings.GetRaw("comparison.back_button"), () => BuildPickerStage());
        }

        private void AddSessionSection(string heading, string sessionId)
        {
            var cardRt = _screen.AddCard(_tileFill);
            _screen.AddRowTo(cardRt, heading, _textPrimary, bold: true);

            string reportJson = SessionReportRepository.GetReportJson(_conn, sessionId);
            if (reportJson == null)
            {
                // HUMAN_CHECKS bug fix, 2026-12-19: "no '- -' placeholders anywhere" -- a
                // bare "-" placeholder reads as unfinished/broken UI rather than a real
                // no-data state; a real sentence says the same thing clearly.
                _screen.AddRowTo(cardRt, _strings.GetRaw("comparison.no_report_available"), _textSecondary);
                return;
            }

            var report = JsonValue.Parse(reportJson);
            decimal betweenEyeDiffMin = 0.20m; // allow-literal: PROVISIONAL default until this reads the session's own config_snapshot, see DECISIONS.md (same placeholder ClinicianAppController.ShowResultsDashboard already uses)
            var model = ResultsDashboardViewModel.Build(report, null, withinVisitWindow: false, betweenEyeDiffMin,
                missionCompleted: true, missionStatusKnown: true, reportFailed: false);

            string galaxy = GameplaySessionRepository.GetGalaxyId(_conn, sessionId) ?? _strings.GetRaw("comparison.galaxy_not_recorded");
            _screen.AddRowTo(cardRt, $"{_strings.GetRaw("session_quality.galaxy_label")}: {galaxy}", _textSecondary); // allow-literal: "label: value" composition, not user-facing copy text on its own
            _screen.AddRowTo(cardRt, FormatPercentLabel(_strings.GetRaw("dashboard.trial_stats_detection_rate_label"), model.TrialStats.OverallDetectionRate), _textPrimary);
            _screen.AddRowTo(cardRt, FormatMsLabel(_strings.GetRaw("dashboard.trial_stats_mean_rt_label"), model.TrialStats.MeanRtMs), _textPrimary);

            DetectionMapRenderer.Draw(_screen, model.DetectionMap, _bandColors, _textPrimary, _textPrimary, _textSecondary, 220f); // allow-literal: "two mini detection maps" (SPEC 13.4) -- smaller than the Results Dashboard's own 340px, a layout choice
        }

        private static string FormatDate(long startedAtUtcMs) =>
            DateTimeOffset.FromUnixTimeMilliseconds(startedAtUtcMs).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static string FormatPercentLabel(string label, decimal? rate)
        {
            string value = rate.HasValue ? (Math.Round(rate.Value * 100m, 0, MidpointRounding.ToEven).ToString(CultureInfo.InvariantCulture) + "%") : "-"; // allow-literal: percent formatting + no-data marker, not clinical/diagnostic language
            return $"{label}: {value}"; // allow-literal: generic "label: value" composition helper, not user-facing copy text on its own
        }

        private static string FormatMsLabel(string label, int? ms) =>
            $"{label}: {(ms.HasValue ? ms.Value.ToString(CultureInfo.InvariantCulture) + " ms" : "-")}"; // allow-literal: generic "label: value" composition helper, not user-facing copy text on its own
    }
}
