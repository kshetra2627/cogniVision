using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>One region's current rehabilitation-training difficulty level (SPEC.md
    /// section 19.2, Migration0003). "A region with no stored level starts at level 1" --
    /// GetLevel returns that default in memory; no row is written until UpsertLevel is
    /// actually called (never pre-populated).</summary>
    public readonly struct TrainingRegionLevelState
    {
        public readonly int Level;
        public readonly int ConsecutiveValidDetections;

        public TrainingRegionLevelState(int level, int consecutiveValidDetections)
        {
            Level = level;
            ConsecutiveValidDetections = consecutiveValidDetections;
        }
    }

    public static class TrainingRegionLevelRepository
    {
        private const int DefaultLevel = 1; // allow-literal: SPEC 19.2 "a region with no stored level starts at level 1"
        private const int DefaultConsecutive = 0; // allow-literal: no prior trial, so no run yet

        public static TrainingRegionLevelState GetLevel(
            SqliteConnection connection, string patientId, string eye, string platform, string region)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT level, consecutive_valid_detections FROM TrainingRegionLevel
WHERE patient_id = $patient_id AND eye = $eye AND platform = $platform AND region = $region;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.Parameters.AddWithValue("$eye", eye);
            cmd.Parameters.AddWithValue("$platform", platform);
            cmd.Parameters.AddWithValue("$region", region);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return new TrainingRegionLevelState(DefaultLevel, DefaultConsecutive);

            return new TrainingRegionLevelState(
                System.Convert.ToInt32(reader.GetValue(0)),
                System.Convert.ToInt32(reader.GetValue(1)));
        }

        public static void UpsertLevel(
            SqliteConnection connection, string patientId, string eye, string platform, string region,
            int newLevel, int newConsecutiveValidDetections, long nowUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO TrainingRegionLevel (patient_id, eye, platform, region, level, consecutive_valid_detections, updated_at)
VALUES ($patient_id, $eye, $platform, $region, $level, $consecutive, $updated_at)
ON CONFLICT(patient_id, eye, platform, region) DO UPDATE SET
    level = excluded.level,
    consecutive_valid_detections = excluded.consecutive_valid_detections,
    updated_at = excluded.updated_at;";
            var p = cmd.Parameters;
            p.AddWithValue("$patient_id", patientId);
            p.AddWithValue("$eye", eye);
            p.AddWithValue("$platform", platform);
            p.AddWithValue("$region", region);
            p.AddWithValue("$level", newLevel);
            p.AddWithValue("$consecutive", newConsecutiveValidDetections);
            p.AddWithValue("$updated_at", nowUtcMs);
            cmd.ExecuteNonQuery();
        }
    }
}
