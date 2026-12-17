using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>HUMAN_CHECKS bug fix, 2026-12-17: the user reported the real First-time setup
    /// screen "looks unfinished: full-width white boxes on light blue, and the button has a
    /// two-tone stripe." Quality rule 2 (any step that changes something visible captures a
    /// real screenshot) -- this is the first real screenshot ever taken of
    /// FirstRunSetupController (it had none before this fix). Same manual
    /// camera-to-RenderTexture technique as every other screenshot test.</summary>
    public class ClinicianShellVisualFixScreenshotCapture
    {
        private const int Width = 1920;
        private const int Height = 1080;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static StringTable LoadStringTable(string folder, string file) =>
            StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static void CaptureCameraToPng(Camera camera, string path)
        {
            var rt = new RenderTexture(Width, Height, 24);
            var previousTarget = camera.targetTexture;
            var previousRect = camera.pixelRect;

            camera.targetTexture = rt;
            camera.pixelRect = new Rect(0, 0, Width, Height);

            RenderTexture.active = rt;
            camera.Render();

            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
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
        public IEnumerator CaptureFirstRunSetup()
        {
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");

            var controllerObject = new GameObject("FirstRunSetup");
            var controller = controllerObject.AddComponent<FirstRunSetupController>();
            controller.Build(strings, designTokens);
            var screen = controllerObject.GetComponent<ClinicianScrollScreen>();

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "clinician_shell_visual_fix");
            Directory.CreateDirectory(outDir);

            try
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                CaptureCameraToPng(screen.RenderCamera, Path.Combine(outDir, "first_run_setup.png"));
            }
            finally
            {
                Object.DestroyImmediate(controllerObject);
            }
        }

    }
}
