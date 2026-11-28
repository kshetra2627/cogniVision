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
    /// <summary>Not a correctness test: captures a real screenshot of the Step 9 Lunar
    /// Frontier environment (cockpit, starfield, Moon, one target) for the visual reference
    /// comparison the user's quality rules require from Step 7 onward. Writes to
    /// docs/screenshots/step_09/. Same manual camera-to-RenderTexture technique as Steps 7
    /// and 8 (ScreenCapture.CaptureScreenshotAsTexture needs WaitForEndOfFrame, unsupported
    /// in batchmode).</summary>
    public class Step09ScreenshotCapture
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
        public IEnumerator CaptureLunarFrontierGameplay()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var displayProfile = LoadJson("profiles", "laptop_display_default.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));

            var root = new GameObject("ScreenshotLunarFrontierEnvironment");
            var builder = root.AddComponent<LunarFrontierEnvironmentBuilder>();
            builder.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_09");
            Directory.CreateDirectory(outDir);

            try
            {
                var profile = DisplayProfile.FromJson(displayProfile);
                builder.Target.gameObject.SetActive(true);
                builder.Target.Place(asteroidIndex: 2, angleDeg: 45.0, eccentricityDeg: 5.0, sizeDeg: 0.8, brightness: 0.9, renderDistanceM: profile.RenderDistanceM);

                yield return null; // let the starfield take one real Update step

                CaptureCameraToPng(builder.MainCamera, Path.Combine(outDir, "lunar_frontier_gameplay.png"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
