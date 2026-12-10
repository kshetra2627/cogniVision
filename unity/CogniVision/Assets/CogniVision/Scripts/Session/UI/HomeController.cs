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

            var (panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            var textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelLightFill, _textPrimary, textSecondary, accent);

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

            _screen.AddButton(_strings.GetRaw("home.settings_button"), () => SettingsRequested?.Invoke());
            _screen.AddButton(_strings.GetRaw("home.logout_button"), () => LogoutRequested?.Invoke());
        }

        private void BuildCrashedSessionSection()
        {
            var running = SessionRepository.FindRunningSessions(_conn);
            if (running.Count == 0) return;

            _screen.AddHeading(_strings.GetRaw("home.crashed_sessions_title"));
            foreach (var row in running)
            {
                string sessionId = row.SessionId; // captured per-iteration for the closures below
                _screen.AddRow($"{(int)row.PlannedTrialCount} planned trials", _textPrimary); // allow-literal: a count only, not identifying; no dedicated string-table key for this diagnostic line yet, see DECISIONS.md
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
                    : "-"; // allow-literal: "no session yet" placeholder dash, not user-facing copy text on its own
                string label = $"{p.PatientId} - {p.SessionCount} sessions - {lastSession}"; // allow-literal: composed from the patient's own code (shown to the clinician by design, SPEC 13.4) and already-computed counts, not a literal itself
                string patientId = p.PatientId; // captured per-iteration for the closure below
                _screen.AddButton(label, () => PatientSelected?.Invoke(patientId));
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
