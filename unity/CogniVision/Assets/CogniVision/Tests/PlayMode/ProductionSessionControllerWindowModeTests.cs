using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>User-reported fix, 2026-12-17: targets are placed by visual angle across the
    /// whole screen (SPEC 5.1), so the live session must run full screen -- a small or
    /// resizable window can cut off outer targets and lets other windows distract the
    /// patient -- and return to the ordinary windowed clinician shell when it ends. Proves
    /// the real transitions happen at the right moments via a fake IWindowModeController
    /// (the same IClock/IResponseInput/IRandom-style seam this codebase always uses for
    /// things a test can't depend on the real OS state for), not a real OS window check.</summary>
    public class ProductionSessionControllerWindowModeTests
    {
        private sealed class FakeWindowModeController : IWindowModeController
        {
            public int FullScreenCalls;
            public int WindowedCalls;
            public void SetFullScreen() => FullScreenCalls++;
            public void SetWindowed() => WindowedCalls++;
        }

        private const string KeyHex = "4c5e8c693fecd39bdcf688850cb32fc568abda52f72817adf7f4c44fd2895dad";
        private const string Actor = "test_admin";

        private static string TestDataDir =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "testdata", "production_session_window_mode"));

        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private string _dataDir;
        private SqliteConnection _conn;
        private string _dbPath;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(TestDataDir);
            _dataDir = Path.Combine(TestDataDir, $"data_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_dataDir);
            _dbPath = Path.Combine(_dataDir, "cognivision.db");
            _conn = EncryptedConnection.Open(_dbPath, KeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);
        }

        [TearDown]
        public void TearDown()
        {
            _conn?.Dispose();
            if (_dataDir != null && Directory.Exists(_dataDir)) Directory.Delete(_dataDir, true);
        }

        [UnityTest]
        public IEnumerator Build_SetsFullScreen_AbortThenDwellElapsed_SetsWindowedBeforeAborted()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);

            var strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));
            var fakeWindowMode = new FakeWindowModeController();

            var controllerObject = new GameObject("ProductionSessionController");
            var controller = controllerObject.AddComponent<ProductionSessionController>();
            controller.WindowMode = fakeWindowMode;

            bool aborted = false;
            controller.Aborted += () => aborted = true;

            try
            {
                controller.Build(
                    _conn, _dataDir, StreamingAssetsDir, patientId, "left", "assessment",
                    Actor, new byte[32], _dbPath, strings, hasSeenTutorial: true);

                Assert.That(fakeWindowMode.FullScreenCalls, Is.EqualTo(1),
                    "starting the live session must switch to full screen exactly once.");
                Assert.That(fakeWindowMode.WindowedCalls, Is.EqualTo(0),
                    "must not switch back to windowed before the session actually ends.");

                // Abort() works before the patient flow even reaches Countdown (no SessionEngine
                // constructed yet, per its own null-conditional _engine?.Abort()) -- exactly
                // what lets this test avoid simulating the full real-timing patient flow/trial
                // sequence just to prove the window-mode transition.
                controller.Abort();
                Assert.That(fakeWindowMode.WindowedCalls, Is.EqualTo(0),
                    "must not switch back to windowed until the post-session dwell elapses.");

                float waitedSeconds = 0f;
                while (!aborted && waitedSeconds < 10f)
                {
                    yield return null;
                    waitedSeconds += Time.unscaledDeltaTime;
                }

                Assert.That(aborted, Is.True, "Aborted must fire once the post-session dwell elapses.");
                Assert.That(fakeWindowMode.WindowedCalls, Is.EqualTo(1),
                    "the session ending must switch back to windowed exactly once, before Aborted fires.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
