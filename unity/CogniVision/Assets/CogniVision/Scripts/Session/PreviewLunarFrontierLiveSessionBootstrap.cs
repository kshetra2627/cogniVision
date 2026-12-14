using System.IO;
using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Scene.Galaxy;

namespace CogniVision.Session
{
    /// <summary>Development preview scene (user request, 2026-12-08): a real live 8-trial
    /// session -- the same trial engine, timing and rules as `LiveSessionController` -- running
    /// INSIDE the real Lunar Frontier environment (cockpit, starfield, Moon, real target
    /// asteroids) built by `LunarFrontierEnvironmentBuilder`, instead of `LiveSessionController`'s
    /// own plain background. Scene: `Assets/CogniVision/Scenes/PreviewLunarFrontierLiveSession.unity`.
    ///
    /// This is a development preview, not a production screen (no Countdown/Calibration/
    /// results-dashboard UI -- those are later steps) and, like `LiveSessionController`
    /// itself, is gated out of real release builds (see that class's doc comment for why).</summary>
#if UNITY_INCLUDE_TESTS
    public sealed class PreviewLunarFrontierLiveSessionBootstrap : MonoBehaviour
    {
        // The real SPEC 3.1 8-trial quicktest config (not the "_fast" variant automated
        // tests use) -- queued fix 1 (DECISIONS.md, 2026-11-27) made this the real timing a
        // person can actually react to.
        [SerializeField] private string _configFileName = "assessment_laptop_quicktest.json";

        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private void Start()
        {
            var assessmentConfig = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "assessment_laptop.json")));
            var displayProfile = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json")));
            var designTokens = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json")));
            var catalog = GalaxyCatalog.FromJson(JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "galaxy_catalog.json"))));

            var environmentObject = new GameObject("LunarFrontierEnvironment");
            var environment = environmentObject.AddComponent<LunarFrontierEnvironmentBuilder>();
            // The environment is built from the FULL assessment config (so the cockpit
            // window, destination body, forward-motion, and background-dressing numbers are
            // the real ones) -- the trial engine below separately loads whichever config
            // _configFileName names (the 8-trial quicktest) for the trial sequence itself.
            environment.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);

            var sessionObject = new GameObject("LiveSessionController");
            var session = sessionObject.AddComponent<LiveSessionController>();
            session.DebugEnvironmentOverride = environment;
            session.DebugConfigFileNameOverride = _configFileName;

            gameObject.AddComponent<GameViewResolutionNotice>().TargetCamera = environment.MainCamera;
        }
    }
#endif
}
