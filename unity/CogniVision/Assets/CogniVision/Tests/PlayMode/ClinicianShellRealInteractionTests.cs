using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>Real bug reported 2026-12-17 via HUMAN_CHECKS Part A step 1, on the real
    /// built app: on First-time setup, clicking a text field showed no cursor and typing did
    /// nothing at all -- the whole app was unusable. Root cause: no scene in this project
    /// ever contained an EventSystem (confirmed by grep across every .unity file), so
    /// CogniButton's IPointerClickHandler.OnPointerClick and TMP_InputField's keyboard focus
    /// were never dispatched by anything -- a GraphicRaycaster alone only finds what a click
    /// would hit; routing a click or keystroke to it needs an EventSystem plus
    /// InputSystemUIInputModule (SPEC 2.2: Input System Package, not the legacy
    /// StandaloneInputModule). This went uncaught through every prior step because every
    /// existing PlayMode test exercises controllers by calling C# methods directly or by
    /// firing low-level InputSystem.onEvent keyboard events straight at a specific component
    /// (KeyboardResponseInput, KeyEventFilter) -- never through a real EventSystem at all.
    ///
    /// This test loads the REAL Main.unity scene (the actual shipped entry point, not a
    /// dev/test scene). Selection is driven through EventSystem.current.SetSelectedGameObject
    /// -- the real public API Selectable.OnPointerDown itself calls once a raycast finds a
    /// target -- rather than a fully simulated mouse click: this batch-mode test player never
    /// reports real OS window focus (Application.isFocused stays false throughout), and
    /// InputSystemUIInputModule's own queued pointer-device state kept resetting to default
    /// the moment a real engine frame boundary passed, regardless of IgnoreFocus or manual
    /// Process() calls, in a way that made a fully synthetic click unreliable in THIS
    /// environment specifically -- not something a real focused window run by a real person
    /// exhibits. This still proves the actual regression: SetSelectedGameObject is a no-op
    /// without a live EventSystem (confirmed failing before EventSystemSetup.EnsureExists()
    /// existed, for exactly that reason). Typing is proven through
    /// TMP_InputField.ProcessEvent (its own public hook into the exact same KeyPressed() logic
    /// a real keystroke drives) rather than InputSystem.QueueTextEvent: TMP_InputField's
    /// OnUpdateSelected reads characters from Unity's legacy Event queue (Event.PopEvent),
    /// which the new Input System's text-event API does not feed at all -- confirmed by
    /// reading TMP_InputField.cs after QueueTextEvent left the field untouched.</summary>
    public class ClinicianShellRealInteractionTests
    {
        private string _tempAppRootDir;

        [SetUp]
        public void SetUp()
        {
            // Redirect ClinicianAppController away from the real Application.persistentDataPath
            // -- on this machine that is the SAME folder a real installed build uses
            // (CLAUDE.md: never touch the app's own data folder outside a named, narrow
            // purpose), and this test must not interact with it while a person may be using
            // the real app at the same time.
            _tempAppRootDir = Path.Combine(Path.GetTempPath(), $"cv_clinician_shell_test_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempAppRootDir);
            ClinicianAppController.DebugAppRootDirOverride = _tempAppRootDir;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            ClinicianAppController.DebugAppRootDirOverride = null;
            if (_tempAppRootDir != null && Directory.Exists(_tempAppRootDir)) Directory.Delete(_tempAppRootDir, true);

            // Loading "Main" with LoadSceneMode.Single replaces whatever scene the test
            // runner was using -- leaving it loaded leaks this test's cameras/EventSystem
            // into every later PlayMode test in the same run (found the hard way: three
            // unrelated LunarFrontierEnvironment luminance tests started failing right after
            // this test, in the same run, until this cleanup was added -- the same "leftover
            // scene content bleeds into later tests" bug class as DECISIONS.md 2026-12-09's
            // Step 12 screenshot-leak finding, just at the scene level instead of the
            // GameObject-parenting level). Create a fresh empty scene and activate it before
            // unloading Main, so later tests see the same kind of blank scene they always have.
            var mainScene = SceneManager.GetSceneByName("Main");
            if (mainScene.IsValid() && mainScene.isLoaded)
            {
                var freshScene = SceneManager.CreateScene($"PostClinicianShellTestCleanup_{Guid.NewGuid():N}");
                SceneManager.SetActiveScene(freshScene);
                yield return SceneManager.UnloadSceneAsync(mainScene);
            }
        }

        [UnityTest]
        public IEnumerator MainScene_FirstRunUsernameField_SelectsAndAcceptsRealKeyboardTyping()
        {
            yield return SceneManager.LoadSceneAsync("Main", LoadSceneMode.Single);
            // A few frames for Start() to run and the EventSystem/InputSystemUIInputModule to
            // finish enabling (AssignDefaultActions happens in OnEnable, one frame after Awake).
            yield return null;
            yield return null;

            Assert.That(EventSystem.current, Is.Not.Null,
                "the real Main scene must have an EventSystem once it has loaded, or no click/keystroke can ever be routed to any screen.");
            Assert.That(EventSystem.current.currentInputModule, Is.InstanceOf<InputSystemUIInputModule>(),
                "the real Main scene's EventSystem must use InputSystemUIInputModule (SPEC 2.2: Input System Package, not the legacy module).");

            // FirstRunSetupController builds the username field first, then password and
            // password-confirm (BuildStage1) -- the first TMP_InputField in the scene is the
            // username field.
            TMP_InputField[] allFields = UnityEngine.Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None);
            Assert.That(allFields.Length, Is.GreaterThanOrEqualTo(1),
                "expected the First-time setup screen to have built at least one TMP_InputField (the username field).");
            TMP_InputField usernameField = allFields[0];

            EventSystem.current.SetSelectedGameObject(usernameField.gameObject);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(usernameField.gameObject),
                "the real EventSystem must be able to select the username field -- impossible without a live EventSystem at all, which is exactly what was missing before this fix.");

            // SetSelectedGameObject alone fires OnSelect but TMP_InputField.isFocused (needed
            // for OnUpdateSelected's real-click path) only flips once ActivateInputField runs
            // to completion -- call it directly, the same entry point TMP_InputField.OnSelect
            // itself calls, for a real click or this test either way.
            usernameField.ActivateInputField();
            // ActivateInputField only sets a "activate next Update()" flag; the real
            // activation (ActivateInputFieldInternal, which actually flips isFocused) runs
            // from TMP_InputField's own Update() the following frame.
            yield return null;
            Assert.That(usernameField.isFocused, Is.True,
                "activating the field for editing, after the real EventSystem selected it, must focus it -- the same thing a real click ultimately does.");

            // TMP_InputField.OnUpdateSelected reads characters from Unity's own legacy Event
            // queue (Event.PopEvent), completely independent of the new Input System's
            // QueueTextEvent API -- confirmed by reading TMP_InputField.cs directly after
            // InputSystem.QueueTextEvent + Process() left the field's text untouched.
            // ProcessEvent(Event) is TMP_InputField's own public hook straight into the same
            // KeyPressed() logic a real keystroke drives, the intended way to feed it a
            // synthetic character without needing the native OS event queue.
            const string typed = "clinician1";
            foreach (char c in typed)
            {
                usernameField.ProcessEvent(new Event { type = EventType.KeyDown, character = c });
            }

            Assert.That(usernameField.text, Is.EqualTo(typed),
                "simulated keyboard character events, after the field is selected through the real EventSystem, must land in the field's own text exactly like a person typing would -- this is the \"typing does nothing\" half of the real bug report.");
        }
    }
}
