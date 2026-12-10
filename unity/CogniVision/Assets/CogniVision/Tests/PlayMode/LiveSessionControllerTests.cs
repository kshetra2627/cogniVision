using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md Step 8 (section 22): the live path, exercised with real simulated
    /// Input System key events and real frame-by-frame elapsed time (not the headless
    /// SessionRunner, which is covered separately in EditMode). Uses the short 8-trial
    /// assessment_laptop_quicktest_fast.json config (DECISIONS.md 2026-11-27, queued-fix 1:
    /// the scene's own default quicktest config now runs real SPEC 3.1 timing for a human
    /// manually pressing Space, so automated tests use this separate fast-timing config
    /// instead) so this runs in a few real seconds.</summary>
    public class LiveSessionControllerTests
    {
        private static string TestConfigDir => System.IO.Path.Combine(Application.dataPath, "CogniVision", "Tests", "PlayMode", "TestData", "config");

        /// <summary>SPEC.md section 22 Step 10 exit criterion: "a PlayMode test proving a
        /// flagged region actually gets confirmation trials in a live session." Uses
        /// assessment_laptop_quicktest_fast_confirmation.json (16 trials = 2 per region, so
        /// a region can reach confirmation.trigger_min_not_detected=2 not-detected
        /// trials) and never presses Space at all, so every main-phase trial is missed --
        /// every region is flagged (SPEC 18.2's "every region flagged" edge case: zero
        /// control trials). This proves the live engine (not just the headless
        /// SessionRunner, covered separately in EditMode) actually appends and logs
        /// confirmation-phase trials after the main phase.</summary>
        [UnityTest]
        public IEnumerator LiveSession_EveryRegionFlagged_AppendsAndLogsConfirmationTrials()
        {
            var controllerObject = new GameObject("TestLiveSessionControllerConfirmation");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast_confirmation.json"; // allow-literal: test-only fast-timing config, never used by the real scene
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            float elapsed = 0f;
            // allow-literal: test safety timeout, not a SPEC value. Generous because this
            // run never presses Space, so every one of the 16 main-phase trials plus up to
            // 24 confirmation trials waits out its full timeout_ms + inter_trial_interval_ms.
            const float timeoutSeconds = 90f;

            try
            {
                // Deliberately never press Space: every main-phase trial is missed, so
                // every region reaches the confirmation trigger and gets flagged.
                while (!controller.IsSessionComplete && elapsed < timeoutSeconds)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }

                Assert.That(controller.IsSessionComplete, Is.True, "live session did not complete within the test timeout");
                Assert.That(controller.DebugConfirmationPhaseAdded, Is.True,
                    "every region was flagged (zero presses, 2 main-phase trials each), so the confirmation phase must have been added");

                int confirmationTrials = controller.DebugCountTrialsWithPhase("confirmation");
                Assert.That(confirmationTrials, Is.GreaterThan(0),
                    "a flagged region must actually have logged confirmation-phase trials in the live session's Trial table");

                // Every region flagged -> SPEC 18.2's edge case: no unflagged region exists
                // to draw a control trial from, so zero control trials, not a reduced number.
                Assert.That(controller.DebugCountTrialsWithPhase("control"), Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }
        [UnityTest]
        public IEnumerator LiveSession_WithRealInputEvents_CompletesAndProducesAStoredReport()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionController");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json"; // allow-literal: test-only fast-timing config, never used by the real scene
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            float elapsed = 0f;
            const float pressIntervalSeconds = 0.12f; // allow-literal: test-only poll interval, not a SPEC value
            const float timeoutSeconds = 30f; // allow-literal: test safety timeout, not a SPEC value

            try
            {
                while (!controller.IsSessionComplete && elapsed < timeoutSeconds)
                {
                    // A real key-down then key-up, exactly as a physical Space press would
                    // arrive through the Input System -- proves the live wiring (Input
                    // System event -> KeyboardResponseInput -> KeyEventFilter ->
                    // TrialClassifier -> TrialRepository) rather than re-testing the
                    // classification math itself (already proven headlessly).
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    InputSystem.Update();
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.Update();

                    yield return new WaitForSecondsRealtime(pressIntervalSeconds);
                    elapsed += pressIntervalSeconds;
                }

                Assert.That(controller.IsSessionComplete, Is.True, "live session did not complete within the test timeout");
                Assert.That(controller.DebugResultsText, Does.Contain("Session complete"),
                    "the analysis step itself must have succeeded, not just the trial loop");
                // The real regression this test exists to catch: every simulated key press
                // was once silently dropped (InputAction.performed never fired from
                // QueueStateEvent in this environment), so every trial came back "missed"
                // while this test's own assertions stayed green. A session run with presses
                // on every trial must show at least one detected trial, not zero.
                Assert.That(controller.DebugCountDetectedTrials(), Is.GreaterThan(0),
                    "no trial was detected despite a key press on every trial -- the live input path is not reaching the trial engine");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        [UnityTest]
        public IEnumerator LiveSession_FocusLost_InvalidatesInFlightTrial_AndResumes()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionControllerFocus");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json"; // allow-literal: test-only fast-timing config, never used by the real scene
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            try
            {
                // Let the first trial begin, then simulate losing and regaining focus --
                // exactly the real SPEC 7.5 callback Unity invokes on the main thread.
                yield return new WaitForSecondsRealtime(0.1f);
                controller.SendMessage("OnApplicationFocus", false);
                yield return new WaitForSecondsRealtime(0.2f);
                controller.SendMessage("OnApplicationFocus", true);

                float elapsed = 0f;
                const float pressIntervalSeconds = 0.12f;
                const float timeoutSeconds = 30f;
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
                Assert.That(controller.DebugCountSessionEvents("focus_lost"), Is.EqualTo(1));
                Assert.That(controller.DebugCountSessionEvents("focus_regained"), Is.EqualTo(1));
                Assert.That(controller.DebugCountTrialsWithValidity("invalid"), Is.GreaterThanOrEqualTo(1),
                    "the trial in progress when focus was lost must be recorded invalid (focus_lost), not silently dropped");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        /// <summary>DECISIONS.md 2026-11-27, queued-fix 2: proves stray presses -- a press
        /// that lands between trials (inter_trial phase) or in the instant just before the
        /// next onset (still inter_trial right up to the SPAWN_TARGET frame) -- are counted
        /// as stray_press SessionEvents, shown on the results screen, and never change a
        /// trial. Presses continuously at a cadence shorter than a typical trial+inter-trial
        /// cycle so several land in each inter-trial window "just before an onset" without
        /// needing to hook the trial engine's own phase transitions from the test.</summary>
        [UnityTest]
        public IEnumerator LiveSession_PressesBetweenTrials_AreCountedAsStrayAndChangeNoTrial()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionControllerStray");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true;
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json";
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            float elapsed = 0f;
            const float pressIntervalSeconds = 0.05f; // allow-literal: shorter than the fast config's inter-trial window so several presses land inside it, not a SPEC value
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

                Assert.That(controller.IsSessionComplete, Is.True, "session did not complete within the test timeout");

                int strayEvents = controller.DebugCountSessionEvents("stray_press");
                Assert.That(strayEvents, Is.GreaterThan(0),
                    "pressing continuously, faster than the inter-trial window, must produce at least one stray_press event between trials");

                // No trial may be changed by a stray press: every trial is still either
                // detected, missed or late (never invalid, since nothing here pauses or
                // loses focus), and the session still completed its full planned count.
                Assert.That(controller.DebugCountTrialsWithValidity("invalid"), Is.EqualTo(0),
                    "stray presses between trials must never invalidate a trial");
                Assert.That(controller.DebugCountDetectedTrials(), Is.GreaterThan(0),
                    "the real per-trial response must still classify correctly despite the extra stray presses");

                Assert.That(controller.DebugResultsText, Does.Contain($"Stray presses: {strayEvents}"),
                    "the results screen must show the same stray-press count the session actually logged");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }

        /// <summary>SPEC 7.5/13.1/17.5 (Step 13b): "Esc is allowed at any time during the
        /// patient flow. It opens the password overlay and pauses the session immediately."
        /// Proves the real wiring (KeyboardClinicianControls -> SessionEngine), not just the
        /// already-unit-tested pause/resume mechanics in isolation: a real simulated Esc key
        /// event closes the in-flight trial as invalid (clinician_pause), the session does
        /// not advance on its own the way a focus-regain would, and only resumes once the
        /// owner calls DebugResumeAfterClinicianAuthenticated() (standing in for the real
        /// password check, which is Authorization's job, not SessionEngine's).</summary>
        [UnityTest]
        public IEnumerator LiveSession_EscPressed_ClosesInFlightTrialAsClinicianPause_ThenResumesAfterAuthentication()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("TestLiveSessionControllerClinicianPause");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true;
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json";
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            try
            {
                // Let the first trial begin, then press Esc mid-trial.
                yield return new WaitForSecondsRealtime(0.1f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                yield return null;

                Assert.That(controller.DebugCountTrialsWithInvalidReason("clinician_pause"), Is.EqualTo(1),
                    "the trial in progress when Esc was pressed must be recorded invalid (clinician_pause)");
                Assert.That(controller.IsSessionComplete, Is.False, "pausing must not complete the session");

                // Unlike focus-lost, a clinician pause does NOT auto-resume -- it waits for
                // authentication. Give it a moment to prove it really is stuck.
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.That(controller.IsSessionComplete, Is.False, "a clinician pause must not resume on its own");

                controller.DebugResumeAfterClinicianAuthenticated();

                float elapsed = 0f;
                const float pressIntervalSeconds = 0.12f; // allow-literal: test-only poll interval, not a SPEC value
                const float timeoutSeconds = 30f; // allow-literal: test safety timeout, not a SPEC value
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

                Assert.That(controller.IsSessionComplete, Is.True, "session must complete after resuming post-authentication");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                UnityEngine.Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
