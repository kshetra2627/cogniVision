using System.IO;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Scene.Galaxy;
using CogniVision.Session.UI;

namespace CogniVision.Session
{
    /// <summary>Development preview scene (Step 12, 2026-12-09): the real patient-facing
    /// screen flow (`PatientFlowController`) running INSIDE the real Lunar Frontier
    /// environment, for visual review and screenshot capture. Scene:
    /// `Assets/CogniVision/Scenes/PreviewPatientFlow.unity`. Gated out of release builds,
    /// same reasoning as `PreviewLunarFrontierLiveSessionBootstrap` (this is a dev preview,
    /// not the production screen hand-off -- see DECISIONS.md "Step 12: screens built,
    /// production session hand-off still open").</summary>
#if UNITY_INCLUDE_TESTS
    public sealed class PreviewPatientFlowBootstrap : MonoBehaviour
    {
        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private void Start()
        {
            EventSystemSetup.EnsureExists();

            var assessmentConfig = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "assessment_laptop.json")));
            var displayProfile = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json")));
            var designTokens = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json")));
            var strings = StringTable.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "strings", "en.json")));
            var catalog = GalaxyCatalog.FromJson(JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "galaxy_catalog.json"))));

            var environmentObject = new GameObject("LunarFrontierEnvironment");
            var environment = environmentObject.AddComponent<Scene.Galaxy.LunarFrontierEnvironmentBuilder>();
            environment.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);
            environment.Target.gameObject.SetActive(false);

            var flowObject = new GameObject("PatientFlowController");
            var flow = flowObject.AddComponent<PatientFlowController>();
            flow.Build(environment.MainCamera, assessmentConfig, strings, designTokens, catalog, hasSeenTutorial: false);

            gameObject.AddComponent<GameViewResolutionNotice>().TargetCamera = environment.MainCamera;
        }
    }
#endif
}
