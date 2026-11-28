using System.IO;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Scene;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>Not a correctness test: captures a real screenshot of Step 7's scene proof
    /// (camera + fixation target + one target placeholder) at 1920x1080 for the visual
    /// reference comparison the user's 2026-11-24 quality rules require from Step 7 onward.
    /// Writes to docs/screenshots/step_07/, committed alongside the code.</summary>
    public class Step07ScreenshotCapture
    {
        private const double RenderDistanceM = 10.0;
        private const int ScreenshotWidth = 1920;
        private const int ScreenshotHeight = 1080;

        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        [Test]
        public void CaptureGameplaySceneProof_WritesScreenshot()
        {
            var profileJson = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json")));
            var tokensJson = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json")));
            var profile = DisplayProfile.FromJson(profileJson);

            var cameraObject = new GameObject("ScreenshotCamera");
            var cam = cameraObject.AddComponent<Camera>();
            // No galaxy art or cockpit yet (Step 9/10) -- see step report: clears to the
            // design tokens' deep-space background rather than a placeholder art scene.
            cameraObject.AddComponent<GameplayCameraSetup>().Apply(profile, DesignTokensLoader.LoadDeepSpaceBackgroundColor(tokensJson));

            var overlayObject = new GameObject("FixationOverlayCamera");
            overlayObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            overlayObject.AddComponent<Camera>();
            overlayObject.AddComponent<FixationOverlayCameraSetup>().Apply(cam); // adds to cam's URP camera stack

            var fixationObject = new GameObject("Fixation");
            fixationObject.transform.position = new Vector3(0, 0, (float)RenderDistanceM);
            var fixation = fixationObject.AddComponent<FixationTarget>();
            fixation.Build(DesignTokensLoader.LoadFixationTokens(tokensJson), RenderDistanceM);

            var targetObject = new GameObject("Target");
            var placeholder = targetObject.AddComponent<TargetAsteroidPlaceholder>();
            placeholder.Place(asteroidIndex: 0, angleDeg: 45.0, eccentricityDeg: 5.0, sizeDeg: 0.8, brightness: 0.9, renderDistanceM: RenderDistanceM);

            var rt = new RenderTexture(ScreenshotWidth, ScreenshotHeight, 24);
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, ScreenshotWidth, ScreenshotHeight);

            try
            {
                RenderTexture.active = rt;
                cam.Render(); // base camera; URP renders the stacked overlay (fixation) in the same call

                var tex = new Texture2D(ScreenshotWidth, ScreenshotHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, ScreenshotWidth, ScreenshotHeight), 0, 0);
                tex.Apply();

                string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_07");
                Directory.CreateDirectory(outDir);
                string outPath = Path.Combine(outDir, "gameplay_scene_proof.png");
                File.WriteAllBytes(outPath, tex.EncodeToPNG());

                UnityEngine.Object.Destroy(tex);
                RenderTexture.active = null;

                Assert.That(File.Exists(outPath), Is.True, "screenshot file was not written");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(fixationObject);
                UnityEngine.Object.DestroyImmediate(targetObject);
                UnityEngine.Object.DestroyImmediate(overlayObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
