using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Microsoft.Data.Sqlite;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Security;
using CogniVision.UI.Clinician;

namespace CogniVision.Tests.EditMode
{
    /// <summary>Wired 2026-12-17 (see DECISIONS.md "Export/Backup wiring"): Settings' Export
    /// button goes through ExportSettingsViewModel, not ExportService directly, so this
    /// view-model's own error-to-ActionResult mapping is what the real UI actually shows.
    /// ExportService.CreateEncryptedExport/CreatePlaintextExport deliberately throw their
    /// password/confirmation-mismatch exceptions outside their own internal try block (see
    /// DataManagementTests.cs's own CreateEncryptedExport_PasswordMismatch_Throws test) -- the
    /// bug this view-model fixes is that, unlike every sibling view-model in
    /// SettingsViewModels.cs, it did not catch those exceptions at all, so a real Settings
    /// screen click would have thrown out of the button handler instead of showing an error
    /// message (CLAUDE.md §14.6: "every button wired with success and error messages").</summary>
    public class ExportSettingsViewModelTests
    {
        private const string TestKeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "export_settings_viewmodel"));

        private SqliteConnection _conn;
        private string _dbPath;
        private string _scratchDir;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"test_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _scratchDir = Path.Combine(TestDataDir, $"scratch_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_scratchDir);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
            if (_scratchDir != null && Directory.Exists(_scratchDir)) Directory.Delete(_scratchDir, true);
        }

        private string NewPatientWithSession()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);
            return patientId;
        }

        [Test]
        public void CreateEncryptedExport_RealFileWritten_ActionResultOk()
        {
            string patientId = NewPatientWithSession();
            var viewModel = new ExportSettingsViewModel(_conn, Role.Clinician, Actor, TestDataDir);

            var sessionIds = new List<string>();
            foreach (var row in SessionRepository.ListForPatient(_conn, patientId)) sessionIds.Add(row.SessionId);

            var result = viewModel.CreateEncryptedExport(sessionIds, "export-password-1", "export-password-1", _scratchDir, 5000);

            Assert.That(result.Success, Is.True, result.Message);
            Assert.That(File.Exists(result.Message), Is.True); // allow-literal: ActionResult.Ok's message carries the written file's path, by this view-model's own convention
        }

        [Test]
        public void CreateEncryptedExport_PasswordMismatch_NeverThrows_ReturnsFailResult()
        {
            NewPatientWithSession();
            var viewModel = new ExportSettingsViewModel(_conn, Role.Clinician, Actor, TestDataDir);

            ActionResult result = null;
            Assert.DoesNotThrow(() =>
                result = viewModel.CreateEncryptedExport(new List<string> { "irrelevant" }, "password-one", "password-two", _scratchDir, 5000));

            Assert.That(result.Success, Is.False);
            Assert.That(Directory.GetFiles(_scratchDir), Is.Empty);
        }

        [Test]
        public void CreatePlaintextExport_ClinicianRole_NeverThrows_ReturnsFailResult()
        {
            string patientId = NewPatientWithSession();
            var viewModel = new ExportSettingsViewModel(_conn, Role.Clinician, Actor, TestDataDir);

            var sessionIds = new List<string>();
            foreach (var row in SessionRepository.ListForPatient(_conn, patientId)) sessionIds.Add(row.SessionId);

            ActionResult result = null;
            Assert.DoesNotThrow(() =>
                result = viewModel.CreatePlaintextExport(sessionIds, _scratchDir, "EXPORT PLAINTEXT", 6000));

            Assert.That(result.Success, Is.False);
        }

        [Test]
        public void CreatePlaintextExport_AdminRole_TypedConfirmationMismatch_NeverThrows_ReturnsFailResult()
        {
            string patientId = NewPatientWithSession();
            var viewModel = new ExportSettingsViewModel(_conn, Role.Admin, Actor, TestDataDir);

            var sessionIds = new List<string>();
            foreach (var row in SessionRepository.ListForPatient(_conn, patientId)) sessionIds.Add(row.SessionId);

            ActionResult result = null;
            Assert.DoesNotThrow(() =>
                result = viewModel.CreatePlaintextExport(sessionIds, _scratchDir, "wrong phrase", 6000));

            Assert.That(result.Success, Is.False);
            Assert.That(Directory.GetFiles(_scratchDir), Is.Empty);
        }
    }
}
