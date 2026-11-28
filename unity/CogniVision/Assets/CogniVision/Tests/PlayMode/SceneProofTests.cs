using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CogniVision.Core.Json;
using CogniVision.Scene;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md Step 7 (section 22) exit criteria: rendering placement test
    /// (within 1 pixel), target luminance consistency test, camera FOV test. Uses the real
    /// laptop_display_default.json profile and design_tokens.json fixation block, not
    /// values typed into the test.</summary>
    public class SceneProofTests
    {
        private const double RenderDistanceM = 10.0;

        private static string StreamingAssetsDir =>
            System.IO.Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadDisplayProfileJson()
        {
            string path = System.IO.Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json");
            string text = System.IO.File.ReadAllText(path);
            return JsonValue.Parse(text);
        }

        private static JsonValue LoadDesignTokensJson()
        {
            string path = System.IO.Path.Combine(StreamingAssetsDir, "config", "design_tokens.json");
            string text = System.IO.File.ReadAllText(path);
            return JsonValue.Parse(text);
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
        public void CameraFov_MatchesDisplayProfileFormula()
        {
            var profile = DisplayProfile.FromJson(LoadDisplayProfileJson());
            BuildCamera(out var cameraObject);
            var cam = cameraObject.GetComponent<Camera>();

            try
            {
                Assert.That(cam.fieldOfView, Is.EqualTo(profile.VerticalFovDeg).Within(1e-4),
                    "Camera.fieldOfView must equal the SPEC 11.3 vertical FOV formula directly.");

                // SPEC 11.3: "A test asserts Unity's resulting horizontal FOV equals
                // 2*atan((width_cm/2)/viewing_distance_cm) within 0.1 degrees."
                double vFovRad = cam.fieldOfView * Mathf.Deg2Rad;
                double hFovRad = 2.0 * Math.Atan(Math.Tan(vFovRad / 2.0) * cam.aspect);
                double hFovDeg = hFovRad * Mathf.Rad2Deg;

                Assert.That(hFovDeg, Is.EqualTo(profile.HorizontalFovDeg).Within(0.1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void CameraSetup_DisablesPostProcessing()
        {
            BuildCamera(out var cameraObject);
            try
            {
                var urpData = cameraObject.GetComponent<Camera>().GetUniversalAdditionalCameraData();
                Assert.That(urpData.renderPostProcessing, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void FixationTarget_AlwaysRendersOnTop_EvenInFrontOfAnOpaqueOccluder()
        {
            BuildCamera(out var cameraObject);
            var cam = cameraObject.GetComponent<Camera>();

            const int width = 200;
            const int height = 200;
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);

            var overlayObject = new GameObject("TestFixationOverlayCamera");
            overlayObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            var overlayCam = overlayObject.AddComponent<Camera>();
            var overlaySetup = overlayObject.AddComponent<FixationOverlayCameraSetup>();
            overlaySetup.Apply(cam); // adds overlayCam to cam's URP camera stack

            var fixationObject = new GameObject("TestFixation");
            fixationObject.transform.position = new Vector3(0, 0, (float)RenderDistanceM);
            var fixation = fixationObject.AddComponent<FixationTarget>();
            var tokens = DesignTokensLoader.LoadFixationTokens(LoadDesignTokensJson());
            fixation.Build(tokens, RenderDistanceM);

            // An opaque, bright-red occluder placed between the camera and the fixation
            // target -- with normal depth testing (or two independent Camera.Render() calls
            // to the same RenderTexture, which URP's Render Graph does not reliably
            // composite -- see DECISIONS.md) this would hide the fixation, or the occluder
            // itself would vanish along with the rest of the base camera's render.
            var occluder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            occluder.transform.position = new Vector3(0, 0, (float)(RenderDistanceM / 2.0));
            occluder.transform.localScale = Vector3.one * (float)(RenderDistanceM / 2.0);
            var occluderMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red };
            occluder.GetComponent<MeshRenderer>().sharedMaterial = occluderMaterial;

            try
            {
                RenderTexture.active = rt;
                cam.Render(); // base camera: URP renders the stack (occluder, then the overlay's fixation) in one call
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                // The fixation core is only a few pixels wide at this resolution (true to its
                // real angular size), so sub-pixel rasterization can shift its exact rendered
                // centre by a pixel -- sample the bluest pixel in a small window around the
                // geometric centre rather than one exact pixel.
                const int searchRadius = 10; // allow-literal: pixel search window, not a SPEC value
                Color bluestNearCenter = Color.black;
                for (int dy = -searchRadius; dy <= searchRadius; dy++)
                {
                    for (int dx = -searchRadius; dx <= searchRadius; dx++)
                    {
                        var p = tex.GetPixel(width / 2 + dx, height / 2 + dy);
                        if (p.b - p.r > bluestNearCenter.b - bluestNearCenter.r) bluestNearCenter = p;
                    }
                }

                // A corner of the frame the fixation never reaches, still inside the giant
                // occluder cube (which fills the whole view) -- proves the base camera's own
                // render (the occluder) was not erased by the overlay pass.
                var cornerPixel = tex.GetPixel(2, 2);

                UnityEngine.Object.Destroy(tex);
                RenderTexture.active = null;

                // The fixation's accent-blue core must win somewhere near the centre, not the
                // occluder's red, proving the "always drawn on top" behaviour (SPEC 14.1)
                // rather than relying on draw order or distance.
                Assert.That(bluestNearCenter.b, Is.GreaterThan(bluestNearCenter.r),
                    $"expected the fixation's blue core on top of the red occluder near the center, bluest pixel found was {bluestNearCenter}");
                Assert.That(cornerPixel.r, Is.GreaterThan(cornerPixel.b),
                    $"expected the occluder's red to still be visible away from the fixation, got {cornerPixel} -- the base camera's render must not be erased by the overlay pass");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(fixationObject);
                UnityEngine.Object.DestroyImmediate(occluder);
                UnityEngine.Object.DestroyImmediate(overlayObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void TargetPlacement_RendersWithinOnePixelOfPredictedScreenPosition()
        {
            var profile = DisplayProfile.FromJson(LoadDisplayProfileJson());
            BuildCamera(out var cameraObject);
            var cam = cameraObject.GetComponent<Camera>();

            const int width = 800;
            const int height = 600;
            var rt = new RenderTexture(width, height, 24);
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);

            var targetObject = new GameObject("TestTarget");
            var placeholder = targetObject.AddComponent<TargetAsteroidPlaceholder>();

            try
            {
                foreach (var (angleDeg, eccentricityDeg) in new (double, double)[]
                         {
                             (90.0, 5.0),   // Upper, cardinal
                             (0.0, 5.0),    // Right, cardinal
                             (45.0, 5.0),   // Upper-right, diagonal
                             (225.0, 7.0),  // Bottom-left, diagonal, larger eccentricity
                         })
                {
                    placeholder.Place(asteroidIndex: 0, angleDeg, eccentricityDeg, sizeDeg: 1.0, brightness: 1.0, renderDistanceM: RenderDistanceM);

                    var worldPos = targetObject.transform.position;
                    Vector3 predictedScreen = cam.WorldToScreenPoint(worldPos);

                    RenderTexture.active = rt;
                    cam.Render();
                    var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();

                    Vector2 centroid = FindLitPixelCentroid(tex);
                    UnityEngine.Object.Destroy(tex);
                    RenderTexture.active = null;

                    double dx = Math.Abs(centroid.x - predictedScreen.x);
                    double dy = Math.Abs(centroid.y - predictedScreen.y);

                    Assert.That(dx, Is.LessThanOrEqualTo(1.0),
                        $"angle={angleDeg} ecc={eccentricityDeg}: rendered centroid x={centroid.x} vs predicted x={predictedScreen.x}");
                    Assert.That(dy, Is.LessThanOrEqualTo(1.0),
                        $"angle={angleDeg} ecc={eccentricityDeg}: rendered centroid y={centroid.y} vs predicted y={predictedScreen.y}");
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(targetObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void TargetLuminance_ScalesWithBrightness_AndIgnoresSceneLighting()
        {
            BuildCamera(out var cameraObject);
            var cam = cameraObject.GetComponent<Camera>();

            const int width = 400;
            const int height = 300;
            // Linear read/write (not the default gamma RenderTexture): SPEC 5.2's
            // "brightness scales the final color uniformly" is a claim about the linear
            // multiply the shader actually performs (Step 9 fixed CvFixedUnlit's _Color to
            // not be gamma-decoded, SPEC 11.8); measuring through a gamma-space readback no
            // longer reflects that relationship 1:1.
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);

            // A bright scene light that must NOT affect the target's rendered luminance
            // (SPEC 5.2: the fixed unlit target shader ignores scene lights).
            var lightObject = new GameObject("TestBrightLight");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 8.0f;

            var targetObject = new GameObject("TestTarget");
            var placeholder = targetObject.AddComponent<TargetAsteroidPlaceholder>();

            try
            {
                float lumHigh = RenderAndMeasureCenterLuminance(cam, rt, placeholder, brightness: 1.0);
                float lumLow = RenderAndMeasureCenterLuminance(cam, rt, placeholder, brightness: 0.5);

                Assert.That(lumHigh, Is.GreaterThan(lumLow),
                    "A brighter target config must render a brighter pixel.");
                Assert.That(lumHigh / lumLow, Is.EqualTo(2.0).Within(0.15),
                    "brightness scales the rendered color by the same ratio (SPEC 5.2).");

                light.enabled = false;
                float lumLightOff = RenderAndMeasureCenterLuminance(cam, rt, placeholder, brightness: 1.0);
                light.enabled = true;
                float lumLightOn = RenderAndMeasureCenterLuminance(cam, rt, placeholder, brightness: 1.0);

                Assert.That(lumLightOn, Is.EqualTo(lumLightOff).Within(0.02f),
                    "the fixed unlit target shader must ignore scene lights (SPEC 5.2).");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(targetObject);
                UnityEngine.Object.DestroyImmediate(lightObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
        }

        private static float RenderAndMeasureCenterLuminance(Camera cam, RenderTexture rt, TargetAsteroidPlaceholder placeholder, double brightness)
        {
            placeholder.Place(asteroidIndex: 0, angleDeg: 90.0, eccentricityDeg: 0.0, sizeDeg: 2.0, brightness: brightness, renderDistanceM: RenderDistanceM);

            RenderTexture.active = rt;
            cam.Render();
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBAHalf, false, true);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();

            var center = tex.GetPixel(rt.width / 2, rt.height / 2);
            UnityEngine.Object.DestroyImmediate(tex);
            RenderTexture.active = null;

            return center.grayscale;
        }

        /// <summary>Centroid of every pixel brighter than half the single brightest pixel
        /// found -- a flat-shaded disc on a black background renders as a uniform-colour
        /// blob with an anti-aliased edge, so the single brightest pixel is an arbitrary tie
        /// (whichever the scan hits first), not the shape's centre. Averaging over the whole
        /// lit footprint gives the true projected centre instead.</summary>
        private static Vector2 FindLitPixelCentroid(Texture2D tex)
        {
            var pixels = tex.GetPixels32();
            int maxValue = 0;
            foreach (var p in pixels)
            {
                int value = p.r + p.g + p.b;
                if (value > maxValue) maxValue = value;
            }

            int threshold = maxValue / 2;
            double sumX = 0, sumY = 0;
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                int value = pixels[i].r + pixels[i].g + pixels[i].b;
                if (value <= threshold) continue;
                sumX += i % tex.width;
                sumY += i / tex.width;
                count++;
            }

            if (count == 0) return new Vector2(-1, -1);
            return new Vector2((float)(sumX / count), (float)(sumY / count));
        }
    }
}
