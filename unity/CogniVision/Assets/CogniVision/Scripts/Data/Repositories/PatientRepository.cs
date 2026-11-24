using System;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    /// <summary>SPEC.md section 17.1 (patient profile rules) and section 4 (Patient table).
    /// Sessions cannot start for a patient until RecordConsent has been called (enforced by
    /// callers checking guardian_consent_recorded; see SPEC 4 Patient notes).</summary>
    public static class PatientRepository
    {
        /// <summary>Generates a fresh patient_id and inserts a new Patient row with no
        /// consent recorded yet. Regenerates on a (astronomically unlikely) collision.</summary>
        public static string Create(SqliteConnection connection, string createdByUsername, long nowUtcMs)
        {
            string patientId = GenerateUniqueCode(connection);

            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO Patient (patient_id, created_at, has_seen_tutorial, guardian_consent_recorded, created_by)
VALUES ($patient_id, $created_at, 0, 0, $created_by);";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.Parameters.AddWithValue("$created_at", nowUtcMs);
            cmd.Parameters.AddWithValue("$created_by", createdByUsername);
            cmd.ExecuteNonQuery();

            return patientId;
        }

        /// <summary>SPEC 4 Patient.consent_recorded_by: no guardian name, contact or
        /// signature is stored -- only which clinician recorded it, when, and which consent
        /// version text was shown.</summary>
        public static void RecordConsent(SqliteConnection connection, string patientId, string consentVersion, string recordedByUsername, long nowUtcMs)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Patient
SET guardian_consent_recorded = 1, consent_recorded_at = $now, consent_version = $version, consent_recorded_by = $by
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
            cmd.CommandText = "SELECT guardian_consent_recorded FROM Patient WHERE patient_id = $patient_id;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            var result = cmd.ExecuteScalar();
            return result != null && Convert.ToInt64(result) == 1;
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
