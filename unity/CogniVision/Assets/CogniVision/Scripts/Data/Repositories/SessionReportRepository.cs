using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 4 SessionReport table and section 2.4 (Unity validates the
    /// Python envelope and stores it here).</summary>
    public static class SessionReportRepository
    {
        public static void Insert(SqliteConnection connection, string sessionId, long generatedAtUtcMs, string analysisVersion, string reportJson, byte[] detectionMapPng)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO SessionReport (session_id, generated_at, analysis_version, report_json, detection_map_png)
VALUES ($session_id, $generated_at, $analysis_version, $report_json, $detection_map_png)
ON CONFLICT(session_id) DO UPDATE SET
    generated_at = excluded.generated_at,
    analysis_version = excluded.analysis_version,
    report_json = excluded.report_json,
    detection_map_png = excluded.detection_map_png;";
            var p = cmd.Parameters;
            p.AddWithValue("$session_id", sessionId);
            p.AddWithValue("$generated_at", generatedAtUtcMs);
            p.AddWithValue("$analysis_version", analysisVersion);
            p.AddWithValue("$report_json", reportJson);
            p.AddWithValue("$detection_map_png", (object)detectionMapPng ?? System.DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        public static string GetReportJson(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT report_json FROM SessionReport WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return cmd.ExecuteScalar() as string;
        }
    }
}
