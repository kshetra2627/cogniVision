using System;
using System.IO;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using CogniVision.Core.Scheduling;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 19.2 (Migration0003/TrainingRegionLevelRepository) and the
    /// "levels are saved only if the session's overall quality is not invalid" rule, exercised
    /// against a real temp encrypted DB, matching PersistenceTests.cs's existing pattern
    /// (section 22 Step 14 exit criteria item d).</summary>
    public class TrainingRegionLevelPersistenceTests
    {
        private const string TestKeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_clinician";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "step14_training"));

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

        [Test]
        public void Migration0003_SetsSchemaVersionTo3()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT version FROM SchemaVersion;";
            Assert.That(Convert.ToInt32(cmd.ExecuteScalar()), Is.EqualTo(3));
        }

        [Test]
        public void GetLevel_WithNoStoredRow_DefaultsToLevel1ConsecutiveZero()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");

            Assert.That(state.Level, Is.EqualTo(1));
            Assert.That(state.ConsecutiveValidDetections, Is.EqualTo(0));
        }

        [Test]
        public void UpsertLevel_ThenGetLevel_RoundTrips()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            TrainingRegionLevelRepository.UpsertLevel(_conn, patientId, "left", "laptop_display", "UL", 2, 1, 2000);

            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");
            Assert.That(state.Level, Is.EqualTo(2));
            Assert.That(state.ConsecutiveValidDetections, Is.EqualTo(1));
        }

        [Test]
        public void UpsertLevel_CalledTwice_OverwritesRatherThanDuplicating()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            TrainingRegionLevelRepository.UpsertLevel(_conn, patientId, "left", "laptop_display", "UL", 2, 1, 2000);
            TrainingRegionLevelRepository.UpsertLevel(_conn, patientId, "left", "laptop_display", "UL", 3, 0, 3000);

            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");
            Assert.That(state.Level, Is.EqualTo(3));
            Assert.That(state.ConsecutiveValidDetections, Is.EqualTo(0));
        }

        [Test]
        public void Region_RejectsEye_NotRecorded()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            Assert.Throws<SqliteException>(() =>
            {
                using var cmd = _conn.CreateCommand();
                cmd.CommandText = @"
INSERT INTO TrainingRegionLevel (patient_id, eye, platform, region, level, consecutive_valid_detections, updated_at)
VALUES ($p, 'not_recorded', 'laptop_display', 'UL', 1, 0, 1000);";
                cmd.Parameters.AddWithValue("$p", patientId);
                cmd.ExecuteNonQuery();
            });
        }

        // ---- TrainingLevelSessionBuffer: invalid session discards level changes ----

        [Test]
        public void Buffer_CommitIfNotInvalid_WithOkQuality_WritesToRepository()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            var buffer = new TrainingLevelSessionBuffer(_conn, patientId, "left", "laptop_display");

            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected);
            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected); // levels up to 2

            bool committed = buffer.CommitIfNotInvalid("ok", 5000);

            Assert.That(committed, Is.True);
            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");
            Assert.That(state.Level, Is.EqualTo(2));
        }

        [Test]
        public void Buffer_CommitIfNotInvalid_WithInvalidQuality_DiscardsChanges_RepositoryUnchanged()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            var buffer = new TrainingLevelSessionBuffer(_conn, patientId, "left", "laptop_display");

            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected);
            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected); // would level up to 2

            bool committed = buffer.CommitIfNotInvalid("invalid", 5000);

            Assert.That(committed, Is.False);
            // Repository still has no row at all -> GetLevel falls back to the level-1 default,
            // proving the in-memory level-up was never written.
            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");
            Assert.That(state.Level, Is.EqualTo(1));
            Assert.That(state.ConsecutiveValidDetections, Is.EqualTo(0));
        }

        [Test]
        public void Buffer_WarningQuality_StillCommits_OnlyInvalidIsExcluded()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            var buffer = new TrainingLevelSessionBuffer(_conn, patientId, "left", "laptop_display");
            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected);

            bool committed = buffer.CommitIfNotInvalid("warning", 5000);

            Assert.That(committed, Is.True);
            var state = TrainingRegionLevelRepository.GetLevel(_conn, patientId, "left", "laptop_display", "UL");
            Assert.That(state.ConsecutiveValidDetections, Is.EqualTo(1));
        }

        [Test]
        public void Buffer_ProducesLevelChangeRecords_ForReportBuilder()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            var buffer = new TrainingLevelSessionBuffer(_conn, patientId, "left", "laptop_display");

            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected); // no change yet
            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidDetected); // 1 -> 2
            buffer.RecordTrial("UL", TrainingTrialOutcome.ValidMissed);   // 2 -> 1

            Assert.That(buffer.Changes.Count, Is.EqualTo(2));
            Assert.That(buffer.Changes[0].OldLevel, Is.EqualTo(1));
            Assert.That(buffer.Changes[0].NewLevel, Is.EqualTo(2));
            Assert.That(buffer.Changes[0].Reason, Is.EqualTo("two consecutive valid detections"));
            Assert.That(buffer.Changes[1].OldLevel, Is.EqualTo(2));
            Assert.That(buffer.Changes[1].NewLevel, Is.EqualTo(1));
            Assert.That(buffer.Changes[1].Reason, Is.EqualTo("missed trial"));
        }
    }
}
