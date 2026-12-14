using System;
using System.IO;
using System.Text;

namespace CogniVision.Core.Logging
{
    public enum LogLevel { Debug, Info, Warn, Error }

    /// <summary>SPEC.md section 17.6 "message-catalog ids": every loggable event in the app,
    /// fixed at compile time -- a caller cannot pass an arbitrary string (there is no
    /// overload that accepts one), so a message id can never embed a patient code, username,
    /// key or password. Add a new event here, never a free-form `CvLog.Info("whatever...")`
    /// call site.</summary>
    public enum LogMessageId
    {
        SessionStarted,
        SessionCompleted,
        SessionAborted,
        SessionAnalysisFailed,
        ClinicianPauseRequested,
        ClinicianPauseResumed,
        LoginSucceeded,
        LoginFailed,
        LogoutSucceeded,
        LoginLockedOut,
        RecoveryKeyUsed,
        IdleLockEngaged,
        IdleLockUnlocked,
        AccountCreated,
        AccountDisabled,
        PasswordChanged,
        ExportSucceeded,
        ExportFailed,
        BackupCreated,
        BackupFailed,
        RestoreStarted,
        RestoreSucceeded,
        RestoreRolledBack,
        PatientDeleted,
        SessionDeleted,
        SessionReassigned,
        ConfigIntegrityFailure,
        ApprovedConfigUpdated,
        AuthorizationDenied,
        UnhandledError,
        DataFolderInconsistent,
    }

    /// <summary>SPEC.md section 17.6 "non-identifying parameters (session GUIDs allowed;
    /// patient codes, keys, passwords forbidden)": the complete allowlist of parameter keys
    /// CvLog accepts. Note what is deliberately absent -- there is no PatientCode, Username,
    /// Password or KeyHex member, and there never should be.</summary>
    public enum LogParamKey
    {
        SessionId,
        OperationId,
        Step,
        Count,
        DurationMs,
        ErrorCode,
        Outcome,
        Role,
        Action,
        QualityFlag,
        Reason,
        Mode,
        Eye,
        Platform,
    }

    /// <summary>SPEC.md section 17.6: "Logs via a CvLog wrapper accepting only message-
    /// catalog ids + non-identifying parameters... Release builds log warnings and errors
    /// only." Both halves of that rule are enforced by the type system here, not left to a
    /// caller's discipline: `LogMessageId`/`LogParamKey` are closed enums, so a free-form
    /// string literally cannot be passed as either. Writes to `&lt;data_dir&gt;/logs/app.log`
    /// (plain text, never the encrypted database -- logs are operational, not patient data),
    /// with a single-backup size-based rotation (PROVISIONAL cap -- SPEC does not state one
    /// for this file, unlike the export/emergency-file byte caps in SecurityConstants; see
    /// DECISIONS.md). `CogniVision.Core` has no engine references (`noEngineReferences:
    /// true`), so this never calls `UnityEngine.Debug.Log` -- `tools/check_hardcoding.py`
    /// fails the build if any other production script does, by name, outside this file.</summary>
    public static class CvLog
    {
        private const long MaxLogFileBytes = 10 * 1024 * 1024; // allow-literal: PROVISIONAL log-rotation size cap, SPEC does not state one for app.log, see DECISIONS.md

        private static string _logFilePath;
        private static LogLevel _minLevel = LogLevel.Info;
        private static bool _isReleaseBuild;

        /// <summary>Must be called once at startup with the real configured level and
        /// whether this is a release (non-development) build. Safe to call again in tests.</summary>
        public static void Configure(string logDir, string configuredLogLevel, bool isReleaseBuild)
        {
            Directory.CreateDirectory(logDir);
            _logFilePath = Path.Combine(logDir, "app.log"); // allow-literal: fixed log file name, not a tunable value
            _minLevel = ParseLevel(configuredLogLevel);
            _isReleaseBuild = isReleaseBuild;
        }

        public static void Debug(LogMessageId id, params (LogParamKey Key, object Value)[] parameters) => Write(LogLevel.Debug, id, parameters);
        public static void Info(LogMessageId id, params (LogParamKey Key, object Value)[] parameters) => Write(LogLevel.Info, id, parameters);
        public static void Warn(LogMessageId id, params (LogParamKey Key, object Value)[] parameters) => Write(LogLevel.Warn, id, parameters);
        public static void Error(LogMessageId id, params (LogParamKey Key, object Value)[] parameters) => Write(LogLevel.Error, id, parameters);

        private static void Write(LogLevel level, LogMessageId id, (LogParamKey Key, object Value)[] parameters)
        {
            if (level < _minLevel) return;
            if (_isReleaseBuild && level < LogLevel.Warn) return; // allow-literal: SPEC 17.6 "release builds log warnings and errors only", a fixed rule, not a tunable value

            var sb = new StringBuilder();
            sb.Append('[').Append(level.ToString().ToUpperInvariant()).Append("] "); // allow-literal: log line format punctuation, not a tunable value
            sb.Append(DateTimeOffset.UtcNow.ToString("O")); // allow-literal: ISO-8601 round-trip timestamp format, not a tunable value
            sb.Append(' ').Append(id);
            if (parameters != null)
            {
                foreach (var p in parameters) sb.Append(' ').Append(p.Key).Append('=').Append(p.Value); // allow-literal: "key=value" log line format, not a tunable value
            }
            string line = sb.ToString();

            if (_logFilePath == null) return;
            try
            {
                RotateIfTooLarge();
                File.AppendAllText(_logFilePath, line + Environment.NewLine);
            }
            catch { /* best effort -- a logging failure must never interrupt the app */ }
        }

        /// <summary>PROVISIONAL single-backup rotation: when app.log reaches
        /// MaxLogFileBytes, it becomes app.log.1 (overwriting any previous backup) and a
        /// fresh app.log starts. Keeps disk usage bounded without needing a full rotation
        /// library for a file this low-volume.</summary>
        private static void RotateIfTooLarge()
        {
            if (!File.Exists(_logFilePath)) return;
            if (new FileInfo(_logFilePath).Length < MaxLogFileBytes) return;

            string backupPath = _logFilePath + ".1"; // allow-literal: fixed single-backup rotation suffix, not a tunable value
            if (File.Exists(backupPath)) File.Delete(backupPath);
            File.Move(_logFilePath, backupPath);
        }

        private static LogLevel ParseLevel(string configuredLogLevel)
        {
            switch (configuredLogLevel)
            {
                case "debug": return LogLevel.Debug;
                case "warn": return LogLevel.Warn;
                case "error": return LogLevel.Error;
                default: return LogLevel.Info; // allow-literal: app_settings.schema.json's own default enum value, not a tunable value
            }
        }
    }
}
