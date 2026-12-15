using System;
using System.Collections.Generic;
using System.Linq;
using CogniVision.Core.Json;

namespace CogniVision.Scene.Galaxy
{
    /// <summary>SPEC.md section 3.4: galaxy_catalog.json's data model. Schema validation
    /// (unknown/missing keys, wrong types) runs first through the generic ConfigLoader,
    /// exactly like every other config file (section 0.3); this is the typed read plus the
    /// cross-field rules a JSON Schema cannot express (order/unlock_requirement) that
    /// AssessmentConfigRules.cs already established the pattern for.
    ///
    /// Step 9 scope: one galaxy ("lunar_frontier"). The catalog's own "every referenced
    /// environment/mission/scenery-category/intro-outro-sequence/mission-event/rocket-
    /// exterior/animation must exist" startup validation (section 3.4) is only checked here
    /// for the fields an environment actually exists for at this point in the build order
    /// (the galaxy and rocket-skin ids themselves); mission events, scenery categories and
    /// intro/outro sequences have no real asset pipeline yet (Scenery Director is Step 11,
    /// Mission progression is Step 16) and are deliberately not existence-checked until
    /// those steps build something to check against -- see docs/step_reports/step_09.md
    /// "What I did not test".</summary>
    public sealed class RocketSkin
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string ExteriorAssetId;
        public readonly string EngineGlowHex;
        public readonly string CompletionAnimationId;

