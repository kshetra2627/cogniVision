using System.IO;
using NUnit.Framework;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Random;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Session;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 5.3/6.1, Step 11. Real file-I/O, real temp encrypted DB,
    /// real deterministic PCG32 streams -- not mocked, same convention as every other
    /// repository test in this project.</summary>
    public class SceneryDirectorTests
    {
        private const string TestKeyHex = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f809"; // allow-literal: throwaway test DB key, test data only

        private static string TestRootDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "scenery_director", System.Guid.NewGuid().ToString("N")));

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

        private SceneryDirector.Config GenerousConfig(Transform parent) => new SceneryDirector.Config
        {
            Enabled = true,
            MaxConcurrent = 1,
            MinGapBetweenMs = 1000,
            PassDurationMs = 200,
            ClearBeforeOnsetMs = 100,
            SizeScaleRangeMin = 0.4,
            SizeScaleRangeMax = 0.7,
            Categories = new[] { "rocky", "cratered" },
            AssessmentFieldOuterEdgeDeg = 8.0,
            MaxBrightness = 0.25,
            RenderDistanceM = 5.0,
            Parent = parent,
        };

        private int CountScenerEvents()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM GameplayEvent WHERE session_id = $session_id AND event_type = 'scenery_asteroid';";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            return (int)(long)cmd.ExecuteScalar();
        }

        [Test]
        public void NeverStartsAPassThatWouldNotClearBeforeTheNextOnset()
        {
            var parent = new GameObject("Parent").transform;
            var director = new SceneryDirector(GenerousConfig(parent), new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            // pass_duration(200) + clear_before_onset(100) = 300 > nextOnsetMs(250): must not fit.
            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 250);
            director.Tick(nowMs: 50, nextOnsetMs: 250);

            Assert.That(CountScenerEvents(), Is.EqualTo(0));

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        [Test]
        public void StartsAndCompletesAPassThatFits_AndLogsExactlyOneGameplayEvent()
        {
            var parent = new GameObject("Parent").transform;
            var director = new SceneryDirector(GenerousConfig(parent), new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            // pass_duration(200) + clear_before_onset(100) = 300 <= nextOnsetMs(1000): fits.
            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 1000);
            director.Tick(nowMs: 50, nextOnsetMs: 1000);
            director.Tick(nowMs: 250, nextOnsetMs: 1000); // past EndMs (200) -- pass completes here

            Assert.That(CountScenerEvents(), Is.EqualTo(1));

            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT event_ref, outcome, phase FROM GameplayEvent WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            using var reader = cmd.ExecuteReader();
            Assert.That(reader.Read(), Is.True);
            string category = reader.GetString(0);
            Assert.That(category == "rocky" || category == "cratered", Is.True);
            Assert.That(reader.GetString(1), Is.EqualTo("passed"));
            Assert.That(reader.GetString(2), Is.EqualTo("inter_trial"));

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        [Test]
        public void RespectsMaxConcurrent_NeverStartsASecondPassWhileOneIsActive()
        {
            var parent = new GameObject("Parent").transform;
            var cfg = GenerousConfig(parent);
            cfg.MinGapBetweenMs = 0; // isolate the MaxConcurrent rule from the min-gap rule
            var director = new SceneryDirector(cfg, new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 100000);
            // Still mid-flight (EndMs=200): Tick before completion must not start a second pass.
            director.Tick(nowMs: 50, nextOnsetMs: 100000);
            director.Tick(nowMs: 100, nextOnsetMs: 100000);

            Assert.That(CountScenerEvents(), Is.EqualTo(0)); // the one active pass has not completed yet

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        [Test]
        public void RespectsMinGapBetweenMs_NoSecondPassImmediatelyAfterTheFirstCompletes()
        {
            var parent = new GameObject("Parent").transform;
            var cfg = GenerousConfig(parent);
            cfg.MinGapBetweenMs = 5000;
            var director = new SceneryDirector(cfg, new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 100000);
            director.Tick(nowMs: 250, nextOnsetMs: 100000); // first pass completes (started at 0, 200ms duration)
            Assert.That(CountScenerEvents(), Is.EqualTo(1));

            director.Tick(nowMs: 300, nextOnsetMs: 100000); // only 300ms since last start, gap requires 5000ms
            Assert.That(CountScenerEvents(), Is.EqualTo(1), "a second pass must not start before min_gap_between_ms has elapsed since the last pass started");

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        [Test]
        public void OnTrialStarted_DiscardsAnyInFlightPass_WithoutLoggingAGameplayEvent()
        {
            var parent = new GameObject("Parent").transform;
            var director = new SceneryDirector(GenerousConfig(parent), new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 100000);
            director.Tick(nowMs: 50, nextOnsetMs: 100000); // still mid-flight, EndMs=200

            director.OnTrialStarted(); // SPEC 5.3 rule 1 defensive guarantee

            Assert.That(CountScenerEvents(), Is.EqualTo(0), "a pass aborted mid-flight is discarded, never logged as a completed 'passed' GameplayEvent");

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        // SPEC 11.8/2.3: "Assessment field = the annulus from central_exclusion_deg to
        // eccentricity_range_deg[1] + size_range_deg[1]/2", and scenery asteroids are
        // explicitly listed as content outside that field -- never overlapping where a
        // target could appear.
        [Test]
        public void EveryPass_IsPlacedOutsideTheAssessmentField_NeverInsideIt()
        {
            var parent = new GameObject("Parent").transform;
            var cfg = GenerousConfig(parent);
            cfg.MinGapBetweenMs = 0;
            var director = new SceneryDirector(cfg, new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            long now = 0;
            for (int i = 0; i < 30; i++)
            {
                director.OnInterTrialStarted(now, nextOnsetMs: now + 100000);
                if (director.DebugLastPassStartEccentricityDeg.HasValue)
                {
                    Assert.That(director.DebugLastPassStartEccentricityDeg.Value, Is.GreaterThanOrEqualTo(cfg.AssessmentFieldOuterEdgeDeg));
                    Assert.That(director.DebugLastPassEndEccentricityDeg.Value, Is.GreaterThanOrEqualTo(cfg.AssessmentFieldOuterEdgeDeg));
                }
                now += cfg.PassDurationMs + cfg.ClearBeforeOnsetMs + 10; // force each pass to complete before the next OnInterTrialStarted draw
                director.Tick(now, nextOnsetMs: now + 100000);
            }

            Assert.That(director.DebugLastPassStartEccentricityDeg.HasValue, Is.True, "no pass ever actually started -- this test proves nothing if that's the case");

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }

        [Test]
        public void NeverStartsAnythingWhenDisabled()
        {
            var parent = new GameObject("Parent").transform;
            var cfg = GenerousConfig(parent);
            cfg.Enabled = false;
            var director = new SceneryDirector(cfg, new Pcg32(1, 2), new Pcg32(1, 3), _conn, _sessionId, _gameplaySessionId);

            director.OnInterTrialStarted(nowMs: 0, nextOnsetMs: 100000);
            director.Tick(nowMs: 250, nextOnsetMs: 100000);

            Assert.That(CountScenerEvents(), Is.EqualTo(0));

            director.Dispose();
            Object.DestroyImmediate(parent.gameObject);
        }
    }
}
