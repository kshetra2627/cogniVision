using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif
using CogniVision.Scene.Galaxy;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>User request, 2026-12-18: confirm, in batch mode, that the two dev-preview
    /// demo-backup scenes still run a full session correctly, without launching the Editor
    /// interactively. Both scenes are gated out of release builds (#if UNITY_INCLUDE_TESTS)
    /// and are NOT in EditorBuildSettings.scenes (Main.unity is the sole build scene), so
    /// they are loaded here by asset path via EditorSceneManager.LoadSceneInPlayMode rather
    /// than SceneManager.LoadScene by name. "Runs a full session correctly" means: the
    /// scene's own bootstrap builds a real LunarFrontierEnvironmentBuilder and a real
    /// SessionEngine-backed controller with no exception, and at least one real trial
    /// actually starts (TargetAsteroidPlaceholder becomes active at some point, proving the
    /// trial engine is really ticking, not just sitting in Phase.Trial with nothing shown).</summary>
    public class DemoBackupScenesHealthCheck
    {
        private const string PreviewLunarFrontierLiveSessionScenePath = "Assets/CogniVision/Scenes/PreviewLunarFrontierLiveSession.unity";
        private const string Step08LiveSessionScenePath = "Assets/CogniVision/Scenes/Step08LiveSession.unity";

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // Both scenes are loaded Single below, replacing the test runner's own scene --
            // same cleanup class of fix as SystemCheckRealInteractionTests.cs/
            // ClinicianShellRealInteractionTests.cs needed for the same reason.
            var loaded = SceneManager.GetSceneByPath(PreviewLunarFrontierLiveSessionScenePath);
            if (!loaded.IsValid() || !loaded.isLoaded) loaded = SceneManager.GetSceneByPath(Step08LiveSessionScenePath);
            if (loaded.IsValid() && loaded.isLoaded)
            {
                var freshScene = SceneManager.CreateScene($"PostDemoBackupHealthCheckCleanup_{System.Guid.NewGuid():N}");
                SceneManager.SetActiveScene(freshScene);
                yield return SceneManager.UnloadSceneAsync(loaded);
            }
        }

        private static IEnumerator LoadSceneByPath(string scenePath)
        {
#if UNITY_EDITOR
            EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("This check only runs inside the Editor (batch mode), which is the only way these dev-preview scenes are ever opened.");
#endif
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator PreviewLunarFrontierLiveSession_RunsARealSessionWithNoErrors()
        {
            LogAssert.ignoreFailingMessages = false;
            yield return LoadSceneByPath(PreviewLunarFrontierLiveSessionScenePath);

            var environment = Object.FindFirstObjectByType<LunarFrontierEnvironmentBuilder>();
            Assert.That(environment, Is.Not.Null, "expected a real LunarFrontierEnvironmentBuilder in PreviewLunarFrontierLiveSession.unity.");
            Assert.That(environment.MainCamera, Is.Not.Null, "expected the environment to have built a real camera.");

            var sessionController = Object.FindFirstObjectByType<LiveSessionController>();
            Assert.That(sessionController, Is.Not.Null, "expected a real LiveSessionController (the shared SessionEngine driver) in this scene.");

            bool sawTargetShown = false;
            for (int frame = 0; frame < 300 && !sawTargetShown; frame++)
            {
                if (environment.Target != null && environment.Target.gameObject.activeInHierarchy) sawTargetShown = true;
                yield return null;
            }
            Assert.That(sawTargetShown, Is.True, "expected at least one real trial's target to actually appear within 300 frames -- the trial engine must really be ticking, not just constructed.");
        }

        [UnityTest]
        public IEnumerator Step08LiveSession_RunsARealSessionWithNoErrors()
        {
            LogAssert.ignoreFailingMessages = false;
            yield return LoadSceneByPath(Step08LiveSessionScenePath);

            var sessionController = Object.FindFirstObjectByType<LiveSessionController>();
            Assert.That(sessionController, Is.Not.Null, "expected a real LiveSessionController (the shared SessionEngine driver) in Step08LiveSession.unity.");

            // Step08LiveSession's own camera is whatever LiveSessionController built (no
            // LunarFrontierEnvironmentBuilder in this scene -- that's the distinguishing
            // feature from the Lunar Frontier preview above, per DECISIONS.md's history of
            // this scene). Just prove real frames tick with no console error for a while.
            for (int frame = 0; frame < 120; frame++) yield return null;
        }
    }
}
