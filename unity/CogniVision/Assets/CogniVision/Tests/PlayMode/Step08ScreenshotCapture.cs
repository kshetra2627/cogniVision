using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using CogniVision.Session;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>Not a correctness test: captures real screenshots of Step 8's live gameplay
    /// and minimal results screen for the visual reference comparison the user's quality
    /// rules require from Step 7 onward. Writes to docs/screenshots/step_08/. Uses a manual
    /// camera render to a RenderTexture (as Step 7's capture does) rather than
    /// ScreenCapture.CaptureScreenshotAsTexture, which needs WaitForEndOfFrame -- not
    /// supported in batchmode.</summary>
    public class Step08ScreenshotCapture
    {
        private const int ScreenshotWidth = 1920;
        private const int ScreenshotHeight = 1080;

        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static void CaptureCameraToPng(Camera camera, string path)
        {
            var rt = new RenderTexture(ScreenshotWidth, ScreenshotHeight, 24);
            var previousTarget = camera.targetTexture;
            var previousRect = camera.pixelRect;

            camera.targetTexture = rt;
            camera.pixelRect = new Rect(0, 0, ScreenshotWidth, ScreenshotHeight);

            RenderTexture.active = rt;
            camera.Render();

            var tex = new Texture2D(ScreenshotWidth, ScreenshotHeight, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, ScreenshotWidth, ScreenshotHeight), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());

            Object.Destroy(tex);
            RenderTexture.active = null;
            camera.targetTexture = previousTarget;
            camera.pixelRect = previousRect;
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        [UnityTest]
        public IEnumerator CaptureLiveGameplayAndResultsScreen()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var controllerObject = new GameObject("ScreenshotLiveSessionController");
            var controller = controllerObject.AddComponent<LiveSessionController>();
            controller.DebugIsApplicationFocusedOverride = () => true; // batch-mode runs cannot guarantee real OS focus throughout a long suite
            controller.DebugConfigFileNameOverride = "assessment_laptop_quicktest_fast.json"; // allow-literal: test-only fast-timing config, never used by the real scene
            controller.DebugConfigDirectoryOverride = Path.Combine(Application.dataPath, "CogniVision", "Tests", "PlayMode", "TestData", "config");

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_08");
            Directory.CreateDirectory(outDir);

            try
            {
                // Mid-session: a target should be visible during its exposure window.
                yield return new WaitForSecondsRealtime(0.15f);
                CaptureCameraToPng(controller.DebugCamera, Path.Combine(outDir, "live_gameplay.png"));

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

                Assert.That(controller.IsSessionComplete, Is.True, "session did not complete in time to capture the results screen");

                CaptureCameraToPng(controller.DebugCamera, Path.Combine(outDir, "results_screen.png"));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                Object.DestroyImmediate(controllerObject);
            }
        }
    }
}
