using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Data.Repositories;

namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 19.3: "A training session never runs the main-phase report
    /// pipeline (section 16) at all; it has its own, separate report" -- Unity builds and
    /// stores it directly, mirroring SessionAnalysisService's own
    /// Insert-report-then-SetReportStatus("ok") pattern (section 16.3) so a training
    /// session's SessionReport row looks the same to every caller that just reads
    /// report_status/report_json, without ever invoking analyze.py.</summary>
    public static class TrainingSessionReportService
    {
        public const string AnalysisVersion = "1.0";

        public static void BuildAndStore(
            SqliteConnection connection, string sessionId, string patientId, string eye, string platform,
            TrainingLevelSessionBuffer levelBuffer, string qualityFlag, long nowUtcMs)
        {
            var trials = new List<TrainingReportBuilder.TrainingTrialRow>();
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT region, trial_validity, response_validity, detected FROM Trial WHERE session_id = $id;";
                cmd.Parameters.AddWithValue("$id", sessionId);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    trials.Add(new TrainingReportBuilder.TrainingTrialRow
                    {
                        Region = reader.GetString(0),
                        TrialValidity = reader.GetString(1),
                        ResponseValidity = reader.GetString(2),
                        Detected = reader.GetInt64(3) == 1, // allow-literal: SQLite stores the detected CHECK(0,1) column as an integer, not a tunable value
                    });
                }
            }

            // SPEC 19.2: "Levels are saved only if the session's overall quality is not
            // invalid" -- same qualityFlag the caller already computed for Session.Complete,
            // never recomputed here.
            levelBuffer.CommitIfNotInvalid(qualityFlag, nowUtcMs);

            var core = TrainingReportBuilder.ComputeTrainingReportCore(trials, levelBuffer.Changes);
            string reportJson = TrainingReportBuilder.BuildReportJson(core, sessionId, patientId, eye, platform, AnalysisVersion, nowUtcMs);

            SessionReportRepository.Insert(connection, sessionId, nowUtcMs, AnalysisVersion, reportJson, null);
            SessionRepository.SetReportStatus(connection, sessionId, "ok");
        }
    }
}
