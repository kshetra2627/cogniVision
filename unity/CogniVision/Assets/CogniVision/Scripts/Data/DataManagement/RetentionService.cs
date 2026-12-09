using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Constants;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 "Retention": "Settings lists patients with no session
    /// in retention.review_after_days for review. Nothing is deleted automatically." Also
    /// implements the backup-reminder day count the Home screen shows (SPEC 17.7 "Backup
    /// reminder").</summary>
    public static class RetentionService
    {
        public sealed class PatientForReview
        {
            public string PatientId;
            public long? MostRecentSessionStartedAt; // null: patient has never had a session
        }

        /// <summary>A patient is listed if their most recent session (if any) started more
        /// than reviewAfterDays ago, or if they have no session at all.</summary>
        public static List<PatientForReview> ListPatientsForReview(SqliteConnection connection, int reviewAfterDays, long nowUtcMs)
        {
            long cutoff = nowUtcMs - (long)reviewAfterDays * UnitConstants.MillisecondsPerDay;
            var results = new List<PatientForReview>();

            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT p.patient_id, MAX(s.started_at) AS most_recent
FROM Patient p
LEFT JOIN Session s ON s.patient_id = p.patient_id
GROUP BY p.patient_id
HAVING most_recent IS NULL OR most_recent < $cutoff;";
            cmd.Parameters.AddWithValue("$cutoff", cutoff);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                results.Add(new PatientForReview
                {
                    PatientId = reader.GetString(0),
                    MostRecentSessionStartedAt = reader.IsDBNull(1) ? (long?)null : reader.GetInt64(1),
                });
            }
            return results;
        }

        /// <summary>Returns null if no successful backup has ever been recorded (the Home
        /// screen should then show an unambiguous "no backup yet" state, never a fabricated
        /// day count).</summary>
        public static int? DaysSinceLastBackup(SqliteConnection connection, long nowUtcMs)
        {
            long? lastBackupAt = AuditEventRepository.GetLatestSuccessTimestampForAction(connection, "backup_create");
            if (!lastBackupAt.HasValue) return null;
            long elapsedMs = nowUtcMs - lastBackupAt.Value;
            return (int)(elapsedMs / UnitConstants.MillisecondsPerDay);
        }

        public static bool IsBackupReminderDue(int? daysSinceLastBackup, int backupReminderDays)
        {
            return daysSinceLastBackup == null || daysSinceLastBackup.Value >= backupReminderDays;
        }
    }
}
