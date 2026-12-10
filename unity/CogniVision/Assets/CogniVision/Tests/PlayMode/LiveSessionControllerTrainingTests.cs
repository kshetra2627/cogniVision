using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 19 (Rehabilitation Training Sessions), proven through the
    /// same live controller Step 8/10 already use (DebugModeOverride = "training" -- there
    /// is no production UI to choose Session.mode yet, DECISIONS.md "production session
    /// hand-off still open"). Proves, with real simulated Input System key events and real
    /// frame-by-frame elapsed time, what Step 14's own merged checkpoint explicitly left
    /// "not proven end-to-end": a training session actually runs, is excluded from the
    /// confirmation phase, never invokes analyze.py, and produces a real stored report plus
    /// real persisted per-region levels.</summary>
    public class LiveSessionControllerTrainingTests
    {
        private static string TestConfigDir => System.IO.Path.Combine(Application.dataPath, "CogniVision", "Tests", "PlayMode", "TestData", "config");

        [UnityTest]
        public IEnumerator LiveTrainingSession_WithRealInputEvents_CompletesWithNoConfirmationPhaseAndATrainingReport()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionControllerTraining");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json"; // allow-literal: test-only fast-timing config, never used by the real scene
            controller.DebugConfigDirectoryOverride = TestConfigDir;
            controller.DebugModeOverride = "training";

            float elapsed = 0f;
            const float pressIntervalSeconds = 0.12f; // allow-literal: test-only poll interval, not a SPEC value
            const float timeoutSeconds = 30f; // allow-literal: test safety timeout, not a SPEC value

            try
            {
                while (!controller.IsSessionComplete && elapsed < timeoutSeconds)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    InputSystem.Update();
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.Update();

                    yield return new WaitForSecondsRealtime(pressIntervalSeconds);
                    elapsed += pressIntervalSeconds;
                }

                Assert.That(controller.IsSessionComplete, Is.True, "live training session did not complete within the test timeout");
                Assert.That(controller.DebugSessionMode(), Is.EqualTo("training"));
                Assert.That(controller.DebugResultsText, Does.Contain("Training session complete"),
                    "the training report build-and-store step itself must have succeeded");
                Assert.That(controller.DebugCountDetectedTrials(), Is.GreaterThan(0),
                    "a key press on every trial must still reach the trial engine in training mode");

                // SPEC 19.3: training is excluded from confirmation calculation entirely --
                // never even scheduled, regardless of how many trials were missed/late.
                Assert.That(controller.DebugCountTrialsWithPhase("confirmation"), Is.EqualTo(0));
                Assert.That(controller.DebugCountTrialsWithPhase("control"), Is.EqualTo(0));

                // SPEC 19.3: a training report has no "screening" block at all -- the
                // between-eye/visit screening result is assessment-only (section 18.5).
                var report = JsonValue.Parse(controller.DebugReportJson());
                Assert.That(report.TryGet("screening", out _), Is.False,
                    "a training session's stored report must never carry a screening block");
                Assert.That(report.AsObject()["mode"].AsString(), Is.EqualTo("training"));

                int totalTrials = (int)report.AsObject()["total_trials"].AsNumber();
                Assert.That(controller.DebugCountTrialsWithPhase("main"), Is.EqualTo(totalTrials),
                    "every training trial must be phase 'main' -- SPEC 19.3, training never adds confirmation/control trials");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        /// <summary>SPEC 19.2: "Levels are saved only if the session's overall quality is not
        /// invalid." A clean run (real presses, real focus, no stray presses) must be OK
        /// quality, so every region actually touched this session must have its level
        /// persisted in TrainingRegionLevelRepository -- read back from the DB, not the
        /// in-memory buffer, proving CommitIfNotInvalid actually ran.</summary>
        [UnityTest]
        public IEnumerator LiveTrainingSession_OkQuality_PersistsRegionLevels()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionControllerTrainingLevels");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true;
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json";
            controller.DebugConfigDirectoryOverride = TestConfigDir;
            controller.DebugModeOverride = "training";

            float elapsed = 0f;
            const float pressIntervalSeconds = 0.12f; // allow-literal: test-only poll interval, not a SPEC value
            const float timeoutSeconds = 30f; // allow-literal: test safety timeout, not a SPEC value

            try
            {
                while (!controller.IsSessionComplete && elapsed < timeoutSeconds)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    InputSystem.Update();
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.Update();

                    yield return new WaitForSecondsRealtime(pressIntervalSeconds);
                    elapsed += pressIntervalSeconds;
                }

                Assert.That(controller.IsSessionComplete, Is.True);

                var report = JsonValue.Parse(controller.DebugReportJson());
                bool anyRegionLeveledUp = false;
                foreach (var regionEntry in report.AsObject()["regions"].AsArray())
                {
                    string region = regionEntry.AsObject()["region"].AsString();
                    int persistedLevel = controller.DebugTrainingRegionLevel(region);
                    // Every region starts at level 1 (SPEC 19.2 default); a persisted level
                    // below 1 or above 3 would mean the level rule or its persistence is
                    // broken, regardless of which regions this particular run happened to draw.
                    Assert.That(persistedLevel, Is.InRange(1, 3));
                    if (persistedLevel > 1) anyRegionLeveledUp = true;
                }

                // Detecting every single trial should level up at least one region that was
                // drawn twice or more (8 trials over 8 equally-weighted regions reliably
                // repeats at least one region with the fixed test seed) -- a real end-to-end
                // proof that detections actually flow into TrainingLevelSessionBuffer, not
                // just that persisted levels stay in range.
                Assert.That(anyRegionLeveledUp, Is.True,
                    "detecting every trial should have leveled up at least one repeated region");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
