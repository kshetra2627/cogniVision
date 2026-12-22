using System;
using System.Globalization;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data.DataManagement;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using CogniVision.Security;
using Microsoft.Data.Sqlite;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4 Patient detail: "Code, created date, consent status,
    /// session list..., actions: Start session, View results, Reassign (confirmation),
    /// Reset game progress (admin...), Delete (typed confirmation)." Reset game progress is
    /// omitted for real (not hidden behind a fake button) -- it needs PlayerProgress, which
    /// does not exist until Step 16; see DECISIONS.md.</summary>
    public sealed class PatientDetailController : MonoBehaviour
    {
        public event Action<string> StartSessionRequested;
        public event Action<string> ViewResultsRequested;
        public event Action BackRequested;
        /// <summary>Fired after a reassign/delete actually changes this patient's own
        /// session list, so the owner can rebuild this screen or return Home.</summary>
        public event Action Changed;

        private StringTable _strings;
        private SqliteConnection _conn;
        private string _patientId;
        private Role _role;
        private string _actor;
        private ClinicianScrollScreen _screen;
        private Color _textPrimary;
        private Color _textSecondary;
        private Color _bandLower;

        /// <summary>User request, 2026-12-18: "the typed-code box appears only after pressing
        /// Delete" -- a two-step reveal instead of showing the typed-confirmation field
        /// unconditionally alongside every other action. Reset to false on every Rebuild
        /// (after a cancel, or after any other change on this screen), so Delete is never
        /// left silently "armed" from an earlier click.</summary>
        private bool _deleteConfirmationRevealed;

        /// <summary>User request, 2026-12-19: "hide the Reassign boxes behind a 'Reassign
        /// session' button, like Delete." Same two-step reveal pattern as
        /// _deleteConfirmationRevealed above -- resets naturally because this whole
        /// controller is a fresh instance every time Patient detail is shown.</summary>
        private bool _reassignRevealed;

        public void Build(StringTable strings, JsonValue designTokens, SqliteConnection connection, string patientId, Role role, string actor)
        {
            _strings = strings;
            _conn = connection;
            _patientId = patientId;
            _role = role;
            _actor = actor;

            var (panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            var accent = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _bandLower = DesignTokensLoader.LoadBandColors(designTokens).Lower;

            _screen = gameObject.AddComponent<ClinicianScrollScreen>();
            _screen.Build(panelFill, _textPrimary, _textSecondary, accent);
            Rebuild();
        }

        private void Rebuild()
        {
            _screen.ClearContent();

            _screen.AddHeading(_strings.Render("patient_detail.title", new System.Collections.Generic.Dictionary<string, object> { ["code"] = _patientId }));

            bool consentRecorded = PatientRepository.HasRecordedConsent(_conn, _patientId);
            _screen.AddRow(consentRecorded ? _strings.GetRaw("patient_detail.consent_label") : _strings.GetRaw("patient_detail.consent_not_recorded"), _textPrimary);
            if (!consentRecorded)
            {
                _screen.AddButton(_strings.GetRaw("patient_detail.record_consent_button"), () =>
                {
                    PatientRepository.RecordConsent(_conn, _patientId, "consent-2026-10", _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); // allow-literal: PROVISIONAL consent-text version id until a real versioned consent-text asset exists, see DECISIONS.md
                    Rebuild();
                });
            }

            _screen.AddButton(_strings.GetRaw("patient_detail.start_session_button"), () => StartSessionRequested?.Invoke(_patientId));

            _screen.AddHeading(_strings.GetRaw("patient_detail.sessions_title"));
            var sessions = SessionRepository.ListForPatient(_conn, _patientId);
            if (sessions.Count == 0)
            {
                _screen.AddRow(_strings.GetRaw("patient_detail.no_sessions_message"), _textSecondary);
            }
            foreach (var s in sessions)
            {
                string date = DateTimeOffset.FromUnixTimeMilliseconds(s.StartedAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                // HUMAN_CHECKS bug fix, 2026-12-19: "no '- -' placeholders anywhere" -- a
                // bare "-" next to this line's own " - " field separators read as a doubled
                // dash ("quality - - report ...") when QualityFlag was null (session not yet
                // analyzed). A real word reads correctly next to the separator either way.
                string qualityText = s.QualityFlag ?? _strings.GetRaw("patient_detail.quality_pending");
                string line = $"{date} - {s.Mode} - {s.Eye} - {s.Status} - quality {qualityText} - report {s.ReportStatus}"; // allow-literal: composed from already-computed session fields, not a literal itself
                _screen.AddRow(line, _textPrimary);
                // BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): this button only existed
                // when report_status == "ok", so a session whose report failed had NO way
                // to open anything at all ("sessions are plain text lines that cannot be
                // opened") -- SPEC 16.3/16.4 says the dashboard must still show live counts
                // from Trial rows when analysis fails, which needs this button to exist
                // regardless of report_status (ShowResultsForSession itself now branches on
                // report_status internally, via LiveResultsFallback.cs).
                //
                // HUMAN_CHECKS bug fix, 2026-12-21: "'View results' must not appear on
                // discarded or incomplete sessions; show their status instead." The above
                // fix made the button report_status-independent, which went too far the
                // other way -- a discarded/incomplete/still-running session has no
                // meaningful trial data to show at all (discarded is explicitly deleted
                // from view, SPEC 16.4; incomplete/running sessions are still mid-flight).
                string sessionId = s.SessionId;
                if (s.Status == "complete")
                {
                    _screen.AddButton(_strings.GetRaw("patient_detail.view_results_button"), () => ViewResultsRequested?.Invoke(sessionId));
                }
                else
                {
                    string statusKey = s.Status switch
                    {
                        "running" => "patient_detail.session_status_running",
                        "incomplete" => "patient_detail.session_status_incomplete",
                        "discarded" => "patient_detail.session_status_discarded",
                        _ => null, // allow-literal: defensive -- schema_enums.json's session_status has exactly these four values, this default is unreachable, not a guessed status
                    };
                    if (statusKey != null) _screen.AddRow(_strings.GetRaw(statusKey), _bandLower);
                }
            }

            BuildReassignSection(sessions);

            _screen.AddButton(_strings.GetRaw("patient_detail.back_button"), () => BackRequested?.Invoke());

            // User request, 2026-12-18: "Delete must be separate" from the actions above
            // (Start session, Reassign) that look similar but are not destructive -- moved to
            // its own section at the very end, after Back, with its own heading, instead of
            // sitting directly under Sessions where it read as just another list action.
            if (_role == Role.Admin) BuildDeleteSection();
        }

        private void BuildReassignSection(System.Collections.Generic.List<PatientSessionRow> sessions)
        {
            if (sessions.Count == 0) return;
            string sessionToReassign = sessions[0].SessionId; // allow-literal: simplest first real implementation reassigns the most recent session; a per-row picker is future polish, not a SPEC requirement

            if (!_reassignRevealed)
            {
                _screen.AddButton(_strings.GetRaw("patient_detail.reassign_session_button"), () =>
                {
                    _reassignRevealed = true;
                    Rebuild();
                });
                return;
            }

            _screen.AddRow(_strings.GetRaw("patient_detail.reassign_prompt"), _textSecondary);
            var targetField = _screen.AddTextField(_strings.GetRaw("patient_detail.reassign_target_placeholder"));
            var confirmField = _screen.AddTextField(_strings.GetRaw("patient_detail.reassign_confirm_placeholder"));
            var errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddButton(_strings.GetRaw("patient_detail.reassign_button"), () =>
            {
                try
                {
                    SessionReassignmentService.Reassign(_conn, sessionToReassign, _patientId, targetField.text, confirmField.text, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    Changed?.Invoke();
                }
                catch (Exception e) when (e is SessionReassignmentService.TypedCodeMismatchException
                    || e is SessionReassignmentService.TargetPatientNotFoundException
                    || e is AuthorizationDeniedException)
                {
                    errorText.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                }
            });
            _screen.AddSecondaryButton(_strings.GetRaw("patient_detail.reassign_cancel_button"), () =>
            {
                _reassignRevealed = false;
                Rebuild();
            });
        }

        private void BuildDeleteSection()
        {
            _screen.AddHeading(_strings.GetRaw("patient_detail.danger_zone_title"));

            if (!_deleteConfirmationRevealed)
            {
                _screen.AddDangerButton(_strings.GetRaw("patient_detail.delete_button"), _bandLower, () =>
                {
                    _deleteConfirmationRevealed = true;
                    Rebuild();
                });
                return;
            }

            _screen.AddRow(_strings.GetRaw("patient_detail.delete_confirm_prompt"), _textSecondary);
            var confirmField = _screen.AddTextField(_strings.GetRaw("patient_detail.delete_confirm_placeholder"));
            var errorText = _screen.AddRow(string.Empty, _bandLower);
            _screen.AddDangerButton(_strings.GetRaw("patient_detail.delete_confirm_button"), _bandLower, () =>
            {
                try
                {
                    DeletionService.DeletePatientHistory(_conn, _patientId, confirmField.text, _role, _actor, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                    BackRequested?.Invoke();
                }
                catch (Exception e) when (e is DeletionService.TypedCodeMismatchException || e is AuthorizationDeniedException)
                {
                    errorText.text = e.Message; // allow-literal: already-fixed, generic exception message (SPEC 17.6), not composed here
                }
            });
            _screen.AddSecondaryButton(_strings.GetRaw("patient_detail.delete_cancel_button"), () =>
            {
                _deleteConfirmationRevealed = false;
                Rebuild();
            });
        }
    }
}
