using System.IO;
using NUnit.Framework;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 13.4/16.1 step 8: "two assessment sessions of the same
    /// patient, same eye, same platform, quality != invalid, same scene_limits +
    /// target_appearance hash, mode = assessment." Real file-I/O, real temp encrypted DB.</summary>
    public class SessionComparisonRepositoryTests
    {
        private const string TestKeyHex = "1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f809"; // allow-literal: throwaway test DB key, test data only

        private static string TestRootDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "session_comparison_repository", System.Guid.NewGuid().ToString("N")));

        private SqliteConnection _conn;
        private string _dbPath;
        private string _patientId;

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
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath)) File.Delete(_dbPath);
        }

        private string CreateSession(string mode, string eye, string platform, string configSnapshot, long startedAt, string qualityFlag)
        {
            string sessionId = System.Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, _patientId, mode, eye, platform, true, startedAt, configSnapshot, "laptop_display_default", "tester", 8);
            if (qualityFlag != null)
            {
                SessionRepository.Complete(_conn, sessionId, startedAt + 1000, qualityFlag, earlyExit: false);
            }
            return sessionId;
        }

        private static string Snapshot(string sha) => $"{{\"config_sha256\":\"{sha}\"}}";

        [Test]
        public void FindsAPriorSession_SameEyePlatformConfig_QualityValid()
        {
            string prior = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 1000, "ok");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            var results = SessionComparisonRepository.FindComparableSessions(_conn, current);

            Assert.That(results.Count, Is.EqualTo(1));
            Assert.That(results[0].SessionId, Is.EqualTo(prior));
        }

        [Test]
        public void ExcludesADifferentEye()
        {
            CreateSession("assessment", "right", "laptop_display", Snapshot("aaa"), 1000, "ok");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            Assert.That(SessionComparisonRepository.FindComparableSessions(_conn, current), Is.Empty);
        }

        [Test]
        public void ExcludesADifferentConfig()
        {
            CreateSession("assessment", "left", "laptop_display", Snapshot("bbb"), 1000, "ok");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            Assert.That(SessionComparisonRepository.FindComparableSessions(_conn, current), Is.Empty);
        }

        [Test]
        public void ExcludesAnInvalidQualitySession()
        {
            CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 1000, "invalid");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            Assert.That(SessionComparisonRepository.FindComparableSessions(_conn, current), Is.Empty);
        }

        [Test]
        public void ExcludesATrainingSession()
        {
            CreateSession("training", "left", "laptop_display", Snapshot("aaa"), 1000, "ok");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            Assert.That(SessionComparisonRepository.FindComparableSessions(_conn, current), Is.Empty);
        }

        [Test]
        public void NeverOffersComparisonForATrainingSessionItself()
        {
            CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 1000, "ok");
            string current = CreateSession("training", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");

            Assert.That(SessionComparisonRepository.FindComparableSessions(_conn, current), Is.Empty);
        }

        [Test]
        public void MostRecentFirst()
        {
            CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 1000, "ok");
            string middle = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 2000, "ok");
            string newest = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 3000, "ok");
            string current = CreateSession("assessment", "left", "laptop_display", Snapshot("aaa"), 4000, "ok");

            var results = SessionComparisonRepository.FindComparableSessions(_conn, current);

            Assert.That(results.Count, Is.EqualTo(3));
            Assert.That(results[0].SessionId, Is.EqualTo(newest));
            Assert.That(results[1].SessionId, Is.EqualTo(middle));
        }
    }
}
