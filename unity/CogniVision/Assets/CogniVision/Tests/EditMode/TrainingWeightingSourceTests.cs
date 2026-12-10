using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.2 "Weighting source: the most recent eligible assessment
    /// session for the same patient, same eye, same platform, with quality_flag != invalid."
    /// `TrainingWeighting.ComputeWeights` (CogniVision.Core.Scheduling) is pure and already
    /// unit-tested against hand-built RegionInput lists; this class is the one that actually
    /// runs the query and reads a real stored report_json, so it needs its own real-DB
    /// tests.</summary>
    public class TrainingWeightingSourceTests
    {
        private const string TestKeyHex = "ccddeeff001122334455667788990011223344556677889900112233aabbccdd"; // allow-literal: throwaway test DB key, test data only
        private const string Actor = "test_clinician";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "training_weighting_source"));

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

        private string NewAssessmentSession(string patientId, long startedAt)
        {
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, startedAt, "{}", "laptop_display_default", Actor, 8);
            return sessionId;
        }

        [Test]
        public void FindRegionInputs_NoEligibleSession_ReturnsEmptyList()
        {
            string patientId = NewPatient();
            var inputs = TrainingWeightingSource.FindRegionInputs(_conn, patientId, "left", "laptop_display");
            Assert.That(inputs, Is.Empty);
        }

        [Test]
        public void FindRegionInputs_InvalidQualitySession_IsExcluded()
        {
            string patientId = NewPatient();
            string sessionId = NewAssessmentSession(patientId, 10_000);
            SessionRepository.Complete(_conn, sessionId, 20_000, "invalid", earlyExit: false);
            SessionReportRepository.Insert(_conn, sessionId, 20_000, "v1",
                "{\"regions\":[{\"region\":\"UL\",\"detection_rate\":0.2}]}", null);

            var inputs = TrainingWeightingSource.FindRegionInputs(_conn, patientId, "left", "laptop_display");
            Assert.That(inputs, Is.Empty, "an invalid-quality session must never be used as a training weighting source");
        }

        [Test]
        public void FindRegionInputs_EligibleSession_ReadsRatesAndConfirmationStatus()
        {
            string patientId = NewPatient();
            string sessionId = NewAssessmentSession(patientId, 10_000);
            SessionRepository.Complete(_conn, sessionId, 20_000, "ok", earlyExit: false);
            SessionReportRepository.Insert(_conn, sessionId, 20_000, "v1", @"{
                ""regions"": [
                    { ""region"": ""UL"", ""detection_rate"": 0.2 },
                    { ""region"": ""U"",  ""detection_rate"": null }
                ],
                ""confirmation_results"": {
                    ""regions"": [ { ""region"": ""UL"", ""status"": ""CONFIRMED"" } ]
                }
            }", null);

            var inputs = TrainingWeightingSource.FindRegionInputs(_conn, patientId, "left", "laptop_display");

            Assert.That(inputs.Count, Is.EqualTo(2));
            var ul = inputs.Single(r => r.Region == "UL");
            Assert.That(ul.DetectionRate, Is.EqualTo(0.2));
            Assert.That(ul.ConfirmationStatus, Is.EqualTo("CONFIRMED"));
            var u = inputs.Single(r => r.Region == "U");
            Assert.That(u.DetectionRate, Is.Null);
            Assert.That(u.ConfirmationStatus, Is.Null);
        }

        [Test]
        public void FindRegionInputs_PicksMostRecentEligibleSession_NotAnOlderOne()
        {
            string patientId = NewPatient();
            string olderSessionId = NewAssessmentSession(patientId, 10_000);
            SessionRepository.Complete(_conn, olderSessionId, 20_000, "ok", earlyExit: false);
            SessionReportRepository.Insert(_conn, olderSessionId, 20_000, "v1", "{\"regions\":[{\"region\":\"UL\",\"detection_rate\":0.9}]}", null);

            string newerSessionId = NewAssessmentSession(patientId, 30_000);
            SessionRepository.Complete(_conn, newerSessionId, 40_000, "ok", earlyExit: false);
            SessionReportRepository.Insert(_conn, newerSessionId, 40_000, "v1", "{\"regions\":[{\"region\":\"UL\",\"detection_rate\":0.1}]}", null);

            var inputs = TrainingWeightingSource.FindRegionInputs(_conn, patientId, "left", "laptop_display");

            Assert.That(inputs.Single(r => r.Region == "UL").DetectionRate, Is.EqualTo(0.1),
                "must read the most recently started eligible session's report, not an older one");
        }

        [Test]
        public void FindRegionInputs_DifferentEyeOrPlatform_IsExcluded()
        {
            string patientId = NewPatient();
            string rightEyeSessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, rightEyeSessionId, patientId, "assessment", "right", "laptop_display", true, 10_000, "{}", "laptop_display_default", Actor, 8);
            SessionRepository.Complete(_conn, rightEyeSessionId, 20_000, "ok", earlyExit: false);
            SessionReportRepository.Insert(_conn, rightEyeSessionId, 20_000, "v1", "{\"regions\":[{\"region\":\"UL\",\"detection_rate\":0.9}]}", null);

            var inputs = TrainingWeightingSource.FindRegionInputs(_conn, patientId, "left", "laptop_display");
            Assert.That(inputs, Is.Empty, "a right-eye session must never be used as the left eye's training weighting source");
        }
    }
}
