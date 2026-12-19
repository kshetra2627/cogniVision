using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace CogniVision.Data.Repositories
{
    public sealed class RunningSessionRow
    {
        public string SessionId;
        public string PatientId;
        public int PlannedTrialCount;
        public long StartedAt;
    }

    /// <summary>SPEC 13.4 Patient detail screen: "session list (date, eye, platform, mode,
    /// galaxy, mission status, quality, report status)." Galaxy/mission status come from
    /// GameplaySession (Step 16, not built yet) -- omitted here, not invented.</summary>
    public sealed class PatientSessionRow
    {
        public string SessionId;
        public string Mode;
        public string Eye;
        public string Platform;
        public long StartedAt;
        public string Status;
        public string QualityFlag;
        public string ReportStatus;
    }

    /// <summary>SPEC 13.4 Session Quality / Session Comparison screens: the session-level
    /// fields both need (quality's `earlyExit`, comparison's eligibility check), fetched
    /// together to avoid four separate round trips.</summary>
    public sealed class SessionQualityContextRow
    {
        public string PatientId;
        public string Mode;
        public string Eye;
        public string Platform;
        public string QualityFlag;
        public bool EarlyExit;
        public string ConfigSnapshot;
    }

    /// <summary>Thrown by SessionRepository.Create when SPEC.md section 4's Patient note
    /// ("sessions cannot start when [patient_consent_recorded is] 0") is violated. The
    /// clinician UI (a later step) must also gate the Start button on this so the patient
    /// never even sees the attempt; this is the data-layer half of the same rule, checked
    /// again here as defense in depth.</summary>
    public sealed class ConsentNotRecordedException : Exception
    {
        // SPEC 17.6: no patient code in the message -- a generic catch-and-log path must
        // never pick one up implicitly.
        public ConsentNotRecordedException()
            : base("This patient has no consent recorded; a session cannot start.") { }
    }

    /// <summary>Thrown by SessionRepository.Create when the eye-patch confirmation (SPEC.md
    /// section 12/18.1: "the clinician confirms, with a required checkbox, that the other
    /// eye is covered with an eye patch. Start is blocked until this is ticked") was not
    /// given. There is no stored "eye patch confirmed" column -- like the "patient is an
    /// adult" checkbox, it is a live, point-in-time clinician gesture, never persisted -- so
    /// this gate works by requiring every caller to explicitly pass the confirmation through,
    /// the same structural pattern as the stored-consent check above, not by reading any
    /// column. The clinician UI (Step 12) must also block the Start button on this so the
    /// patient never even sees the attempt.</summary>
    public sealed class EyePatchNotConfirmedException : Exception
    {
        public EyePatchNotConfirmedException()
            : base("The other eye's patch has not been confirmed; a session cannot start.") { }
    }

    /// <summary>SPEC.md section 4 (Session table) and 16.4 (crash recovery needs to find
    /// sessions still `running` on the next unlock).</summary>
    public static class SessionRepository
    {
        /// <summary>SPEC 18.1: every assessment and training session tests exactly one eye,
        /// chosen by the clinician before System Check. eye must be "left" or "right" here --
        /// "not_recorded" is a schema-level sentinel for sessions logged before Session.eye
        /// existed (Migration0002) and is never written by this method, so a real eye is
        /// never silently guessed for a new session.</summary>
        public static void Create(
            SqliteConnection connection,
            string sessionId,
            string patientId,
            string mode,
            string eye,
            string platform,
            bool eyePatchConfirmed,
            long startedAtUtcMs,
            string configSnapshotJson,
            string displayProfileId,
            string startedByUsername,
            int plannedTrialCount)
        {
            if (eye != "left" && eye != "right")
            {
                throw new ArgumentException(
                    $"eye must be \"left\" or \"right\" for a new session, got \"{eye}\".", nameof(eye));
            }

            if (!PatientRepository.HasRecordedConsent(connection, patientId))
            {
                throw new ConsentNotRecordedException();
            }

            if (!eyePatchConfirmed)
            {
                throw new EyePatchNotConfirmedException();
            }

            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
INSERT INTO Session (session_id, patient_id, mode, eye, platform, started_at, config_snapshot,
                      early_exit, status, report_status, display_profile_id, started_by, planned_trial_count)
VALUES ($session_id, $patient_id, $mode, $eye, $platform, $started_at, $config_snapshot,
        0, 'running', 'pending', $display_profile_id, $started_by, $planned_trial_count);";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            cmd.Parameters.AddWithValue("$mode", mode);
            cmd.Parameters.AddWithValue("$eye", eye);
            cmd.Parameters.AddWithValue("$platform", platform);
            cmd.Parameters.AddWithValue("$started_at", startedAtUtcMs);
            cmd.Parameters.AddWithValue("$config_snapshot", configSnapshotJson);
            cmd.Parameters.AddWithValue("$display_profile_id", displayProfileId);
            cmd.Parameters.AddWithValue("$started_by", startedByUsername);
            cmd.Parameters.AddWithValue("$planned_trial_count", plannedTrialCount);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 18.1/18.3: used by the confirmation retest, training weighting and
        /// Session Comparison to skip sessions of a different eye.</summary>
        public static string GetEye(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT eye FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return (string)cmd.ExecuteScalar();
        }

        public static SessionQualityContextRow GetContextForQuality(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT patient_id, mode, eye, platform, quality_flag, early_exit, config_snapshot FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read()) return null;
            return new SessionQualityContextRow
            {
                PatientId = reader.GetString(0),
                Mode = reader.GetString(1),
                Eye = reader.IsDBNull(2) ? null : reader.GetString(2), // allow-literal: SELECT column ordinal, not a tunable value
                Platform = reader.GetString(3), // allow-literal: SELECT column ordinal, not a tunable value
                QualityFlag = reader.IsDBNull(4) ? null : reader.GetString(4), // allow-literal: SELECT column ordinal, not a tunable value
                EarlyExit = reader.GetInt64(5) == 1, // allow-literal: SELECT column ordinal, not a tunable value
                ConfigSnapshot = reader.GetString(6), // allow-literal: SELECT column ordinal, not a tunable value
            };
        }

        /// <summary>SPEC 18.2 step 6: finalizes planned_trial_count after the confirmation
        /// phase's extra trials (if any) were added, once, right after the main phase.</summary>
        public static void FinalizePlannedTrialCount(SqliteConnection connection, string sessionId, int plannedTrialCount)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Session SET planned_trial_count = $count WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$count", plannedTrialCount);
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.ExecuteNonQuery();
        }

        public static void Complete(SqliteConnection connection, string sessionId, long endedAtUtcMs, string qualityFlag, bool earlyExit)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Session SET ended_at = $ended_at, quality_flag = $quality_flag, early_exit = $early_exit,
                    status = $status, report_status = 'pending'
WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$ended_at", endedAtUtcMs);
            cmd.Parameters.AddWithValue("$quality_flag", qualityFlag);
            cmd.Parameters.AddWithValue("$early_exit", earlyExit ? 1 : 0);
            cmd.Parameters.AddWithValue("$status", earlyExit ? "incomplete" : "complete");
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 16.4 "Mark incomplete": status, early_exit, ended_at = last
        /// committed row's time; quality is assigned invalid by the analysis step, not here.</summary>
        public static void MarkIncompleteAfterCrash(SqliteConnection connection, string sessionId, long endedAtUtcMsOfLastCommittedRow)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
UPDATE Session SET status = 'incomplete', early_exit = 1, ended_at = $ended_at, report_status = 'pending'
WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$ended_at", endedAtUtcMsOfLastCommittedRow);
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.ExecuteNonQuery();
        }

        /// <summary>SPEC 16.4 "Discard": data kept, status = discarded. Only admin delete
        /// (SPEC 17.7) actually removes it.</summary>
        public static void Discard(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Session SET status = 'discarded' WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.ExecuteNonQuery();
        }

        public static List<RunningSessionRow> FindRunningSessions(SqliteConnection connection)
        {
            var rows = new List<RunningSessionRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT session_id, patient_id, planned_trial_count, started_at FROM Session WHERE status = 'running';";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(new RunningSessionRow
                {
                    SessionId = reader.GetString(0),
                    PatientId = reader.GetString(1),
                    PlannedTrialCount = reader.GetInt32(2),
                    StartedAt = reader.GetInt64(3), // allow-literal: SELECT column ordinal, not a tunable value
                });
            }
            return rows;
        }

        public static long GetStartedAt(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT started_at FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return System.Convert.ToInt64(cmd.ExecuteScalar());
        }

        /// <summary>SPEC 16.3: report_status is pending/ok/failed, and never changes
        /// session status, quality or mission completion (section 2.4).</summary>
        public static void SetReportStatus(SqliteConnection connection, string sessionId, string reportStatus)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "UPDATE Session SET report_status = $report_status WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$report_status", reportStatus);
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.ExecuteNonQuery();
        }

        public static string GetReportStatus(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT report_status FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return cmd.ExecuteScalar() as string;
        }

        public static string GetConfigSnapshot(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT config_snapshot FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return cmd.ExecuteScalar() as string;
        }

        public static string GetStatus(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT status FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            var result = cmd.ExecuteScalar();
            return result as string;
        }

        public static List<PatientSessionRow> ListForPatient(SqliteConnection connection, string patientId)
        {
            var result = new List<PatientSessionRow>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
SELECT session_id, mode, eye, platform, started_at, status, quality_flag, report_status
FROM Session WHERE patient_id = $patient_id ORDER BY started_at DESC;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                result.Add(new PatientSessionRow
                {
                    SessionId = reader.GetString(0),
                    Mode = reader.GetString(1),
                    Eye = reader.GetString(2),
                    Platform = reader.GetString(3), // allow-literal: SELECT column ordinal, not a tunable value
                    StartedAt = reader.GetInt64(4), // allow-literal: SELECT column ordinal, not a tunable value
                    Status = reader.GetString(5), // allow-literal: SELECT column ordinal, not a tunable value
                    QualityFlag = reader.IsDBNull(6) ? null : reader.GetString(6), // allow-literal: SELECT column ordinal, not a tunable value
                    ReportStatus = reader.GetString(7), // allow-literal: SELECT column ordinal, not a tunable value
                });
            }
            return result;
        }
    }
}
