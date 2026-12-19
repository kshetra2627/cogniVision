using System;
using System.IO;
using NUnit.Framework;
using Microsoft.Data.Sqlite;
using CogniVision.Analysis.Dashboard;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 16.3/16.4: "Python analysis fails -> report_status =
    /// failed... dashboard shows live counts from Trial rows." BLOCKING BUG found 2026-12-19
    /// (HUMAN_CHECKS): clicking a session whose report failed previously did nothing at all
    /// (ClinicianAppController.ShowResultsForSession parsed a null report_json
    /// unconditionally) -- this proves the real fallback, LiveResultsFallback.cs, actually
    /// computes correct counts straight from Trial rows, with no report_json and no Python
    /// involved at all.</summary>
    public class LiveResultsFallbackTests
    {
        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "live_results_fallback"));

        private SqliteConnection _conn;
        private string _dbPath;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"test_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private static string RealConfigSnapshot()
        {
            string streamingAssetsDir = Path.Combine(UnityEngine.Application.dataPath, "StreamingAssets", "CogniVision");
            string configText = File.ReadAllText(Path.Combine(streamingAssetsDir, "config", "assessment_laptop.json"));
            // SessionConfigSnapshotBuilder wraps the raw config under a "config" key, the
            // same shape LiveResultsFallback.BuildModel parses back out -- a minimal
            // hand-built envelope is enough here since only the "bands" sub-object is read.
            return "{\"config\":" + configText + "}";
        }

        private TrialRecord NewTrial(string sessionId, long trialId, string region, string trialValidity, string responseValidity, bool detected, long? reactionTimeMs) =>
            new TrialRecord
            {
                SessionId = sessionId,
                TrialId = trialId,
                AsteroidId = $"asteroid_{trialId}", // allow-literal: synthetic test fixture id, not a SPEC value
                Region = region,
                AngleDeg = 0,
                EccentricityDeg = 10,
                XPos = 0,
                YPos = 0,
                SizeDeg = 1,
                Brightness = 0.5,
                ExposureMs = 200,
                TimeoutMs = 2000,
                StimulusOnsetTimestamp = 1000 + trialId * 3000,
                StimulusOffsetTimestamp = 1200 + trialId * 3000,
                ResponseTime = reactionTimeMs.HasValue ? 1000 + trialId * 3000 + reactionTimeMs.Value : (long?)null,
                ReactionTimeMs = reactionTimeMs,
                TrialValidity = trialValidity,
                InvalidReason = trialValidity == "invalid" ? "focus_lost" : null, // allow-literal: SPEC schema_enums.json fixed value, synthetic test fixture
                ResponseValidity = responseValidity,
                Detected = detected,
                ResponseSource = "keyboard", // allow-literal: SPEC schema_enums.json fixed value
            };

        [Test]
        public void BuildModel_RealTrialRows_ComputesCorrectLiveCounts_NoReportJsonInvolved()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, RealConfigSnapshot(), "laptop_display_default", Actor, 4);

            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 1, "U", "valid", "valid", true, 350));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 2, "U", "valid", "none", false, null));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 3, "L", "valid", "late", false, null));
            TrialRepository.InsertIdempotent(_conn, NewTrial(sessionId, 4, "L", "invalid", "none", false, null));
            // report_status stays "pending" (SessionRepository.Create's own default) -- no
            // SessionReportRepository.Insert ever runs, exactly like a real analyze.py failure.

            var model = LiveResultsFallback.BuildModel(_conn, sessionId);

            Assert.That(model, Is.Not.Null);
            Assert.That(model.Report, Is.EqualTo(ResultsDashboardViewModel.ReportBadge.Failed));
            Assert.That(model.Eye, Is.EqualTo("left"));
            Assert.That(model.TrialStats.ValidTrials, Is.EqualTo(3), "the invalid trial must be excluded, same as a real report.");
            Assert.That(model.TrialStats.DetectedTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.MissedTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.LateTrials, Is.EqualTo(1));
            Assert.That(model.TrialStats.MeanRtMs, Is.EqualTo(350));
            Assert.That(model.DirectionBars, Is.Not.Null.And.Count.EqualTo(8), "every canonical region must appear, even with zero trials.");
        }

        [Test]
        public void BuildModel_UnknownSessionId_ReturnsNull()
        {
            var model = LiveResultsFallback.BuildModel(_conn, "no-such-session");
            Assert.That(model, Is.Null);
        }
    }
}
