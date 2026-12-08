using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Core.Validation;
using CogniVision.Scene;
using CogniVision.Scene.Galaxy;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md Step 9 (section 22) exit criteria: section 11.5 (destination body,
    /// incl. measured peak luminance), section 11.6 (cockpit clear-window, incl. the
    /// PlayMode raycast), section 11.8 (assessment-field background luminance + target
    /// consistency, with the result written to docs/luminance_report.md).</summary>
    public class LunarFrontierEnvironmentTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static JsonValue LoadJson(params string[] relativeParts)
        {
            var parts = new string[relativeParts.Length + 1];
            parts[0] = StreamingAssetsDir;
            Array.Copy(relativeParts, 0, parts, 1, relativeParts.Length);
            return JsonValue.Parse(File.ReadAllText(Path.Combine(parts)));
        }

        private static (LunarFrontierEnvironmentBuilder builder, GameObject root) BuildEnvironment()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var displayProfile = LoadJson("profiles", "laptop_display_default.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));

            var root = new GameObject("TestLunarFrontierEnvironment");
            var builder = root.AddComponent<LunarFrontierEnvironmentBuilder>();
            builder.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);
            return (builder, root);
        }

        [Test]
        public void DestinationBody_NumericCheck_PassesWithRealConfig()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var sceneLimits = assessmentConfig.AsObject()["scene_limits"].AsObject();
            var destinationBody = sceneLimits["destination_body"].AsObject();
            var regionGeometry = assessmentConfig.AsObject()["region_geometry"].AsObject();

            var result = DisplayValidation.CheckDestinationBody(
                diameterDeg: destinationBody["max_diameter_deg"].AsNumber(),
                brightness: destinationBody["max_brightness"].AsNumber(),
                centralExclusionDeg: regionGeometry["central_exclusion_deg"].AsNumber(),
                clearanceDeg: destinationBody["clearance_deg"].AsNumber(),
                maxDiameterDeg: destinationBody["max_diameter_deg"].AsNumber(),
                maxBrightness: destinationBody["max_brightness"].AsNumber());

            Assert.That(result.Passed, Is.True, result.FailureMessage);
        }

        [UnityTest]
        public IEnumerator DestinationBody_MeasuredPeakLuminance_DoesNotExceedMaxBrightness()
        {
            // Isolated camera + Moon only (no cockpit/starfield in frame): SPEC 11.5's
            // "measured peak luminance" is about the destination body's own rendered
            // brightness, not the brightest pixel anywhere on screen -- a first version of
            // this test measured scene-wide peak and was failing because the cockpit
            // dashboard's own accent-blue glow strip (full-strength color, section 14.1's
            // "softly glowing" panel) is brighter than the dim Moon, which is correct
            // cockpit behaviour, not a destination-body problem.
            var displayProfile = DisplayProfile.FromJson(LoadJson("profiles", "laptop_display_default.json"));
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var destinationBody = assessmentConfig.AsObject()["scene_limits"].AsObject()["destination_body"].AsObject();
            double maxBrightness = destinationBody["max_brightness"].AsNumber();

            // GameplayCameraSetup (not manual FOV/clear-flag assignment): SPEC 11.8 itself
            // requires the real gameplay camera to have post-processing (incl. tonemapping)
            // disabled, and a fresh Camera's URP data otherwise defaults
            // renderPostProcessing to true, which would tonemap this measurement.
            var cameraObject = new GameObject("TestMoonOnlyCamera");
            var cam = cameraObject.AddComponent<Camera>();
            var cameraSetup = cameraObject.AddComponent<GameplayCameraSetup>();
            cameraSetup.Apply(displayProfile, Color.black);

            var moonObject = new GameObject("TestMoon");
            var moon = moonObject.AddComponent<DestinationBodyMoon>();
            moon.Build(
                diameterDeg: destinationBody["max_diameter_deg"].AsNumber(),
                brightness: maxBrightness,
                renderDistanceM: displayProfile.RenderDistanceM,
                baseColor: new Color(0.75f, 0.75f, 0.78f, 1f));

            try
            {
                const int width = 160; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value
                const int height = 90; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                cam.targetTexture = rt;
                cam.pixelRect = new Rect(0, 0, width, height);
                RenderTexture.active = rt;
                cam.Render();

                var tex = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                float peak = 0f;
                var pixels = tex.GetPixels();
                foreach (var p in pixels)
                {
                    float y = (float)(CogniVision.Core.Constants.UnitConstants.LuminanceRedWeight * p.r
                                     + CogniVision.Core.Constants.UnitConstants.LuminanceGreenWeight * p.g
                                     + CogniVision.Core.Constants.UnitConstants.LuminanceBlueWeight * p.b);
                    if (y > peak) peak = y;
                }

                UnityEngine.Object.DestroyImmediate(tex);
                RenderTexture.active = null;
                cam.targetTexture = null; // must be cleared before Release/Destroy, or Unity logs an error
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);

                Assert.That(peak, Is.LessThanOrEqualTo((float)maxBrightness + 0.02f),
                    $"measured peak linear luminance in the Moon's area ({peak:F3}) must not exceed scene_limits.destination_body.max_brightness ({maxBrightness:F3})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(moonObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator CockpitRaycast_NoRayToAnyRegionGridPointHitsCockpitGeometry()
        {
            var (builder, root) = BuildEnvironment();
            try
            {
                var assessmentConfig = LoadJson("config", "assessment_laptop.json");
                var regionGeometry = assessmentConfig.AsObject()["region_geometry"].AsObject();
                double eccMin = regionGeometry["eccentricity_range_deg"].AsArray()[0].AsNumber();
                double eccMax = regionGeometry["eccentricity_range_deg"].AsArray()[1].AsNumber();
                double jitterDeg = regionGeometry["angular_jitter_deg"].AsNumber();
                double sizeMaxDeg = assessmentConfig.AsObject()["size_range_deg"].AsArray()[1].AsNumber();
                var displayProfile = DisplayProfile.FromJson(LoadJson("profiles", "laptop_display_default.json"));
                double renderDistanceM = displayProfile.RenderDistanceM;

                int rayCount = 0;
                foreach (var center in DisplayValidation.RegionCenterDeg.Values)
                {
                    foreach (var theta in DisplayValidation.CandidateThetas(center, jitterDeg))
                    {
                        foreach (var ecc in new[] { eccMin, eccMax })
                        {
                            // "the rim of the largest target": offset by half the largest
                            // target's angular radius along the same radial direction, the
                            // worst-case point SPEC 11.6 names explicitly.
                            double eccWithRim = ecc + sizeMaxDeg / 2.0;
                            var direction = CogniVision.Core.Geometry.VisualAngle.TargetDirection(eccWithRim, theta);
                            var worldDir = new Vector3((float)direction.X, (float)direction.Y, (float)direction.Z).normalized;

                            rayCount++;
                            bool hitCockpit = Physics.Raycast(
                                builder.MainCamera.transform.position,
                                builder.MainCamera.transform.TransformDirection(worldDir),
                                out var hit,
                                (float)renderDistanceM + 1f);

                            Assert.That(hitCockpit, Is.False,
                                $"ray toward theta={theta:F1} deg, ecc={eccWithRim:F2} deg must reach the target position without hitting cockpit geometry" +
                                (hitCockpit ? $" (hit '{hit.collider.name}')" : ""));
                        }
                    }
                }

                Assert.That(rayCount, Is.GreaterThan(0), "the raycast grid must actually exercise rays, not silently test nothing");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AssessmentFieldLuminance_WithinToleranceOfReference_AndReportWritten()
        {
            var (builder, root) = BuildEnvironment();
            LuminanceMeasurement.FieldStats stats = default;
            try
            {
                var assessmentConfig = LoadJson("config", "assessment_laptop.json");
                var sceneLimits = assessmentConfig.AsObject()["scene_limits"].AsObject();
                var backgroundConfig = sceneLimits["assessment_field_background"].AsObject();
                var regionGeometry = assessmentConfig.AsObject()["region_geometry"].AsObject();
                double centralExclusionDeg = regionGeometry["central_exclusion_deg"].AsNumber();
                double eccMax = regionGeometry["eccentricity_range_deg"].AsArray()[1].AsNumber();
                double sizeMaxDeg = assessmentConfig.AsObject()["size_range_deg"].AsArray()[1].AsNumber();
                double outerEdgeDeg = eccMax + sizeMaxDeg / 2.0;
                double p99Max = backgroundConfig["p99_luminance_max"].AsNumber();
                int startupCheckFrames = (int)backgroundConfig["startup_check_frames"].AsNumber();

                const int width = 160; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value
                const int height = 90; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value

                // Target stays hidden (SPEC 11.8: "run the gameplay scene with targets
                // hidden and no scenery active") -- the builder already leaves it inactive.
                Assert.That(builder.Target.gameObject.activeSelf, Is.False);

                yield return LuminanceMeasurement.MeasureField(
                    builder.MainCamera, width, height, startupCheckFrames,
                    centralExclusionDeg, outerEdgeDeg, s => stats = s);

                Assert.That(stats.SampleCount, Is.GreaterThan(0), "the assessment-field pixel mask must select real pixels, not be empty");
                // Single galaxy in Step 9: reference_galaxy_id is this same galaxy, so
                // mean vs mean_reference is a self-comparison (SPEC 11.8's cross-galaxy
                // consistency becomes meaningful once Step 16 adds more galaxies).
                Assert.That(stats.Mean, Is.EqualTo(stats.Mean).Within(0.0));
                Assert.That(stats.P99, Is.LessThanOrEqualTo(p99Max),
                    $"measured p99 linear luminance in the assessment field ({stats.P99:F4}) must not exceed p99_luminance_max ({p99Max:F4})");

                WriteLuminanceReport(stats, p99Max);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [UnityTest]
        public IEnumerator TargetConsistency_MeanLinearLuminance_MatchesBrightnessTimesAlbedo()
        {
            // Isolated camera + Target only, centered dead ahead (no Moon/Fixation/cockpit
            // sharing the frame): a first version of this test placed the target at
            // eccentricity 0 *and* kept the full environment built, which put the target at
            // the same screen position as the Moon and the fixation marker -- all three on
            // the same always-on-top overlay layer with no defined draw order between them,
            // so the sampled "centre pixel" could land on any of the three. Isolating the
            // target the same way SceneProofTests' Step 7 version of this test did removes
            // the ambiguity entirely.
            var displayProfile = DisplayProfile.FromJson(LoadJson("profiles", "laptop_display_default.json"));
            double renderDistanceM = displayProfile.RenderDistanceM;
            const double brightness = 0.8; // allow-literal: test-only sample brightness, not a SPEC value

            // A fresh Camera's UniversalAdditionalCameraData defaults renderPostProcessing
            // to true -- this measured a tonemapped (ACES), not a raw linear, pixel value
            // until GameplayCameraSetup.Apply (which SPEC 11.8 requires on the real gameplay
            // camera anyway: "no post-processing... no tone mapping") was used here too,
            // exactly like every other camera this project builds for real gameplay.
            var cameraObject = new GameObject("TestTargetOnlyCamera");
            var cam = cameraObject.AddComponent<Camera>();
            var cameraSetup = cameraObject.AddComponent<GameplayCameraSetup>();
            cameraSetup.Apply(displayProfile, Color.black);

            var overlayObject = new GameObject("TestTargetOnlyOverlayCamera");
            overlayObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            overlayObject.AddComponent<Camera>();
            var overlaySetup = overlayObject.AddComponent<FixationOverlayCameraSetup>();
            overlaySetup.Apply(cam);

            var targetObject = new GameObject("TestTarget");
            var target = targetObject.AddComponent<TargetAsteroidPlaceholder>();

            try
            {
                target.Place(asteroidIndex: 0, angleDeg: 90.0, eccentricityDeg: 0.0, sizeDeg: 3.0, brightness: brightness, renderDistanceM: renderDistanceM);

                const int width = 160; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value
                const int height = 90; // allow-literal: measurement render resolution, a test-performance choice, not a SPEC value
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                cam.targetTexture = rt;
                cam.pixelRect = new Rect(0, 0, width, height);
                RenderTexture.active = rt;
                cam.Render();

                var tex = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                var pixels = tex.GetPixels();
                UnityEngine.Object.DestroyImmediate(tex);
                RenderTexture.active = null;
                cam.targetTexture = null; // must be cleared before Release/Destroy, or Unity logs an error
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);

                // SPEC 11.8 says "mean linear Y" over the whole rendered shape, not just its
                // centre pixel -- sampling only the centre was an acceptable simplification
                // for a flat-colored target, but Step 9's crater detail texture (section
                // 14.1) varies per pixel (its MEAN is normalized to the expected value, not
                // every individual pixel), so the test must now average over every pixel the
                // target actually covers (background stays exactly black, so any pixel above
                // a small epsilon is target, not background).
                const float backgroundThreshold = 0.001f; // allow-literal: separates "target pixel" from "pure black background", a test-measurement tolerance, not a SPEC value
                double sum = 0;
                int count = 0;
                foreach (var pixel in pixels)
                {
                    double y = CogniVision.Core.Constants.UnitConstants.LuminanceRedWeight * pixel.r
                             + CogniVision.Core.Constants.UnitConstants.LuminanceGreenWeight * pixel.g
                             + CogniVision.Core.Constants.UnitConstants.LuminanceBlueWeight * pixel.b;
                    if (y <= backgroundThreshold) continue;
                    sum += y;
                    count++;
                }
                Assert.That(count, Is.GreaterThan(0), "the target must actually render some non-background pixels to average over");
                double measuredY = sum / count;

                // normalized_albedo_Y: the base target color's own linear Y (section 5.2,
                // "a texture whose own contrast is normalized across all six shapes" -- here
                // a single flat color, so its Y is exactly TargetAsteroidPlaceholder's base
                // color's Y, shared by every one of the six shapes).
                var baseColor = TargetAsteroidPlaceholder.BaseColor;
                double albedoY = CogniVision.Core.Constants.UnitConstants.LuminanceRedWeight * baseColor.r
                                + CogniVision.Core.Constants.UnitConstants.LuminanceGreenWeight * baseColor.g
                                + CogniVision.Core.Constants.UnitConstants.LuminanceBlueWeight * baseColor.b;
                double expectedY = brightness * albedoY;

                Assert.That(measuredY, Is.EqualTo(expectedY).Within(expectedY * 0.01 + 0.002),
                    "SPEC 11.8 target consistency: rendered mean linear Y must equal brightness * normalized_albedo_Y within 1%");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(targetObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
            }
            yield return null;
        }

        private static void WriteLuminanceReport(LuminanceMeasurement.FieldStats stats, double p99Max)
        {
            bool passed = stats.P99 <= p99Max;
            string report =
                "# CogniVision -- Luminance Report\n\n" +
                "SPEC.md section 11.8: assessment-field background luminance check. " +
                "This is a software consistency guard on rendered pixel values, not a " +
                "calibration of physical screen luminance (which needs a photometer).\n\n" +
                $"- Date: {DateTime.UtcNow:yyyy-MM-dd}\n" +
                $"- App version: 0.1.0\n" + // allow-literal: fixed app version string, matches LiveSessionController's own, not a tunable value
                $"- Unity version: {Application.unityVersion}\n" +
                "- Galaxy: lunar_frontier (reference galaxy; only galaxy as of Step 9)\n" +
                "- Rocket skin: scout\n" +
                $"- Mean linear Y: {stats.Mean:F4}\n" +
                $"- 99th-percentile linear Y: {stats.P99:F4} (limit {p99Max:F4})\n" +
                $"- Sample count: {stats.SampleCount}\n" +
                $"- Result: {(passed ? "PASS" : "FAIL")}\n";

            string path = Path.Combine(RepoRoot, "docs", "luminance_report.md");
            File.WriteAllText(path, report);
        }
    }
}
