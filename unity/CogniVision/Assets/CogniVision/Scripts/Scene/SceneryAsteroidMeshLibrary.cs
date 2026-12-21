using System;
using System.Collections.Generic;
using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 5.3: "Scenery asteroid library: reusable prefabs, at least
    /// six distinct models per category (rocky, cratered, icy, volcanic, metallic), each with
    /// material variants. Categories are purely visual and never imply anything about vision
    /// or health." Generated procedurally, deterministically, the same way
    /// `TargetAsteroidMeshLibrary` builds the six real target shapes -- seeded per-vertex
    /// radial displacement on a sphere primitive -- but with category-specific displacement
    /// amounts and a category-specific flat tint (not the target's own warm grey-brown), so
    /// scenery reads as visually distinct from targets at a glance (SPEC 5.3 rule 4) without
    /// needing a separate asset pipeline this project has no art budget for.</summary>
    public static class SceneryAsteroidMeshLibrary
    {
        public const int ModelsPerCategory = 6; // allow-literal: SPEC 5.3 exact "at least six distinct models per category"

        public static readonly string[] Categories = { "rocky", "cratered", "icy", "volcanic", "metallic" }; // allow-literal: SPEC 5.3 exact category names

        // Flat tint per category -- distinct from TargetAsteroidPlaceholder.BaseColor's warm
        // grey-brown (SPEC 14.1), and from each other, so categories read as different at a
        // glance. Brightness is still fully controlled by scenery_asteroids.max_brightness at
        // placement time (same uniform-color-multiplier convention as targets, SPEC 5.2) --
        // these are base hues only, not final on-screen brightness.
        // HUMAN_CHECKS bug fix, 2026-12-21: "23 of 49 stray presses were at scenery
        // asteroids." "rocky" was (0.52, 0.46, 0.40) -- within a few hundredths of
        // TargetAsteroidPlaceholder.BaseColor's (0.55, 0.47, 0.38) "warm grey-brown" -- an
        // almost exact color match to the one thing SPEC 5.2 requires scenery to never be
        // confused with, despite this file's own doc comment above claiming otherwise. This
        // is the real root cause of the reported stray presses: Lunar Frontier's own
        // catalog entry uses exactly this "rocky" category (galaxy_catalog.json). Every
        // warm-toned category is now cool/dark-toned (SPEC 5.2: "scenery is cool/dark-toned
        // for that galaxy"), verified by direct comparison against BaseColor in
        // SceneryAsteroidMeshLibraryTests.cs, not just asserted in a comment.
        private static readonly Dictionary<string, Color> CategoryBaseColor = new Dictionary<string, Color>
        {
            ["rocky"] = new Color(0.36f, 0.40f, 0.46f, 1f), // allow-literal: procedural-art category tint, not a SPEC value -- cool slate-blue-grey, was a near-match to the target's own warm grey-brown
            ["cratered"] = new Color(0.28f, 0.31f, 0.37f, 1f), // allow-literal: procedural-art category tint, not a SPEC value -- cool dark slate
            ["icy"] = new Color(0.72f, 0.80f, 0.86f, 1f), // allow-literal: procedural-art category tint, not a SPEC value
            ["volcanic"] = new Color(0.22f, 0.08f, 0.06f, 1f), // allow-literal: procedural-art category tint, not a SPEC value -- dark, saturated near-black red, satisfying SPEC 5.2's "dark-toned" alternative while keeping a volcanic character
            ["metallic"] = new Color(0.58f, 0.58f, 0.60f, 1f), // allow-literal: procedural-art category tint, not a SPEC value
        };

        // Per-category silhouette irregularity (same mechanism as TargetAsteroidMeshLibrary's
        // displacementRange, different amount per category so the five read as distinct
        // shapes too, not just distinct colors): icy/metallic are smoother (closer to the
        // base sphere), rocky/volcanic are rougher, cratered sits in between.
        private static readonly Dictionary<string, float> CategoryDisplacementRange = new Dictionary<string, float>
        {
            ["rocky"] = 0.22f, // allow-literal: procedural-art silhouette irregularity, not a SPEC value
            ["cratered"] = 0.14f, // allow-literal: procedural-art silhouette irregularity, not a SPEC value
            ["icy"] = 0.08f, // allow-literal: procedural-art silhouette irregularity, not a SPEC value
            ["volcanic"] = 0.26f, // allow-literal: procedural-art silhouette irregularity, not a SPEC value
            ["metallic"] = 0.06f, // allow-literal: procedural-art silhouette irregularity, not a SPEC value
        };

        // One fixed seed per (category, model) pair, offset per category so no category's
        // shapes collide with another's or with TargetAsteroidMeshLibrary's own 101-606 range.
        private static readonly Dictionary<string, int> CategorySeedBase = new Dictionary<string, int>
        {
            ["rocky"] = 1001, // allow-literal: fixed per-category seed base, not SPEC-tunable
            ["cratered"] = 2001, // allow-literal: fixed per-category seed base, not SPEC-tunable
            ["icy"] = 3001, // allow-literal: fixed per-category seed base, not SPEC-tunable
            ["volcanic"] = 4001, // allow-literal: fixed per-category seed base, not SPEC-tunable
            ["metallic"] = 5001, // allow-literal: fixed per-category seed base, not SPEC-tunable
        };

        private static readonly Dictionary<string, Mesh[]> MeshCache = new Dictionary<string, Mesh[]>();

        public static bool IsKnownCategory(string category) => CategoryBaseColor.ContainsKey(category);

        public static Color GetCategoryColor(string category)
        {
            if (!CategoryBaseColor.TryGetValue(category, out var color))
            {
                throw new ArgumentException($"not a known scenery asteroid category: '{category}'", nameof(category));
            }
            return color;
        }

        /// <summary>modelIndex is 0-based, 0..ModelsPerCategory-1.</summary>
        public static Mesh GetMesh(string category, int modelIndex)
        {
            if (!CategoryBaseColor.ContainsKey(category))
            {
                throw new ArgumentException($"not a known scenery asteroid category: '{category}'", nameof(category));
            }
            if (modelIndex < 0 || modelIndex >= ModelsPerCategory)
            {
                throw new ArgumentOutOfRangeException(nameof(modelIndex));
            }

            if (!MeshCache.TryGetValue(category, out var meshes))
            {
                meshes = new Mesh[ModelsPerCategory];
                MeshCache[category] = meshes;
            }

            if (meshes[modelIndex] == null)
            {
                int seed = CategorySeedBase[category] + modelIndex;
                meshes[modelIndex] = BuildIrregularRock(seed, CategoryDisplacementRange[category], category, modelIndex);
            }
            return meshes[modelIndex];
        }

        private static Mesh BuildIrregularRock(int seed, float displacementRange, string category, int modelIndex)
        {
            var baseMesh = BuildBaseSphere();
            var vertices = baseMesh.vertices;
            var rng = new System.Random(seed);

            for (int i = 0; i < vertices.Length; i++)
            {
                float displacement = 1f + ((float)rng.NextDouble() * 2f - 1f) * displacementRange;
                vertices[i] *= displacement;
            }

            var mesh = new Mesh { name = $"Scenery_{category}_{modelIndex + 1:00}" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(baseMesh.triangles, 0);
            mesh.SetUVs(0, baseMesh.uv);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(baseMesh);
            return mesh;
        }

        private static Mesh BuildBaseSphere()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = UnityEngine.Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.DestroyImmediate(temp);
            return mesh;
        }
    }
}
