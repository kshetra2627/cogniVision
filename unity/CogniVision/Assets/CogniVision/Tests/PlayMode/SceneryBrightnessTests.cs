using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Scene;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 11.8/5.3: "Brightness after galaxy lighting must stay &lt;=
    /// scenery_asteroids.max_brightness", which is itself always &lt; brightness_range[0] (the
    /// dimmest a target is ever allowed to be, SPEC 3.3's decorative-brightness validation
    /// rule). Proven here by actually rendering both a scenery asteroid (at its configured
    /// max_brightness) and a target asteroid (at its dimmest configured brightness) through
    /// the same camera/shader and comparing real measured pixel luminance -- not just
    /// asserting on the config numbers, which `ConfigLoaderTests.DecorativeBrightnessRule_*`
    /// already covers. Reuses the exact camera setup and single-pixel-readback technique
    /// `SceneProofTests.BuildCamera`/`RenderAndMeasureCenterLuminance` already established for
    /// target brightness, so this is an apples-to-apples comparison under conditions already
    /// proven to render `TargetAsteroidPlaceholder` correctly.</summary>
    public class SceneryBrightnessTests
    {
        private const double RenderDistanceM = 10.0;
        private const double DimmestTargetBrightness = 0.3; // allow-literal: the shipped assessment_laptop.json's brightness_range[0]
        private const double SceneryMaxBrightness = 0.25; // allow-literal: the shipped assessment_laptop.json's scene_limits.scenery_asteroids.max_brightness

        private static string StreamingAssetsDir =>
            System.IO.Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadDisplayProfileJson()
        {
            string path = System.IO.Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json");
            return JsonValue.Parse(System.IO.File.ReadAllText(path));
        }

        private static JsonValue LoadDesignTokensJson()
        {
            string path = System.IO.Path.Combine(StreamingAssetsDir, "config", "design_tokens.json");
            return JsonValue.Parse(System.IO.File.ReadAllText(path));
        }

        private static Camera BuildCamera(out GameObject cameraObject)
        {
            cameraObject = new GameObject("TestGameplayCamera");
            cameraObject.transform.position = Vector3.zero;
            cameraObject.transform.rotation = Quaternion.identity;
            var cam = cameraObject.AddComponent<Camera>();
            var setup = cameraObject.AddComponent<GameplayCameraSetup>();
            setup.Apply(DisplayProfile.FromJson(LoadDisplayProfileJson()), DesignTokensLoader.LoadDeepSpaceBackgroundColor(LoadDesignTokensJson()));
            return cam;
        }

        [Test]
        public void SceneryAtItsConfiguredMaxBrightness_IsRenderedDimmerThanTheDimmestTarget()
        {
            var cam = BuildCamera(out var cameraObject);

            const int width = 400;
            const int height = 300;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);

            var targetObject = new GameObject("TestTarget");
            var target = targetObject.AddComponent<TargetAsteroidPlaceholder>();

            var sceneryObject = new GameObject("TestScenery");
            var sceneryFilter = sceneryObject.AddComponent<MeshFilter>();
            var sceneryRenderer = sceneryObject.AddComponent<MeshRenderer>();
            var sceneryMaterial = new Material(Shader.Find("CogniVision/FixedUnlit"));
            sceneryRenderer.sharedMaterial = sceneryMaterial;
            sceneryObject.layer = SceneLayers.FixationLayer;

            try
            {
                target.Place(asteroidIndex: 0, angleDeg: 90.0, eccentricityDeg: 0.0, sizeDeg: 2.0, brightness: DimmestTargetBrightness, renderDistanceM: RenderDistanceM);
                float targetLuminance = RenderAndMeasureCenterLuminance(cam, rt, width, height);
                target.gameObject.SetActive(false);

                sceneryFilter.sharedMesh = SceneryAsteroidMeshLibrary.GetMesh("rocky", 0);
                sceneryMaterial.SetColor("_Color", SceneryAsteroidMeshLibrary.GetCategoryColor("rocky") * (float)SceneryMaxBrightness);
                sceneryObject.transform.position = new Vector3(0f, 0f, (float)RenderDistanceM);
                sceneryObject.transform.localScale = Vector3.one * (float)(RenderDistanceM * System.Math.Tan(2.0 * System.Math.PI / 180.0));
                float sceneryLuminance = RenderAndMeasureCenterLuminance(cam, rt, width, height);

                Assert.That(sceneryLuminance, Is.LessThan(targetLuminance),
                    "scenery rendered at its configured max_brightness must be dimmer than a target rendered at its dimmest configured brightness (SPEC 11.8)");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(targetObject);
                Object.DestroyImmediate(sceneryObject);
                Object.DestroyImmediate(cameraObject);
            }
        }

        private static float RenderAndMeasureCenterLuminance(Camera cam, RenderTexture rt, int width, int height)
        {
            RenderTexture.active = rt;
            cam.Render();
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBAHalf, false, true);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();

            var center = tex.GetPixel(width / 2, height / 2);
            Object.DestroyImmediate(tex);
            return 0.2126f * center.r + 0.7152f * center.g + 0.0722f * center.b;
        }
    }
}
