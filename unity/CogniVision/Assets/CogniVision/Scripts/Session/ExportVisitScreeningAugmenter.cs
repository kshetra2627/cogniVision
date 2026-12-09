using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis;
using CogniVision.Core.Json;
using CogniVision.Data.Repositories;

namespace CogniVision.Session
{
    /// <summary>SPEC.md section 17.7 "[v2.13] Every exported reports/&lt;session_id&gt;.json
    /// ... When an export includes both sessions of a visit ..., the export also includes
    /// the visit-level result, computed by calling the exact same shared function the
    /// dashboard uses (section 18.5) -- never re-derived, never re-worded." Lives in
    /// `CogniVision.Session` (not `CogniVision.Data`, where `ExportService` itself lives)
    /// because `ReportStatistics.ComputeVisitScreening` is in `CogniVision.Analysis`, which
    /// already depends on `CogniVision.Data` -- `Data` referencing `Analysis` back would be
    /// circular. `CogniVision.Session` already sees both, so this is the one place that can
    /// supply `ExportService.BuildExportZipBytes`'s `augmentReportJson` callback.</summary>
    public static class ExportVisitScreeningAugmenter
    {
        /// <summary>Returns `reportJson` unchanged when the session has no "screening"
        /// block (training sessions, SPEC 19.3), has `eye = "not_recorded"`, or has no
        /// fellow-eye session within `screening.&lt;platform&gt;.visit_window_hours` --
        /// matching `ResultsDashboardViewModel`'s own "no fellow eye -> no visit card"
        /// rule (section 13.4), so the export and the dashboard never disagree about when a
        /// visit-level result exists at all.</summary>
        public static string Augment(SqliteConnection connection, string sessionId, string reportJson)
        {
            if (reportJson == null) return reportJson;
            var report = JsonValue.Parse(reportJson);
            if (!report.TryGet("screening", out var screeningVal) || screeningVal.Kind != JsonKind.Object)
            {
                return reportJson;
            }

            if (!TryGetSessionMeta(connection, sessionId, out var patientId, out var eye, out var platform, out var startedAt, out var configSnapshotJson))
            {
                return reportJson;
            }
            if (eye == "not_recorded") return reportJson;

            if (!TryGetVisitThresholds(configSnapshotJson, platform, out decimal betweenEyeDiffMin, out long visitWindowMs))
            {
                return reportJson;
            }

            string fellowEye = eye == "left" ? "right" : "left";
            if (!TryFindFellowSessionId(connection, patientId, platform, fellowEye, startedAt, visitWindowMs, out string fellowSessionId))
            {
                return reportJson;
            }

            string fellowReportJson = SessionReportRepository.GetReportJson(connection, fellowSessionId);
            if (fellowReportJson == null) return reportJson;
            var fellowReport = JsonValue.Parse(fellowReportJson);
            if (!fellowReport.TryGet("screening", out var fellowScreeningVal) || fellowScreeningVal.Kind != JsonKind.Object)
            {
                return reportJson;
            }

            var thisEyeResult = ReadEyeScreeningResult(report, screeningVal);
            var fellowEyeResult = ReadEyeScreeningResult(fellowReport, fellowScreeningVal);
            var visitResult = ReportStatistics.ComputeVisitScreening(thisEyeResult, fellowEyeResult, withinVisitWindow: true, betweenEyeDiffMin);

            var newRoot = new Dictionary<string, JsonValue>();
            foreach (var kvp in report.AsObject()) newRoot[kvp.Key] = kvp.Value;
            newRoot["visit_screening"] = JsonValue.OfObject(new Dictionary<string, JsonValue>
            {
                ["result"] = JsonValue.Of(visitResult.Result),
                ["reasons"] = JsonValue.OfArray(visitResult.Reasons.Select(JsonValue.Of).ToList()),
            });
            return JsonValue.OfObject(newRoot).Serialize();
        }

