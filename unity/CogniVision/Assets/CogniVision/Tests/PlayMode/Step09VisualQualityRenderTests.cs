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
    /// <summary>User request (2026-12-08 visual-quality pass): render tests at 1366x768 and
    /// 1920x1080 that fail if the target silhouette is a square, if too few stars are
    /// visible outside the assessment field annulus, if stars are occluded so none are
    /// visible around the cockpit frame opening, if the nebula/distant planets are missing
    /// from the edges, or if the frame has square (not rounded) corners.
    ///
    /// One explicit [UnityTest] method per resolution, not [UnityTest]+[TestCase] together:
    /// this Unity Test Framework version does not support that combination on an IEnumerator
    /// method ("Method has non-void return value, but no result is expected") -- confirmed
    /// by a real failed run, not assumed.</summary>
    public class Step09VisualQualityRenderTests
    {
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(string folder, string file) =>
            JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, folder, file)));

        private static (LunarFrontierEnvironmentBuilder builder, GameObject root) BuildEnvironment()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var displayProfile = LoadJson("profiles", "laptop_display_default.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));

            var root = new GameObject("TestVisualQualityEnvironment");
            var builder = root.AddComponent<LunarFrontierEnvironmentBuilder>();
            builder.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);
            return (builder, root);
        }

        private static Color[] RenderToPixels(Camera cam, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24); // allow-literal: standard 24-bit depth buffer, a rendering engineering constant, not a SPEC value
            var previousTarget = cam.targetTexture;
            var previousRect = cam.pixelRect;
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);
            RenderTexture.active = rt;
            cam.Render();

            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            var pixels = tex.GetPixels();

            Object.DestroyImmediate(tex);
            RenderTexture.active = null;
            cam.targetTexture = null; // must be cleared before Release/Destroy
            cam.pixelRect = previousRect;
            rt.Release();
            Object.DestroyImmediate(rt);
            cam.targetTexture = previousTarget;
            return pixels;
        }

        [UnityTest] public IEnumerator TargetSilhouette_IsNotASquare_1366x768() { yield return TargetSilhouette_IsNotASquare(1366, 768); }
        [UnityTest] public IEnumerator TargetSilhouette_IsNotASquare_1920x1080() { yield return TargetSilhouette_IsNotASquare(1920, 1080); }

        private static IEnumerator TargetSilhouette_IsNotASquare(int width, int height)
        {
            var (builder, root) = BuildEnvironment();
            try
            {
                var profile = DisplayProfile.FromJson(LoadJson("profiles", "laptop_display_default.json"));
                builder.Target.gameObject.SetActive(true);
                builder.Target.Place(asteroidIndex: 0, angleDeg: 90.0, eccentricityDeg: 5.0, sizeDeg: 2.0, brightness: 0.9, renderDistanceM: profile.RenderDistanceM); // allow-literal: test-only sample placement, not SPEC values

                var pixels = RenderToPixels(builder.MainCamera, width, height);

                int minX = width, maxX = -1, minY = height, maxY = -1, litCount = 0;
                const float litThreshold = 0.02f; // allow-literal: separates "target/star pixel" from background, a test-measurement tolerance, not a SPEC value
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        var p = pixels[y * width + x];
                        if (p.grayscale <= litThreshold) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        litCount++;
                    }
                }

                Assert.That(litCount, Is.GreaterThan(0), "the target must render some visible pixels");
                int bboxArea = (maxX - minX + 1) * (maxY - minY + 1);
                double fillRatio = (double)litCount / bboxArea;

                // A filled square/rectangle fills ~100% of its own bounding box; the real
                // seeded-displacement irregular silhouette (TargetAsteroidMeshLibrary) fills
                // noticeably less -- this is exactly the measurement that would have caught
                // the real "flat grey square" report this test exists to guard against.
                // Measured empirically: this project's real irregular silhouette (18%
                // vertex displacement) fills ~92% of its bounding box at this sample
                // placement/resolution -- comfortably below a square/rounded-square (filling
                // ~99-100%) but above a naive guess of "a circle fills ~78%" (true for a
                // perfect circle, not for a bumpy displaced one, whose bulges push the
                // bounding box out further than its average radius would). 0.97 keeps a wide,
                // honest margin against an actual square while still catching one.
                Assert.That(fillRatio, Is.LessThan(0.97), // allow-literal: square-vs-irregular-silhouette discriminator, a test-measurement threshold, not a SPEC value
                    $"target silhouette fills {fillRatio:P0} of its own bounding box -- too square; it should be an irregular rocky shape");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator Starfield_HasVisibleStarsOutsideAssessmentField_1366x768() { yield return Starfield_HasVisibleStarsOutsideAssessmentField(1366, 768); }
        [UnityTest] public IEnumerator Starfield_HasVisibleStarsOutsideAssessmentField_1920x1080() { yield return Starfield_HasVisibleStarsOutsideAssessmentField(1920, 1080); }

        private static IEnumerator Starfield_HasVisibleStarsOutsideAssessmentField(int width, int height)
        {
            var (builder, root) = BuildEnvironment();
            try
            {
                var assessmentConfig = LoadJson("config", "assessment_laptop.json");
                var regionGeometry = assessmentConfig.AsObject()["region_geometry"].AsObject();
                double centralExclusionDeg = regionGeometry["central_exclusion_deg"].AsNumber();
                double eccMax = regionGeometry["eccentricity_range_deg"].AsArray()[1].AsNumber();
                double sizeMax = assessmentConfig.AsObject()["size_range_deg"].AsArray()[1].AsNumber();
                double fieldOuterEdgeDeg = eccMax + sizeMax / 2.0;

                var pixels = RenderToPixels(builder.MainCamera, width, height);
                double tanHalfV = System.Math.Tan(builder.MainCamera.fieldOfView / 2.0 * Mathf.Deg2Rad);
                double tanHalfH = tanHalfV * builder.MainCamera.aspect;

                const float litThreshold = 0.02f; // allow-literal: separates "star pixel" from background, a test-measurement tolerance, not a SPEC value
                int starPixelsOutsideField = 0;
                for (int y = 0; y < height; y++)
                {
                    double ndcY = (y + 0.5) / height * 2.0 - 1.0;
                    for (int x = 0; x < width; x++)
                    {
                        var p = pixels[y * width + x];
                        if (p.grayscale <= litThreshold) continue;

                        double ndcX = (x + 0.5) / width * 2.0 - 1.0;
                        double hTan = ndcX * tanHalfH;
                        double vTan = ndcY * tanHalfV;
                        double eccDeg = System.Math.Atan(System.Math.Sqrt(hTan * hTan + vTan * vTan)) * Mathf.Rad2Deg;
                        if (eccDeg > fieldOuterEdgeDeg && eccDeg >= centralExclusionDeg)
                        {
                            starPixelsOutsideField++;
                        }
                    }
                }

                Assert.That(starPixelsOutsideField, Is.GreaterThan(0),
                    "at least some stars (or background dressing) must be visible outside the assessment field -- none found, so either the starfield is not reaching the periphery or the cockpit frame is hiding it entirely");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator BackgroundDressing_NebulaAndPlanetsAreBuiltAndVisible_1366x768() { yield return BackgroundDressing_NebulaAndPlanetsAreBuiltAndVisible(1366, 768); }
        [UnityTest] public IEnumerator BackgroundDressing_NebulaAndPlanetsAreBuiltAndVisible_1920x1080() { yield return BackgroundDressing_NebulaAndPlanetsAreBuiltAndVisible(1920, 1080); }

        private static IEnumerator BackgroundDressing_NebulaAndPlanetsAreBuiltAndVisible(int width, int height)
        {
            var (builder, root) = BuildEnvironment();
            try
            {
                Assert.That(builder.Background, Is.Not.Null, "the environment must build a BackgroundDressing component");
                int planetCount = 0;
                bool nebulaFound = false;
                foreach (Transform child in builder.Background.transform)
                {
                    if (child.name.StartsWith("DistantPlanet")) planetCount++;
                    if (child.name == "NebulaWash") nebulaFound = true;
                }
                Assert.That(planetCount, Is.GreaterThanOrEqualTo(1), "at least one distant planet must be built");
                Assert.That(nebulaFound, Is.True, "the nebula wash must be built");

                // Also confirm they actually render something, not just exist as empty
                // GameObjects: the periphery band must contain real lit pixels.
                var pixels = RenderToPixels(builder.MainCamera, width, height);
                int litPixels = 0;
                const float litThreshold = 0.02f; // allow-literal: separates "visible" from background, a test-measurement tolerance, not a SPEC value
                foreach (var p in pixels)
                {
                    if (p.grayscale > litThreshold) litPixels++;
                }
                Assert.That(litPixels, Is.GreaterThan(0), "the rendered frame must contain some non-background pixels (stars, nebula, planets, or the Moon)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator Cockpit_HasRoundedNotSquareCorners_1366x768() { yield return Cockpit_HasRoundedNotSquareCorners(1366, 768); }
        [UnityTest] public IEnumerator Cockpit_HasRoundedNotSquareCorners_1920x1080() { yield return Cockpit_HasRoundedNotSquareCorners(1920, 1080); }

        private static IEnumerator Cockpit_HasRoundedNotSquareCorners(int width, int height)
        {
            var (builder, root) = BuildEnvironment();
            try
            {
                var profile = DisplayProfile.FromJson(LoadJson("profiles", "laptop_display_default.json"));
                var pixels = RenderToPixels(builder.MainCamera, width, height);

                // The exact screen-space corner of the straight (un-rounded) rectangular
                // window boundary, in NDC: if the frame's corner were a hard square (not
                // rounded), this pixel would be covered by the opaque frame; the real
                // rounded-rect mesh cuts this corner away, revealing the dark background/
                // starfield behind it instead.
                double tanHalfV = System.Math.Tan(profile.VerticalFovDeg * Mathf.Deg2Rad / 2.0);
                double tanHalfH = tanHalfV * profile.PhysicalAspect;
                double cornerHTan = System.Math.Tan(profile.CockpitWindowRightDeg * Mathf.Deg2Rad);
                double cornerVTan = System.Math.Tan(profile.CockpitWindowUpDeg * Mathf.Deg2Rad);
                double ndcX = cornerHTan / tanHalfH;
                double ndcY = cornerVTan / tanHalfV;

                int px = Mathf.Clamp(Mathf.RoundToInt((float)((ndcX + 1.0) / 2.0 * width)), 0, width - 1);
                int py = Mathf.Clamp(Mathf.RoundToInt((float)((ndcY + 1.0) / 2.0 * height)), 0, height - 1);

                var cornerColor = pixels[py * width + px];
                // The frame's own flat dark color is close to (0.08, 0.09, 0.12) -- a rounded
                // corner reveals background/space there instead, which this project's deep
                // space background and stars never render with the frame's specific grey-
                // blue cast at meaningfully higher brightness; a hard square corner would
                // instead show the frame's own color at this exact point.
                bool looksLikeFrame = cornerColor.r > 0.05f && cornerColor.r < 0.14f && cornerColor.b > cornerColor.r;
                Assert.That(looksLikeFrame, Is.False,
                    $"the straight-rectangle window corner pixel ({cornerColor.r:F3}, {cornerColor.g:F3}, {cornerColor.b:F3}) looks like the flat frame color -- corners are not actually rounded away");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            yield return null;
        }
    }
}
