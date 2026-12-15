using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using CogniVision.Core.Config;
using CogniVision.Core.Json;
using CogniVision.Scene.Galaxy;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 3.4 (galaxy_catalog.json) and section 22 Step 9 ("catalog
    /// with one galaxy").</summary>
    public class GalaxyCatalogTests
    {
        private static string StreamingAssetsDir =>
            Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private static GalaxyCatalog LoadRealCatalog()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "galaxy_catalog.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "galaxy_catalog.schema.json"));
            var json = ConfigLoader.LoadAndValidate("galaxy_catalog.json", configText, schemaText);
            return GalaxyCatalog.FromJson(json);
        }

        [Test]
        public void GalaxyCatalog_ValidatesAgainstItsSchema()
        {
            var configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "galaxy_catalog.json"));
            var schemaText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "schemas", "galaxy_catalog.schema.json"));

            Assert.DoesNotThrow(() => ConfigLoader.LoadAndValidate("galaxy_catalog.json", configText, schemaText));
        }

        [Test]
        public void GalaxyCatalog_HasExactlyOneGalaxy_LunarFrontier()
        {
            var catalog = LoadRealCatalog();
            Assert.That(catalog.Galaxies.Count, Is.EqualTo(1));
            Assert.That(catalog.Galaxies[0].Id, Is.EqualTo("lunar_frontier"));
            Assert.That(catalog.DefaultGalaxyId, Is.EqualTo("lunar_frontier"));
        }

        [Test]
        public void GalaxyCatalog_HasScoutSkinUnlockedByLunarFrontier()
        {
            var catalog = LoadRealCatalog();
            Assert.That(catalog.Galaxies[0].UnlocksRocketSkinId, Is.EqualTo("scout"));
            Assert.That(catalog.RocketSkins.Any(r => r.Id == "scout"), Is.True);
        }

        [Test]
        public void GalaxyCatalog_RealFile_HasContiguousOrderAndCorrectUnlockRequirements()
        {
            var catalog = LoadRealCatalog();
            Assert.That(GalaxyCatalogRules.HasContiguousOrder(catalog), Is.True);
            Assert.That(GalaxyCatalogRules.HasCorrectUnlockRequirements(catalog), Is.True);
            Assert.That(GalaxyCatalogRules.FindDanglingReferences(catalog), Is.Empty);
        }

        [Test]
        public void HasContiguousOrder_GapInOrder_ReturnsFalse()
        {
            var json = JsonValue.Parse(@"{
                ""catalog_version"": ""1.0"", ""asset_library_version"": ""1.0"", ""procgen_algorithm_version"": ""1.0"",
                ""default_galaxy_id"": ""a"",
                ""galaxies"": [
                    { ""id"": ""a"", ""order"": 1, ""display_name"": ""A"", ""unlock_requirement"": ""default"", ""environment_asset_id"": ""e1"", ""destination_body_id"": ""d1"", ""scenery_asteroid_categories"": [], ""scene_seed_policy"": ""derived_from_session_seed"", ""scenery_complexity"": ""low"", ""unlocks_rocket_skin_id"": ""scout"", ""mission_id"": ""m1"" },
                    { ""id"": ""b"", ""order"": 3, ""display_name"": ""B"", ""unlock_requirement"": ""previous_mission_complete"", ""environment_asset_id"": ""e2"", ""destination_body_id"": ""d2"", ""scenery_asteroid_categories"": [], ""scene_seed_policy"": ""derived_from_session_seed"", ""scenery_complexity"": ""low"", ""unlocks_rocket_skin_id"": ""scout"", ""mission_id"": ""m1"" }
                ],
                ""missions"": [ { ""id"": ""m1"", ""briefing_key"": ""k"", ""intro_sequence_id"": ""i"", ""outro_sequence_id"": ""o"", ""mission_event_ids"": [] } ],
                ""rocket_skins"": [ { ""id"": ""scout"", ""display_name"": ""Scout"", ""exterior_asset_id"": ""r"", ""engine_glow"": ""#4fb3ff"", ""completion_animation_id"": ""a"" } ]
            }");
            var catalog = GalaxyCatalog.FromJson(json);
            Assert.That(GalaxyCatalogRules.HasContiguousOrder(catalog), Is.False);
        }

        [Test]
        public void FindDanglingReferences_MissingMission_IsReported()
        {
            var json = JsonValue.Parse(@"{
                ""catalog_version"": ""1.0"", ""asset_library_version"": ""1.0"", ""procgen_algorithm_version"": ""1.0"",
                ""default_galaxy_id"": ""a"",
                ""galaxies"": [
                    { ""id"": ""a"", ""order"": 1, ""display_name"": ""A"", ""unlock_requirement"": ""default"", ""environment_asset_id"": ""e1"", ""destination_body_id"": ""d1"", ""scenery_asteroid_categories"": [], ""scene_seed_policy"": ""derived_from_session_seed"", ""scenery_complexity"": ""low"", ""unlocks_rocket_skin_id"": ""scout"", ""mission_id"": ""does_not_exist"" }
                ],
                ""missions"": [],
                ""rocket_skins"": [ { ""id"": ""scout"", ""display_name"": ""Scout"", ""exterior_asset_id"": ""r"", ""engine_glow"": ""#4fb3ff"", ""completion_animation_id"": ""a"" } ]
            }");
            var catalog = GalaxyCatalog.FromJson(json);
            var errors = GalaxyCatalogRules.FindDanglingReferences(catalog);
            Assert.That(errors.Count, Is.EqualTo(1));
            Assert.That(errors[0], Does.Contain("does_not_exist"));
        }

        // [Step 11] Deliberately deferred until the Scenery Director's real asset library
        // existed (see GalaxyCatalog's class doc comment) -- now closed.
        [Test]
        public void FindDanglingReferences_UnknownSceneryCategory_IsReported()
        {
            var json = JsonValue.Parse(@"{
                ""catalog_version"": ""1.0"", ""asset_library_version"": ""1.0"", ""procgen_algorithm_version"": ""1.0"",
                ""default_galaxy_id"": ""a"",
                ""galaxies"": [
                    { ""id"": ""a"", ""order"": 1, ""display_name"": ""A"", ""unlock_requirement"": ""default"", ""environment_asset_id"": ""e1"", ""destination_body_id"": ""d1"", ""scenery_asteroid_categories"": [""rocky"", ""not_a_real_category""], ""scene_seed_policy"": ""derived_from_session_seed"", ""scenery_complexity"": ""low"", ""unlocks_rocket_skin_id"": ""scout"", ""mission_id"": ""m1"" }
                ],
                ""missions"": [ { ""id"": ""m1"", ""briefing_key"": ""k"", ""intro_sequence_id"": ""i"", ""outro_sequence_id"": ""o"", ""mission_event_ids"": [] } ],
                ""rocket_skins"": [ { ""id"": ""scout"", ""display_name"": ""Scout"", ""exterior_asset_id"": ""r"", ""engine_glow"": ""#4fb3ff"", ""completion_animation_id"": ""a"" } ]
            }");
            var catalog = GalaxyCatalog.FromJson(json);
            var errors = GalaxyCatalogRules.FindDanglingReferences(catalog);
            Assert.That(errors.Count, Is.EqualTo(1));
            Assert.That(errors[0], Does.Contain("not_a_real_category"));
        }

        [Test]
        public void GalaxyCatalog_RealFile_SceneryCategoriesAllExistInTheRealAssetLibrary()
        {
            var catalog = LoadRealCatalog();
            foreach (string category in catalog.Galaxies[0].SceneryAsteroidCategories)
            {
                Assert.That(CogniVision.Scene.SceneryAsteroidMeshLibrary.IsKnownCategory(category), Is.True, category);
            }
        }
    }
}
