using System;
using System.IO;
using NUnit.Framework;
using CogniVision.Data;
using CogniVision.Data.DataManagement;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Security;
using Microsoft.Data.Sqlite;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.6: "Logs via a CvLog wrapper accepting only message-
    /// catalog ids + non-identifying parameters... patient codes, keys, passwords forbidden."
    /// The same rule must hold for exception messages, not just CvLog calls -- a generic
    /// catch-and-log path can pick up `ex.Message` without anyone deliberately choosing to
    /// echo identifying data. Each test here triggers a real exception with a real patient
    /// code/username/key character and asserts the thrown message never contains it (only a
    /// fixed, generic sentence) -- found and fixed for real 2026-12-10, see DECISIONS.md.</summary>
    public class ExceptionMessageSecurityTests
    {
        private const string TestKeyHex = "9962be60b6da7b219ed3e7b4426c24601fdaecf466d6885b8f67775d1765a320"; // allow-literal: throwaway test DB key, test data only
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "exception_message_security"));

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

        private string NewPatient()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            return patientId;
        }

        [Test]
        public void DeletionService_TypedCodeMismatch_MessageHasNoPatientCode()
        {
            string patientId = NewPatient();
            var ex = Assert.Throws<DeletionService.TypedCodeMismatchException>(() =>
                DeletionService.DeletePatientHistory(_conn, patientId, "CV-WRONGCODE", Role.Admin, Actor, 10000));
            Assert.That(ex.Message, Does.Not.Contain(patientId));
        }

        [Test]
        public void DeletionService_SessionNotFound_MessageHasNoPatientCodeOrSessionId()
        {
            string patientId = NewPatient();
            string missingSessionId = Guid.NewGuid().ToString();
            var ex = Assert.Throws<InvalidOperationException>(() =>
                DeletionService.DeleteSession(_conn, missingSessionId, patientId, patientId, Role.Admin, Actor, 10000));
            Assert.That(ex.Message, Does.Not.Contain(patientId));
            Assert.That(ex.Message, Does.Not.Contain(missingSessionId));
        }

        [Test]
        public void SessionReassignmentService_TypedCodeMismatch_MessageHasNoPatientCode()
        {
            string fromPatientId = NewPatient();
            string toPatientId = NewPatient();
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, fromPatientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);

            var ex = Assert.Throws<SessionReassignmentService.TypedCodeMismatchException>(() =>
                SessionReassignmentService.Reassign(_conn, sessionId, fromPatientId, toPatientId, "CV-WRONGCODE", Role.Clinician, Actor, 10000));
            Assert.That(ex.Message, Does.Not.Contain(toPatientId));
        }

        [Test]
        public void SessionReassignmentService_TargetPatientNotFound_MessageHasNoPatientCode()
        {
            string fromPatientId = NewPatient();
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, fromPatientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);
            string missingTargetId = "CV-DOESNOTEXIST";

            var ex = Assert.Throws<SessionReassignmentService.TargetPatientNotFoundException>(() =>
                SessionReassignmentService.Reassign(_conn, sessionId, fromPatientId, missingTargetId, missingTargetId, Role.Clinician, Actor, 10000));
            Assert.That(ex.Message, Does.Not.Contain(missingTargetId));
        }

        [Test]
        public void SessionReassignmentService_SessionNotFound_MessageHasNoPatientCodeOrSessionId()
        {
            string fromPatientId = NewPatient();
            string toPatientId = NewPatient();
            string missingSessionId = Guid.NewGuid().ToString();

            var ex = Assert.Throws<SessionReassignmentService.SessionNotFoundException>(() =>
                SessionReassignmentService.Reassign(_conn, missingSessionId, fromPatientId, toPatientId, toPatientId, Role.Clinician, Actor, 10000));
            Assert.That(ex.Message, Does.Not.Contain(fromPatientId));
            Assert.That(ex.Message, Does.Not.Contain(missingSessionId));
        }

        [Test]
        public void SessionRepository_ConsentNotRecorded_MessageHasNoPatientCode()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000); // no consent recorded
            var ex = Assert.Throws<ConsentNotRecordedException>(() =>
                SessionRepository.Create(_conn, Guid.NewGuid().ToString(), patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5));
            Assert.That(ex.Message, Does.Not.Contain(patientId));
        }

        [Test]
        public void AccountManagement_DuplicateUsername_MessageHasNoUsername()
        {
            var (keystore, mk, _) = KeystoreService.CreateFirstRun("admin_one", "correct-horse-battery", 1000);
            var ex = Assert.Throws<AccountManagementService.DuplicateUsernameException>(() =>
                AccountManagementService.CreateAccount(_conn, keystore, mk, "admin_one", "another-password-1", Role.Clinician, Role.Admin, Actor, 2000));
            Assert.That(ex.Message, Does.Not.Contain("admin_one"));
        }

        [Test]
        public void AccountManagement_AccountNotFound_MessageHasNoUsername()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("admin_one", "correct-horse-battery", 1000);
            var ex = Assert.Throws<AccountManagementService.AccountNotFoundException>(() =>
                AccountManagementService.DisableAccount(_conn, keystore, "no_such_user", Role.Admin, Actor, 2000));
            Assert.That(ex.Message, Does.Not.Contain("no_such_user"));
        }

        [Test]
        public void AccountManagement_LastActiveAdmin_MessageHasNoUsername()
        {
            var (keystore, _, _) = KeystoreService.CreateFirstRun("only_admin", "correct-horse-battery", 1000);
            var ex = Assert.Throws<AccountManagementService.LastActiveAdminException>(() =>
                AccountManagementService.DisableAccount(_conn, keystore, "only_admin", Role.Admin, Actor, 2000));
            Assert.That(ex.Message, Does.Not.Contain("only_admin"));
        }

        [Test]
        public void RecoveryKey_InvalidCharacter_MessageHasNoKeyMaterial()
        {
            string typed = "AAAAA-AAAAA-AAAAA-AAAAA-AAAAA-AAAA!"; // allow-literal: deliberately includes one invalid character ('!'), test data only
            var ex = Assert.Throws<RecoveryKey.InvalidRecoveryKeyException>(() => RecoveryKey.Normalize(typed));
            Assert.That(ex.Message, Does.Not.Contain("!"));
            Assert.That(ex.Message, Does.Not.Contain(typed));
        }

        [Test]
        public void StartupRecovery_RollbackFailed_MessageHasNoFolderPaths()
        {
            string dataDir = Path.Combine(TestDataDir, "data");
            string preRestorePath = Path.Combine(TestDataDir, "pre_restore_20261210");
            var ex = new StartupRecovery.RollbackFailedException(dataDir, preRestorePath, new IOException("simulated"));

            Assert.That(ex.Message, Does.Not.Contain(dataDir));
            Assert.That(ex.Message, Does.Not.Contain(preRestorePath));
            // The paths are still available -- deliberately -- as properties for the
            // recovery-dialog UI to display (SPEC 17.7 "shows the exact folder names").
            Assert.That(ex.DataDir, Is.EqualTo(dataDir));
            Assert.That(ex.PreRestorePath, Is.EqualTo(preRestorePath));
        }
    }
}
