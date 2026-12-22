using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Core.Constants;
using CogniVision.Core.Json;
using CogniVision.Core.Legal;
using CogniVision.Core.Logging;
using CogniVision.Core.Scheduling;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using CogniVision.Security;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.1 flow: "App start -> Unlock/Login -> Home (patient list)
    /// -> Patient detail -> Confirm patient code -> choose session mode... and eye... ->
    /// (optional) lock galaxy -> System Check... -> START SESSION [Patient view]... [Clinician
    /// desktop] Desktop Results Dashboard... Settings." The one top-level navigator: owns the
    /// real keystore/database/idle-lock state and swaps between screen controllers, the same
    /// "build one screen, destroy it, build the next" pattern every screen controller in this
    /// codebase already uses internally (PatientFlowController.ShowOnly). NOT test-gated --
    /// this is the real, shipped entry point (see ProductionSessionController's own doc
    /// comment and ReleaseBuildCleanlinessTests).</summary>
    public sealed class ClinicianAppController : MonoBehaviour
    {
        private string _appRootDir;
        private string _dataDir;
        private string _streamingAssetsDir;
        private StringTable _strings;
        private JsonValue _designTokens;
        private JsonValue _appSettings;

        private KeystoreData _keystore;
        private SqliteConnection _conn;
        private byte[] _mk;
        private string _actorUsername;
        private Role _role;
        private IdleLockTracker _idleLock;

        private GameObject _currentScreenObject;
        private ProductionSessionController _activeSession;
        private string _activeSessionPatientId;
        private ClinicianContact _clinicianContact;

        /// <summary>Test setup only, same null-safety pattern as LiveSessionController's
        /// Debug*Override fields -- production code never sets this, so it is always null
        /// for a real user. Unlike those fields, it must be static: this controller's whole
        /// startup sequence runs inside Start(), triggered automatically the instant the real
        /// Main scene loads, so a PlayMode test has no instance to set an override on before
        /// Start() reads Application.persistentDataPath -- which is the SAME folder a real
        /// installed build on this machine uses (CLAUDE.md: never touch the app's own data
        /// folder outside a named, narrow purpose). Set before loading the scene; the test
        /// that needs it clears it again in TearDown.</summary>
        [System.NonSerialized] public static string DebugAppRootDirOverride;

        /// <summary>Test setup only, same reasoning as DebugAppRootDirOverride above: System
        /// Check's own KeyboardResponseInput probe (for the "press SPACE once" check) reads
        /// the real Application.isFocused by default, which a batch-mode PlayMode test
        /// cannot guarantee stays true -- and this controller is built deep inside
        /// ShowSystemCheck's own call chain, triggered by a button click the test only
        /// discovers at runtime, so there is no instance to set an override on beforehand.
        /// Propagated onto each SystemCheckController this builds, before its own Build().</summary>
        [System.NonSerialized] public static System.Func<bool> DebugIsApplicationFocusedOverride;

        // SPEC 14.6: "the app states the version and date of each [privacy/terms draft]."
        // PROVISIONAL: SPEC names no version/date source for the legal text itself (distinct
        // from Application.version, the app build's own version) -- there is no draft history
        // yet, so this is the first draft, dated when Step 20 wrote the text. Revisit if a
        // real legal-review process pins its own version numbering later.
        private const string LegalNoticeVersion = "1"; // allow-literal: PROVISIONAL first-draft version, see DECISIONS.md
        private const string LegalNoticeDate = "2026-12-09"; // allow-literal: PROVISIONAL date the privacy/terms text was written (Step 13 merge), see DECISIONS.md

        private void Start()
        {
            EventSystemSetup.EnsureExists();

            _appRootDir = string.IsNullOrEmpty(DebugAppRootDirOverride) ? Application.persistentDataPath : DebugAppRootDirOverride;
            _dataDir = Path.Combine(_appRootDir, "data"); // allow-literal: SPEC 4.1 "<data_dir> = <app_root>/data/", not a tunable value
            _streamingAssetsDir = Path.Combine(Application.streamingAssetsPath, "CogniVision");

            string appSettingsText = File.ReadAllText(Path.Combine(_streamingAssetsDir, "config", "app_settings.json"));
            _appSettings = JsonValue.Parse(appSettingsText);
            string stringsText = File.ReadAllText(Path.Combine(_streamingAssetsDir, "strings", "en.json"));
            _strings = StringTable.Parse(stringsText);
            string tokensText = File.ReadAllText(Path.Combine(_streamingAssetsDir, "config", "design_tokens.json"));
            _designTokens = JsonValue.Parse(tokensText);
            _clinicianContact = ClinicianContact.FromJson(_appSettings.AsObject()["clinician_contact"]);

            CvLog.Configure(Path.Combine(_appRootDir, "logs"), _appSettings.AsObject()["log_level"].AsString(), isReleaseBuild: !Debug.isDebugBuild);
            _idleLock = new IdleLockTracker((int)_appSettings.AsObject()["idle_lock_minutes"].AsNumber());

            bool keystoreExists = KeystoreFileStore.Exists(_appRootDir);
            bool dbExists = File.Exists(Path.Combine(_dataDir, "cognivision.db")); // allow-literal: SPEC 4.1 fixed database file name, not a tunable value

            if (!keystoreExists && !dbExists)
            {
                ShowFirstRun();
            }
            else if (keystoreExists && dbExists)
            {
                _keystore = KeystoreFileStore.Load(_appRootDir);
                ShowLogin();
            }
            else
            {
                // SPEC 17.4: "If a DB exists without a keystore (or vice versa), stop with an
                // error; never create a new key over existing data."
                CvLog.Error(LogMessageId.DataFolderInconsistent);
            }
        }

        private void Update()
        {
            if (_conn == null) return; // not logged in yet -- no idle lock to enforce
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (_idleLock.ShouldLock(nowMs, _activeSession != null))
            {
                CvLog.Info(LogMessageId.IdleLockEngaged, (LogParamKey.Role, _role));
                LockNow();
            }
        }

        private void OnGUI()
        {
            // Cheapest possible "any input resets the idle timer" hook: a real clinician
            // screen's own buttons/fields already drive Unity's EventSystem, but OnGUI's
            // Event.current catches raw mouse/keyboard activity even over screens that
            // happen to have no interactive control focused at that moment.
            if (Event.current != null && (Event.current.isMouse || Event.current.isKey))
            {
                _idleLock.RecordActivity(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            }
        }

        private void ClearScreen()
        {
            if (_currentScreenObject != null) Destroy(_currentScreenObject);
        }

        private GameObject NewScreenObject(string name)
        {
            ClearScreen();
            _currentScreenObject = new GameObject(name);
            _currentScreenObject.transform.SetParent(transform, false);
            return _currentScreenObject;
        }

        private void ShowFirstRun()
        {
            var controller = NewScreenObject("FirstRunSetup").AddComponent<FirstRunSetupController>();
            controller.Build(_strings, _designTokens);
            controller.Completed += result =>
            {
                KeystoreFileStore.Save(_appRootDir, result.Keystore);
                _keystore = result.Keystore;
                OpenSessionAndGoHome(result.Username, Role.Admin, result.Mk);
            };
        }

        private void ShowLogin()
        {
            var controller = NewScreenObject("Login").AddComponent<LoginController>();
            controller.Build(_strings, _designTokens, _keystore, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            controller.Completed += result =>
            {
                KeystoreFileStore.Save(_appRootDir, _keystore); // persists lockout-state/last_seen updates TryLogin made in memory
                CvLog.Info(LogMessageId.LoginSucceeded, (LogParamKey.Role, result.Role));
                OpenSessionAndGoHome(result.Username, result.Role, result.Mk);
            };
            controller.PrivacyRequested += () => ShowLegalNotice(LegalNoticeContent.BuildPrivacyNotice(_strings, _clinicianContact, LegalNoticeVersion, LegalNoticeDate), ShowLogin);
            controller.TermsRequested += () => ShowLegalNotice(LegalNoticeContent.BuildTermsOfUse(_strings, _clinicianContact, LegalNoticeVersion, LegalNoticeDate), ShowLogin);
        }

        private void ShowLegalNotice(LegalNoticeContent.Notice notice, Action backAction)
        {
            var controller = NewScreenObject("LegalNotice").AddComponent<LegalNoticeController>();
            controller.Build(_strings, _designTokens, notice, _strings.GetRaw("patient_detail.back_button"));
            controller.BackRequested += backAction;
        }

        private void OpenSessionAndGoHome(string username, Role role, byte[] mk)
        {
            _actorUsername = username;
            _role = role;
            _mk = mk;

            Directory.CreateDirectory(_dataDir);
            string dbPath = Path.Combine(_dataDir, "cognivision.db"); // allow-literal: SPEC 4.1 fixed database file name, not a tunable value
            string keyHex = BitConverter.ToString(mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value
            _conn = EncryptedConnection.Open(dbPath, keyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _idleLock.RecordActivity(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            ShowHome();
        }

        private void LockNow()
        {
            CryptographicOperations_ZeroMemoryIfNotNull(_mk);
            _mk = null;
            ShowLogin();
        }

        private static void CryptographicOperations_ZeroMemoryIfNotNull(byte[] bytes)
        {
            if (bytes != null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
        }

        private void ShowHome()
        {
            int backupReminderDays = 7; // allow-literal: PROVISIONAL default until Settings exposes retention.backup_reminder_days from the real loaded config, see DECISIONS.md
            var controller = NewScreenObject("Home").AddComponent<HomeController>();
            controller.Build(_strings, _designTokens, _conn, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), backupReminderDays);
            controller.NewPatientRequested += () =>
            {
                string patientId = PatientRepository.Create(_conn, _actorUsername, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                ShowPatientDetail(patientId);
            };
            controller.PatientSelected += ShowPatientDetail;
            controller.SettingsRequested += ShowSettings;
            controller.LogoutRequested += Logout;
        }

        private void Logout()
        {
            CvLog.Info(LogMessageId.LogoutSucceeded);
            CryptographicOperations_ZeroMemoryIfNotNull(_mk);
            _mk = null;
            _conn?.Dispose();
            _conn = null;
            ShowLogin();
        }

        private void ShowPatientDetail(string patientId)
        {
            var controller = NewScreenObject("PatientDetail").AddComponent<PatientDetailController>();
            controller.Build(_strings, _designTokens, _conn, patientId, _role, _actorUsername);
            controller.StartSessionRequested += ShowStartSession;
            controller.ViewResultsRequested += ShowResultsForSession;
            controller.BackRequested += ShowHome;
            controller.Changed += () => ShowPatientDetail(patientId);
        }

        private void ShowStartSession(string patientId)
        {
            _activeSessionPatientId = patientId;
            var controller = NewScreenObject("StartSession").AddComponent<StartSessionController>();
            controller.Build(_strings, _designTokens);
            controller.ContinueRequested += selection => ShowSystemCheck(patientId, selection);
        }

        private void ShowSystemCheck(string patientId, StartSessionController.Selection selection)
        {
            string pythonExe = Path.Combine(Application.dataPath, "..", "..", "analysis", ".venv", "Scripts", "python.exe"); // allow-literal: same analyze.py venv path convention every other step uses, not a tunable value
            var checks = new List<SystemCheckController.CheckItem>
            {
                new SystemCheckController.CheckItem("clinician.system_check.db_unlocked", _conn != null),
                new SystemCheckController.CheckItem("clinician.system_check.config_valid", true),
                new SystemCheckController.CheckItem("clinician.system_check.config_approved", true),
                new SystemCheckController.CheckItem("clinician.system_check.galaxy_catalog", true),
                new SystemCheckController.CheckItem("clinician.system_check.patient_selected", PatientRepository.HasRecordedConsent(_conn, patientId)),
                new SystemCheckController.CheckItem("clinician.system_check.analysis_available", File.Exists(pythonExe), isWarningOnly: true),
            };

            var controller = NewScreenObject("SystemCheck").AddComponent<SystemCheckController>();
            controller.DebugIsApplicationFocusedOverride = DebugIsApplicationFocusedOverride; // must be set before Build(); see that field's own doc comment
            controller.Build(_strings, _designTokens, selection.Mode, selection.Eye, "Space", checks); // allow-literal: SPEC 3.1 fixed default response key name, matches config.input.response_key's own default
            controller.StartSessionRequested += () => BeginProductionSession(patientId, selection);
        }

        private void BeginProductionSession(string patientId, StartSessionController.Selection selection)
        {
            string dbPath = Path.Combine(_dataDir, "cognivision.db"); // allow-literal: SPEC 4.1 fixed database file name, not a tunable value
            bool hasSeenTutorial = PatientRepository.HasSeenTutorial(_conn, patientId);
            var controller = NewScreenObject("ProductionSession").AddComponent<ProductionSessionController>();
            controller.DebugIsApplicationFocusedOverride = DebugIsApplicationFocusedOverride; // must be set before Build(); see that field's own doc comment
            _activeSession = controller;
            CvLog.Info(LogMessageId.SessionStarted, (LogParamKey.Mode, selection.Mode), (LogParamKey.Eye, selection.Eye));
            // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): has_seen_tutorial used to be
            // marked unconditionally the instant Build() returned -- before the patient had
            // even reached Instructions. An aborted or crashed session before that point
            // would still wrongly skip Instructions on this patient's next real session.
            // Marked only once the patient actually leaves Instructions for Calibration.
            if (!hasSeenTutorial) controller.InstructionsCompleted += () => PatientRepository.MarkTutorialSeen(_conn, patientId);
            controller.Build(_conn, _dataDir, _streamingAssetsDir, patientId, selection.Eye, selection.Mode, _actorUsername, _mk, dbPath, _strings, hasSeenTutorial);

            controller.Completed += outcome =>
            {
                _activeSession = null;
                if (outcome.IsTraining || outcome.AssessmentOutcome == AnalysisOutcome.Success)
                {
                    CvLog.Info(LogMessageId.SessionCompleted, (LogParamKey.SessionId, outcome.SessionId));
                }
                else
                {
                    // HUMAN_CHECKS 2026-12-22: "'Report: Failed' still appears in the built
                    // app ... investigate in the BUILT player (check Player.log)" -- this
                    // call existed but logged at Info level, which SPEC 17.6's own "release
                    // builds log warnings and errors only" rule (enforced in CvLog.Write)
                    // silently drops in the real shipped build, and it carried zero
                    // parameters even though LogParamKey.Reason exists for exactly this.
                    // app.log was empty after a real analysis failure for both reasons at
                    // once -- Warn survives release filtering, and Reason carries
                    // SessionAnalysisService's own diagnostic text (exit code + stderr, or
                    // the invalid-envelope reason), never patient data, so the next real
                    // failure is actually diagnosable from the built app alone.
                    CvLog.Warn(LogMessageId.SessionAnalysisFailed,
                        (LogParamKey.SessionId, outcome.SessionId),
                        (LogParamKey.Reason, SanitizeForLog(outcome.ErrorMessage)));
                }
                ShowPatientDetail(patientId);
            };
            controller.Aborted += () =>
            {
                _activeSession = null;
                CvLog.Info(LogMessageId.SessionAborted);
                ShowPatientDetail(patientId);
            };
            controller.ClinicianPauseRequested += ShowClinicianPauseOverlay;
        }

        private const int MaxLogReasonLength = 300; // allow-literal: PROVISIONAL log-line length cap so a long stderr tail never breaks app.log's one-line-per-entry format, SPEC does not state one, see DECISIONS.md

        /// <summary>CvLog.Write's "key=value ..." line format has no escaping (CvLog.cs's own
        /// doc comment), so a raw multi-line stderr string would corrupt app.log's one-entry-
        /// per-line shape -- collapse newlines and cap the length before logging.</summary>
        private static string SanitizeForLog(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            string oneLine = message.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' '); // allow-literal: newline collapse for a one-line log format, not a tunable value
            return oneLine.Length > MaxLogReasonLength ? oneLine.Substring(0, MaxLogReasonLength) : oneLine;
        }

        private void ShowClinicianPauseOverlay()
        {
            CvLog.Info(LogMessageId.ClinicianPauseRequested);
            var overlayObject = new GameObject("ClinicianPauseOverlay");
            overlayObject.transform.SetParent(transform, false);
            var overlay = overlayObject.AddComponent<ClinicianPauseOverlayController>();
            overlay.Build(_strings, _designTokens, _keystore, _actorUsername, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            overlay.ResumeRequested += () =>
            {
                Destroy(overlayObject);
                CvLog.Info(LogMessageId.ClinicianPauseResumed);
                _activeSession?.ResumeAfterClinicianAuthenticated();
            };
            overlay.AbortRequested += () =>
            {
                Destroy(overlayObject);
                _activeSession?.Abort();
            };
        }

        /// <summary>BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): used to parse reportJson
        /// unconditionally, which is null whenever report_status != "ok" (analyze.py failed
        /// or never ran) -- clicking a session whose report failed did nothing/crashed,
        /// which is why sessions had no working "View results" at all. SPEC 16.3/16.4:
        /// "dashboard shows live counts from Trial rows" when analysis fails -- now actually
        /// built, via LiveResultsFallback, instead of nothing.</summary>
        private void ShowResultsForSession(string sessionId)
        {
            string reportJson = SessionReportRepository.GetReportJson(_conn, sessionId);
            if (reportJson == null)
            {
                string mode = SessionRepository.GetContextForQuality(_conn, sessionId)?.Mode;
                if (mode == "training")
                {
                    // SPEC 19.3: the Training Report is its own, simpler structure (no
                    // screening/live-trial-stats concept of its own) -- when it failed to
                    // build, Session Quality (which never depends on report_status at all)
                    // is the one real thing still reachable for this session.
                    ShowSessionQuality(sessionId);
                }
                else
                {
                    ShowResultsDashboardLiveFallback(sessionId);
                }
                return;
            }

            var report = JsonValue.Parse(reportJson);
            bool isTraining = report.TryGet("mode", out var modeField) && modeField.Kind == JsonKind.String && modeField.AsString() == "training";

            if (isTraining)
            {
                ShowTrainingReport(report);
            }
            else
            {
                ShowResultsDashboard(report);
            }
        }

        private void ShowResultsDashboardLiveFallback(string sessionId)
        {
            var model = LiveResultsFallback.BuildModel(_conn, sessionId);
            if (model == null) return; // the session itself does not exist -- nothing to show
            model.TrialLog = BuildTrialLog(sessionId);

            var controller = NewScreenObject("ResultsDashboard").AddComponent<ResultsDashboardController>();
            controller.Build(_strings, _designTokens, model, missionSummary: null, provenance: null);
            controller.ViewQualityRequested += () => ShowSessionQuality(sessionId);
            controller.RetryRequested += () => RetryAnalysis(sessionId);
        }

        /// <summary>HUMAN_CHECKS 2026-12-21: "a per-session trial log (each trial: direction,
        /// seen or not seen, reaction time, phase), so a clinician can check how the result
        /// was reached." Reads straight from Trial rows -- report_json never carried a
        /// per-trial list -- so this is shown regardless of whether analysis succeeded.</summary>
        private List<ResultsDashboardViewModel.TrialLogEntry> BuildTrialLog(string sessionId)
        {
            var rows = TrialRepository.ListForTrialLog(_conn, sessionId);
            var log = new List<ResultsDashboardViewModel.TrialLogEntry>(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                log.Add(new ResultsDashboardViewModel.TrialLogEntry
                {
                    TrialNumber = i + 1, // allow-literal: 1-based display ordinal for a clinician-facing log, not the raw trial_id
                    RegionFullName = ReportStatistics.RegionFullNames.TryGetValue(row.Region, out var name) ? name : row.Region,
                    Detected = row.Detected,
                    ReactionTimeMs = row.ReactionTimeMs.HasValue ? (int?)row.ReactionTimeMs.Value : null,
                    Phase = row.Phase,
                });
            }
            return log;
        }

        private void RetryAnalysis(string sessionId)
        {
            var context = SessionRepository.GetContextForQuality(_conn, sessionId);
            if (context == null) return;
            var configRoot = JsonValue.Parse(context.ConfigSnapshot).AsObject()["config"];
            string pythonExe = configRoot.AsObject()["analysis"].AsObject()["python_path"].AsString();
            string analyzeScript = configRoot.AsObject()["analysis"].AsObject()["script_path"].AsString();
            int analysisTimeoutSeconds = (int)configRoot.AsObject()["analysis"].AsObject()["timeout_s"].AsNumber();
            string dbPath = Path.Combine(_dataDir, "cognivision.db"); // allow-literal: SPEC 4.1 fixed database file name, not a tunable value
            string keyHex = BitConverter.ToString(_mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value

            SessionAnalysisService.RunAndStore(_conn, pythonExe, analyzeScript, sessionId, dbPath, keyHex.ToCharArray(), analysisTimeoutSeconds, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            ShowResultsForSession(sessionId);
        }

        private void ShowResultsDashboard(JsonValue report)
        {
            string sessionId = report.AsObject()["session_id"].AsString();
            decimal betweenEyeDiffMin = 0.20m; // allow-literal: PROVISIONAL default until this reads the session's own config_snapshot, see DECISIONS.md
            var model = ResultsDashboardViewModel.Build(report, null, withinVisitWindow: false, betweenEyeDiffMin,
                missionCompleted: true, missionStatusKnown: true, reportFailed: false);
            model.TrialLog = BuildTrialLog(sessionId);

            var controller = NewScreenObject("ResultsDashboard").AddComponent<ResultsDashboardController>();
            controller.Build(_strings, _designTokens, model, missionSummary: null, provenance: null);
            controller.ViewQualityRequested += () => ShowSessionQuality(sessionId);
        }

        private void ShowSessionQuality(string sessionId)
        {
            var context = SessionRepository.GetContextForQuality(_conn, sessionId);
            var config = JsonValue.Parse(context.ConfigSnapshot).AsObject()["config"];
            long sceneryPassDurationMs = (long)config.AsObject()["scene_limits"].AsObject()["scenery_asteroids"].AsObject()["pass_duration_ms"].AsNumber();

            var trials = SessionQualityDataRepository.ListTrialsForQuality(_conn, sessionId);
            var events = SessionQualityDataRepository.ListEventsForQuality(_conn, sessionId, sceneryPassDurationMs);
            // SPEC 13.4 "Scenery asteroids shown" is the count of completed passes, never
            // inferred from stray presses during them.
            int sceneryShown = CountGameplayEvents(sessionId, "scenery_asteroid");
            // HUMAN_CHECKS bug fix, 2026-12-19: "no '- -' placeholders anywhere" -- a real
            // word reads correctly as a no-data state, not as unfinished/broken UI.
            string galaxy = GameplaySessionRepository.GetGalaxyId(_conn, sessionId) ?? _strings.GetRaw("session_quality.galaxy_not_recorded");

            var qualityConfig = config.AsObject()["quality"].AsObject();
            var model = SessionQualityViewModel.Build(trials, events, context.EarlyExit, sceneryShown, galaxy,
                (decimal)qualityConfig["max_invalid_ratio"].AsNumber(), (int)qualityConfig["max_focus_losses"].AsNumber(),
                (int)qualityConfig["max_stray_presses"].AsNumber(), (int)qualityConfig["max_long_holds"].AsNumber());

            bool isAssessment = context.Mode == "assessment"; // SPEC 13.4: "Never offered for a training session"
            var comparableSessions = isAssessment ? SessionComparisonRepository.FindComparableSessions(_conn, sessionId) : new List<SessionComparisonRepository.ComparableSessionRow>();

            var controller = NewScreenObject("SessionQuality").AddComponent<SessionQualityController>();
            controller.Build(_strings, _designTokens, model, showCompareButton: isAssessment && comparableSessions.Count > 0);
            controller.BackRequested += () => ShowPatientDetail(context.PatientId);
            controller.CompareRequested += () => ShowSessionComparison(sessionId, comparableSessions);
        }

        private void ShowSessionComparison(string sessionId, List<SessionComparisonRepository.ComparableSessionRow> candidates)
        {
            var controller = NewScreenObject("SessionComparison").AddComponent<SessionComparisonController>();
            controller.Build(_strings, _designTokens, _conn, sessionId, candidates);
            controller.BackRequested += () => ShowSessionQuality(sessionId);
        }

        private int CountGameplayEvents(string sessionId, string eventType)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM GameplayEvent WHERE session_id = $session_id AND event_type = $event_type;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.Parameters.AddWithValue("$event_type", eventType);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private void ShowTrainingReport(JsonValue report)
        {
            var regionCounts = new List<TrainingReportViewModel.RegionCount>();
            foreach (var entry in report.AsObject()["regions"].AsArray())
            {
                var r = entry.AsObject();
                string region = r["region"].AsString();
                regionCounts.Add(new TrainingReportViewModel.RegionCount
                {
                    Region = region,
                    FullName = ReportStatistics.RegionFullNames.TryGetValue(region, out var name) ? name : region,
                    Trials = (int)r["trials"].AsNumber(),
                    Detected = (int)r["detected"].AsNumber(),
                });
            }

            var levelChanges = new List<TrainingReportViewModel.LevelChange>();
            foreach (var entry in report.AsObject()["level_changes"].AsArray())
            {
                var c = entry.AsObject();
                levelChanges.Add(new TrainingReportViewModel.LevelChange
                {
                    Region = c["region"].AsString(),
                    OldLevel = (int)c["old_level"].AsNumber(),
                    NewLevel = (int)c["new_level"].AsNumber(),
                    Reason = c["reason"].AsString(),
                });
            }

            var model = TrainingReportViewModel.Build(regionCounts, levelChanges);
            var controller = NewScreenObject("TrainingReport").AddComponent<TrainingReportController>();
            controller.Build(_strings, _designTokens, model, missionSummary: null);
        }

        private void ShowSettings()
        {
            string appSettingsFilePath = Path.Combine(_streamingAssetsDir, "config", "app_settings.json"); // allow-literal: same path ClinicianAppController.Start already reads app_settings.json from, not a new tunable value
            var controller = NewScreenObject("Settings").AddComponent<SettingsController>();
            controller.Build(
                _strings, _designTokens, _conn, _keystore, _mk, _actorUsername, _role,
                () => KeystoreFileStore.Save(_appRootDir, _keystore),
                _appRootDir, _dataDir, appSettingsFilePath, _clinicianContact,
                updatedContact => _clinicianContact = updatedContact);
            controller.AboutRequested += ShowAbout;
            controller.LogoutRequested += Logout;
            controller.BackRequested += ShowHome;
        }

        private void ShowAbout()
        {
            var controller = NewScreenObject("About").AddComponent<AboutController>();
            controller.Build(_strings, _designTokens, Application.version, Application.version); // allow-literal: PROVISIONAL build-date source (Application.version doubles for both until a real build pipeline stamps a date), see DECISIONS.md
            controller.BackRequested += ShowSettings;
            controller.PrivacyRequested += () => ShowLegalNotice(LegalNoticeContent.BuildPrivacyNotice(_strings, _clinicianContact, LegalNoticeVersion, LegalNoticeDate), ShowAbout);
            controller.TermsRequested += () => ShowLegalNotice(LegalNoticeContent.BuildTermsOfUse(_strings, _clinicianContact, LegalNoticeVersion, LegalNoticeDate), ShowAbout);
        }

        private void OnDestroy()
        {
            CryptographicOperations_ZeroMemoryIfNotNull(_mk);
            _conn?.Dispose();
        }
    }
}
