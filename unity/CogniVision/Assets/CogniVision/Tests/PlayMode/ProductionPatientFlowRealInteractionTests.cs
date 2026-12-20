using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Security;
using CogniVision.Session;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>HUMAN_CHECKS 2026-12-19/20 real-build report: "only the Mission Briefing
    /// screen appears -- Welcome, How to play and Calibration are skipped"; "GET READY and
    /// a 0 stay in the centre for the whole session"; "Mission Complete says 'You flew past
    /// 0 asteroids' although targets appeared and I responded." All three were reported
    /// against the real built Player, but every existing automated proof for this flow
    /// either drove PatientFlowController in isolation (PatientFlowControllerTests.cs --
    /// never through the real production wiring a clinician's own click actually
    /// constructs) or stopped short of a full real completion (ProductionSessionController
    /// WindowModeTests.cs -- aborts before Countdown). This test drives the real
    /// `ProductionSessionController.Build()` -- the exact method the real Main scene's
    /// ClinicianAppController.BeginProductionSession calls -- through every patient-facing
    /// screen with real simulated Space presses and real elapsed time, to a real trial
    /// completion, and checks all three reports against it directly.</summary>
    public class ProductionPatientFlowRealInteractionTests
    {
        private const string Actor = "test_admin";
        private const string AdminUsername = "demo_admin";
        private const string AdminPassword = "correct-horse-battery-staple";

        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private string _tempAppRootDir;
        private string _dataDir;
        private SqliteConnection _conn;
        private Keyboard _keyboard;

        [SetUp]
        public void SetUp()
        {
            _tempAppRootDir = Path.Combine(Path.GetTempPath(), $"cv_production_patient_flow_test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempAppRootDir);
            _dataDir = Path.Combine(_tempAppRootDir, "data");
            Directory.CreateDirectory(Path.Combine(_dataDir, "config"));

            // Pre-seed a 1-trial, fast-timing copy of the real assessment config directly
            // into <data_dir>/config/ -- ProtectedConfigLoader.LoadOrInitialize only copies
            // the shipped StreamingAssets default when the data_dir file does not already
            // exist, so a file already there (with no approval record yet) is simply
            // self-healed and approved as-is (SPEC 17.8's own documented first-run-without-
            // an-approval-record path). Every other value is copied from the real shipped
            // config (same region/geometry/confirmation/quality/scenery shape this test
            // wants to exercise for real), only trial_count and the timing fields are
            // shortened so this test runs in real seconds, not tens of seconds.
            string realConfigText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "assessment_laptop.json"));
            string fastConfigText = realConfigText
                .Replace("\"trial_count\": 50", "\"trial_count\": 1")
                .Replace("\"exposure_ms_range\": [500, 1500]", "\"exposure_ms_range\": [200, 300]")
                .Replace("\"timeout_ms\": 2000", "\"timeout_ms\": 600")
                .Replace("\"inter_trial_interval_ms\": [800, 1500]", "\"inter_trial_interval_ms\": [200, 300]")
                .Replace("\"countdown_seconds\": 3", "\"countdown_seconds\": 1")
                .Replace("\"success_display_ms\": 1000", "\"success_display_ms\": 200");
            Assert.That(fastConfigText, Does.Not.Contain("\"trial_count\": 50"), "the fast-config substitution must actually have matched the real file's current text -- a SPEC config edit elsewhere would otherwise silently leave this test running the slow 50-trial default.");
            File.WriteAllText(Path.Combine(_dataDir, "config", "assessment_laptop.json"), fastConfigText);

            var (keystore, generatedMk, _) = KeystoreService.CreateFirstRun(AdminUsername, AdminPassword, 1000);
            _mk = generatedMk;
            string keyHex = BitConverter.ToString(generatedMk).Replace("-", string.Empty).ToLowerInvariant();
            _conn = EncryptedConnection.Open(Path.Combine(_dataDir, "cognivision.db"), keyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private byte[] _mk;

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            _conn?.Dispose();
            if (_tempAppRootDir != null && Directory.Exists(_tempAppRootDir)) Directory.Delete(_tempAppRootDir, true);
        }

        private IEnumerator PressSpaceOneFrame()
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
        }

        private static GameObject FindScreenRoot(ProductionSessionController controller, string screenName)
        {
            var flow = controller.GetComponentInChildren<PatientFlowController>(includeInactive: true);
            var child = flow.transform.Find(screenName);
            return child != null ? child.gameObject : null;
        }

        [UnityTest]
        public IEnumerator RealProductionSession_WalksEveryPatientScreenInOrder_ThenCompletesWithRealCounts()
        {
            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            var strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));

            var controllerObject = new GameObject("ProductionSessionController");
            var controller = controllerObject.AddComponent<ProductionSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode test run cannot guarantee real OS focus

            try
            {
                controller.Build(
                    _conn, _dataDir, StreamingAssetsDir, patientId, "left", "assessment",
                    Actor, _mk, Path.Combine(_dataDir, "cognivision.db"), strings, hasSeenTutorial: false);
                yield return null;

                var flow = controller.GetComponentInChildren<PatientFlowController>(includeInactive: true);
                Assert.That(flow, Is.Not.Null, "ProductionSessionController must build a real PatientFlowController.");

                // ---- HUMAN_CHECKS "only Mission Briefing appears" -- every screen must
                // actually be reached, in SPEC 13.1's order, through the real production
                // wiring, not skipped. ----
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Welcome), "the real session must start on Welcome.");

                yield return PressSpaceOneFrame();
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.GalaxySelection));

                yield return PressSpaceOneFrame();
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionBriefing));

                yield return PressSpaceOneFrame();
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Instructions),
                    "hasSeenTutorial is false, so Instructions ('How to play') must show, not be skipped.");

                yield return PressSpaceOneFrame();
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Calibration));

                yield return PressSpaceOneFrame(); // arms calibration success
                float waitedCalibration = 0f;
                while (flow.CurrentState == PatientFlowController.State.Calibration && waitedCalibration < 10f) // allow-literal: real-time safety cap, not a SPEC value
                {
                    yield return null;
                    waitedCalibration += Time.unscaledDeltaTime;
                }
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Countdown));

                // ---- HUMAN_CHECKS "GET READY and a 0 stay in the centre for the whole
                // session" -- the Countdown overlay must be gone, and nothing must cover
                // the fixation area, by the time the real trial engine starts. ----
                float waitedCountdown = 0f;
                var countdownRoot = FindScreenRoot(controller, "CountdownScreen");
                Assert.That(countdownRoot, Is.Not.Null);
                while (countdownRoot.activeSelf && waitedCountdown < 10f) // allow-literal: real-time safety cap, not a SPEC value
                {
                    yield return null;
                    waitedCountdown += Time.unscaledDeltaTime;
                }
                Assert.That(countdownRoot.activeSelf, Is.False,
                    "the countdown overlay must be gone once gameplay actually starts -- nothing may cover the fixation area during a trial.");

                // ---- HUMAN_CHECKS "You flew past 0 asteroids although targets appeared" --
                // insert one real completed scenery pass for THIS session (decoupled from
                // real scenery pass timing, which SceneryDirectorTests already covers on its
                // own) and confirm Mission Complete's own count reflects it, not a hardcoded
                // 0. ----
                string sessionId = QueryLatestSessionId(patientId);
                string gameplaySessionId = QueryGameplaySessionId(sessionId);
                GameplayEventRepository.Insert(_conn, new GameplayEventRecord
                {
                    GameplaySessionId = gameplaySessionId,
                    SessionId = sessionId,
                    EventType = "scenery_asteroid",
                    EventRef = "ice",
                    Direction = null,
                    Outcome = "passed",
                    Phase = "inter_trial",
                    EventTimestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    PrecedingTrialId = null,
                });

                // Never press Space during the trial itself: the 1 configured trial simply
                // times out as missed -- irrelevant to what this test checks (the overlay,
                // the screen order, and the asteroid count), and avoids needing to time a
                // press against the fast config's own exposure window.
                float waitedCompletion = 0f;
                while (controller.gameObject.activeInHierarchy && flow.CurrentState != PatientFlowController.State.MissionComplete && waitedCompletion < 20f) // allow-literal: real-time safety cap, not a SPEC value
                {
                    yield return null;
                    waitedCompletion += Time.unscaledDeltaTime;
                }
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionComplete),
                    "the real session must reach Mission Complete after its one configured trial.");

                var missionCompleteRoot = FindScreenRoot(controller, "MissionCompleteScreen");
                var flewPastText = missionCompleteRoot.transform.Find("PanelCanvas/PanelContent/FlewPast").GetComponent<TMPro.TextMeshProUGUI>();
                string expected = strings.Render("patient.mission_complete.flew_past", new Dictionary<string, object> { ["count"] = 1 });
                Assert.That(flewPastText.text, Is.EqualTo(expected),
                    "Mission Complete must show the real completed-scenery-pass count (1), not a hardcoded 0.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        private string QueryLatestSessionId(string patientId)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT session_id FROM Session WHERE patient_id = $patient_id ORDER BY started_at DESC LIMIT 1;";
            cmd.Parameters.AddWithValue("$patient_id", patientId);
            return (string)cmd.ExecuteScalar();
        }

        private string QueryGameplaySessionId(string sessionId)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT gameplay_session_id FROM GameplaySession WHERE assessment_session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return (string)cmd.ExecuteScalar();
        }
    }
}
