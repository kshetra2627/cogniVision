using System;
using System.IO;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Core.Json;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.7 "[v2.13]": an export's per-session report gains a
    /// "visit_screening" field, computed by the exact same `ReportStatistics.ComputeVisitScreening`
    /// the Results Dashboard uses, when a fellow-eye assessment session exists within
    /// `screening.&lt;platform&gt;.visit_window_hours`. Real temp encrypted DB, same pattern
    /// as `DataManagementTests`/`PersistenceTests`.</summary>
    public class ExportVisitScreeningAugmenterTests
    {
        private const string TestKeyHex = "aabbccddeeff001122334455667788990011223344556677889900112233aabb";
        private const string Actor = "test_clinician";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "export_visit_screening"));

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

        private const string ConfigSnapshotWithScreening =
            "{\"config\":{\"screening\":{\"laptop_display\":{\"between_eye_diff_min\":0.20,\"visit_window_hours\":24}}}}"; // allow-literal: realistic config_snapshot fragment mirroring assessment_laptop.json's own values, test data only

        private string NewPatient()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            return patientId;
        }

        private string NewSession(string patientId, string eye, long startedAt, string configSnapshot = ConfigSnapshotWithScreening)
        {
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", eye, "laptop_display", true, startedAt, configSnapshot, "laptop_display_default", Actor, 50);
            return sessionId;
        }

        private static string Report(string result, decimal overallRate) =>
            $"{{\"overall_detection_rate\":{overallRate},\"screening\":{{\"result\":\"{result}\",\"reasons\":[]}}}}"; // allow-literal: minimal realistic report_json fragment, test data only

        [Test]
        public void Augment_FellowEyeWithinWindow_AddsVisitScreeningField()
        {
            string patientId = NewPatient();
            string leftId = NewSession(patientId, "left", startedAt: 10_000);
            string rightId = NewSession(patientId, "right", startedAt: 10_000 + 3_600_000); // 1 hour later, within the 24h window

            SessionReportRepository.Insert(_conn, leftId, 20_000, "v1", Report("FURTHER_TESTS_RECOMMENDED", 0.5m), null);
            SessionReportRepository.Insert(_conn, rightId, 20_000, "v1", Report("NO_FURTHER_TESTS_INDICATED", 0.95m), null);

            string leftReportJson = SessionReportRepository.GetReportJson(_conn, leftId);
            string augmented = ExportVisitScreeningAugmenter.Augment(_conn, leftId, leftReportJson);

            var parsed = JsonValue.Parse(augmented);
            Assert.That(parsed.TryGet("visit_screening", out var visit), Is.True);
            Assert.That(visit.AsObject()["result"].AsString(), Is.EqualTo("FURTHER_TESTS_RECOMMENDED"));
        }

        [Test]
        public void Augment_NoFellowEyeSession_ReturnsReportUnchanged()
        {
            string patientId = NewPatient();
            string leftId = NewSession(patientId, "left", startedAt: 10_000);
            SessionReportRepository.Insert(_conn, leftId, 20_000, "v1", Report("NO_FURTHER_TESTS_INDICATED", 0.9m), null);

            string reportJson = SessionReportRepository.GetReportJson(_conn, leftId);
            string result = ExportVisitScreeningAugmenter.Augment(_conn, leftId, reportJson);

            Assert.That(result, Is.EqualTo(reportJson));
        }

        [Test]
        public void Augment_FellowEyeOutsideWindow_ReturnsReportUnchanged()
        {
            string patientId = NewPatient();
            string leftId = NewSession(patientId, "left", startedAt: 10_000);
            string rightId = NewSession(patientId, "right", startedAt: 10_000 + 25L * 3_600_000); // 25 hours later, outside the 24h window

            SessionReportRepository.Insert(_conn, leftId, 20_000, "v1", Report("NO_FURTHER_TESTS_INDICATED", 0.9m), null);
            SessionReportRepository.Insert(_conn, rightId, 20_000, "v1", Report("NO_FURTHER_TESTS_INDICATED", 0.9m), null);

            string reportJson = SessionReportRepository.GetReportJson(_conn, leftId);
            string result = ExportVisitScreeningAugmenter.Augment(_conn, leftId, reportJson);

            Assert.That(result, Is.EqualTo(reportJson));
        }

        [Test]
        public void Augment_TrainingSessionWithNoScreeningBlock_ReturnsReportUnchanged()
        {
            string patientId = NewPatient();
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "training", "left", "laptop_display", true, 10_000, ConfigSnapshotWithScreening, "laptop_display_default", Actor, 50);
            string reportJson = "{\"trials_per_region\":{}}"; // allow-literal: minimal training-report shape (no screening block), test data only
            SessionReportRepository.Insert(_conn, sessionId, 20_000, "v1", reportJson, null);

            string result = ExportVisitScreeningAugmenter.Augment(_conn, sessionId, reportJson);

            Assert.That(result, Is.EqualTo(reportJson));
        }
    }
}
