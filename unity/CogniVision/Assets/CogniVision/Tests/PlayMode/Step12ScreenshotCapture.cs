using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene.Galaxy;
using CogniVision.Session.UI;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 22 quality rule 2 (docs/PROGRESS.md): real 1920x1080
    /// screenshots of new visible UI, for comparison against docs/ui_reference/
    /// cognivision_reference.png. Same manual camera-to-RenderTexture technique as every
    /// earlier screenshot test (WaitForEndOfFrame-based ScreenCapture APIs do not work in
    /// batchmode).</summary>
    public class Step12ScreenshotCapture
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
        public IEnumerator CapturePatientFlowScreens()
        {
            var assessmentConfig = LoadJson("config", "assessment_laptop.json");
            var displayProfile = LoadJson("profiles", "laptop_display_default.json");
            var designTokens = LoadJson("config", "design_tokens.json");
            var strings = LoadStringTable("strings", "en.json");
            var catalog = GalaxyCatalog.FromJson(LoadJson("config", "galaxy_catalog.json"));

            var environmentObject = new GameObject("PreviewEnvironment");
            var environment = environmentObject.AddComponent<Scene.Galaxy.LunarFrontierEnvironmentBuilder>();
            environment.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);
            environment.Target.gameObject.SetActive(false);
            // HUMAN_CHECKS bug fix, 2026-12-22: "the fixation circle overlaps the text (past
            // 67)" on Mission Complete. ProductionSessionController hides this same Fixation
            // crosshair immediately after building the environment, then keeps it in sync via
            // StateChanged (see its own doc comment) -- the explicit hide here matters because
            // PatientFlowController.Build() below fires its first StateChanged(Welcome) before
            // anyone has subscribed to it, same as in production, so the subscription alone is
            // not enough to hide it for the Welcome screenshot. This screenshot harness built
            // PatientFlowController standalone and never did either, so Fixation stayed at its
            // default active state through every patient-menu screen captured here -- a harness
            // gap that made the regenerated comparison screenshots misrepresent the real,
            // already-fixed app.
            environment.Fixation.gameObject.SetActive(false);

            var flowObject = new GameObject("PatientFlow");
            var flow = flowObject.AddComponent<PatientFlowController>();
            flow.Build(environment.MainCamera, assessmentConfig, strings, designTokens, catalog, hasSeenTutorial: false);
            flow.StateChanged += state => environment.Fixation.gameObject.SetActive(state == PatientFlowController.State.Countdown);

            string outDir = Path.Combine(RepoRoot, "docs", "screenshots", "step_12");
            Directory.CreateDirectory(outDir);

            try
            {
                yield return null;
                Assert.IsFalse(environment.Fixation.gameObject.activeSelf, "Fixation must be hidden on the Welcome screen.");
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "patient_welcome.png"));

                AdvanceTo(flow, PatientFlowController.State.GalaxySelection);
                yield return null;
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "patient_galaxy_selection.png"));

                AdvanceTo(flow, PatientFlowController.State.MissionBriefing);
                yield return null;
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "patient_mission_briefing.png"));

                AdvanceTo(flow, PatientFlowController.State.Calibration);
                yield return null;
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "patient_calibration.png"));

                flow.ShowMissionComplete(asteroidsFlownPast: 54, newGalaxyUnlockedName: null, newShipUnlockedName: null); // allow-literal: representative sample count for this screenshot only, not a SPEC value
                yield return null;
                Assert.IsFalse(environment.Fixation.gameObject.activeSelf, "Fixation must be hidden on Mission Complete, not overlapping its text (HUMAN_CHECKS 2026-12-22).");
                CaptureCameraToPng(environment.MainCamera, Path.Combine(outDir, "patient_mission_complete.png"));
            }
            finally
            {
                Object.DestroyImmediate(flowObject);
                Object.DestroyImmediate(environmentObject);
            }
        }

        /// <summary>There is no public "jump to state" API on PatientFlowController by
        /// design -- production code only ever advances via a real Space press through
        /// Update(), which simulating here would need the full Input System test package for
        /// no behavioral benefit (navigation logic itself is covered by
        /// PatientFlowControllerTests, not this screenshot tool). Reflection into the private
        /// ShowOnly(state) is the simplest way to put the real screens in front of the real
        /// camera for a screenshot, with zero risk of this test diverging from what ShowOnly
        /// actually does (it calls the exact same method production code calls).</summary>
        private static void AdvanceTo(PatientFlowController flow, PatientFlowController.State state)
        {
            var method = typeof(PatientFlowController).GetMethod("ShowOnly",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            method.Invoke(flow, new object[] { state, false });
        }
    }
}
