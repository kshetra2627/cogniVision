using System.IO;
using UnityEngine;
using CogniVision.Core.Json;

namespace CogniVision.Scene.Galaxy
{
    /// <summary>SPEC.md Step 9 (section 22): lets a developer open
    /// Step09LunarFrontier.unity and press Play to see the real environment -- loads the
    /// real StreamingAssets config/profile/design-tokens/catalog files and builds the scene
    /// through LunarFrontierEnvironmentBuilder, the same code PlayMode tests use. Not gated
    /// behind UNITY_INCLUDE_TESTS: unlike Step 8's LiveSessionController (a disposable,
    /// test-key-bearing dev harness), this is the real environment-building code later
    /// steps' real game flow will also use, so it ships normally.</summary>
    public sealed class Step09SceneBootstrap : MonoBehaviour
    {
        [SerializeField] private string _configFileName = "assessment_laptop.json";

        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private void Start()
        {
            var assessmentConfig = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", _configFileName)));
            var displayProfile = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json")));
            var designTokens = JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json")));
            var catalog = GalaxyCatalog.FromJson(JsonValue.Parse(File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "galaxy_catalog.json"))));

            var builder = gameObject.AddComponent<LunarFrontierEnvironmentBuilder>();
            builder.Build(assessmentConfig, displayProfile, designTokens, catalog.Galaxies[0]);
        }
    }
}
