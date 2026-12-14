using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 13.4 Home screen row: "code, session count, last session
    /// date". Never a name, age or DOB -- there is none to show.</summary>
    public sealed class PatientSummaryRow
    {
        public string PatientId;
        public long CreatedAt;
        public bool ConsentRecorded;
        public int SessionCount;
        public long? LastSessionStartedAt;
    }


    /// <summary>SPEC.md section 17.1 (patient profile rules) and section 4 (Patient table).
    /// Sessions cannot start for a patient until RecordConsent has been called (enforced by
    /// callers checking patient_consent_recorded; see SPEC 4 Patient notes). **[v2.12]** Field
    /// renamed from guardian_consent_recorded: patients are adults (SPEC 17.1 item 8), not
    /// children, so there is no guardian; the clinician ticks "patient is an adult" in the UI
    /// (Step 12) with no age/DOB stored anywhere. **[v2.13]** Research consent (17.1 item 9)
    /// and the gated follow_up_outcome field (17.1 item 10, section 4) added.</summary>
    public static class PatientRepository
    {
        /// <summary>Generates a fresh patient_id and inserts a new Patient row with no
        /// consent recorded yet. Regenerates on a (astronomically unlikely) collision.</summary>
        public static string Create(SqliteConnection connection, string createdByUsername, long nowUtcMs)
        {
            string patientId = GenerateUniqueCode(connection);

            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO Patient (patient_id, created_at, has_seen_tutorial, patient_consent_recorded, created_by)
VALUES ($patient_id, $created_at, 0, 0, $created_by);";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.Parameters.AddWithValue("$created_at", nowUtcMs);
            cmd.Parameters.AddWithValue("$created_by", createdByUsername);
            cmd.ExecuteNonQuery();

            return patientId;
        }

        /// <summary>SPEC 4 Patient.consent_recorded_by: no name, contact or signature is
        /// stored -- only which clinician recorded it, when, and which consent version text
        /// was shown. The "patient is an adult" checkbox (SPEC 17.1 item 8) is a UI-side gate
        /// (Step 12) before this is called; it is not a separate stored column because no
        /// age or date of birth may be stored at all.</summary>
        public static void RecordConsent(SqliteConnection connection, string patientId, string consentVersion, string recordedByUsername, long nowUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Patient
SET patient_consent_recorded = 1, consent_recorded_at = $now, consent_version = $version, consent_recorded_by = $by
WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$now", nowUtcMs);
            cmd.Parameters.AddWithValue("$version", consentVersion);
            cmd.Parameters.AddWithValue("$by", recordedByUsername);
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.ExecuteNonQuery();
        }

        public static bool HasRecordedConsent(SqliteConnection connection, string patientId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT patient_consent_recorded FROM Patient WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            var result = cmd.ExecuteScalar();
            return result != null && Convert.ToInt64(result) == 1;
        }

        /// <summary>SPEC §13.2 "Instructions" screen: "Shown when has_seen_tutorial = 0."</summary>
        public static bool HasSeenTutorial(SqliteConnection connection, string patientId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT has_seen_tutorial FROM Patient WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            var result = cmd.ExecuteScalar();
            return result != null && Convert.ToInt64(result) == 1;
        }

        public static void MarkTutorialSeen(SqliteConnection connection, string patientId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Patient SET has_seen_tutorial = 1 WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 17.1 item 9: a separate, optional checkbox, never required to run a
        /// session. Caller is responsible for the audit_event_action "research_consent_record"
        /// row (this data-layer method has no audit side effects, same pattern as
        /// RecordConsent above -- audit logging is wired at the UI call site, Step 12).</summary>
        public static void RecordResearchConsent(SqliteConnection connection, string patientId, long nowUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Patient SET research_consent_recorded = 1, research_consent_recorded_at = $now
WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$now", nowUtcMs);
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 4/17.1 item 10: clinician-only, overwrite-not-append, gated on
        /// research_consent_recorded = 1 by the Patient table's own CHECK constraint
        /// (Migration0002) -- this method does not duplicate that check in code, so a bug
        /// here cannot silently bypass the data-layer guarantee. Caller is responsible for
        /// the confirmation dialog and the "outcome_record" audit row (Step 12/15 UI).
        /// Never read back into any screening result (SPEC 18.5, 21) -- enforced by
        /// analyze.py/ReportStatistics.cs never querying this column, not by anything here.</summary>
        public static void RecordFollowUpOutcome(SqliteConnection connection, string patientId, string followUpOutcome, string recordedByUsername, long nowUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Patient SET follow_up_outcome = $outcome, outcome_recorded_at = $now, outcome_recorded_by = $by
WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$outcome", followUpOutcome);
            cmd.Parameters.AddWithValue("$now", nowUtcMs);
            cmd.Parameters.AddWithValue("$by", recordedByUsername);
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 13.4 Home screen: "Searchable/filterable patient code list (code,
        /// session count, last session date)." Searching/filtering itself is the caller's
        /// (UI's) job over this already-small list -- there is no separate patient name to
        /// search by, only the code.</summary>
        public static List<PatientSummaryRow> ListSummaries(SqliteConnection connection)
        {
            var result = new List<PatientSummaryRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT p.patient_id, p.created_at, p.patient_consent_recorded,
       COUNT(s.session_id) AS session_count, MAX(s.started_at) AS last_started_at
FROM Patient p
LEFT JOIN Session s ON s.patient_id = p.patient_id
GROUP BY p.patient_id
ORDER BY p.created_at DESC;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new PatientSummaryRow
                {
                    PatientId = reader.GetString(0),
                    CreatedAt = reader.GetInt64(1),
                    ConsentRecorded = reader.GetInt64(2) == 1,
                    SessionCount = reader.GetInt32(3), // allow-literal: SELECT column ordinal, not a tunable value
                    LastSessionStartedAt = reader.IsDBNull(4) ? (long?)null : reader.GetInt64(4), // allow-literal: SELECT column ordinal, not a tunable value
                });
            }
            return result;
        }

        public static bool Exists(SqliteConnection connection, string patientId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM Patient WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            return cmd.ExecuteScalar() != null;
        }

        private static string GenerateUniqueCode(SqliteConnection connection)
        {
            string code;
            do
            {
                code = GenerateCode();
            } while (Exists(connection, code));
            return code;
        }

        private static string GenerateCode()
        {
            var chars = new char[PatientIdConstants.CodeChars];
            using (var rng = RandomNumberGenerator.Create())
            {
                var buffer = new byte[PatientIdConstants.CodeChars];
                rng.GetBytes(buffer);
                for (int i = 0; i < buffer.Length; i++)
                {
                    chars[i] = PatientIdConstants.Alphabet[buffer[i] % PatientIdConstants.Alphabet.Length];
                }
            }
            return PatientIdConstants.Prefix + new string(chars);
        }
    }
}
