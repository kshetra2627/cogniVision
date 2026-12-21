using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene.Galaxy;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 13.1-13.3: the patient screen flow actually advances on a
    /// real Space keypress, in the right order, and never advances past Welcome/Mission
    /// Complete on an unrelated key.</summary>
    public class PatientFlowControllerTests
    {
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static StringTable LoadStringTable(string folder, string file) =>
            StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private GameObject _cameraObject;
        private GameObject _flowObject;
        private PatientFlowController _flow;
        private Keyboard _keyboard;

        [SetUp]
        public void SetUp()
        {
            var config = LoadJson("config", "assessment_laptop.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));

            _cameraObject = new GameObject("TestCamera");
            var camera = _cameraObject.AddComponent<Camera>();

            _flowObject = new GameObject("PatientFlowUnderTest");
            _flow = _flowObject.AddComponent<PatientFlowController>();
            _flow.DebugIsApplicationFocusedOverride = () => true; // batch-mode test run cannot guarantee real OS focus
            _flow.Build(camera, config, strings, designTokens, catalog, hasSeenTutorial: false);

            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void TearDown()
        {
            InputSystem.RemoveDevice(_keyboard);
            Object.DestroyImmediate(_flowObject);
            Object.DestroyImmediate(_cameraObject);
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

        [UnityTest]
        public IEnumerator StartsOnWelcome()
        {
            yield return null;
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Welcome));
        }

        /// <summary>HUMAN_CHECKS bug fix, 2026-12-20: "the patient START button still has a
        /// two-tone stripe; make it flat." CogniButton's puffy overlay (flat: false) adds
        /// "Highlight"/"InnerShadow" child objects -- their absence is the direct proof a
        /// patient-screen button is flat.</summary>
        [UnityTest]
        public IEnumerator WelcomeStartButton_IsFlat_NoHighlightOrShadowOverlay()
        {
            yield return null;
            var startButton = _flow.transform.Find("WelcomeScreen/PanelCanvas/PanelContent/StartButton");
            Assert.That(startButton, Is.Not.Null);
            Assert.That(startButton.Find("Highlight"), Is.Null, "a patient-screen button must be flat, no puffy highlight overlay");
            Assert.That(startButton.Find("InnerShadow"), Is.Null, "a patient-screen button must be flat, no puffy shadow overlay");
        }

        [UnityTest]
        public IEnumerator SpacePress_AdvancesThroughWelcomeGalaxySelectionBriefingToInstructions()
        {
            // has_seen_tutorial = false in SetUp, so Mission Briefing goes to Instructions,
            // not straight to Calibration (SPEC 13.2 "Instructions ... shown when
            // has_seen_tutorial = 0").
            yield return null;
            yield return PressSpaceOneFrame();
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.GalaxySelection));

            yield return PressSpaceOneFrame();
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionBriefing));

            yield return PressSpaceOneFrame();
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Instructions));

            yield return PressSpaceOneFrame();
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Calibration));
        }

        [UnityTest]
        public IEnumerator Calibration_SpacePress_ArmsSuccessState_ThenMovesToCountdown()
        {
            yield return null;
            yield return PressSpaceOneFrame(); // -> GalaxySelection
            yield return PressSpaceOneFrame(); // -> MissionBriefing
            yield return PressSpaceOneFrame(); // -> Instructions
            yield return PressSpaceOneFrame(); // -> Calibration
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Calibration));

            yield return PressSpaceOneFrame(); // arms the calibration success state
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Calibration),
                "still Calibration while the success message is shown, before success_display_ms elapses");

            // success_display_ms default is short (assessment_laptop.json's calibration
            // block) -- wait real wall-clock time, not a frame count (batch-mode frame
            // duration is not 1:1 with wall-clock ms, so a frame-count cap is unreliable).
            float waitedCalibration = 0f;
            while (_flow.CurrentState == PatientFlowController.State.Calibration && waitedCalibration < 10f) // allow-literal: real-time safety cap well above any real success_display_ms config value, not a SPEC value
            {
                yield return null;
                waitedCalibration += Time.deltaTime;
            }
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Countdown));
        }

        [UnityTest]
        public IEnumerator Countdown_RaisesGameplayShouldStart_AfterRealSeconds()
        {
            bool raised = false;
            _flow.GameplayShouldStart += () => raised = true;

            yield return null;
            yield return PressSpaceOneFrame(); // -> GalaxySelection
            yield return PressSpaceOneFrame(); // -> MissionBriefing
            yield return PressSpaceOneFrame(); // -> Instructions
            yield return PressSpaceOneFrame(); // -> Calibration
            yield return PressSpaceOneFrame(); // arms calibration success
            float waitedCalibration2 = 0f;
            while (_flow.CurrentState == PatientFlowController.State.Calibration && waitedCalibration2 < 10f) // allow-literal: real-time safety cap well above any real success_display_ms config value, not a SPEC value
            {
                yield return null;
                waitedCalibration2 += Time.deltaTime;
            }
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Countdown));

            var countdownNumberText = _flow.transform.Find("CountdownScreen/PanelCanvas/PanelContent/Number")
                .GetComponent<TMPro.TextMeshProUGUI>();
            float waited = 0f;
            while (!raised && waited < 10f) // allow-literal: real-time safety cap well above any real countdown_seconds config value, not a SPEC value
            {
                yield return null;
                waited += Time.deltaTime;
                // SECOND BUG found 2026-12-20 (HUMAN_CHECKS): SPEC 13.3 "three-second
                // countdown 3 -> 2 -> 1" -- "0" must never be displayed at all, not even
                // briefly before the overlay hides.
                Assert.That(countdownNumberText.text, Is.Not.EqualTo("0"), "the countdown must never display 0 -- SPEC 13.3 is 3, 2, 1, then gone");
            }
            Assert.That(raised, Is.True, "GameplayShouldStart must fire once the real countdown elapses");

            // BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): the Countdown overlay never
            // used to hide itself once this fired -- "GET READY 0" stayed on screen,
            // bouncing, over the fixation area for the rest of the session.
            var countdownScreen = _flow.transform.Find("CountdownScreen");
            Assert.That(countdownScreen, Is.Not.Null, "expected a CountdownScreen child GameObject to exist.");
            Assert.That(countdownScreen.gameObject.activeSelf, Is.False,
                "the countdown overlay must be gone once gameplay actually starts -- nothing may cover the fixation area during a trial.");
        }

        [UnityTest]
        public IEnumerator MissionComplete_SpacePress_ReturnsToWelcome()
        {
            yield return null;
            _flow.ShowMissionComplete(asteroidsFlownPast: 50, newGalaxyUnlockedName: null, newShipUnlockedName: null); // allow-literal: representative test-only sample count, not a SPEC value
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.MissionComplete));

            yield return PressSpaceOneFrame();
            Assert.That(_flow.CurrentState, Is.EqualTo(PatientFlowController.State.Welcome));
        }
    }
}
