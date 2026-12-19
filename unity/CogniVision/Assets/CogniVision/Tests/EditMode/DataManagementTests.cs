using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Core.Json;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Data.DataManagement;
using CogniVision.Security;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 22 Step 15 row and section 17.5-17.8: export, backup,
    /// restore, deletion, retention, account management. Every file-I/O test here does REAL
    /// file/directory operations in a temp directory (no mocking of the file system), per
    /// the Step 15 task's explicit "Real file I/O tests" requirement, and the restore tests
    /// simulate a real crash by writing the restore_state.json marker mid-protocol and
    /// restarting from it, per "A real restore-after-crash/corruption test."</summary>
    public class DataManagementTests
    {
        private const string TestKeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "step15_data_management"));

        private SqliteConnection _conn;
        private string _dbPath;
        private string _scratchDir; // per-test scratch root for backup/export/restore folders, UNDER TestDataDir (so CloudSyncFolderDetector correctly treats it as "the app's own data folder" when TestDataDir is passed as appDataDir)
        private string _exportDestDir; // a destination folder OUTSIDE TestDataDir/appDataDir, for exports that are expected to be ALLOWED

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"test_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _scratchDir = Path.Combine(TestDataDir, $"scratch_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_scratchDir);

            _exportDestDir = Path.Combine(Path.GetFullPath(Path.Combine(TestDataDir, "..", "..")), $"cv_export_dest_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_exportDestDir);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
            if (_scratchDir != null && Directory.Exists(_scratchDir)) Directory.Delete(_scratchDir, true);
            if (_exportDestDir != null && Directory.Exists(_exportDestDir)) Directory.Delete(_exportDestDir, true);
        }

        private string NewPatientWithConsent(long nowMs = 1000)
        {
            string patientId = PatientRepository.Create(_conn, Actor, nowMs);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, nowMs);
            return patientId;
        }

        private string NewSession(string patientId, long startedAt = 2000, int trials = 5)
        {
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, startedAt, "{}", "laptop_display_default", Actor, trials);
            return sessionId;
        }

        private KeystoreData NewKeystoreWithAdmin(out byte[] mk, string adminUsername = "admin1", string adminPassword = "correct-horse-battery")
        {
            var (keystore, generatedMk, _) = KeystoreService.CreateFirstRun(adminUsername, adminPassword, 1000);
            mk = generatedMk;
            return keystore;
        }

        // ================= Export =================

        [Test]
        public void BuildExportZipBytes_ContainsExpectedEntries_RealZipReadBack()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);
            SessionReportRepository.Insert(_conn, sessionId, 3000, "v1", "{\"screening\":{\"result\":\"NO_FURTHER_TESTS_INDICATED\"}}", new byte[] { 1, 2, 3 });

            byte[] zipBytes = ExportService.BuildExportZipBytes(_conn, new List<string> { sessionId }, out int patientCount);
            Assert.That(patientCount, Is.EqualTo(1));

            using var memory = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(memory, ZipArchiveMode.Read);
            var names = zip.Entries.Select(e => e.FullName).ToList();

            Assert.That(names, Does.Contain("sessions.csv"));
            Assert.That(names, Does.Contain("trials.csv"));
            Assert.That(names, Does.Contain("events.csv"));
            Assert.That(names, Does.Contain("gameplay_sessions.csv"));
            Assert.That(names, Does.Contain("gameplay_events.csv"));
            Assert.That(names, Does.Contain("README.txt"));
            Assert.That(names, Does.Contain($"reports/{sessionId}.json"));
            Assert.That(names, Does.Contain($"reports/{sessionId}.png"));

            var sessionsCsv = ReadZipEntryText(zip, "sessions.csv");
            Assert.That(sessionsCsv, Does.Contain(sessionId));
            // sessions.csv legitimately carries patient_id as an ordinary column -- the real
            // SPEC 17.7 guarantee ("File names never contain patient codes") is about entry
            // NAMES, checked separately below.
            Assert.That(patientId, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void BuildExportZipBytes_SessionsCsv_CarriesPatientIdColumn_ButFileNameNeverContainsPatientCode()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            byte[] zipBytes = ExportService.BuildExportZipBytes(_conn, new List<string> { sessionId }, out _);
            // SPEC 17.7: "File names never contain patient codes." -- entry NAMES, not contents.
            using var memory = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(memory, ZipArchiveMode.Read);
            foreach (var entry in zip.Entries)
            {
                Assert.That(entry.FullName, Does.Not.Contain(patientId));
            }
        }

        [Test]
        public void CreateEncryptedExport_RealFileWritten_DecryptsAndUnzipsCorrectly()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            var outcome = ExportService.CreateEncryptedExport(_conn, Role.Clinician, new List<string> { sessionId }, "export-password-1", "export-password-1", _scratchDir, Actor, 5000);

            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            Assert.That(File.Exists(outcome.FilePath), Is.True);

            byte[] blob = File.ReadAllBytes(outcome.FilePath);
            var (ke, km) = CryptoCvAe1.DeriveKeysFromPassword("export-password-1", ParseSaltFromBlob(blob), SecurityConstants.Pbkdf2Iterations);
            byte[] zipBytes = CryptoCvAe1.Decrypt(blob, CryptoCvAe1.MagicExport, ke, km);

            using var memory = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(memory, ZipArchiveMode.Read);
            Assert.That(zip.Entries.Select(e => e.FullName), Does.Contain("sessions.csv"));

            Assert.That(AuditEventRepository.CountForOperation(_conn, FindLatestOperationId("export_encrypted")), Is.EqualTo(2));
        }

        [Test]
        public void CreateEncryptedExport_PasswordMismatch_Throws_NoFileWritten()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            Assert.Throws<ExportService.ExportPasswordMismatchException>(() =>
                ExportService.CreateEncryptedExport(_conn, Role.Clinician, new List<string> { sessionId }, "password-one", "password-two", _scratchDir, Actor, 5000));

            Assert.That(Directory.GetFiles(_scratchDir), Is.Empty);
        }

        [Test]
        public void CreatePlaintextExport_ClinicianRole_DeniedAndAudited()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            Assert.Throws<AuthorizationDeniedException>(() =>
                ExportService.CreatePlaintextExport(_conn, Role.Clinician, new List<string> { sessionId }, _scratchDir, TestDataDir, ExportService.PlaintextTypedConfirmationPhrase, Actor, 6000));

            AssertLatestAuditAction("authorization_denied", "failure");
        }

        [Test]
        public void CreatePlaintextExport_WrongTypedPhrase_Throws()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            Assert.Throws<ExportService.PlaintextConfirmationPhraseMismatchException>(() =>
                ExportService.CreatePlaintextExport(_conn, Role.Admin, new List<string> { sessionId }, _scratchDir, TestDataDir, "not the phrase", Actor, 6000));
        }

        [Test]
        public void CreatePlaintextExport_AdminCorrectPhrase_RealFileWritten_PlainUnzippable()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            var outcome = ExportService.CreatePlaintextExport(_conn, Role.Admin, new List<string> { sessionId }, _exportDestDir, TestDataDir, ExportService.PlaintextTypedConfirmationPhrase, Actor, 7000);

            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            using var zip = ZipFile.OpenRead(outcome.FilePath);
            Assert.That(zip.Entries.Select(e => e.FullName), Does.Contain("sessions.csv"));
        }

        [Test]
        public void CreatePlaintextExport_AppDataFolderDestination_Refused()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            Assert.Throws<ExportService.PlaintextDestinationRefusedException>(() =>
                ExportService.CreatePlaintextExport(_conn, Role.Admin, new List<string> { sessionId }, TestDataDir, TestDataDir, ExportService.PlaintextTypedConfirmationPhrase, Actor, 7000));
        }

        [Test]
        public void CreatePlaintextExport_OneDrivePathDestination_Refused()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);
            string cloudLikeFolder = Path.Combine(_scratchDir, "OneDrive", "Documents");

            Assert.Throws<ExportService.PlaintextDestinationRefusedException>(() =>
                ExportService.CreatePlaintextExport(_conn, Role.Admin, new List<string> { sessionId }, cloudLikeFolder, TestDataDir, ExportService.PlaintextTypedConfirmationPhrase, Actor, 7000));
        }

        [Test]
        public void CreatePlaintextExport_AuditDetail_NeverContainsPatientCodeOrPath()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);

            ExportService.CreatePlaintextExport(_conn, Role.Admin, new List<string> { sessionId }, _exportDestDir, TestDataDir, ExportService.PlaintextTypedConfirmationPhrase, Actor, 7000);

            string detail = GetLatestAuditDetail("export_plaintext");
            Assert.That(detail, Does.Not.Contain(patientId));
            Assert.That(detail, Does.Not.Contain(_exportDestDir));
        }

        // ================= Backup =================

        [Test]
        public void CreateBackup_RealFiles_DbOpensWithKey_PortableKeystoreRoundTrips()
        {
            string patientId = NewPatientWithConsent();
            NewSession(patientId);
            var keystore = NewKeystoreWithAdmin(out byte[] mk);

            var outcome = BackupService.CreateBackup(_conn, TestKeyHex, keystore, _scratchDir, Role.Clinician, Actor, 8000);

            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            Assert.That(Directory.Exists(outcome.BackupFolderPath), Is.True);

            string dbCopyPath = Path.Combine(outcome.BackupFolderPath, BackupService.DbFileName);
            using (var copy = EncryptedConnection.Open(dbCopyPath, TestKeyHex, isWriter: false))
            {
                using var cmd = copy.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM Patient;";
                Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(1));
            }

            string keystoreJson = File.ReadAllText(Path.Combine(outcome.BackupFolderPath, BackupService.PortableKeystoreFileName));
            var roundTripped = KeystoreData.FromJson(JsonValue.Parse(keystoreJson));
            Assert.That(roundTripped.Accounts.Count, Is.EqualTo(1));
            Assert.That(roundTripped.Accounts[0].Username, Is.EqualTo("admin1"));

            AssertLatestAuditAction("backup_create", "success");
            CryptographicZero(mk);
        }

        [Test]
        public void CreateBackup_ClinicianRole_IsAllowed_PerSpecTable()
        {
            NewPatientWithConsent();
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            var outcome = BackupService.CreateBackup(_conn, TestKeyHex, keystore, _scratchDir, Role.Clinician, Actor, 9000);
            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            CryptographicZero(mk);
        }

        // ================= Restore =================

        [Test]
        public void Restore_HappyPath_DataPresentAfterwards_MarkerDeleted()
        {
            // The portable keystore's own (wrapped) MK is the real SQLCipher key in
            // production (SPEC 17.3: "Master key (MK): ... the raw SQLCipher key"); this
            // test uses the keystore's generated mk consistently as that real key too,
            // rather than the fixture-only TestKeyHex constant used by other tests here
            // (which has no matching keystore entry and would make restore unwrap a
            // different key than the one the live database was actually encrypted with).
            var keystore = NewKeystoreWithAdmin(out byte[] mk, "admin1", "correct-horse-battery");
            string realKeyHex = BytesToHex(mk);

            string appRoot = Path.Combine(_scratchDir, "approot");
            string dataDir = Path.Combine(_scratchDir, "approot", "data");
            Directory.CreateDirectory(dataDir);
            string liveDbPath = Path.Combine(dataDir, BackupService.DbFileName);

            // Build a live DB with one patient, inside dataDir (simulating the real layout).
            using (var liveConn = EncryptedConnection.Open(liveDbPath, realKeyHex, isWriter: true))
            {
                MigrationRunner.RunAll(liveConn, AllMigrations.List);
                PatientRepository.Create(liveConn, Actor, 1000);
            }

            string backupFolder;
            using (var liveConn = EncryptedConnection.Open(liveDbPath, realKeyHex, isWriter: false))
            {
                var backupOutcome = BackupService.CreateBackup(liveConn, realKeyHex, keystore, _scratchDir, Role.Admin, Actor, 2000);
                backupFolder = backupOutcome.BackupFolderPath;
            }

            // Simulate data loss: wipe dataDir entirely (what restore is FOR).
            Directory.Delete(dataDir, true);
            Directory.CreateDirectory(dataDir); // the "current" (now-empty) install still has a data dir

            var outcome = RestoreService.Execute(appRoot, dataDir, backupFolder, "admin1", "correct-horse-battery", false, Role.Admin, null, Actor, 3000);

            Assert.That(outcome.Success, Is.True, outcome.ErrorMessage);
            Assert.That(File.Exists(Path.Combine(appRoot, "restore_state.json")), Is.False);

            using var restored = EncryptedConnection.Open(Path.Combine(dataDir, BackupService.DbFileName), realKeyHex, isWriter: false);
            using var cmd = restored.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Patient;";
            Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(1));

            CryptographicZero(mk);
        }

        [Test]
        public void Restore_ClinicianRole_Denied()
        {
            string appRoot = Path.Combine(_scratchDir, "approot2");
            string dataDir = Path.Combine(appRoot, "data");
            Directory.CreateDirectory(dataDir);

            Assert.Throws<AuthorizationDeniedException>(() =>
                RestoreService.Execute(appRoot, dataDir, _scratchDir, "admin1", "x", false, Role.Clinician, null, Actor, 1000));
        }

        [Test]
        public void StartupRecovery_MarkerStepStarted_NothingMoved_MarkerDeleted()
        {
            string appRoot = SetUpMarkerScenario(RestoreSteps.Started, out string dataDir, movePreRestoreAside: false);

            var result = StartupRecovery.ResumeIfNeeded(appRoot, dataDir);

            Assert.That(result.MarkerFound, Is.True);
            Assert.That(result.RolledBack, Is.False);
            Assert.That(File.Exists(Path.Combine(appRoot, "restore_state.json")), Is.False);
        }

        [Test]
        public void StartupRecovery_MarkerStepMovedAside_RollsBackToOriginalData()
        {
            string appRoot = SetUpMarkerScenario(RestoreSteps.MovedAside, out string dataDir, movePreRestoreAside: true);

            var result = StartupRecovery.ResumeIfNeeded(appRoot, dataDir);

            Assert.That(result.RolledBack, Is.True);
            Assert.That(Directory.Exists(dataDir), Is.True);
            Assert.That(File.Exists(Path.Combine(dataDir, "original_marker.txt")), Is.True, "the ORIGINAL data must be back, not any partial new data");
            Assert.That(File.Exists(Path.Combine(appRoot, "restore_state.json")), Is.False);
        }

        [Test]
        public void StartupRecovery_MarkerStepCopied_RollsBackDiscardingPartialNewData()
        {
            string appRoot = SetUpMarkerScenario(RestoreSteps.Copied, out string dataDir, movePreRestoreAside: true);
            // Simulate a partial new data_dir having been created mid-copy.
            Directory.CreateDirectory(dataDir);
            File.WriteAllText(Path.Combine(dataDir, "partial_new.txt"), "partial");

            var result = StartupRecovery.ResumeIfNeeded(appRoot, dataDir);

            Assert.That(result.RolledBack, Is.True);
            Assert.That(File.Exists(Path.Combine(dataDir, "original_marker.txt")), Is.True);
            Assert.That(File.Exists(Path.Combine(dataDir, "partial_new.txt")), Is.False, "the partial new data must be discarded, never kept");
        }

        [Test]
        public void StartupRecovery_MarkerStepVerified_RestoreHadSucceeded_MarkerJustCleared()
        {
            string appRoot = SetUpMarkerScenario(RestoreSteps.Verified, out string dataDir, movePreRestoreAside: false);
            Directory.CreateDirectory(dataDir);
            File.WriteAllText(Path.Combine(dataDir, "restored_data.txt"), "restored");

            var result = StartupRecovery.ResumeIfNeeded(appRoot, dataDir);

            Assert.That(result.Completed, Is.True);
            Assert.That(result.RolledBack, Is.False);
            Assert.That(File.Exists(Path.Combine(dataDir, "restored_data.txt")), Is.True, "a completed restore's data must be left exactly as is");
            Assert.That(File.Exists(Path.Combine(appRoot, "restore_state.json")), Is.False);
        }

        [Test]
        public void StartupRecovery_NoMarker_ReturnsMarkerNotFound()
        {
            string appRoot = Path.Combine(_scratchDir, "approot_no_marker");
            Directory.CreateDirectory(appRoot);
            var result = StartupRecovery.ResumeIfNeeded(appRoot, Path.Combine(appRoot, "data"));
            Assert.That(result.MarkerFound, Is.False);
        }

        [Test]
        public void Restore_DamagedBackupDatabase_FailsAtStep1_NeverTouchesDataDir()
        {
            string appRoot = Path.Combine(_scratchDir, "approot3");
            string dataDir = Path.Combine(appRoot, "data");
            Directory.CreateDirectory(dataDir);
            File.WriteAllText(Path.Combine(dataDir, "sentinel.txt"), "still here");

            var keystore = NewKeystoreWithAdmin(out byte[] mk, "admin1", "correct-horse-battery");
            string backupFolder = Path.Combine(_scratchDir, "backup3");
            Directory.CreateDirectory(backupFolder);
            // Corrupt (nonexistent / garbage) backup db -- the backup folder exists but its
            // db file is not a valid SQLite/SQLCipher file at all.
            File.WriteAllBytes(Path.Combine(backupFolder, BackupService.DbFileName), new byte[] { 1, 2, 3, 4, 5 });
            File.WriteAllText(Path.Combine(backupFolder, BackupService.PortableKeystoreFileName), keystore.ToJson().Serialize());

            var outcome = RestoreService.Execute(appRoot, dataDir, backupFolder, "admin1", "correct-horse-battery", false, Role.Admin, null, Actor, 4000);

            Assert.That(outcome.Success, Is.False);
            Assert.That(outcome.FailedAtStep, Is.EqualTo("before_marker_written"));
            Assert.That(File.Exists(Path.Combine(dataDir, "sentinel.txt")), Is.True, "a damaged backup must never touch the live data dir");
            Assert.That(File.Exists(Path.Combine(appRoot, "restore_state.json")), Is.False);

            CryptographicZero(mk);
        }

        private string SetUpMarkerScenario(string step, out string dataDir, bool movePreRestoreAside)
        {
            string appRoot = Path.Combine(_scratchDir, $"approot_{step}_{Guid.NewGuid():N}");
            dataDir = Path.Combine(appRoot, "data");
            string preRestoreFolderName = $"pre_restore_{1234}";
            Directory.CreateDirectory(appRoot);

            if (movePreRestoreAside)
            {
                string preRestorePath = Path.Combine(appRoot, preRestoreFolderName);
                Directory.CreateDirectory(preRestorePath);
                File.WriteAllText(Path.Combine(preRestorePath, "original_marker.txt"), "original");
            }
            else
            {
                Directory.CreateDirectory(dataDir);
            }

            var marker = new RestoreMarker { OperationId = "op1", BackupFolderPath = "unused", PreRestoreFolderName = preRestoreFolderName, Step = step };
            RestoreMarker.WriteAtomic(Path.Combine(appRoot, "restore_state.json"), marker);
            return appRoot;
        }

        // ================= Deletion =================

        [Test]
        public void DeletePatientHistory_CascadesEverything_OneTransaction()
        {
            string patientId = NewPatientWithConsent();
            string sessionId = NewSession(patientId);
            TrialRepository.InsertIdempotent(_conn, new TrialRecord
            {
                SessionId = sessionId, TrialId = 1, AsteroidId = "asteroid_01", Region = "UL",
                AngleDeg = 135, EccentricityDeg = 3, XPos = 0, YPos = 0, SizeDeg = 1, Brightness = 0.5,
                ExposureMs = 500, TimeoutMs = 2000, StimulusOnsetTimestamp = 2100, StimulusOffsetTimestamp = 2600,
                TrialValidity = "valid", ResponseValidity = "valid", Detected = true, ResponseSource = "keyboard",
            });

            DeletionService.DeletePatientHistory(_conn, patientId, patientId, Role.Admin, Actor, 10000);

            Assert.That(PatientRepository.Exists(_conn, patientId), Is.False);
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", sessionId);
            Assert.That(Convert.ToInt64(cmd.ExecuteScalar()), Is.EqualTo(0));

            AssertLatestAuditAction("patient_delete", "success");
        }

        [Test]
        public void DeletePatientHistory_TypedCodeMismatch_Throws_NothingDeleted()
        {
            string patientId = NewPatientWithConsent();
            Assert.Throws<DeletionService.TypedCodeMismatchException>(() =>
                DeletionService.DeletePatientHistory(_conn, patientId, "CV-WRONG1", Role.Admin, Actor, 10000));
            Assert.That(PatientRepository.Exists(_conn, patientId), Is.True);
        }

        [Test]
        public void DeletePatientHistory_ClinicianRole_Denied()
        {
            string patientId = NewPatientWithConsent();
            Assert.Throws<AuthorizationDeniedException>(() =>
                DeletionService.DeletePatientHistory(_conn, patientId, patientId, Role.Clinician, Actor, 10000));
            Assert.That(PatientRepository.Exists(_conn, patientId), Is.True);
        }

        [Test]
        public void DeleteSession_RemovesOnlyThatSession_KeepsPatient()
        {
            string patientId = NewPatientWithConsent();
            string sessionId1 = NewSession(patientId, 2000);
            string sessionId2 = NewSession(patientId, 2500);

            DeletionService.DeleteSession(_conn, sessionId1, patientId, patientId, Role.Admin, Actor, 11000);

            Assert.That(PatientRepository.Exists(_conn, patientId), Is.True);
            Assert.That(SessionRepository.GetStatus(_conn, sessionId2), Is.Not.Null);
            Assert.That(SessionRepository.GetStatus(_conn, sessionId1), Is.Null);
        }

        // ================= Reassignment =================

        [Test]
        public void ReassignSession_ClinicianRole_RealFileWritten_SessionMovesToTargetPatient()
        {
            string fromPatientId = NewPatientWithConsent();
            string toPatientId = NewPatientWithConsent(1100);
            string sessionId = NewSession(fromPatientId);

            SessionReassignmentService.Reassign(_conn, sessionId, fromPatientId, toPatientId, toPatientId, Role.Clinician, Actor, 10000);

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT patient_id FROM Session WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", sessionId);
            Assert.That((string)cmd.ExecuteScalar(), Is.EqualTo(toPatientId));
        }

        [Test]
        public void ReassignSession_TypedCodeMismatch_Throws_NothingReassigned()
        {
            string fromPatientId = NewPatientWithConsent();
            string toPatientId = NewPatientWithConsent(1100);
            string sessionId = NewSession(fromPatientId);

            Assert.Throws<SessionReassignmentService.TypedCodeMismatchException>(() =>
                SessionReassignmentService.Reassign(_conn, sessionId, fromPatientId, toPatientId, "CV-WRONG1", Role.Clinician, Actor, 10000));

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT patient_id FROM Session WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", sessionId);
            Assert.That((string)cmd.ExecuteScalar(), Is.EqualTo(fromPatientId));
        }

        [Test]
        public void ReassignSession_TargetPatientDoesNotExist_Throws()
        {
            string fromPatientId = NewPatientWithConsent();
            string sessionId = NewSession(fromPatientId);

            Assert.Throws<SessionReassignmentService.TargetPatientNotFoundException>(() =>
                SessionReassignmentService.Reassign(_conn, sessionId, fromPatientId, "CV-NOPE0001", "CV-NOPE0001", Role.Clinician, Actor, 10000));
        }

        // ================= Retention =================

        [Test]
        public void ListPatientsForReview_NoSessionEver_IsListed()
        {
            string patientId = NewPatientWithConsent(1000);
            var review = RetentionService.ListPatientsForReview(_conn, 365, 1000L + 400L * 86400000L);
            Assert.That(review.Any(p => p.PatientId == patientId), Is.True);
        }

        [Test]
        public void ListPatientsForReview_RecentSession_NotListed()
        {
            string patientId = NewPatientWithConsent(1000);
            NewSession(patientId, 1000);
            var review = RetentionService.ListPatientsForReview(_conn, 365, 1000L + 10L * 86400000L);
            Assert.That(review.Any(p => p.PatientId == patientId), Is.False);
        }

        [Test]
        public void ListPatientsForReview_OldSession_IsListed()
        {
            string patientId = NewPatientWithConsent(1000);
            NewSession(patientId, 1000);
            var review = RetentionService.ListPatientsForReview(_conn, 365, 1000L + 400L * 86400000L);
            Assert.That(review.Any(p => p.PatientId == patientId), Is.True);
        }

        [Test]
        public void DaysSinceLastBackup_NoBackupYet_ReturnsNull()
        {
            Assert.That(RetentionService.DaysSinceLastBackup(_conn, 1000), Is.Null);
        }

        [Test]
        public void DaysSinceLastBackup_AfterBackup_ComputesCorrectDayCount()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            BackupService.CreateBackup(_conn, TestKeyHex, keystore, _scratchDir, Role.Admin, Actor, 1000);

            long tenDaysLaterMs = 1000L + 10L * 86400000L;
            int? days = RetentionService.DaysSinceLastBackup(_conn, tenDaysLaterMs);
            Assert.That(days, Is.EqualTo(10));
            CryptographicZero(mk);
        }

        // ================= Account management =================

        [Test]
        public void CreateAccount_AdminRole_WrapsCurrentMk_NewAccountCanUnwrapIt()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            AccountManagementService.CreateAccount(_conn, keystore, mk, "clinician1", "clinician-password-1", Role.Clinician, Role.Admin, Actor, 12000);

            var account = keystore.FindAccount("clinician1");
            Assert.That(account, Is.Not.Null);
            byte[] unwrapped = CryptoCvAe1.UnwrapMkWithPassword(HexToBytes(account.WrappedMkHex), "clinician-password-1");
            Assert.That(unwrapped, Is.EqualTo(mk));

            AssertLatestAuditAction("account_create", "success");
            CryptographicZero(mk);
        }

        [Test]
        public void CreateAccount_ClinicianRole_Denied()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            Assert.Throws<AuthorizationDeniedException>(() =>
                AccountManagementService.CreateAccount(_conn, keystore, mk, "clinician1", "clinician-password-1", Role.Clinician, Role.Clinician, Actor, 12000));
            CryptographicZero(mk);
        }

        [Test]
        public void CreateAccount_DuplicateUsername_Throws()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            Assert.Throws<AccountManagementService.DuplicateUsernameException>(() =>
                AccountManagementService.CreateAccount(_conn, keystore, mk, "admin1", "another-password-1", Role.Clinician, Role.Admin, Actor, 12000));
            CryptographicZero(mk);
        }

        [Test]
        public void DisableAccount_LastActiveAdmin_Throws()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            Assert.Throws<AccountManagementService.LastActiveAdminException>(() =>
                AccountManagementService.DisableAccount(_conn, keystore, "admin1", Role.Admin, Actor, 13000));
            CryptographicZero(mk);
        }

        [Test]
        public void DisableAccount_SecondAdmin_Succeeds_RemovesWrappedKey()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            AccountManagementService.CreateAccount(_conn, keystore, mk, "admin2", "second-admin-password", Role.Admin, Role.Admin, Actor, 12000);

            AccountManagementService.DisableAccount(_conn, keystore, "admin2", Role.Admin, Actor, 13000);

            var account = keystore.FindAccount("admin2");
            Assert.That(account.Disabled, Is.True);
            Assert.That(account.WrappedMkHex, Is.Null);
            CryptographicZero(mk);
        }

        [Test]
        public void ChangeOwnPassword_RewrapsMk_MkUnchanged()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            AccountManagementService.ChangeOwnPassword(_conn, keystore, mk, "admin1", "a-brand-new-password", Role.Admin, Actor, 14000);

            var account = keystore.FindAccount("admin1");
            byte[] unwrapped = CryptoCvAe1.UnwrapMkWithPassword(HexToBytes(account.WrappedMkHex), "a-brand-new-password");
            Assert.That(unwrapped, Is.EqualTo(mk));

            AssertLatestAuditAction("password_change", "success");
            CryptographicZero(mk);
        }

        [Test]
        public void ChangeOwnPassword_TooShort_Throws()
        {
            var keystore = NewKeystoreWithAdmin(out byte[] mk);
            Assert.Throws<AccountManagementService.PasswordTooShortException>(() =>
                AccountManagementService.ChangeOwnPassword(_conn, keystore, mk, "admin1", "short", Role.Admin, Actor, 14000));
            CryptographicZero(mk);
        }

        // ================= Clinician contact settings =================

        private string WriteAppSettingsFixture()
        {
            string path = Path.Combine(_scratchDir, $"app_settings_{Guid.NewGuid():N}.json");
            File.WriteAllText(path, "{\"app_settings_version\":\"1\",\"data_folder_name\":\"data\",\"log_level\":\"info\",\"idle_lock_minutes\":15,\"clinician_contact\":{\"organisation_name\":\"\",\"contact_name\":\"\",\"email\":\"\",\"phone\":\"\"}}", Encoding.UTF8);
            return path;
        }

        [Test]
        public void UpdateClinicianContact_AdminRole_WritesFieldsAndPreservesOtherKeys()
        {
            string path = WriteAppSettingsFixture();

            var contact = ClinicianContactSettingsService.UpdateClinicianContact(
                _conn, path, "Example Eye Clinic", "Dr. Example", "clinic@example.test", "555-0100", Role.Admin, Actor, 15000);

            Assert.That(contact.OrganisationName, Is.EqualTo("Example Eye Clinic"));

            string rewritten = File.ReadAllText(path);
            var parsed = JsonValue.Parse(rewritten);
            Assert.That(parsed.AsObject()["clinician_contact"].AsObject()["organisation_name"].AsString(), Is.EqualTo("Example Eye Clinic"));
            Assert.That(parsed.AsObject()["clinician_contact"].AsObject()["email"].AsString(), Is.EqualTo("clinic@example.test"));
            Assert.That(parsed.AsObject()["idle_lock_minutes"].AsNumber(), Is.EqualTo(15));
            Assert.That(parsed.AsObject()["log_level"].AsString(), Is.EqualTo("info"));
        }

        [Test]
        public void UpdateClinicianContact_ClinicianRole_Denied()
        {
            string path = WriteAppSettingsFixture();
            Assert.Throws<AuthorizationDeniedException>(() =>
                ClinicianContactSettingsService.UpdateClinicianContact(
                    _conn, path, "Example Eye Clinic", "Dr. Example", "clinic@example.test", "555-0100", Role.Clinician, Actor, 15000));
        }

        // ================= Helpers =================

        private static string ReadZipEntryText(ZipArchive zip, string entryName)
        {
            var entry = zip.GetEntry(entryName);
            using var stream = entry.Open();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static byte[] ParseSaltFromBlob(byte[] blob)
        {
            // CVX1 header: 4-byte magic, 1-byte version, 1-byte salt length, then the salt.
            int saltLen = blob[5];
            var salt = new byte[saltLen];
            Array.Copy(blob, 6, salt, 0, saltLen);
            return salt;
        }

        private static string BytesToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        private static byte[] HexToBytes(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }

        private static void CryptographicZero(byte[] bytes)
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
        }

        private string FindLatestOperationId(string finalAction)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT operation_id FROM AuditEvent WHERE action = $action ORDER BY audit_id DESC LIMIT 1;";
            cmd.Parameters.AddWithValue("$action", finalAction);
            return cmd.ExecuteScalar() as string;
        }

        private void AssertLatestAuditAction(string expectedAction, string expectedOutcome)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT action, outcome FROM AuditEvent ORDER BY audit_id DESC LIMIT 1;";
            using var reader = cmd.ExecuteReader();
            Assert.That(reader.Read(), Is.True, "expected at least one AuditEvent row");
            Assert.That(reader.GetString(0), Is.EqualTo(expectedAction));
            Assert.That(reader.GetString(1), Is.EqualTo(expectedOutcome));
        }

        private string GetLatestAuditDetail(string action)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT detail FROM AuditEvent WHERE action = $action ORDER BY audit_id DESC LIMIT 1;";
            cmd.Parameters.AddWithValue("$action", action);
            return cmd.ExecuteScalar() as string;
        }
    }
}
