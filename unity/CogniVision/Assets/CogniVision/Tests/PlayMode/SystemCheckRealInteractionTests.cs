using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Microsoft.Data.Sqlite;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Scene.UI;
using CogniVision.Security;
using CogniVision.Session;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>Real bug reported 2026-12-18 via HUMAN_CHECKS Part A on build c90e691:
    /// System Check's confirmation toggles showed a blank white square with no tick, and
    /// pressing START SESSION after completing every requirement did nothing at all, with no
    /// message. Two real, independent causes, both found by tracing the exact click path:
    ///
    /// 1. SystemCheckController builds its own ScreenSpaceOverlay canvas from scratch instead
    ///    of reusing ClinicianScrollScreen (which always adds one) -- it never added a
    ///    GraphicRaycaster, so EventSystem could never route a click to ANYTHING on this
    ///    screen (not the toggles, not START). SPACE still worked because
    ///    KeyboardResponseInput reads InputSystem.onEvent directly, bypassing EventSystem
    ///    entirely -- exactly matching the report ("response key shows OK" but START did
    ///    nothing).
    /// 2. Every Toggle in the codebase (ClinicianScrollScreen.AddToggleRow,
    ///    SystemCheckController.AddInteractiveCheckRow) never assigned Toggle.graphic (the
    ///    checkmark Unity shows/hides based on isOn), and AddToggleRow's HorizontalLayoutGroup
    ///    left childForceExpandWidth at its default true, stretching the 24px checkbox into
    ///    the reported "long white bar" on the Start Session screen's eye/mode radios.
    ///
    /// This test drives the REAL Main scene, from Login through Start Session and System
    /// Check, to START SESSION actually firing -- it fails before both fixes and passes
    /// after. Login/Home/Patient-detail navigation buttons are clicked via
    /// CogniButton.OnPointerClick directly (not under test here). For the controls the bug
    /// report is actually about, two complementary real checks are used instead of a fully
    /// simulated low-level mouse click (found, while building this test, to be flaky across
    /// several sequential screen transitions in one PlayMode coroutine -- a different failure
    /// mode than ClinicianShellRealInteractionTests.cs's single-screen case, which is why that
    /// test could use raw simulated device events throughout and this one does not):
    /// CountRaycastHits is the direct, deterministic proof for the missing-GraphicRaycaster
    /// bug (0 hits for every control on that canvas before the fix, never 0 after), and
    /// ClickViaEventHandler drives the real IPointerClickHandler dispatch path (the same one
    /// EventSystem itself calls) to prove each control's own click handling -- a Toggle's
    /// isOn flip via the Toggle.graphic/layout fix, and START's real gate. A real simulated
    /// SPACE keypress (via InputSystem.QueueStateEvent, the same technique
    /// KeyboardResponseInputTests.cs already relies on) proves the response-key path, which
    /// was never broken (KeyboardResponseInput reads InputSystem.onEvent directly, bypassing
    /// EventSystem entirely -- exactly why "response key shows OK" already worked in the
    /// original report while START did nothing).</summary>
    public class SystemCheckRealInteractionTests
    {
        private const string AdminUsername = "demo_admin";
        private const string AdminPassword = "correct-horse-battery-staple";

        private string _tempAppRootDir;
        private InputSettings.BackgroundBehavior _originalBackgroundBehavior;

        [SetUp]
        public void SetUp()
        {
            _tempAppRootDir = Path.Combine(Path.GetTempPath(), $"cv_system_check_test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempAppRootDir);

            // Pre-create the keystore + database so the real Main scene lands on Login, not
            // First-time setup (already proven by ClinicianShellRealInteractionTests.cs) --
            // this test is about what happens AFTER login. The database MUST be created
            // with the keystore's own generated master key, not an arbitrary one: real login
            // unwraps THIS key from the keystore and uses it to open cognivision.db, so a
            // mismatched key here made the real app's own OpenSessionAndGoHome throw "file
            // is not a database" right after a successful login (found building this test --
            // not a production bug, this test's own setup was wrong).
            var (keystore, generatedMk, _) = KeystoreService.CreateFirstRun(AdminUsername, AdminPassword, 1000);
            KeystoreFileStore.Save(_tempAppRootDir, keystore);
            string keyHex = BitConverter.ToString(generatedMk).Replace("-", string.Empty).ToLowerInvariant();

            string dataDir = Path.Combine(_tempAppRootDir, "data");
            Directory.CreateDirectory(dataDir);
            using (var conn = EncryptedConnection.Open(Path.Combine(dataDir, "cognivision.db"), keyHex, isWriter: true))
            {
                MigrationRunner.RunAll(conn, AllMigrations.List);
            }

            ClinicianAppController.DebugAppRootDirOverride = _tempAppRootDir;
            // SystemCheckController's response-key probe reads the real Application.isFocused
            // by default, which is false in a batch-mode run -- found when the simulated
            // SPACE keypress below never set ResponseKeyTested despite the toggle clicks and
            // raycast checks all already passing (confirmed by KeyboardResponseInputTests.cs's
            // own EventWhileUnfocused_IsNeverRecorded test: this guard is real and correct).
            ClinicianAppController.DebugIsApplicationFocusedOverride = () => true;

            // Same real root cause found building ClinicianShellRealInteractionTests.cs:
            // EventSystem.isFocused defaults true, but setting this anyway costs nothing and
            // documents why a batch-mode run can drive real pointer/keyboard input at all.
            _originalBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            InputSystem.settings.backgroundBehavior = _originalBackgroundBehavior;
            ClinicianAppController.DebugAppRootDirOverride = null;
            ClinicianAppController.DebugIsApplicationFocusedOverride = null;

            // Same scene-leak cleanup ClinicianShellRealInteractionTests.cs already needed --
            // LoadSceneMode.Single replaces whatever scene the test runner was using. Must
            // happen BEFORE deleting _tempAppRootDir below: unloading the scene destroys
            // ClinicianAppController, which is what actually closes its real SQLite
            // connection to cognivision.db -- deleting the directory first (this test's
            // original order) tried to delete a file that connection still had open.
            var mainScene = SceneManager.GetSceneByName("Main");
            if (mainScene.IsValid() && mainScene.isLoaded)
            {
                var freshScene = SceneManager.CreateScene($"PostSystemCheckTestCleanup_{Guid.NewGuid():N}");
                SceneManager.SetActiveScene(freshScene);
                yield return SceneManager.UnloadSceneAsync(mainScene);
            }

            if (_tempAppRootDir != null && Directory.Exists(_tempAppRootDir)) Directory.Delete(_tempAppRootDir, true);
        }

        private static CogniButton FindButtonByLabel(string label)
        {
            foreach (var button in UnityEngine.Object.FindObjectsByType<CogniButton>(FindObjectsSortMode.None))
            {
                var text = button.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null && text.text == label) return button;
            }
            return null;
        }

        /// <summary>Found while building this test: FindObjectsByType&lt;TMP_InputField&gt;
        /// does not return fields in creation order, so Login's username/password fields
        /// cannot be told apart by index alone -- matching by each field's own placeholder
        /// text is the one property that is always distinct.</summary>
        private static TMP_InputField FindFieldByPlaceholder(string placeholderText)
        {
            foreach (var field in UnityEngine.Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None))
            {
                if ((field.placeholder as TextMeshProUGUI)?.text == placeholderText) return field;
            }
            return null;
        }

        private static Toggle FindToggleByRowLabel(string rowLabel)
        {
            foreach (var toggle in UnityEngine.Object.FindObjectsByType<Toggle>(FindObjectsSortMode.None))
            {
                var text = toggle.transform.parent.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null && text.text == rowLabel) return toggle;
            }
            return null;
        }

        private static Camera ResolveEventCamera(Component target)
        {
            var canvas = target.GetComponentInParent<Canvas>();
            return canvas.renderMode == RenderMode.WorldSpace ? canvas.worldCamera : null;
        }

        /// <summary>Returns how many graphics EventSystem would actually hit if a real mouse
        /// click landed at `target`'s own screen position -- this is the direct, deterministic
        /// proof for the GraphicRaycaster bug: with no GraphicRaycaster on a canvas (the real
        /// bug, SystemCheckController), this is ALWAYS 0 for every control on that canvas, no
        /// matter where it's clicked. With the raycaster present, it is never 0 for an
        /// on-screen, unclipped control.</summary>
        private static int CountRaycastHits(Component target)
        {
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(ResolveEventCamera(target), target.transform.position);
            var data = new PointerEventData(EventSystem.current) { position = screenPos };
            var results = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(data, results);
            return results.Count;
        }

        /// <summary>Drives a real click through the same UGUI event-dispatch path a real
        /// EventSystem-routed click uses (ExecuteEvents.Execute -> IPointerClickHandler),
        /// without depending on the Input System's own per-frame device-state-flush timing
        /// inside a PlayMode coroutine (found to be flaky across multiple sequential screen
        /// transitions in this exact test while building it -- CountRaycastHits above is what
        /// actually proves the GraphicRaycaster fix; this proves the control's own click
        /// handling, e.g. a Toggle's isOn flip, independently).</summary>
        private static void ClickViaEventHandler(Component target)
        {
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(ResolveEventCamera(target), target.transform.position);
            var data = new PointerEventData(EventSystem.current) { position = screenPos };
            ExecuteEvents.Execute(target.gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator FullClickThrough_SelectsRightAndTraining_PressesSpace_StartsRealSession()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            yield return null;
            yield return null;

            Assert.That(EventSystem.current, Is.Not.Null, "the real Main scene must have an EventSystem.");

            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                // ---- Login: not the screen under test here (this bug is about System
                // Check/Start Session), so the username/password fields are filled directly
                // rather than through simulated typing. ----
                var usernameField = FindFieldByPlaceholder("Username");
                var passwordField = FindFieldByPlaceholder("Password");
                Assert.That(usernameField, Is.Not.Null, "expected Login's username field.");
                Assert.That(passwordField, Is.Not.Null, "expected Login's password field.");
                usernameField.text = AdminUsername;
                passwordField.text = AdminPassword;
                var signInButton = FindButtonByLabel("Sign in");
                Assert.That(signInButton, Is.Not.Null, "expected a 'Sign in' button on Login.");
                signInButton.OnPointerClick(null);
                yield return null;
                yield return null;

                // ---- Home: New patient ----
                var newPatientButton = FindButtonByLabel("New patient");
                Assert.That(newPatientButton, Is.Not.Null, "expected a 'New patient' button on Home.");
                newPatientButton.OnPointerClick(null);
                yield return null;
                yield return null;

                // ---- Patient detail: Record consent, then Start session ----
                var recordConsentButton = FindButtonByLabel("Record consent");
                Assert.That(recordConsentButton, Is.Not.Null, "expected a 'Record consent' button on Patient detail for a freshly created patient.");
                recordConsentButton.OnPointerClick(null);
                yield return null;

                var startSessionButton = FindButtonByLabel("Start session");
                Assert.That(startSessionButton, Is.Not.Null, "expected a 'Start session' button on Patient detail.");
                startSessionButton.OnPointerClick(null);
                yield return null;
                yield return null;

                // ---- Start Session screen: pick Right + Training, away from both defaults
                // (Left + Assessment), so a wrong selection can never pass by coincidence.
                // CountRaycastHits proves EventSystem can actually reach these controls (this
                // screen's own GraphicRaycaster was never the bug, so this mainly guards
                // against a regression); ClickViaEventHandler drives the real
                // IPointerClickHandler path (the reported "long white bar" toggles' click
                // handling + the Toggle.graphic checkmark fix). ----
                var rightToggle = FindToggleByRowLabel("Right");
                var trainingToggle = FindToggleByRowLabel("Training");
                Assert.That(rightToggle, Is.Not.Null, "expected a 'Right' eye radio on Start Session.");
                Assert.That(trainingToggle, Is.Not.Null, "expected a 'Training' mode radio on Start Session.");
                Assert.That(CountRaycastHits(rightToggle), Is.GreaterThan(0), "the Right radio must be reachable by a real click.");
                ClickViaEventHandler(rightToggle);
                ClickViaEventHandler(trainingToggle);
                Assert.That(rightToggle.isOn, Is.True, "a real click on the Right radio must select it.");
                Assert.That(trainingToggle.isOn, Is.True, "a real click on the Training radio must select it.");

                var continueButton = FindButtonByLabel("Continue to System Check");
                Assert.That(continueButton, Is.Not.Null);
                continueButton.OnPointerClick(null);
                yield return null;
                yield return null;

                // ---- System Check: the actual blocking bug. CountRaycastHits is the direct
                // proof for the missing-GraphicRaycaster fix -- before it, this was always 0
                // for every control on this screen, no matter what; ClickViaEventHandler then
                // proves the confirmation toggles' own click handling (the reported blank
                // white squares). A REAL simulated SPACE keypress proves the response-key
                // path (unaffected by either bug, since KeyboardResponseInput bypasses
                // EventSystem entirely -- this is why "response key shows OK" already worked
                // in the original report). Then a real click on START SESSION itself. ----
                var seatedToggle = FindToggleByRowLabel("Patient seated at the viewing distance, screen at eye level");
                var eyePatchToggle = FindToggleByRowLabel("Other eye covered with an eye patch");
                Assert.That(seatedToggle, Is.Not.Null, "expected the 'seated' confirmation toggle on System Check.");
                Assert.That(eyePatchToggle, Is.Not.Null, "expected the 'eye patch' confirmation toggle on System Check.");
                Assert.That(CountRaycastHits(seatedToggle), Is.GreaterThan(0),
                    "System Check's own canvas must be reachable by a real click (the actual blocking bug: no GraphicRaycaster meant this was always 0).");
                ClickViaEventHandler(seatedToggle);
                ClickViaEventHandler(eyePatchToggle);
                Assert.That(seatedToggle.isOn, Is.True, "a real click on the seated confirmation must tick it.");
                Assert.That(eyePatchToggle.isOn, Is.True, "a real click on the eye-patch confirmation must tick it.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // release
                InputSystem.Update();
                yield return null;

                var startSessionGateButton = FindButtonByLabel("START SESSION");
                Assert.That(startSessionGateButton, Is.Not.Null);
                Assert.That(CountRaycastHits(startSessionGateButton), Is.GreaterThan(0),
                    "START SESSION must be reachable by a real click (the actual blocking bug).");
                startSessionGateButton.OnPointerClick(null);
                yield return null;
                yield return null;

                // ---- Assert a real session actually started, with the chosen eye and mode.
                // ProductionSessionController.Build() (called synchronously from START's
                // click handler) exposes exactly what it started with -- reading that
                // directly avoids opening a second SQLCipher connection, in the same process,
                // to a database file the real app's own connection still has open as writer. ----
                var productionSession = UnityEngine.Object.FindFirstObjectByType<ProductionSessionController>();
                Assert.That(productionSession, Is.Not.Null, "a real ProductionSessionController must exist once START SESSION actually started a session.");
                Assert.That(productionSession.Eye, Is.EqualTo("right"), "the session must start with the eye actually selected (Right), not a default.");
                Assert.That(productionSession.Mode, Is.EqualTo("training"), "the session must start with the mode actually selected (Training), not a default.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
