using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Assessment;
using CogniVision.Core.Config;
using CogniVision.Core.Json;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Analysis;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md Step 8 (section 22) exit criteria: "Happy-path end-to-end test
    /// passes; C#/Python golden-fixture parity passes; failure paths (wrong DB key, Python
    /// killed mid-analysis, malformed or extra stdout output)." Drives a full 50-trial
    /// session through the real classification/persistence/analysis pipeline against a
    /// real encrypted database and a real `python analyze.py` subprocess -- nothing here is
    /// mocked.</summary>
    public class EndToEndVerticalSliceTests
    {
        private const string TestKeyHex = "9b4e7a1f3c6d8052e9a4b7c1d3f6e8a0b2c4d6e8f0a2c4e6b8d0f2a4c6e8b0d2";

        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static string TestDataDir =>
            Path.Combine(RepoRoot, "testdata", "step8_e2e");

        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static string PythonExe => Path.Combine(RepoRoot, "analysis", ".venv", "Scripts", "python.exe");
        private static string AnalyzeScript => Path.Combine(RepoRoot, "analysis", "analyze.py");

        private string _dbPath;
        private SqliteConnection _conn;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dbPath = Path.Combine(TestDataDir, $"e2e_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, TestKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, new IMigration[] { new Migration0001InitialSchema() });
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private static string ReadStreamingAsset(params string[] relativeParts)
        {
            var parts = new List<string> { StreamingAssetsDir };
            parts.AddRange(relativeParts);
            return File.ReadAllText(Path.Combine(parts.ToArray()));
        }

        private string BuildFullSession(out int trialCount)
        {
            string configText = ReadStreamingAsset("config", "assessment_laptop.json");
            string profileText = ReadStreamingAsset("profiles", "laptop_display_default.json");
            var config = JsonValue.Parse(configText);
            var profile = JsonValue.Parse(profileText);

            trialCount = (int)config.AsObject()["trial_count"].AsNumber();
            var regions = config.AsObject()["regions"].AsArray().Select(r => r.AsString()).ToList();
            var regionGeometry = config.AsObject()["region_geometry"].AsObject();
            double[] eccentricityRange = regionGeometry["eccentricity_range_deg"].AsArray().Select(v => v.AsNumber()).ToArray();
            double[] sizeRange = config.AsObject()["size_range_deg"].AsArray().Select(v => v.AsNumber()).ToArray();
            double[] brightnessRange = config.AsObject()["brightness_range"].AsArray().Select(v => v.AsNumber()).ToArray();
            int[] exposureRange = config.AsObject()["exposure_ms_range"].AsArray().Select(v => (int)v.AsNumber()).ToArray();
            int[] itiRange = config.AsObject()["inter_trial_interval_ms"].AsArray().Select(v => (int)v.AsNumber()).ToArray();
            double angularJitter = regionGeometry["angular_jitter_deg"].AsNumber();
            int maxConsecutive = (int)config.AsObject()["max_consecutive_same_region"].AsNumber();
            long timeoutMs = (long)config.AsObject()["timeout_ms"].AsNumber();
            long responseGraceMs = (long)config.AsObject()["response_grace_ms"].AsNumber();

            var streamForOrder = new Pcg32(42, 1);
            var counts = RegionAllocator.AllocateCounts(trialCount, regions, streamForOrder);
            var ordered = RegionAllocator.BuildOrderedList(counts, regions, streamForOrder, maxConsecutive, maxReshuffleAttempts: 100);

            var stream1 = new Pcg32(42, 1);
            var stimuli = StimulusSequenceGenerator.Generate(
                ordered, stream1, eccentricityRange, sizeRange, brightnessRange, exposureRange, itiRange, angularJitter);

            string patientId = PatientRepository.Create(_conn, "test_clinician", 1_000_000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", "test_clinician", 1_000_000);

            string configSnapshot = SessionConfigSnapshotBuilder.Build(
                configText, profile, "laptop_display_default", assessmentSeed: 42,
                catalogVersion: "1.0", assetLibraryVersion: "1.0", procgenAlgorithmVersion: "1.0",
                unityVersion: Application.unityVersion, appVersion: "0.1.0");

            string sessionId = Guid.NewGuid().ToString();

            // 4 of every 5 trials press within the exposure window (detected); the 5th has
            // no press at all (missed) -- a clean, deterministic happy-path mix.
            Func<int, long?> responseOffset = i => (i % 5 == 0) ? (long?)null : 300L;

            SessionRunner.RunHeadlessSession(
                _conn, patientId, sessionId, "laptop_display_default", configSnapshot,
                "test_clinician", 1_000_000, stimuli,
                ResponseWindowMode.ExposureOnly, responseGraceMs, timeoutMs, eccentricityRange[1], responseOffset);

            return sessionId;
        }

        [Test]
        public void HappyPath_FullSessionThroughRealAnalysis_Succeeds()
        {
            string sessionId = BuildFullSession(out int trialCount);

            var result = SessionAnalysisService.RunAndStore(
                _conn, PythonExe, AnalyzeScript, sessionId, _dbPath, TestKeyHex.ToCharArray(), timeoutSeconds: 60, nowUtcMs: 2_000_000);

            Assert.That(result.Outcome, Is.EqualTo(AnalysisOutcome.Success), result.ErrorMessage);
            Assert.That(SessionRepository.GetReportStatus(_conn, sessionId), Is.EqualTo("ok"));

            string reportJson = SessionReportRepository.GetReportJson(_conn, sessionId);
            Assert.That(reportJson, Is.Not.Null.And.Not.Empty);

            var report = JsonValue.Parse(reportJson);
            Assert.That((int)report.AsObject()["total_trials"].AsNumber(), Is.EqualTo(trialCount));
            Assert.That(report.AsObject()["regions"].AsArray().Count, Is.EqualTo(8));
            Assert.That(report.AsObject()["detection_map"].AsArray().Count, Is.EqualTo(8));

            int total = (int)report.AsObject()["total_trials"].AsNumber();
            int detected = (int)report.AsObject()["detected_trials"].AsNumber();
            int missed = (int)report.AsObject()["missed_trials"].AsNumber();
            int late = (int)report.AsObject()["late_trials"].AsNumber();
            int invalid = (int)report.AsObject()["invalid_trials"].AsNumber();
            Assert.That(total, Is.EqualTo(detected + missed + late + invalid));
        }

        [Test]
        public void WrongKey_AnalysisFails_ButSessionAndTrialsUnchanged()
        {
            string sessionId = BuildFullSession(out _);
            string statusBefore = SessionRepository.GetStatus(_conn, sessionId);
            long trialsBefore = TrialRepository.CountCommittedTrials(_conn, sessionId);

            var wrongKeyHex = new string('0', TestKeyHex.Length).ToCharArray();
            var result = SessionAnalysisService.RunAndStore(
                _conn, PythonExe, AnalyzeScript, sessionId, _dbPath, wrongKeyHex, timeoutSeconds: 60, nowUtcMs: 2_000_000);

            Assert.That(result.Outcome, Is.EqualTo(AnalysisOutcome.Failed));
            Assert.That(SessionRepository.GetReportStatus(_conn, sessionId), Is.EqualTo("failed"));

            // SPEC 2.4: "in every failure case, trials, session status, quality and mission
            // completion are unchanged."
            Assert.That(SessionRepository.GetStatus(_conn, sessionId), Is.EqualTo(statusBefore));
            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(trialsBefore));
        }

        [Test]
        public void MalformedStdout_IsRejected_SessionUnchanged()
        {
            string sessionId = BuildFullSession(out _);
            string statusBefore = SessionRepository.GetStatus(_conn, sessionId);
            long trialsBefore = TrialRepository.CountCommittedTrials(_conn, sessionId);

            string brokenScript = Path.Combine(TestDataDir, "broken_analyze.py");
            File.WriteAllText(brokenScript, "print('not json and not an envelope')\n");

            var result = SessionAnalysisService.RunAndStore(
                _conn, PythonExe, brokenScript, sessionId, _dbPath, TestKeyHex.ToCharArray(), timeoutSeconds: 60, nowUtcMs: 2_000_000);

            Assert.That(result.Outcome, Is.EqualTo(AnalysisOutcome.Failed));
            Assert.That(SessionRepository.GetReportStatus(_conn, sessionId), Is.EqualTo("failed"));
            Assert.That(SessionRepository.GetStatus(_conn, sessionId), Is.EqualTo(statusBefore));
            Assert.That(TrialRepository.CountCommittedTrials(_conn, sessionId), Is.EqualTo(trialsBefore));

            File.Delete(brokenScript);
        }

        [Test]
        public void ProcessTimeout_IsKilled_TreatedAsFailure()
        {
            string sessionId = BuildFullSession(out _);

            string slowScript = Path.Combine(TestDataDir, "slow_analyze.py");
            File.WriteAllText(slowScript, "import time\ntime.sleep(30)\n");

            var result = SessionAnalysisService.RunAndStore(
                _conn, PythonExe, slowScript, sessionId, _dbPath, TestKeyHex.ToCharArray(), timeoutSeconds: 2, nowUtcMs: 2_000_000);

            Assert.That(result.Outcome, Is.EqualTo(AnalysisOutcome.Failed));
            Assert.That(SessionRepository.GetReportStatus(_conn, sessionId), Is.EqualTo("failed"));

            File.Delete(slowScript);
        }
    }
}