        public RocketSkin(string id, string displayName, string exteriorAssetId, string engineGlowHex, string completionAnimationId)
        {
            Id = id;
            DisplayName = displayName;
            ExteriorAssetId = exteriorAssetId;
            EngineGlowHex = engineGlowHex;
            CompletionAnimationId = completionAnimationId;
        }
    }

    public sealed class Mission
    {
        public readonly string Id;
        public readonly string BriefingKey;
        public readonly string IntroSequenceId;
        public readonly string OutroSequenceId;
        public readonly IReadOnlyList<string> MissionEventIds;

        public Mission(string id, string briefingKey, string introSequenceId, string outroSequenceId, IReadOnlyList<string> missionEventIds)
        {
            Id = id;
            BriefingKey = briefingKey;
            IntroSequenceId = introSequenceId;
            OutroSequenceId = outroSequenceId;
            MissionEventIds = missionEventIds;
        }
    }

    public sealed class GalaxyEntry
    {
        public readonly string Id;
        public readonly int Order;
        public readonly string DisplayName;
        public readonly string UnlockRequirement;
        public readonly string EnvironmentAssetId;
        public readonly string DestinationBodyId;
        public readonly IReadOnlyList<string> SceneryAsteroidCategories;
        public readonly string SceneSeedPolicy;
        public readonly string SceneryComplexity;
        public readonly string UnlocksRocketSkinId;
        public readonly string MissionId;

        public GalaxyEntry(string id, int order, string displayName, string unlockRequirement,
            string environmentAssetId, string destinationBodyId, IReadOnlyList<string> sceneryAsteroidCategories,
            string sceneSeedPolicy, string sceneryComplexity, string unlocksRocketSkinId, string missionId)
        {
            Id = id;
            Order = order;
            DisplayName = displayName;
            UnlockRequirement = unlockRequirement;
            EnvironmentAssetId = environmentAssetId;
            DestinationBodyId = destinationBodyId;
            SceneryAsteroidCategories = sceneryAsteroidCategories;
            SceneSeedPolicy = sceneSeedPolicy;
            SceneryComplexity = sceneryComplexity;
            UnlocksRocketSkinId = unlocksRocketSkinId;
            MissionId = missionId;
        }
    }

    public sealed class GalaxyCatalog
    {
        public readonly string CatalogVersion;
        public readonly string AssetLibraryVersion;
        public readonly string ProcgenAlgorithmVersion;
        public readonly string DefaultGalaxyId;
        public readonly IReadOnlyList<GalaxyEntry> Galaxies;
        public readonly IReadOnlyList<Mission> Missions;
        public readonly IReadOnlyList<RocketSkin> RocketSkins;

        private GalaxyCatalog(string catalogVersion, string assetLibraryVersion, string procgenAlgorithmVersion,
            string defaultGalaxyId, IReadOnlyList<GalaxyEntry> galaxies, IReadOnlyList<Mission> missions, IReadOnlyList<RocketSkin> rocketSkins)
        {
            CatalogVersion = catalogVersion;
            AssetLibraryVersion = assetLibraryVersion;
            ProcgenAlgorithmVersion = procgenAlgorithmVersion;
            DefaultGalaxyId = defaultGalaxyId;
            Galaxies = galaxies;
            Missions = missions;
            RocketSkins = rocketSkins;
        }

        public static GalaxyCatalog FromJson(JsonValue root)
        {
            var galaxies = root.AsObject()["galaxies"].AsArray().Select(ParseGalaxy).ToList();
            var missions = root.AsObject()["missions"].AsArray().Select(ParseMission).ToList();
            var rocketSkins = root.AsObject()["rocket_skins"].AsArray().Select(ParseRocketSkin).ToList();

            return new GalaxyCatalog(
                catalogVersion: root.AsObject()["catalog_version"].AsString(),
                assetLibraryVersion: root.AsObject()["asset_library_version"].AsString(),
                procgenAlgorithmVersion: root.AsObject()["procgen_algorithm_version"].AsString(),
                defaultGalaxyId: root.AsObject()["default_galaxy_id"].AsString(),
                galaxies: galaxies,
                missions: missions,
                rocketSkins: rocketSkins);
        }

        private static GalaxyEntry ParseGalaxy(JsonValue g)
        {
            var o = g.AsObject();
            return new GalaxyEntry(
                id: o["id"].AsString(),
                order: (int)o["order"].AsNumber(),
                displayName: o["display_name"].AsString(),
                unlockRequirement: o["unlock_requirement"].AsString(),
                environmentAssetId: o["environment_asset_id"].AsString(),
                destinationBodyId: o["destination_body_id"].AsString(),
                sceneryAsteroidCategories: o["scenery_asteroid_categories"].AsArray().Select(v => v.AsString()).ToList(),
                sceneSeedPolicy: o["scene_seed_policy"].AsString(),
                sceneryComplexity: o["scenery_complexity"].AsString(),
                unlocksRocketSkinId: o["unlocks_rocket_skin_id"].AsString(),
                missionId: o["mission_id"].AsString());
        }

        private static Mission ParseMission(JsonValue m)
        {
            var o = m.AsObject();
            return new Mission(
                id: o["id"].AsString(),
                briefingKey: o["briefing_key"].AsString(),
                introSequenceId: o["intro_sequence_id"].AsString(),
                outroSequenceId: o["outro_sequence_id"].AsString(),
                missionEventIds: o["mission_event_ids"].AsArray().Select(v => v.AsString()).ToList());
        }

        private static RocketSkin ParseRocketSkin(JsonValue r)
        {
            var o = r.AsObject();
            return new RocketSkin(
                id: o["id"].AsString(),
                displayName: o["display_name"].AsString(),
                exteriorAssetId: o["exterior_asset_id"].AsString(),
                engineGlowHex: o["engine_glow"].AsString(),
                completionAnimationId: o["completion_animation_id"].AsString());
        }
    }

    /// <summary>SPEC.md section 3.4 cross-field rules a JSON Schema cannot express.</summary>
    public static class GalaxyCatalogRules
    {
        /// <summary>"order must be 1..N with no gaps".</summary>
        public static bool HasContiguousOrder(GalaxyCatalog catalog)
        {
            var orders = catalog.Galaxies.Select(g => g.Order).OrderBy(o => o).ToList();
            for (int i = 0; i < orders.Count; i++)
            {
                if (orders[i] != i + 1) return false;
            }
            return orders.Count > 0;
        }

        /// <summary>"unlock_requirement is default for order 1 and previous_mission_complete
        /// otherwise".</summary>
        public static bool HasCorrectUnlockRequirements(GalaxyCatalog catalog)
        {
            foreach (var galaxy in catalog.Galaxies)
            {
                string expected = galaxy.Order == 1 ? "default" : "previous_mission_complete";
                if (galaxy.UnlockRequirement != expected) return false;
            }
            return true;
        }

        /// <summary>Every galaxy's mission_id and unlocks_rocket_skin_id must reference a
        /// mission/rocket skin that actually exists in the same catalog. [Step 11] Every
        /// galaxy's scenery_asteroid_categories must reference a category the real scenery
        /// asset library actually has models for -- deliberately deferred until Step 11 built
        /// that library (see this file's class doc comment and docs/step_reports/step_09.md
        /// "What I did not test"; now closed).</summary>
        public static IReadOnlyList<string> FindDanglingReferences(GalaxyCatalog catalog)
        {
            var missionIds = new HashSet<string>(catalog.Missions.Select(m => m.Id));
            var rocketSkinIds = new HashSet<string>(catalog.RocketSkins.Select(r => r.Id));
            var errors = new List<string>();

            foreach (var galaxy in catalog.Galaxies)
            {
                if (!missionIds.Contains(galaxy.MissionId))
                {
                    errors.Add($"galaxy '{galaxy.Id}' references missing mission '{galaxy.MissionId}'");
                }
                if (!rocketSkinIds.Contains(galaxy.UnlocksRocketSkinId))
                {
                    errors.Add($"galaxy '{galaxy.Id}' references missing rocket skin '{galaxy.UnlocksRocketSkinId}'");
                }
                foreach (string category in galaxy.SceneryAsteroidCategories)
                {
                    if (!CogniVision.Scene.SceneryAsteroidMeshLibrary.IsKnownCategory(category))
                    {
                        errors.Add($"galaxy '{galaxy.Id}' references unknown scenery asteroid category '{category}'");
                    }
                }
            }
            return errors;
        }
    }
}
