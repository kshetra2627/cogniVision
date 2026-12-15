using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 5.3 rule 1: "Scenery may appear only during the inter-trial
    /// delay, never during an active trial window or pause." Proven live, through the real
    /// `LiveSessionController`/`SessionEngine` trial loop with real frame-by-frame elapsed
    /// time -- not a headless/EditMode-only check -- the same precedent Step 8/10 set for
    /// every other trial-timing invariant. Uses a dedicated fast-timing config
    /// (assessment_laptop_quicktest_fast_scenery.json) with a longer inter-trial interval
    /// than the regular fast config, specifically so a scenery pass can actually fit and
    /// complete -- the regular fast config's own ITI range is too short for any pass to ever
    /// start at all (by the same SPEC 3.3 "could never fit" rule this step's config
    /// validation enforces), which would make this test trivially, uninformatively green.</summary>
    public class SceneryDirectorLiveTests
    {
        private static string TestConfigDir =>
            Path.Combine(Application.dataPath, "CogniVision", "Tests", "PlayMode", "TestData", "config");

        private static bool AnySceneryAsteroidActive(Camera camera)
        {
            foreach (Transform child in camera.transform)
            {
                if (child.gameObject.name == "SceneryAsteroid" && child.gameObject.activeSelf) return true;
            }
            return false;
        }

        [UnityTest]
        public IEnumerator SceneryNeverAppearsDuringAnActiveTrial_AndAtLeastOnePassActuallyCompletes()
        {
            var controllerObject = new GameObject("TestLiveSessionControllerScenery");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast_scenery.json";
            controller.DebugConfigDirectoryOverride = TestConfigDir;

            float elapsed = 0f;
            const float timeoutSeconds = 30f; // allow-literal: test safety timeout, not a SPEC value
            bool sawSceneryWhileInActiveTrial = false;

            try
            {
                while (!controller.IsSessionComplete && elapsed < timeoutSeconds)
                {
                    if (controller.DebugIsInActiveTrial && AnySceneryAsteroidActive(controller.DebugCamera))
                    {
                        sawSceneryWhileInActiveTrial = true;
                    }
                    yield return null;
                    elapsed += Time.deltaTime;
                }

                Assert.That(controller.IsSessionComplete, Is.True, "live session did not complete within the test timeout");
                Assert.That(sawSceneryWhileInActiveTrial, Is.False, "a scenery asteroid was visible during an active trial window (SPEC 5.3 rule 1)");
                Assert.That(controller.DebugCountGameplayEvents("scenery_asteroid"), Is.GreaterThan(0),
                    "expected at least one completed scenery pass with this config's generous inter-trial interval -- if this is 0, the scheduling logic itself is not actually running, not just correctly declining to start");
            }
            finally
            {
                Object.Destroy(controllerObject);
            }
        }
    }
}
