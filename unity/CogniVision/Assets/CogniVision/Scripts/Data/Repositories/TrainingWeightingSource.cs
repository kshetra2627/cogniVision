using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Core.Scheduling;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 19.2 "Weighting source: the most recent eligible assessment
    /// session for the same patient, same eye, same platform, with quality_flag != invalid."
    /// `TrainingWeighting.ComputeWeights` (CogniVision.Core.Scheduling) is pure and takes an
    /// already-resolved `RegionInput` list by design, so it stays unit-testable without a DB
    /// -- this class is the one place that actually runs that query and reads the eligible
    /// session's stored `report_json` into the shape `ComputeWeights` expects. Returns an
    /// empty list (never null) when no eligible session exists, matching
    /// `TrainingWeighting.ComputeWeights`'s own "empty/null regions -> EqualWeights()" rule
    /// (SPEC 19.2 "If none exists, all regions are weighted equally").</summary>
    public static class TrainingWeightingSource
    {
        public static List<TrainingWeighting.RegionInput> FindRegionInputs(SqliteConnection connection, string patientId, string eye, string platform)
        {
            string sessionId = FindMostRecentEligibleAssessmentSessionId(connection, patientId, eye, platform);
            if (sessionId == null) return new List<TrainingWeighting.RegionInput>();

            string reportJson = SessionReportRepository.GetReportJson(connection, sessionId);
            if (reportJson == null) return new List<TrainingWeighting.RegionInput>();

            var report = JsonValue.Parse(reportJson);
            var statusByRegion = new Dictionary<string, string>();
            if (report.TryGet("confirmation_results", out var confirmationResults) && confirmationResults.Kind == JsonKind.Object
                && confirmationResults.TryGet("regions", out var confirmedRegions))
            {
                foreach (var r in confirmedRegions.AsArray())
                {
                    statusByRegion[r.AsObject()["region"].AsString()] = r.AsObject()["status"].AsString();
                }
            }

            var result = new List<TrainingWeighting.RegionInput>();
            if (!report.TryGet("regions", out var regions) || regions.Kind != JsonKind.Array) return result;

            foreach (var entry in regions.AsArray())
            {
                var obj = entry.AsObject();
                string region = obj["region"].AsString();
                var rateVal = obj["detection_rate"];
                double? rate = rateVal.Kind == JsonKind.Number ? rateVal.AsNumber() : (double?)null;
                statusByRegion.TryGetValue(region, out var status);

                result.Add(new TrainingWeighting.RegionInput
                {
                    Region = region,
                    DetectionRate = rate,
                    ConfirmationStatus = status,
                });
            }
            return result;
        }

        private static string FindMostRecentEligibleAssessmentSessionId(SqliteConnection connection, string patientId, string eye, string platform)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT session_id FROM Session
WHERE patient_id = $pid AND eye = $eye AND platform = $platform
  AND mode = 'assessment' AND quality_flag IS NOT NULL AND quality_flag != 'invalid'
ORDER BY started_at DESC
LIMIT 1;"; // allow-literal: fixed enum values from schema_enums.json's session_mode/session_quality_flag, not tunable values
            cmd.Parameters.AddWithValue("$pid", patientId);
            cmd.Parameters.AddWithValue("$eye", eye);
            cmd.Parameters.AddWithValue("$platform", platform);
            return cmd.ExecuteScalar() as string;
        }
    }
}
