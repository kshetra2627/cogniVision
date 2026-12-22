using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Security;
using CogniVision.Session.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS 2026-12-19: "no '- -' placeholders anywhere." A freshly created
    /// session has no QualityFlag yet (it is only ever computed once analysis finishes) --
    /// the session-list row composed that value straight next to this line's own " - "
    /// field separators, so a null QualityFlag rendered a literal doubled dash
    /// ("quality - - report pending"), exactly the artifact reported. Fixed by using a real
    /// "pending" word in place of the bare fallback dash.</summary>
    public class PatientDetailControllerTests
    {
        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "patient_detail_controller"));

        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue DesignTokens() => JsonValue.Parse(@"{
            ""colors"": {
                ""panel-navy"": { ""fill"": ""#0d1530"", ""border"": ""#1e2b52"" },
                ""text-primary-dark"": ""#ffffff"",
                ""text-secondary"": ""#7f8db3"",
                ""accent-blue"": { ""glow"": ""#4fb3ff"", ""solid"": ""#2563eb"" },
                ""band-higher"": ""#33d17a"", ""band-mixed"": ""#f0c419"", ""band-lower"": ""#f0554a"", ""band-none"": ""#b8c0d6""
            }
        }");

        private string _dataDir;
        private SqliteConnection _conn;
        private GameObject _gameObject;
        private PatientDetailController _controller;
        private StringTable _strings;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dataDir = Path.Combine(TestDataDir, $"data_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_dataDir);
            _conn = EncryptedConnection.Open(Path.Combine(_dataDir, "cognivision.db"), KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
            _strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));

            _gameObject = new GameObject("PatientDetailUnderTest");
            _controller = _gameObject.AddComponent<PatientDetailController>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            _conn?.Dispose();
            if (_dataDir != null && Directory.Exists(_dataDir)) Directory.Delete(_dataDir, true);
        }

        [Test]
        public void SessionRow_NullQualityFlag_NeverRendersDoubleDash()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);

            _controller.Build(_strings, DesignTokens(), _conn, patientId, Role.Clinician, Actor);

            var rows = _gameObject.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text).ToList();
            Assert.That(rows.Any(r => r.Contains("- -")), Is.False, "no row should contain a doubled dash placeholder");
            Assert.That(rows.Any(r => r.Contains(_strings.GetRaw("patient_detail.quality_pending"))), Is.True, "the session row should show a real word for a not-yet-computed quality flag");
        }

        /// <summary>HUMAN_CHECKS bug fix, 2026-12-21: "'View results' must not appear on
        /// discarded or incomplete sessions; show their status instead."</summary>
        [Test]
        public void SessionRow_CompleteStatus_ShowsViewResultsButton()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);
            SessionRepository.Complete(_conn, sessionId, 3000, "ok", earlyExit: false);

            _controller.Build(_strings, DesignTokens(), _conn, patientId, Role.Clinician, Actor);

            var buttonLabels = _gameObject.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Select(t => t.text).ToList();
            Assert.That(buttonLabels, Has.Member(_strings.GetRaw("patient_detail.view_results_button")));
        }

        [TestCase("running", "patient_detail.session_status_running")]
        [TestCase("incomplete", "patient_detail.session_status_incomplete")]
        [TestCase("discarded", "patient_detail.session_status_discarded")]
        public void SessionRow_NonCompleteStatus_HidesViewResultsButton_ShowsStatusInstead(string status, string expectedStatusKey)
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            string sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(_conn, sessionId, patientId, "assessment", "left", "laptop_display", true, 2000, "{}", "laptop_display_default", Actor, 5);
            switch (status)
            {
                case "incomplete": SessionRepository.MarkIncompleteAfterCrash(_conn, sessionId, 2500); break;
                case "discarded": SessionRepository.Discard(_conn, sessionId); break;
                // "running" needs no further call -- SessionRepository.Create's own default.
            }

            _controller.Build(_strings, DesignTokens(), _conn, patientId, Role.Clinician, Actor);

            var texts = _gameObject.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Select(t => t.text).ToList();
            Assert.That(texts, Has.No.Member(_strings.GetRaw("patient_detail.view_results_button")),
                $"a {status} session must never show a 'View results' button");
            Assert.That(texts, Has.Member(_strings.GetRaw(expectedStatusKey)),
                $"a {status} session must show its real status instead of the button");
        }
    }
}
