using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 4 GameplaySession. Full mission-progression logic (choosing
    /// a galaxy/rocket skin, unlocks, PlayerProgress) is Step 16 scope, not built here --
    /// but GameplayEvent (SPEC 4, Step 11's own "GameplayEvent logging" requirement) has a
    /// mandatory, non-null `gameplay_session_id` foreign key, so one real row has to exist
    /// per assessment session before any scenery pass can be logged at all. This is the
    /// minimal real row Step 11 needs: one per `Session`, with the only real choices that
    /// exist today (the single galaxy "lunar_frontier", the single rocket skin "scout", a
    /// clinician-initiated session since there is no patient-facing galaxy/skin picker yet)
    /// -- not mission/unlock logic itself, which stays Step 16's job.</summary>
    public static class GameplaySessionRepository
    {
        public static string Create(
            SqliteConnection connection, string gameplaySessionId, string patientId, string assessmentSessionId,
            string galaxyId, string missionId, string rocketSkinId, string catalogVersion, string assetLibraryVersion,
            string procgenAlgorithmVersion, long sceneSeed, long startedAtUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO GameplaySession (gameplay_session_id, patient_id, assessment_session_id, galaxy_id,
                              mission_id, rocket_skin_id, chosen_by, catalog_version,
                              asset_library_version, procgen_algorithm_version, scene_seed,
                              mission_status, started_at, completed_at, unlocked_content)
VALUES ($gameplay_session_id, $patient_id, $assessment_session_id, $galaxy_id,
        $mission_id, $rocket_skin_id, $chosen_by, $catalog_version,
        $asset_library_version, $procgen_algorithm_version, $scene_seed,
        $mission_status, $started_at, NULL, $unlocked_content);";
            var p = cmd.Parameters;
            p.AddWithValue("$gameplay_session_id", gameplaySessionId);
            p.AddWithValue("$patient_id", patientId);
            p.AddWithValue("$assessment_session_id", assessmentSessionId);
            p.AddWithValue("$galaxy_id", galaxyId);
            p.AddWithValue("$mission_id", missionId);
            p.AddWithValue("$rocket_skin_id", rocketSkinId);
            p.AddWithValue("$chosen_by", "clinician"); // allow-literal: SPEC schema_enums.json fixed value -- no patient-facing galaxy/skin picker exists yet, the clinician starts every session today
            p.AddWithValue("$catalog_version", catalogVersion);
            p.AddWithValue("$asset_library_version", assetLibraryVersion);
            p.AddWithValue("$procgen_algorithm_version", procgenAlgorithmVersion);
            p.AddWithValue("$scene_seed", sceneSeed);
            p.AddWithValue("$mission_status", "started"); // allow-literal: SPEC schema_enums.json fixed value
            p.AddWithValue("$started_at", startedAtUtcMs);
            p.AddWithValue("$unlocked_content", "[]"); // allow-literal: no unlock logic exists yet (Step 16); an empty list is the honest current state, not a placeholder claiming unlocks happened
            cmd.ExecuteNonQuery();
            return gameplaySessionId;
        }

        /// <summary>SPEC 13.4 Session Quality screen's "Galaxy" row. Null if (unexpectedly)
        /// no GameplaySession row exists for this assessment session yet -- callers show the
        /// id as-is in that case rather than failing the whole screen.</summary>
        public static string GetGalaxyId(SqliteConnection connection, string assessmentSessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT galaxy_id FROM GameplaySession WHERE assessment_session_id = $assessment_session_id;";
            cmd.Parameters.AddWithValue("$assessment_session_id", assessmentSessionId);
            var result = cmd.ExecuteScalar();
            return result as string;
        }

        public static void Complete(SqliteConnection connection, string gameplaySessionId, long completedAtUtcMs, bool earlyExit)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE GameplaySession SET completed_at = $completed_at, mission_status = $mission_status
WHERE gameplay_session_id = $gameplay_session_id;";
            var p = cmd.Parameters;
            p.AddWithValue("$completed_at", completedAtUtcMs);
            p.AddWithValue("$mission_status", earlyExit ? "incomplete" : "complete"); // allow-literal: SPEC schema_enums.json fixed values
            p.AddWithValue("$gameplay_session_id", gameplaySessionId);
            cmd.ExecuteNonQuery();
        }
    }
}
