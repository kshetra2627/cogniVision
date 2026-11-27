using Microsoft.Data.Sqlite;
using CogniVision.Data.Repositories;

namespace CogniVision.Analysis
{
    public enum AnalysisOutcome { Success, Failed }

    public sealed class SessionAnalysisResult
    {
        public AnalysisOutcome Outcome;
        public string ErrorMessage;
    }

    /// <summary>SPEC.md section 16.3: "Python analysis fails -> report_status = failed...
    /// Never changes session status, quality or mission completion." Orchestrates launching
    /// analyze.py, validating its envelope, and storing the result -- or marking the
    /// session's report failed without touching anything else.</summary>
    public static class SessionAnalysisService
    {
        public const string AnalysisVersion = "1.0";

        public static SessionAnalysisResult RunAndStore(
            SqliteConnection connection,
            string pythonPath,
            string scriptPath,
            string sessionId,
            string dbPath,
            char[] keyHexChars,
            int timeoutSeconds,
            long nowUtcMs)
        {
            var processResult = AnalysisProcessLauncher.Run(pythonPath, scriptPath, sessionId, dbPath, keyHexChars, timeoutSeconds);

            if (processResult.TimedOut)
            {
                SessionRepository.SetReportStatus(connection, sessionId, "failed");
                return Failed("analysis timed out and was killed");
            }

            if (processResult.ExitCode != 0)
            {
                SessionRepository.SetReportStatus(connection, sessionId, "failed");
                return Failed($"analyze.py exited with code {processResult.ExitCode}: {processResult.Stderr}");
            }

            var validation = AnalysisEnvelopeValidator.Validate(processResult.Stdout, sessionId);
            if (!validation.Valid)
            {
                SessionRepository.SetReportStatus(connection, sessionId, "failed");
                return Failed($"invalid analysis output: {validation.ErrorMessage}");
            }

            byte[] pngBytes = System.Convert.FromBase64String(validation.DetectionMapPngBase64);
            string reportJson = validation.Report.Serialize();

            SessionReportRepository.Insert(connection, sessionId, nowUtcMs, AnalysisVersion, reportJson, pngBytes);
            SessionRepository.SetReportStatus(connection, sessionId, "ok");

            return new SessionAnalysisResult { Outcome = AnalysisOutcome.Success };
        }

        private static SessionAnalysisResult Failed(string message) =>
            new SessionAnalysisResult { Outcome = AnalysisOutcome.Failed, ErrorMessage = message };
    }
}
