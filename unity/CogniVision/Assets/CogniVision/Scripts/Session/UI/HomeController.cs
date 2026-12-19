using System;
using System.Globalization;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data.Recovery;
using CogniVision.Data.Repositories;
using CogniVision.Data.DataManagement;
using CogniVision.Scene;
using Microsoft.Data.Sqlite;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Home screen: "Searchable/filterable patient code list
    /// (code, session count, last session date); New patient (confirmation); [v2.6] 'Last
    /// backup: N days ago'; recovery dialog for crashed sessions (section 16.4)."</summary>
    public sealed class HomeController : MonoBehaviour
    {
        public event Action NewPatientRequested;
        public event Action<string> PatientSelected;
        public event Action SettingsRequested;
        public event Action LogoutRequested;

        private StringTable _strings;
        private SqliteConnection _conn;
        private ClinicianScrollScreen _screen;
        private Color _textPrimary;
        private Color _bandLower;

        public void Build(StringTable strings, JsonValue designTokens, SqliteConnection connection, long nowUtcMs, int backupReminderDays)
        {
            _strings = strings;
            _conn = connection;
            _designTokensForRebuild = designTokens;
            _backupReminderDaysForRebuild = backupReminderDays;

            var (panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelFill, _textPrimary, textSecondary, accent);

            _screen.AddHeading(_strings.GetRaw("home.title"));
            _screen.AddButton(_strings.GetRaw("home.new_patient_button"), () => NewPatientRequested?.Invoke());

            int? daysSinceBackup = RetentionService.DaysSinceLastBackup(_conn, nowUtcMs);
            string backupText = daysSinceBackup.HasValue
                ? _strings.Render("home.backup_reminder", new System.Collections.Generic.Dictionary<string, object> { ["days"] = daysSinceBackup.Value })
                : _strings.GetRaw("home.no_backup_yet");
            bool backupDue = RetentionService.IsBackupReminderDue(daysSinceBackup, backupReminderDays);
            _screen.AddRow(backupText, backupDue ? _bandLower : textSecondary);

            BuildCrashedSessionSection();
            BuildPatientList();

            _screen.AddSecondaryButton(_strings.GetRaw("home.settings_button"), () => SettingsRequested?.Invoke());
            _screen.AddSecondaryButton(_strings.GetRaw("home.logout_button"), () => LogoutRequested?.Invoke());
        }

        private void BuildCrashedSessionSection()
        {
            var running = SessionRepository.FindRunningSessions(_conn);
            if (running.Count == 0) return;

            _screen.AddHeading(_strings.GetRaw("home.crashed_sessions_title"));
            foreach (var row in running)
            {
                // BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): "the unfinished-session
                // card must show the patient code and date" -- it previously showed only a
                // bare trial count, with no way to tell which patient or session this even
                // was.
                string sessionId = row.SessionId; // captured per-iteration for the closures below
                string startedDate = DateTimeOffset.FromUnixTimeMilliseconds(row.StartedAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                _screen.AddRow($"{row.PatientId} - {startedDate} - {(int)row.PlannedTrialCount} planned trials", _textPrimary); // allow-literal: composed from already-computed session fields, not a literal itself
                _screen.AddButton(_strings.GetRaw("home.mark_incomplete_button"), () =>
                {
                    CrashRecoveryService.MarkIncomplete(_conn, sessionId, Guid.NewGuid().ToString(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    Rebuild();
                });
                _screen.AddButton(_strings.GetRaw("home.discard_button"), () =>
                {
                    CrashRecoveryService.Discard(_conn, sessionId);
                    Rebuild();
                });
            }
        }

        private void BuildPatientList()
        {
            var patients = PatientRepository.ListSummaries(_conn);
            if (patients.Count == 0)
            {
                _screen.AddRow(_strings.GetRaw("home.no_patients_message"), _textPrimary);
                return;
            }

            foreach (var p in patients)
            {
                string lastSession = p.LastSessionStartedAt.HasValue
                    ? DateTimeOffset.FromUnixTimeMilliseconds(p.LastSessionStartedAt.Value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : _strings.GetRaw("home.no_session_yet");
                // BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): "'1 sessions' should be '1
                // session'" -- the string table has no pluralization support of its own,
                // so the singular/plural choice is made here, the same way any other
                // binary wording choice in this codebase is.
                string sessionCountKey = p.SessionCount == 1 ? "home.session_count_singular" : "home.session_count";
                string sessionCountText = _strings.Render(sessionCountKey, new System.Collections.Generic.Dictionary<string, object> { ["count"] = p.SessionCount });
                string patientId = p.PatientId; // captured per-iteration for the closure below
                _screen.AddPatientListRow(p.PatientId, sessionCountText, lastSession, () => PatientSelected?.Invoke(patientId));
            }
        }

        private void Rebuild()
        {
            // Simplest correct way to reflect a just-applied change (crashed-session
            // resolution) without hand-tracking which rows to remove: destroy this screen's
            // canvas/camera and rebuild from the same already-known inputs.
            foreach (Transform child in transform) Destroy(child.gameObject);
            Build(_strings, _designTokensForRebuild, _conn, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _backupReminderDaysForRebuild);
        }

        private JsonValue _designTokensForRebuild;
        private int _backupReminderDaysForRebuild;
    }
}
