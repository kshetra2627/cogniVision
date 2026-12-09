using Microsoft.Data.Sqlite;
using CogniVision.Generated;

namespace CogniVision.Data.Migrations
{
    /// <summary>SPEC.md section 22 Step 14 row / section 19.2: per-patient, per-eye,
    /// per-platform, per-region rehabilitation training difficulty level. "A region with no
    /// stored level starts at level 1" (section 19.2) -- rows are created lazily by
    /// TrainingRegionLevelRepository.UpsertLevel, never pre-populated here.
    ///
    /// eye uses GeneratedEnumChecks.SessionEyeCheck for the allowed-value list (left / right /
    /// not_recorded is the generated check, since "region" and "session_eye" are the only two
    /// existing schema_enums.json enums this table needs -- section 19 never introduces a new
    /// enum), with an extra explicit "AND eye != 'not_recorded'" clause: a training session
    /// always tests a real eye (SPEC 19.1: the clinician picks the mode, same per-eye System
    /// Check as assessment, section 18.1), so "not_recorded" must never appear here even though
    /// the generated check still allows it for Session.eye's own historical-backfill reason
    /// (Migration0002).</summary>
    public sealed class Migration0003TrainingRegionLevel : IMigration
    {
        public int Version => 3; // allow-literal: migration sequence number, not a SPEC-tunable value

        public void Apply(SqliteConnection connection)
        {
            Exec(connection, $@"
CREATE TABLE TrainingRegionLevel (
    patient_id TEXT NOT NULL REFERENCES Patient(patient_id) ON DELETE CASCADE,
    eye TEXT NOT NULL CHECK (eye {GeneratedEnumChecks.SessionEyeCheck} AND eye != 'not_recorded'),
    platform TEXT NOT NULL,
    region TEXT NOT NULL CHECK (region {GeneratedEnumChecks.RegionCheck}),
    level INTEGER NOT NULL CHECK (level IN (1,2,3)), -- allow-literal: SPEC 19.2 exact 1 to 3 level range
    consecutive_valid_detections INTEGER NOT NULL DEFAULT 0,
    updated_at INTEGER NOT NULL,
    PRIMARY KEY (patient_id, eye, platform, region)
);");

            Exec(connection, "CREATE INDEX idx_training_region_level_patient ON TrainingRegionLevel(patient_id, eye, platform);");
        }

        private static void Exec(SqliteConnection connection, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
}
