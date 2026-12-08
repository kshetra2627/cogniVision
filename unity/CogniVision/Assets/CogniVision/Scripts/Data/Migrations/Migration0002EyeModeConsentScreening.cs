using Microsoft.Data.Sqlite;
using CogniVision.Generated;

namespace CogniVision.Data.Migrations
{
    /// <summary>SPEC.md section 22 Step 10 row: per-eye sessions, Session.mode widened to
    /// include "training" (column only -- the training code path is Step 14), Trial.phase,
    /// renaming Patient.guardian_consent_recorded to patient_consent_recorded, and the
    /// research-consent / follow_up_outcome fields (section 4, section 17.1 items 9-10).
    ///
    /// Patient needs a full table rebuild (SQLite's ALTER TABLE ADD COLUMN cannot add a CHECK
    /// that references another column, and section 4 requires the cross-column CHECK
    /// "(follow_up_outcome IS NULL) OR (research_consent_recorded = 1)" -- line 691). Session
    /// and Trial only need single-column additions, which SQLite's ADD COLUMN supports
    /// (including a CHECK, as long as it does not reference another column).</summary>
    public sealed class Migration0002EyeModeConsentScreening : IMigration
    {
        public int Version => 2;

        public void Apply(SqliteConnection connection)
        {
            Exec(connection, "PRAGMA foreign_keys = OFF;");

            Exec(connection, $@"
CREATE TABLE Patient_new (
    patient_id TEXT PRIMARY KEY,
    created_at INTEGER NOT NULL,
    has_seen_tutorial INTEGER NOT NULL DEFAULT 0 CHECK (has_seen_tutorial IN (0,1)),
    patient_consent_recorded INTEGER NOT NULL DEFAULT 0 CHECK (patient_consent_recorded IN (0,1)),
    consent_recorded_at INTEGER,
    consent_version TEXT,
    consent_recorded_by TEXT,
    research_consent_recorded INTEGER NOT NULL DEFAULT 0 CHECK (research_consent_recorded IN (0,1)),
    research_consent_recorded_at INTEGER,
    follow_up_outcome TEXT CHECK (follow_up_outcome {GeneratedEnumChecks.FollowUpOutcomeCheck} OR follow_up_outcome IS NULL),
    outcome_recorded_at INTEGER,
    outcome_recorded_by TEXT,
    created_by TEXT NOT NULL,
    CHECK (follow_up_outcome IS NULL OR research_consent_recorded = 1)
);");

            // Backfill: every pre-existing Patient row carried no research consent and no
            // follow-up outcome, because those fields did not exist before this migration.
            Exec(connection, @"
INSERT INTO Patient_new (patient_id, created_at, has_seen_tutorial, patient_consent_recorded,
    consent_recorded_at, consent_version, consent_recorded_by, research_consent_recorded,
    research_consent_recorded_at, follow_up_outcome, outcome_recorded_at, outcome_recorded_by,
    created_by)
SELECT patient_id, created_at, has_seen_tutorial, guardian_consent_recorded,
    consent_recorded_at, consent_version, consent_recorded_by, 0, NULL, NULL, NULL, NULL,
    created_by
FROM Patient;");

            Exec(connection, "DROP TABLE Patient;");
            Exec(connection, "ALTER TABLE Patient_new RENAME TO Patient;");

            // Session.eye: required going forward (SPEC 18.1), but no pre-existing Session row
            // was ever tagged with an eye (the concept did not exist) -- there is no correct
            // guess, so it must never be guessed as left or right. "not_recorded" is a
            // sentinel, never written by new code (SessionRepository.Create only ever takes
            // "left"/"right" from the clinician's choice); analyze.py/ReportStatistics.cs
            // exclude eye = "not_recorded" sessions from the §18.5 screening result and the
            // between-eye comparison, and show "Eye not recorded" wherever a report names
            // the eye (Step 10 part 3).
            Exec(connection, $@"
ALTER TABLE Session ADD COLUMN eye TEXT NOT NULL DEFAULT 'not_recorded'
    CHECK (eye {GeneratedEnumChecks.SessionEyeCheck});");

            // Trial.phase: every pre-existing Trial row was, in fact, a main-phase trial --
            // the confirmation/control phases did not exist before this migration, so "main"
            // is the historically correct backfill, not a placeholder.
            Exec(connection, $@"
ALTER TABLE Trial ADD COLUMN phase TEXT NOT NULL DEFAULT 'main'
    CHECK (phase {GeneratedEnumChecks.TrialPhaseCheck});");

            // GameplaySessionChosenBy enum value rename: child -> patient (schema_enums.json).
            Exec(connection, "UPDATE GameplaySession SET chosen_by = 'patient' WHERE chosen_by = 'child';");

            Exec(connection, "PRAGMA foreign_keys = ON;");
            using (var check = connection.CreateCommand())
            {
                check.CommandText = "PRAGMA foreign_key_check;";
                using var reader = check.ExecuteReader();
                if (reader.Read())
                {
                    throw new System.InvalidOperationException(
                        "Migration0002: foreign_key_check found a violation after the Patient table rebuild.");
                }
            }
        }

        private static void Exec(SqliteConnection connection, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }
}