        private static ReportStatistics.EyeScreeningResult ReadEyeScreeningResult(JsonValue report, JsonValue screening)
        {
            var reasons = new List<string>();
            if (screening.TryGet("reasons", out var reasonsVal) && reasonsVal.Kind == JsonKind.Array)
            {
                foreach (var r in reasonsVal.AsArray()) reasons.Add(r.AsString());
            }
            decimal? overallRate = null;
            if (report.TryGet("overall_detection_rate", out var rateVal) && rateVal.Kind == JsonKind.Number)
            {
                overallRate = (decimal)rateVal.AsNumber();
            }
            return new ReportStatistics.EyeScreeningResult
            {
                Result = screening.AsObject()["result"].AsString(),
                Reasons = reasons,
                OverallRate = overallRate,
            };
        }

        private static bool TryGetSessionMeta(SqliteConnection connection, string sessionId, out string patientId, out string eye, out string platform, out long startedAt, out string configSnapshotJson)
        {
            patientId = eye = platform = configSnapshotJson = null;
            startedAt = 0;

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT patient_id, eye, platform, started_at, config_snapshot FROM Session WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", sessionId);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return false;

            patientId = reader.GetString(0);
            eye = reader.GetString(1);
            platform = reader.GetString(2);
            startedAt = reader.GetInt64(3); // allow-literal: SELECT column ordinal, not a tunable value
            configSnapshotJson = reader.GetString(4); // allow-literal: SELECT column ordinal, not a tunable value
            return true;
        }

        private static bool TryGetVisitThresholds(string configSnapshotJson, string platform, out decimal betweenEyeDiffMin, out long visitWindowMs)
        {
            betweenEyeDiffMin = 0m;
            visitWindowMs = 0;

            var snapshot = JsonValue.Parse(configSnapshotJson);
            if (!snapshot.TryGet("config", out var config)) return false;
            if (!config.TryGet("screening", out var screeningBlock)) return false;
            if (!screeningBlock.TryGet(platform, out var platformScreening)) return false;
            if (!platformScreening.TryGet("between_eye_diff_min", out var diffVal) || diffVal.Kind != JsonKind.Number) return false;
            if (!platformScreening.TryGet("visit_window_hours", out var hoursVal) || hoursVal.Kind != JsonKind.Number) return false;

            betweenEyeDiffMin = (decimal)diffVal.AsNumber();
            visitWindowMs = (long)(hoursVal.AsNumber() * 3600000.0); // allow-literal: hours-to-milliseconds unit conversion, not a tunable value
            return true;
        }

        /// <summary>Picks the fellow-eye assessment session closest in time to this one, then
        /// checks it is within the visit window -- SPEC 18.5 says a visit result exists when
        /// "the fellow eye's session exists within the window", not which one to prefer when
        /// several do, so the closest-in-time session is the least surprising choice.</summary>
        private static bool TryFindFellowSessionId(SqliteConnection connection, string patientId, string platform, string fellowEye, long startedAt, long visitWindowMs, out string fellowSessionId)
        {
            fellowSessionId = null;
            long bestDiff = long.MaxValue;

            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT session_id, started_at FROM Session WHERE patient_id = $pid AND platform = $platform AND eye = $eye AND mode = 'assessment';"; // allow-literal: fixed enum value from schema_enums.json's session_mode, not a tunable value
            cmd.Parameters.AddWithValue("$pid", patientId);
            cmd.Parameters.AddWithValue("$platform", platform);
            cmd.Parameters.AddWithValue("$eye", fellowEye);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                long otherStartedAt = reader.GetInt64(1);
                long diff = System.Math.Abs(otherStartedAt - startedAt);
                if (diff <= visitWindowMs && diff < bestDiff)
                {
                    bestDiff = diff;
                    fellowSessionId = reader.GetString(0);
                }
            }
            return fellowSessionId != null;
        }
    }
}
