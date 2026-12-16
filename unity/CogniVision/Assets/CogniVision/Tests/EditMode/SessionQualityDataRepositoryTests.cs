using System.IO;
using NUnit.Framework;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 13.4 Session Quality screen's real data-fetching layer --
    /// the screen (Step 13) and its aggregator (Step 13) existed, but nothing had ever
    /// queried the database for them (found while building Step 19).</summary>
    public class SessionQualityDataRepositoryTests
    {
        private const string TestKeyHex = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f809"; // allow-literal: throwaway test DB key, test data only

        private static string TestRootDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "session_quality_data_repository", System.Guid.NewGuid().ToString("N")));

        private SqliteConnection _conn;
        private string _dbPath;
        private string _patientId;
        private string _sessionId;
        private string _gameplaySessionId;

        [SetUp]
        public void SetUp()
        {
            string root = TestRootDir;
            Directory.CreateDirectory(root);
            _dbPath = Path.Combine(root, "test.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _patientId = PatientRepository.Create(_conn, "tester", 1000);
            PatientRepository.RecordConsent(_conn, _patientId, "consent-2026-10", "tester", 1000);
            _sessionId = System.Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, _sessionId, _patientId, "assessment", "left", "laptop_display", true, 1000, "{}", "laptop_display_default", "tester", 8);
            _gameplaySessionId = GameplaySessionRepository.Create(
                _conn, System.Guid.NewGuid().ToString(), _patientId, _sessionId, "lunar_frontier", "mission_01",
                "scout", "1.0", "1.0", "1.0", 42L, 1000);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private void InsertTrial(int trialId, string phase, string validity, string invalidReason)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = @"
INSERT INTO Trial (trial_id, session_id, asteroid_id, region, angle_deg, eccentricity_deg,
                    x_pos, y_pos, size_deg, brightness, exposure_ms, timeout_ms,
                    stimulus_onset_timestamp, stimulus_offset_timestamp, response_time,
                    reaction_time_ms, trial_validity, invalid_reason, response_validity,
                    detected, response_source, phase)
VALUES ($trial_id, $session_id, 'asteroid_01', 'U', 0, 3, 0, 0, 0.5, 0.5, 400, 2000,
        0, 400, NULL, NULL, $validity, $invalid_reason, 'none', 0, 'keyboard', $phase);";
            cmd.Parameters.AddWithValue("$trial_id", trialId);
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$validity", validity);
            cmd.Parameters.AddWithValue("$invalid_reason", (object)invalidReason ?? System.DBNull.Value);
            cmd.Parameters.AddWithValue("$phase", phase);
            cmd.ExecuteNonQuery();
        }

        private void InsertSessionEvent(string eventType, string phase, long timestamp)
        {
            SessionEventRepository.InsertIdempotent(_conn, new SessionEventRecord
            {
                EventUuid = System.Guid.NewGuid().ToString(),
                SessionId = _sessionId,
                Timestamp = timestamp,
                Phase = phase,
                EventType = eventType,
            });
        }

        private void InsertSceneryEvent(long endTimestamp)
        {
            GameplayEventRepository.Insert(_conn, new GameplayEventRecord
            {
                GameplaySessionId = _gameplaySessionId,
                SessionId = _sessionId,
                EventType = "scenery_asteroid",
                EventRef = "rocky",
                Outcome = "passed",
                Phase = "inter_trial",
                EventTimestamp = endTimestamp,
            });
        }

        [Test]
        public void ListTrialsForQuality_ReadsRealRows_LowFrameRateAlwaysFalse()
        {
            InsertTrial(1, "main", "valid", null);
            InsertTrial(2, "main", "invalid", "focus_lost");

            var trials = SessionQualityDataRepository.ListTrialsForQuality(_conn, _sessionId);

            Assert.That(trials.Count, Is.EqualTo(2));
            Assert.That(trials[0].TrialValidity, Is.EqualTo("valid"));
            Assert.That(trials[1].TrialValidity, Is.EqualTo("invalid"));
            Assert.That(trials[1].InvalidReason, Is.EqualTo("focus_lost"));
            Assert.That(trials[0].LowFrameRate, Is.False);
            Assert.That(trials[1].LowFrameRate, Is.False);
        }

        [Test]
        public void ListEventsForQuality_StrayPressDuringASceneryPassWindow_IsFlagged()
        {
            // Pass window is [EndMs - duration, EndMs] = [800, 1000] for a 200ms pass ending at 1000.
            InsertSceneryEvent(endTimestamp: 1000);
            InsertSessionEvent("stray_press", "inter_trial", timestamp: 900); // inside the window

            var events = SessionQualityDataRepository.ListEventsForQuality(_conn, _sessionId, sceneryPassDurationMs: 200);

            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].DuringScenery, Is.True);
            Assert.That(events[0].DuringMissionEvent, Is.False);
        }

        [Test]
        public void ListEventsForQuality_StrayPressOutsideAnySceneryPassWindow_IsNotFlagged()
        {
            InsertSceneryEvent(endTimestamp: 1000);
            InsertSessionEvent("stray_press", "inter_trial", timestamp: 500); // well before the [800,1000] window

            var events = SessionQualityDataRepository.ListEventsForQuality(_conn, _sessionId, sceneryPassDurationMs: 200);

            Assert.That(events[0].DuringScenery, Is.False);
        }

        [Test]
        public void ListEventsForQuality_FocusLoss_NeverFlaggedDuringScenery()
        {
            // Only stray_press is ever checked against scenery windows (SPEC 13.4 only names
            // "stray presses (scenery N, mission event N)").
            InsertSceneryEvent(endTimestamp: 1000);
            InsertSessionEvent("focus_lost", "trial", timestamp: 900);

            var events = SessionQualityDataRepository.ListEventsForQuality(_conn, _sessionId, sceneryPassDurationMs: 200);

            Assert.That(events[0].EventType, Is.EqualTo("focus_lost"));
            Assert.That(events[0].DuringScenery, Is.False);
        }
    }
}
