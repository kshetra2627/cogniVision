using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Data.Writer;
using CogniVision.Data.Recovery;
using CogniVision.Data.ConfigIntegrity;
using CogniVision.Security;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md Step 6 (section 22): schema/migrations/generated CHECK constraints,
    /// repositories, idempotent writer queue, crash recovery, emergency files, audit log,
    /// config integrity. Exit criteria: "Constraint, idempotency, crash-recovery and
    /// config-tamper tests" -- this file is that suite.</summary>
    public class PersistenceTests
    {
        private const string TestKeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_clinician";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "step6_persistence"));

        private SqliteConnection _conn;
        private string _dbPath;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"test_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private string NewPatientWithConsent(long nowMs = 1000)
        {
            string patientId = PatientRepository.Create(_conn, Actor, nowMs);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, nowMs);
            return patientId;
        }

        // ---- Migration / schema ----

        [Test]
        public void Migration_SetsSchemaVersion()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT version FROM SchemaVersion;";
            // Step 14 added Migration0003 (TrainingRegionLevel), so the schema version
            // produced by running every migration is now 3, not 2.
            Assert.That(Convert.ToInt32(cmd.ExecuteScalar()), Is.EqualTo(3));
        }

        [Test]
        public void Migration_IsIdempotent_RunningTwiceDoesNotFail()
        {
            Assert.DoesNotThrow(() => MigrationRunner.RunAll(_conn, AllMigrations.List));
        }

        // ---- Step 10: Migration0002 (eye, phase, consent rename, research consent/outcome) ----

        [Test]
        public void Migration0002_RenamesConsentColumn_PatientConsentRecordedExistsAndWorks()
        {
            string patientId = NewPatientWithConsent();
            Assert.That(PatientRepository.HasRecordedConsent(_conn, patientId), Is.True);

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT patient_consent_recorded FROM Patient WHERE patient_id = $id;";
            cmd.Parameters.AddWithValue("$id", patientId);
            Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(1));
        }

        [Test]
        public void Migration0002_OldGuardianConsentColumnName_NoLongerExists()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "PRAGMA table_info(Patient);";
            using var reader = cmd.ExecuteReader();
            var names = new System.Collections.Generic.List<string>();
            while (reader.Read()) names.Add(reader.GetString(1));
            Assert.That(names, Does.Not.Contain("guardian_consent_recorded"));
            Assert.That(names, Does.Contain("patient_consent_recorded"));
        }

        [Test]
        public void Migration0002_FollowUpOutcome_RefusedAtDataLayerWithoutResearchConsent()
        {
            string patientId = NewPatientWithConsent();
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = @"UPDATE Patient SET follow_up_outcome = 'glaucoma_confirmed',
                outcome_recorded_at = $now, outcome_recorded_by = $by WHERE patient_id = $id;";
            cmd.Parameters.AddWithValue("$now", 1000L);
            cmd.Parameters.AddWithValue("$by", Actor);
            cmd.Parameters.AddWithValue("$id", patientId);
            Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => cmd.ExecuteNonQuery());
        }

        [Test]
        public void Migration0002_FollowUpOutcome_SucceedsOnceResearchConsentRecorded()
        {
            string patientId = NewPatientWithConsent();
            PatientRepository.RecordResearchConsent(_conn, patientId, 2000);
            Assert.DoesNotThrow(() => PatientRepository.RecordFollowUpOutcome(
                _conn, patientId, "glaucoma_suspect", Actor, 3000));

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT follow_up_outcome FROM Patient WHERE patient_id = $id;";
            cmd.Parameters.AddWithValue("$id", patientId);
            Assert.That(cmd.ExecuteScalar(), Is.EqualTo("glaucoma_suspect"));
        }

        [Test]
        public void Migration0002_PreExistingSessionRow_EyeBackfillsAsNotRecorded_NeverGuessed()
        {
            // Simulate a Session row logged before Session.eye existed: insert directly,
            // bypassing SessionRepository.Create (which requires a real eye for new rows).
            string patientId = NewPatientWithConsent();
            string sessionId = Guid.NewGuid().ToString();
            using (var insert = _conn.CreateCommand())
            {
                insert.CommandText = @"
INSERT INTO Session (session_id, patient_id, mode, platform, started_at, config_snapshot,
                      early_exit, status, report_status, display_profile_id, started_by, planned_trial_count)
VALUES ($id, $patient_id, 'assessment', 'laptop_display', 1000, '{}', 0, 'complete', 'ok', 'laptop_display_default', $actor, 1);";
                insert.Parameters.AddWithValue("$id", sessionId);
                insert.Parameters.AddWithValue("$patient_id", patientId);
                insert.Parameters.AddWithValue("$actor", Actor);
                insert.ExecuteNonQuery();
            }

            Assert.That(SessionRepository.GetEye(_conn, sessionId), Is.EqualTo("not_recorded"));
        }

        [Test]
        public void SessionCreate_RejectsNotRecordedEye_NeverGuessesOrAcceptsSentinelForNewSessions()
        {
            string patientId = NewPatientWithConsent();
            Assert.Throws<ArgumentException>(() =>
                SessionRepository.Create(_conn, Guid.NewGuid().ToString(), patientId, "assessment",
                    "not_recorded", "laptop_display", true, 1000, "{}", "laptop_display_default", Actor, 50));
        }

        // ---- Patient workflow + consent ----

        [Test]
        public void PatientId_HasExpectedFormat()
        {
            string id = PatientRepository.Create(_conn, Actor, 1000);
            Assert.That(id, Does.StartWith(PatientIdConstants.Prefix));
            Assert.That(id.Length, Is.EqualTo(PatientIdConstants.Prefix.Length + PatientIdConstants.CodeChars));
            foreach (char c in id.Substring(PatientIdConstants.Prefix.Length))
            {
                Assert.That(PatientIdConstants.Alphabet.IndexOf(c), Is.GreaterThanOrEqualTo(0));
            }
        }

        [Test]
        public void SessionStart_WithoutConsent_Throws()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000); // no consent recorded
            Assert.Throws<ConsentNotRecordedException>(() =>
                SessionRepository.Create(_conn, Guid.NewGuid().ToString(), patientId, "assessment", "left", "laptop_display", true, 1000, "{}", "laptop_display_default", Actor, 50));
        }

        [Test]
        public void SessionStart_WithConsent_Succeeds()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = Guid.NewGuid().ToString();
            Assert.DoesNotThrow(() =>
                SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 1000, "{}", "laptop_display_default", Actor, 50));
            Assert.That(SessionRepository.GetStatus(_conn, sessionId), Is.EqualTo("running"));
        }

        [Test]
        public void SessionStart_WithoutEyePatchConfirmed_Throws()
        {
            // SPEC 12/18.1: System Check blocks Start until the other eye's patch is
            // confirmed, the same way consent and the response-key check block it. There is
            // no stored column for this (it is a live clinician gesture, not persisted data,
            // same as the "patient is an adult" checkbox) -- the gate works by requiring
            // every caller to pass the confirmation explicitly.
            string patientId = NewPatientWithConsent();
            Assert.Throws<EyePatchNotConfirmedException>(() =>
                SessionRepository.Create(_conn, Guid.NewGuid().ToString(), patientId, "assessment", "left", "laptop_display", false, 1000, "{}", "laptop_display_default", Actor, 50));
        }

        // ---- Generated CHECK constraints ----

        [Test]
        public void Trial_InvalidRegion_Rejected()
        {
            string sessionId = MakeRunningSession();
            Assert.Throws<SqliteException>(() => InsertRawTrial(sessionId, 1, region: "NOPE"));
        }

        [Test]
        public void Trial_AngleOutOfRange_Rejected()
        {
            string sessionId = MakeRunningSession();
            Assert.Throws<SqliteException>(() => InsertRawTrial(sessionId, 1, angleDeg: 360.0));
        }

        [Test]
        public void Trial_ValidWithInvalidReason_Rejected()
        {
            string sessionId = MakeRunningSession();
            Assert.Throws<SqliteException>(() => InsertRawTrial(sessionId, 1, trialValidity: "valid", invalidReason: "manual_abort"));
        }

        [Test]
        public void Trial_InvalidWithoutInvalidReason_Rejected()
        {
            string sessionId = MakeRunningSession();
            Assert.Throws<SqliteException>(() => InsertRawTrial(sessionId, 1, trialValidity: "invalid", invalidReason: null));
        }

        [Test]
        public void Trial_DetectedButNotValidResponse_Rejected()
        {
            string sessionId = MakeRunningSession();
            Assert.Throws<SqliteException>(() => InsertRawTrial(sessionId, 1, detected: 1, responseValidity: "none"));
        }

        [Test]
        public void Trial_ValidRow_Accepted()
        {
            string sessionId = MakeRunningSession();
            Assert.DoesNotThrow(() => InsertRawTrial(sessionId, 1));
        }

        // ---- Idempotent writer: Trial ----

        [Test]
        public void TrialRepository_SameRecordTwice_IsIdempotent()
        {
            string sessionId = MakeRunningSession();
            var trial = MakeTrialRecord(sessionId, 1);

            var first = TrialRepository.InsertIdempotent(_conn, trial);
            var second = TrialRepository.InsertIdempotent(_conn, trial);

            Assert.That(first.Outcome, Is.EqualTo(IdempotentWriteOutcome.Inserted));
            Assert.That(second.Outcome, Is.EqualTo(IdempotentWriteOutcome.AlreadyExistsMatching));
            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(1));
        }

        [Test]
        public void TrialRepository_ConflictingRetry_IsDetectedAndFirstRowKept()
        {
            string sessionId = MakeRunningSession();
            var original = MakeTrialRecord(sessionId, 1);
            var conflicting = MakeTrialRecord(sessionId, 1);
            conflicting.Region = "BL"; // same identity (session_id, trial_id), different data

            TrialRepository.InsertIdempotent(_conn, original);
            var result = TrialRepository.InsertIdempotent(_conn, conflicting);

            Assert.That(result.Outcome, Is.EqualTo(IdempotentWriteOutcome.IntegrityMismatch));
            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(1));

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT region FROM Trial WHERE session_id = $sid AND trial_id = 1;";
            cmd.Parameters.AddWithValue("$sid", sessionId);
            Assert.That(cmd.ExecuteScalar(), Is.EqualTo(original.Region)); // first row kept
        }

        // ---- Idempotent writer: SessionEvent ----

        [Test]
        public void SessionEventRepository_SameUuidTwice_IsIdempotent()
        {
            string sessionId = MakeRunningSession();
            var record = new SessionEventRecord { EventUuid = Guid.NewGuid().ToString(), SessionId = sessionId, Timestamp = 1000, Phase = "trial", EventType = "stray_press" };

            var first = SessionEventRepository.InsertIdempotent(_conn, record);
            var second = SessionEventRepository.InsertIdempotent(_conn, record);

            Assert.That(first.Outcome, Is.EqualTo(IdempotentWriteOutcome.Inserted));
            Assert.That(second.Outcome, Is.EqualTo(IdempotentWriteOutcome.AlreadyExistsMatching));
        }

        // ---- Write queue ----

        [Test]
        public void WriteQueue_RetriesUntilSuccess_ThenStopsBeingQueued()
        {
            var queue = new WriteQueue();
            int attempts = 0;
            queue.Enqueue(new PendingWrite
            {
                Description = "flaky",
                Attempt = conn => { attempts++; return attempts >= 3; },
            });

            queue.AttemptAll(_conn);
            queue.AttemptAll(_conn);
            Assert.That(queue.AnyStillQueued, Is.True);

            queue.AttemptAll(_conn);
            Assert.That(queue.AnyStillQueued, Is.False);
            Assert.That(attempts, Is.EqualTo(3));
        }

        [Test]
        public void WriteQueue_ExhaustedRetries_StillQueuedForEmergencyFile()
        {
            var queue = new WriteQueue();
            queue.Enqueue(new PendingWrite { Description = "always fails", Attempt = conn => false, EmergencyPayloadJson = "{\"a\":1}" });

            for (int i = 0; i < 5; i++) queue.AttemptAll(_conn);

            Assert.That(WriteQueue.HasExhaustedRetries(queue.StillQueued[0], maxRetries: 3), Is.True);
            Assert.That(queue.BuildEmergencyPayloadJsonArray(), Is.EqualTo("[{\"a\":1}]"));
        }

        // ---- Crash recovery ----

        [Test]
        public void CrashRecovery_MarkIncomplete_UsesLastCommittedTrialTime()
        {
            string sessionId = MakeRunningSession();
            TrialRepository.InsertIdempotent(_conn, MakeTrialRecord(sessionId, 1, offsetTimestamp: 5000));
            TrialRepository.InsertIdempotent(_conn, MakeTrialRecord(sessionId, 2, offsetTimestamp: 9000));

            CrashRecoveryService.MarkIncomplete(_conn, sessionId, Guid.NewGuid().ToString(), nowUtcMs: 20000);

            Assert.That(SessionRepository.GetStatus(_conn, sessionId), Is.EqualTo("incomplete"));

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT ended_at, early_exit FROM Session WHERE session_id = $sid;";
            cmd.Parameters.AddWithValue("$sid", sessionId);
            using var reader = cmd.ExecuteReader();
            reader.Read();
            Assert.That(reader.GetInt64(0), Is.EqualTo(9000)); // last committed trial's offset timestamp
            Assert.That(reader.GetInt32(1), Is.EqualTo(1));

            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(2)); // kept, nothing invented
        }

        [Test]
        public void CrashRecovery_MarkIncomplete_WithNoCommittedTrials_FallsBackToStartedAt()
        {
            string sessionId = MakeRunningSession(startedAtMs: 500);
            CrashRecoveryService.MarkIncomplete(_conn, sessionId, Guid.NewGuid().ToString(), nowUtcMs: 20000);

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT ended_at FROM Session WHERE session_id = $sid;";
            cmd.Parameters.AddWithValue("$sid", sessionId);
            Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(500));
        }

        [Test]
        public void CrashRecovery_Discard_KeepsDataButMarksDiscarded()
        {
            string sessionId = MakeRunningSession();
            TrialRepository.InsertIdempotent(_conn, MakeTrialRecord(sessionId, 1));

            CrashRecoveryService.Discard(_conn, sessionId);

            Assert.That(SessionRepository.GetStatus(_conn, sessionId), Is.EqualTo("discarded"));
            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(1)); // data kept
        }

        // ---- Audit log ----

        [Test]
        public void AuditEvent_InsertInTransaction_RollsBackWithCaller()
        {
            using var transaction = _conn.BeginTransaction();
            AuditEventRepository.InsertInTransaction(_conn, transaction, Guid.NewGuid().ToString(), null, 1000, Actor, "patient_create", "patient", "CV-ABCDEF", "success", null);
            transaction.Rollback();

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM AuditEvent;";
            Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(0));
        }

        [Test]
        public void AuditEvent_TwoRowFileOpPattern_BothRowsPresent_NotFlaggedUnfinished()
        {
            string operationId = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(_conn, Guid.NewGuid().ToString(), operationId, 1000, Actor, "export_started", "export", null);
            AuditEventRepository.InsertFinalFileOp(_conn, Guid.NewGuid().ToString(), operationId, 1500, Actor, "export_encrypted", "export", null, "success", null);

            Assert.That(AuditEventRepository.CountForOperation(_conn, operationId), Is.EqualTo(2));
            Assert.That(AuditEventRepository.FindUnfinishedFileOperationIds(_conn), Does.Not.Contain(operationId));
        }

        [Test]
        public void AuditEvent_CrashBetweenStartedAndFinal_IsDetectedAsUnfinished()
        {
            string operationId = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(_conn, Guid.NewGuid().ToString(), operationId, 1000, Actor, "backup_started", "backup", null);
            // Simulated crash: no final row written.

            var unfinished = AuditEventRepository.FindUnfinishedFileOperationIds(_conn);
            Assert.That(unfinished, Contains.Item(operationId));

            AuditEventRepository.InsertFileOperationOutcomeUnknown(_conn, Guid.NewGuid().ToString(), operationId, 2000, Actor);
            Assert.That(AuditEventRepository.FindUnfinishedFileOperationIds(_conn), Does.Not.Contain(operationId));
        }

        [Test]
        public void AuditEvent_RetryOfFinalRow_NeverDuplicates()
        {
            string operationId = Guid.NewGuid().ToString();
            string finalUuid = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(_conn, Guid.NewGuid().ToString(), operationId, 1000, Actor, "export_started", "export", null);

            // The audit_uuid is created in memory before the first attempt (SPEC 4/16.4), so
            // retrying this exact call with the same uuid -- e.g. because the caller wasn't
            // sure the first commit landed -- must be a safe no-op, never a duplicate or an
            // exception.
            AuditEventRepository.InsertFinalFileOp(_conn, finalUuid, operationId, 1500, Actor, "export_encrypted", "export", null, "success", null);
            Assert.DoesNotThrow(() =>
                AuditEventRepository.InsertFinalFileOp(_conn, finalUuid, operationId, 1600, Actor, "export_encrypted", "export", null, "success", null));
            Assert.That(AuditEventRepository.CountForOperation(_conn, operationId), Is.EqualTo(2)); // started + final, no duplicate
        }

        // ---- Config integrity ----

        [Test]
        public void ConfigIntegrity_NoApprovedVersionYet()
        {
            var result = ConfigIntegrityService.CheckForTamper(_conn, "assessment_laptop.json", System.Text.Encoding.UTF8.GetBytes("{\"a\":1}"));
            Assert.That(result.Status, Is.EqualTo(TamperCheckStatus.NoApprovedVersionYet));
        }

        [Test]
        public void ConfigIntegrity_UnchangedFile_Matches()
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes("{\"a\":1}");
            ConfigIntegrityService.Approve(_conn, "assessment_laptop.json", bytes, "admin", 1000);

            var result = ConfigIntegrityService.CheckForTamper(_conn, "assessment_laptop.json", bytes);
            Assert.That(result.Status, Is.EqualTo(TamperCheckStatus.Matches));
        }

        [Test]
        public void ConfigIntegrity_ChangedFile_IsTampered()
        {
            var approvedBytes = System.Text.Encoding.UTF8.GetBytes("{\"a\":1}");
            ConfigIntegrityService.Approve(_conn, "assessment_laptop.json", approvedBytes, "admin", 1000);

            var tamperedBytes = System.Text.Encoding.UTF8.GetBytes("{\"a\":2}");
            var result = ConfigIntegrityService.CheckForTamper(_conn, "assessment_laptop.json", tamperedBytes);
            Assert.That(result.Status, Is.EqualTo(TamperCheckStatus.Tampered));
        }

        [Test]
        public void ConfigIntegrity_DamagedApprovedRecord_IsDetected()
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes("{\"a\":1}");
            ConfigIntegrityService.Approve(_conn, "assessment_laptop.json", bytes, "admin", 1000);

            // Simulate a damaged record: content changed without its sha256 being updated
            // (something only possible by tampering with the DB file directly, not through
            // the app -- this is exactly what the self-check is meant to catch).
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "UPDATE ApprovedConfig SET content = '{\"a\":999}' WHERE file_name = 'assessment_laptop.json';";
            cmd.ExecuteNonQuery();

            var result = ConfigIntegrityService.CheckForTamper(_conn, "assessment_laptop.json", bytes);
            Assert.That(result.Status, Is.EqualTo(TamperCheckStatus.ApprovedRecordDamaged));
        }

        [Test]
        public void ConfigIntegrity_Approve_IncrementsVersion()
        {
            var v1 = System.Text.Encoding.UTF8.GetBytes("{\"a\":1}");
            var v2 = System.Text.Encoding.UTF8.GetBytes("{\"a\":2}");
            ConfigIntegrityService.Approve(_conn, "assessment_laptop.json", v1, "admin", 1000);
            ConfigIntegrityService.Approve(_conn, "assessment_laptop.json", v2, "admin", 2000);

            var latest = ApprovedConfigRepository.GetLatest(_conn, "assessment_laptop.json");
            Assert.That(latest.VersionNo, Is.EqualTo(2));
            Assert.That(latest.Content, Is.EqualTo("{\"a\":2}"));
        }

        [Test]
        public void ConfigIntegrity_Diff_FindsChangedPath()
        {
            string oldJson = "{\"trial_count\":50,\"nested\":{\"x\":1}}";
            string newJson = "{\"trial_count\":60,\"nested\":{\"x\":1}}";

            var diff = ConfigIntegrityService.ComputeDiff(oldJson, newJson);
            Assert.That(diff.FormattingOnly, Is.False);
            Assert.That(diff.ChangedPaths, Has.Count.EqualTo(1));
            Assert.That(diff.ChangedPaths[0], Does.Contain("trial_count"));
        }

        [Test]
        public void ConfigIntegrity_Diff_FormattingOnlyChange_HasNoChangedPaths()
        {
            string oldJson = "{\"a\":1,\"b\":2}";
            string newJson = "{\n  \"a\": 1,\n  \"b\": 2\n}";

            var diff = ConfigIntegrityService.ComputeDiff(oldJson, newJson);
            Assert.That(diff.FormattingOnly, Is.True);
            Assert.That(diff.ChangedPaths, Is.Empty);
        }

        // ---- Emergency files ----

        [Test]
        public void EmergencyFile_RoundTrips()
        {
            var mk = RandomBytes(SecurityConstants.MasterKeyBytes);
            string json = "[{\"kind\":\"trial\",\"session_id\":\"s1\"}]";

            var blob = EmergencyFileService.Encrypt(mk, json);
            string decrypted = EmergencyFileService.Decrypt(mk, blob);

            Assert.That(decrypted, Is.EqualTo(json));
        }

        [Test]
        public void EmergencyFile_TamperedBlob_FailsGenerically()
        {
            var mk = RandomBytes(SecurityConstants.MasterKeyBytes);
            var blob = EmergencyFileService.Encrypt(mk, "[]");
            blob[blob.Length - 1] ^= 0xFF; // flip a byte in the tag

            Assert.Throws<CryptoCvAe1.CvAe1Exception>(() => EmergencyFileService.Decrypt(mk, blob));
        }

        [Test]
        public void EmergencyFile_WriteAndReadFromDisk_RoundTrips()
        {
            var mk = RandomBytes(SecurityConstants.MasterKeyBytes);
            string json = "[{\"kind\":\"session_event\"}]";
            string path = Path.Combine(TestDataDir, $"emergency_{Guid.NewGuid():N}.cvd");

            try
            {
                EmergencyFileService.WriteToFile(mk, json, path);
                string readBack = EmergencyFileService.ReadFromFile(mk, path);
                Assert.That(readBack, Is.EqualTo(json));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        // ---- Helpers ----

        private string MakeRunningSession(long startedAtMs = 1000)
        {
            string patientId = NewPatientWithConsent(startedAtMs);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, startedAtMs, "{}", "laptop_display_default", Actor, 50);
            return sessionId;
        }

        private TrialRecord MakeTrialRecord(string sessionId, long trialId, long offsetTimestamp = 2000, string region = "UL")
        {
            return new TrialRecord
            {
                SessionId = sessionId,
                TrialId = trialId,
                AsteroidId = "asteroid_01",
                Region = region,
                AngleDeg = 135.0,
                EccentricityDeg = 5.0,
                XPos = 0.1,
                YPos = 0.2,
                SizeDeg = 0.6,
                Brightness = 0.8,
                ExposureMs = 800,
                TimeoutMs = 2000,
                StimulusOnsetTimestamp = offsetTimestamp - 800,
                StimulusOffsetTimestamp = offsetTimestamp,
                ResponseTime = null,
                ReactionTimeMs = null,
                TrialValidity = "valid",
                InvalidReason = null,
                ResponseValidity = "none",
                Detected = false,
                ResponseSource = "keyboard",
            };
        }

        private void InsertRawTrial(
            string sessionId, long trialId,
            string region = "UL", double angleDeg = 135.0,
            string trialValidity = "valid", string invalidReason = null,
            string responseValidity = "none", int detected = 0)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = @"
INSERT INTO Trial (trial_id, session_id, asteroid_id, region, angle_deg, eccentricity_deg,
                    x_pos, y_pos, size_deg, brightness, exposure_ms, timeout_ms,
                    stimulus_onset_timestamp, stimulus_offset_timestamp, trial_validity,
                    invalid_reason, response_validity, detected, response_source)
VALUES ($trial_id, $session_id, 'asteroid_01', $region, $angle_deg, 5.0,
        0.1, 0.2, 0.6, 0.8, 800, 2000,
        1200, 2000, $trial_validity,
        $invalid_reason, $response_validity, $detected, 'keyboard');";
            var p = cmd.Parameters;
            p.AddWithValue("$trial_id", trialId);
            p.AddWithValue("$session_id", sessionId);
            p.AddWithValue("$region", region);
            p.AddWithValue("$angle_deg", angleDeg);
            p.AddWithValue("$trial_validity", trialValidity);
            p.AddWithValue("$invalid_reason", (object)invalidReason ?? DBNull.Value);
            p.AddWithValue("$response_validity", responseValidity);
            p.AddWithValue("$detected", detected);
            cmd.ExecuteNonQuery();
        }

        private static byte[] RandomBytes(int count)
        {
            var bytes = new byte[count];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return bytes;
        }
    }
}
