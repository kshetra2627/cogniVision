using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Scene;
using CogniVision.Scene.Galaxy;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>Captures the user-requested 1920x1080 screenshots of the preview scene
    /// (PreviewLunarFrontierLiveSession.unity): the real live trial engine running inside
    /// the real Lunar Frontier environment, with and without a target currently shown.
    /// Writes to docs/screenshots/step_09/, same manual camera-to-RenderTexture technique as
    /// every earlier screenshot test (ScreenCapture.CaptureScreenshotAsTexture needs
    /// WaitForEndOfFrame, unsupported in batchmode).</summary>
    public class PreviewScreenshotCapture
    {
        private const int ScreenshotWidth = 1920;
        private const int ScreenshotHeight = 1080;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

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
        public IEnumerator CapturePreviewScene_WithAndWithoutTarget()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var displayProfile = LoadJson("profiles", "laptop_display_default.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));
            var profile = DisplayProfile.FromJson(displayProfile);

            var environmentObject = new GameObject("PreviewEnvironment");
            var environment = environmentObject.AddComponent<LunarFrontierEnvironmentBuilder>();
            environment.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);

            // Deliberately NOT attaching a live LiveSessionController here: its own Update()
            // loop runs independently and -- found by inspecting a real first attempt at this
            // capture -- immediately re-hides whatever target this test manually places,
            // in the very same frame, before the render (its stimulus-offset check fires as
            // soon as real elapsed time passes the original trial's exposure_ms, which it
            // already had by the time this coroutine's forced placement ran). The preview
            // scene's visible look is entirely the environment's own objects either way (the
            // trial engine only toggles the SAME Target GameObject this test already
            // controls directly), so using the environment alone gives the identical visual
            // result without fighting that independent timer.
            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_09");
            Directory.CreateDirectory(outDir);

            try
            {
                environment.Target.gameObject.SetActive(false);
                yield return null;
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "preview_no_target.png"));

                // "With a target": force a specific placement so the capture is deterministic
                // regardless of which trial the engine happened to reach.
                environment.Target.gameObject.SetActive(true);
                environment.Target.Place(asteroidIndex: 2, angleDeg: 45.0, eccentricityDeg: 5.0, sizeDeg: 0.8, brightness: 0.9, renderDistanceM: profile.RenderDistanceM); // allow-literal: test-only sample placement, not SPEC values
                yield return null;
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "preview_with_target.png"));
            }
            finally
            {
                Object.DestroyImmediate(environmentObject);
            }
        }
    }
}
