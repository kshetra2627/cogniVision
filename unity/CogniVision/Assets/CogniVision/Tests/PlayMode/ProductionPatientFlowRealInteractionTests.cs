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
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;
using CogniVision.Core.Strings;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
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
        private string _originalCurrentDirectory;

        [SetUp]
        public void SetUp()
        {
            // HUMAN_CHECKS 2026-12-20: "find why analysis fails in the built player" --
            // the real bug was resolving analysis.python_path/script_path relative to
            // whatever directory happened to be the Player process's current directory,
            // never guaranteed to be Builds/Windows/. Deliberately pointing this test
            // process's own current directory somewhere unrelated proves the fix
            // (AnalysisPathResolver, anchored at Application.dataPath) is actually
            // independent of it, not merely untested.
            _originalCurrentDirectory = Environment.CurrentDirectory;
            Environment.CurrentDirectory = Path.GetTempPath();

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
            Environment.CurrentDirectory = _originalCurrentDirectory;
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
                var fixation = controller.GetComponentInChildren<FixationTarget>(includeInactive: true);
                Assert.That(fixation, Is.Not.Null);

                // ---- HUMAN_CHECKS "only Mission Briefing appears" -- every screen must
                // actually be reached, in SPEC 13.1's order, through the real production
                // wiring, not skipped. ----
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Welcome), "the real session must start on Welcome.");
                Assert.That(fixation.gameObject.activeSelf, Is.False,
                    "HUMAN_CHECKS: the fixation crosshair must not cover patient-menu screens like Welcome.");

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
                yield return null; // one frame for ProductionSessionController.Update() to sync Fixation visibility
                Assert.That(fixation.gameObject.activeSelf, Is.True,
                    "HUMAN_CHECKS: the fixation crosshair must be visible once Countdown/gameplay starts (SPEC 13.4 'central fixation always visible').");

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
                while (controller.gameObject.activeInHierarchy && flow.CurrentState != PatientFlowController.State.MissionComplete && waitedCompletion < 30f) // allow-literal: real-time safety cap -- generous because this now also waits for a real analyze.py subprocess (venv startup + imports), not a SPEC value
                {
                    yield return null;
                    waitedCompletion += Time.unscaledDeltaTime;
                }
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionComplete),
                    "the real session must reach Mission Complete after its one configured trial.");
                yield return null; // one frame for ProductionSessionController.Update() to sync Fixation visibility against the new state

                var missionCompleteRoot = FindScreenRoot(controller, "MissionCompleteScreen");
                var flewPastText = missionCompleteRoot.transform.Find("PanelCanvas/PanelContent/FlewPast").GetComponent<TMPro.TextMeshProUGUI>();
                string expected = strings.Render("patient.mission_complete.flew_past", new Dictionary<string, object> { ["count"] = 1 });
                Assert.That(flewPastText.text, Is.EqualTo(expected),
                    "Mission Complete must show the real completed-scenery-pass count (1), not a hardcoded 0.");
                Assert.That(fixation.gameObject.activeSelf, Is.False,
                    "HUMAN_CHECKS: the fixation crosshair must not overlap Mission Complete's own text.");

                // ---- HUMAN_CHECKS 2026-12-20: "every session says Report: Failed in the
                // built app." SessionEngine.Complete() calls SessionAnalysisService.RunAndStore
                // synchronously BEFORE Completed fires (so MissionComplete already showing,
                // above, means the real analyze.py subprocess has already finished) -- this
                // proves the real production path, with Environment.CurrentDirectory
                // deliberately pointed somewhere unrelated to simulate "launched a different
                // way than expected" (SetUp below), still resolves analysis.python_path/
                // script_path correctly and gets a real report, not report_status = "failed". ----
                Assert.That(QueryReportStatus(sessionId), Is.EqualTo("ok"),
                    "analysis must succeed in the real production path (ProductionSessionController.Build()), " +
                    "with the process's current directory pointed somewhere unrelated to Builds/Windows/ -- " +
                    "report_status must never be 'failed' just because of where the exe happened to be launched from.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        /// <summary>HUMAN_CHECKS 2026-12-22: "a normal main phase gave 58% detected, but
        /// EVERY confirmation and control trial was missed." Drives the real production flow
        /// (ProductionSessionController.Build(), the same method a clinician's own START
        /// click constructs) through a full main phase designed to flag exactly one region,
        /// then responds to every single confirmation and control target, and asserts every
        /// one of them is stored as detected = true with the right phase -- proving the
        /// rendering, classification and per-trial logging are correct when the patient
        /// actually responds. This also exercises the SPEC 18.2 step 5 transition screen
        /// fix (SessionEngine.ConfirmationPhaseStarting/Ended, newly wired in
        /// ProductionSessionController.StartGameplay()): before this fix, nothing ever told
        /// the patient new trials were starting, which is the most likely real explanation
        /// for the reported 0% confirmation/control detection rate.</summary>
        [UnityTest]
        public IEnumerator RealProductionSession_RespondsToEveryConfirmationAndControlTarget_AllCountedDetected()
        {
            const uint seed = 12345; // allow-literal: fixed test seed so the main-phase region order is known in advance, not a SPEC value
            const int trialCount = 16; // allow-literal: 2 per region (8 regions), enough to flag exactly one region deterministically, not a SPEC value
            const int maxConsecutive = 2;
            var regions = new List<string> { "UL", "U", "UR", "R", "BR", "B", "BL", "L" };
            const string regionToFlag = "U"; // allow-literal: arbitrary single region left undetected on purpose, not a SPEC value

            // Replicates ProductionSessionController's own main-phase region draw exactly
            // (same functions, same seed) so this test knows ahead of time which of the 16
            // main trials is "U", without guessing or duplicating stimulus-generation logic.
            var orderStream = new Pcg32(seed, 1);
            var counts = RegionAllocator.AllocateCounts(trialCount, regions, orderStream);
            var orderedRegions = RegionAllocator.BuildOrderedList(counts, regions, orderStream, maxConsecutive, maxReshuffleAttempts: 100);
            Assert.That(orderedRegions.FindAll(r => r == regionToFlag).Count, Is.EqualTo(2),
                "this test's own precomputed region order must match what production will actually draw -- 2 trials for the flagged region out of 16 total, 8 regions.");

            string patientId = PatientRepository.Create(_conn, Actor, 1000);
            PatientRepository.RecordConsent(_conn, patientId, "consent-2026-10", Actor, 1000);
            var strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));

            string realConfigText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "assessment_laptop.json"));
            string fastConfigText = realConfigText
                .Replace("\"random_seed\": null", $"\"random_seed\": {seed}")
                .Replace("\"trial_count\": 50", $"\"trial_count\": {trialCount}")
                .Replace("\"exposure_ms_range\": [500, 1500]", "\"exposure_ms_range\": [200, 300]")
                .Replace("\"timeout_ms\": 2000", "\"timeout_ms\": 600")
                .Replace("\"inter_trial_interval_ms\": [800, 1500]", "\"inter_trial_interval_ms\": [200, 300]")
                .Replace("\"countdown_seconds\": 3", "\"countdown_seconds\": 1")
                .Replace("\"success_display_ms\": 1000", "\"success_display_ms\": 200")
                .Replace("\"transition_display_ms\": 2500", "\"transition_display_ms\": 50");
            Assert.That(fastConfigText, Does.Not.Contain("\"trial_count\": 50").Or.Contain($"\"trial_count\": {trialCount}"));
            File.WriteAllText(Path.Combine(_dataDir, "config", "assessment_laptop.json"), fastConfigText);

            var controllerObject = new GameObject("ProductionSessionController");
            var controller = controllerObject.AddComponent<ProductionSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true;

            try
            {
                controller.Build(
                    _conn, _dataDir, StreamingAssetsDir, patientId, "left", "assessment",
                    Actor, _mk, Path.Combine(_dataDir, "cognivision.db"), strings, hasSeenTutorial: true);
                yield return null;

                var flow = controller.GetComponentInChildren<PatientFlowController>(includeInactive: true);
                var target = controller.GetComponentInChildren<TargetAsteroidPlaceholder>(includeInactive: true);
                Assert.That(flow, Is.Not.Null);
                Assert.That(target, Is.Not.Null);

                // Walk through every patient-menu screen once (same real production wiring as
                // the other test in this file), reaching gameplay.
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Welcome));
                yield return PressSpaceOneFrame(); // Welcome -> Galaxy Selection
                yield return PressSpaceOneFrame(); // Galaxy Selection -> Mission Briefing
                yield return PressSpaceOneFrame(); // Mission Briefing -> Calibration (hasSeenTutorial: true skips Instructions)
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Calibration));
                yield return PressSpaceOneFrame(); // arms calibration success
                float waitedCalibration = 0f;
                while (flow.CurrentState == PatientFlowController.State.Calibration && waitedCalibration < 10f)
                {
                    yield return null;
                    waitedCalibration += Time.unscaledDeltaTime;
                }
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.Countdown));

                // ---- Respond to every main trial except the two deliberately-missed
                // "U" trials, then respond to EVERY confirmation and control trial. Detected
                // by polling TargetAsteroidPlaceholder's own active flag each frame -- the
                // exact moment it turns on is the exact moment a new trial's exposure window
                // starts (SessionEngine.StartTrial()), so pressing in that same frame is well
                // inside even this fast config's 200-300 ms exposure window. ----
                bool wasActive = false;
                int trialsSeen = 0;
                bool sawConfirmationPhaseStartScreen = false;
                float safety = 0f;
                const int expectedConfirmationTrials = 4; // allow-literal: confirmation.trials_per_region default, one flagged region
                const int expectedControlTrials = 4; // allow-literal: confirmation.control_trials default
                int expectedTotalTrials = trialCount + expectedConfirmationTrials + expectedControlTrials;

                while (trialsSeen < expectedTotalTrials && safety < 90f) // allow-literal: real-time safety cap, not a SPEC value
                {
                    yield return null;
                    safety += Time.unscaledDeltaTime;

                    if (flow.CurrentState == PatientFlowController.State.ConfirmationPhaseStart)
                    {
                        sawConfirmationPhaseStartScreen = true;
                    }

                    bool isActive = target.gameObject.activeSelf;
                    if (isActive && !wasActive)
                    {
                        bool isMainTrial = trialsSeen < trialCount;
                        bool shouldPress = !isMainTrial || orderedRegions[trialsSeen] != regionToFlag;
                        if (shouldPress)
                        {
                            // A single QueueStateEvent pulse is not always reliably delivered
                            // in this batch-mode environment (LiveSessionControllerTests.cs's
                            // own comment on the exact same quirk: "every simulated key press
                            // was once silently dropped") -- pressing repeatedly while the
                            // target stays active (its own exposure window) makes delivery
                            // reliable without risking a press landing in the NEXT trial.
                            float pressWindow = 0f;
                            while (target.gameObject.activeSelf && pressWindow < 1f) // allow-literal: real-time safety cap well under this fast config's exposure, not a SPEC value
                            {
                                yield return PressSpaceOneFrame();
                                pressWindow += Time.unscaledDeltaTime;
                            }
                        }
                        trialsSeen++;
                    }
                    wasActive = isActive;
                }

                Assert.That(trialsSeen, Is.EqualTo(expectedTotalTrials),
                    "every main, confirmation and control trial must actually present a target within the safety window.");
                Assert.That(sawConfirmationPhaseStartScreen, Is.True,
                    "SPEC 18.2 step 5: the 'A few more targets.' transition screen must actually show once between the main phase and the confirmation phase.");

                float waitedCompletion = 0f;
                while (flow.CurrentState != PatientFlowController.State.MissionComplete && waitedCompletion < 30f)
                {
                    yield return null;
                    waitedCompletion += Time.unscaledDeltaTime;
                }
                Assert.That(flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionComplete));

                string sessionId = QueryLatestSessionId(patientId);

                // Logged before the strict assertions below so a future failure's cause is
                // immediately visible in the test log: whether this test's own press
                // mechanism worked at all (main trials), separately from whether
                // confirmation/control trials specifically are classified correctly.
                int mainDetected = CountTrials(sessionId, "main", detected: true);
                int mainMissed = CountTrials(sessionId, "main", detected: false);
                int confirmationDetected = CountTrials(sessionId, "confirmation", detected: true);
                int confirmationMissed = CountTrials(sessionId, "confirmation", detected: false);
                int controlDetected = CountTrials(sessionId, "control", detected: true);
                int controlMissed = CountTrials(sessionId, "control", detected: false);
                UnityEngine.Debug.Log($"[diagnostic] main detected={mainDetected} missed={mainMissed}; " +
                    $"confirmation detected={confirmationDetected} missed={confirmationMissed}; " +
                    $"control detected={controlDetected} missed={controlMissed}");

                Assert.That(mainMissed, Is.EqualTo(2),
                    "exactly the two deliberately-unanswered 'U' main trials should be missed.");
                Assert.That(mainDetected, Is.EqualTo(trialCount - 2),
                    "every main trial this test actually pressed for must be counted as detected -- proves this test's own press mechanism works at all.");

                // ---- The core assertion: every confirmation/control target this test
                // actually responded to must be stored as detected. ----
                Assert.That(confirmationDetected, Is.EqualTo(expectedConfirmationTrials),
                    "every confirmation trial must be counted as detected when the patient actually responds.");
                Assert.That(confirmationMissed, Is.EqualTo(0),
                    "no confirmation trial should be missed in this test -- every one was responded to.");
                Assert.That(controlDetected, Is.EqualTo(expectedControlTrials),
                    "every control trial must be counted as detected when the patient actually responds.");
                Assert.That(controlMissed, Is.EqualTo(0),
                    "no control trial should be missed in this test -- every one was responded to.");

                // ---- Per-trial log includes confirmation/control trials with their phase
                // (HUMAN_CHECKS 2026-12-22 item 1's explicit ask). ----
                var trialLog = TrialRepository.ListForTrialLog(_conn, sessionId);
                Assert.That(trialLog.Count, Is.EqualTo(expectedTotalTrials));
                Assert.That(trialLog.FindAll(t => t.Phase == "confirmation").Count, Is.EqualTo(expectedConfirmationTrials));
                Assert.That(trialLog.FindAll(t => t.Phase == "control").Count, Is.EqualTo(expectedControlTrials));
                Assert.That(trialLog.FindAll(t => t.Phase == "confirmation" || t.Phase == "control").TrueForAll(t => t.Detected), Is.True,
                    "the per-trial log must show every responded-to confirmation/control trial as detected, not just the DB row underneath it.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        private int CountTrials(string sessionId, string phase, bool detected)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id AND phase = $phase AND detected = $detected;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            cmd.Parameters.AddWithValue("$phase", phase);
            cmd.Parameters.AddWithValue("$detected", detected ? 1 : 0);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private string QueryReportStatus(string sessionId)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT report_status FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", sessionId);
            return (string)cmd.ExecuteScalar();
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
