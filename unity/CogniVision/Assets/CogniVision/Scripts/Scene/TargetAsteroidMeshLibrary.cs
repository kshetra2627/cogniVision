using System;
using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: "6 realistic rocky asteroids (asteroid_01..06, set
    /// target_rocky_v1): irregular meshes... Generated procedurally (seeded displacement...)
    /// or from a CC0 source -- license recorded." These six meshes are generated here,
    /// deterministically, from Unity's built-in sphere primitive with seeded per-vertex
    /// radial displacement -- original, procedural content (recorded in
    /// docs/asset_licenses.md), not a CC0 import.
    ///
    /// CvFixedUnlit.shader (section 5.2/11.8, "ignores scene lights... fixed unlit") is a
    /// flat single-color fill with no normal-based shading, so every shape's silhouette is
    /// the only visible cue between the six asteroids; there is no per-shape texture or
    /// normal map to "normalize" for luminance/contrast (section 14.1's normalized-albedo
    /// requirement) -- a flat material color shared by all six shapes already has identical
    /// mean luminance and zero contrast for every shape, satisfying that rule by
    /// construction rather than by a separate normalization step.</summary>
    public static class TargetAsteroidMeshLibrary
    {
        public const int AsteroidCount = 6; // allow-literal: SPEC 14.1 exact "6 realistic rocky asteroids"

        // One fixed seed per asteroid id, so the same id always yields the same mesh (and a
        // test can assert that). Cosmetic mesh generation only -- never used for stimulus or
        // scenery timing/placement (SPEC 0.1 rule 6 governs those, not static mesh authoring).
        private static readonly int[] Seeds = { 101, 202, 303, 404, 505, 606 }; // allow-literal: fixed per-shape seeds, not SPEC-tunable values

        private static readonly Mesh[] Cache = new Mesh[AsteroidCount];
        private static readonly Texture2D[] TextureCache = new Texture2D[AsteroidCount];

        /// <summary>SPEC.md section 4 Trial.asteroid_id format: "asteroid_01".."asteroid_06"
        /// (Scripts/Core/Scheduling/StimulusSequenceGenerator.cs, 1-based). Returns the
        /// matching 0-based index for GetMesh.</summary>
        public static int ParseIndexFromAsteroidId(string asteroidId)
        {
            if (string.IsNullOrEmpty(asteroidId) || !asteroidId.StartsWith("asteroid_"))
            {
                throw new ArgumentException($"not a valid asteroid id: '{asteroidId}'", nameof(asteroidId));
            }
            int oneBased = int.Parse(asteroidId.Substring("asteroid_".Length));
            return oneBased - 1;
        }

        /// <summary>asteroidIndex is 0-based (asteroid_01 = index 0 .. asteroid_06 = index 5).</summary>
        public static Mesh GetMesh(int asteroidIndex)
        {
            if (asteroidIndex < 0 || asteroidIndex >= AsteroidCount)
            {
                throw new ArgumentOutOfRangeException(nameof(asteroidIndex));
            }

            if (Cache[asteroidIndex] == null)
            {
                Cache[asteroidIndex] = BuildIrregularRock(Seeds[asteroidIndex], asteroidIndex);
            }
            return Cache[asteroidIndex];
        }

        /// <summary>The crater/rock detail texture for this shape (section 14.1), mean
        /// pixel value normalized to exactly 1.0 (see ProceduralTextures' doc comment) so it
        /// never changes the brightness * normalized_albedo_Y relationship section 11.8's
        /// target-consistency test checks -- only the per-pixel pattern.</summary>
        public static Texture2D GetCraterTexture(int asteroidIndex)
        {
            if (asteroidIndex < 0 || asteroidIndex >= AsteroidCount)
            {
                throw new ArgumentOutOfRangeException(nameof(asteroidIndex));
            }

            if (TextureCache[asteroidIndex] == null)
            {
                // A different seed from the mesh's own (Seeds[i] + a fixed offset), so the
                // crater pattern and the silhouette displacement are independently varied,
                // not visually correlated.
                TextureCache[asteroidIndex] = ProceduralTextures.BuildAsteroidCraterTexture(Seeds[asteroidIndex] + 1); // allow-literal: seed offset so texture/mesh noise are decorrelated, not a SPEC value
            }
            return TextureCache[asteroidIndex];
        }

        private static Mesh BuildIrregularRock(int seed, int index)
        {
            var baseMesh = BuildBaseSphere();
            var vertices = baseMesh.vertices;
            var rng = new System.Random(seed);

            // Per-vertex radial displacement: each vertex moves inward/outward along its own
            // direction from the mesh origin by a seeded fraction, giving an irregular rock
            // silhouette instead of a perfect sphere. Low-frequency per-vertex noise (not
            // per-pixel), deliberately modest so the bounding diameter used for SPEC 5.1 G5
            // placement math stays close to the unit sphere it is scaled from.
            const float displacementRange = 0.18f; // allow-literal: silhouette irregularity amount, a procedural-art constant, not a SPEC value
            for (int i = 0; i < vertices.Length; i++)
            {
                float displacement = 1f + ((float)rng.NextDouble() * 2f - 1f) * displacementRange;
                vertices[i] *= displacement;
            }

            var mesh = new Mesh { name = $"TargetAsteroid_{index + 1:00}" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(baseMesh.triangles, 0);
            // UVs: a brand-new Mesh has no UV channel at all unless one is copied in
            // explicitly (SetVertices/SetTriangles do not bring it along from baseMesh) --
            // without this, every vertex samples UV (0,0), so CvFixedUnlit's _MainTex
            // (crater detail, Step 9 visual-quality pass) would render as one flat,
            // untextured value instead of real surface detail. The base sphere primitive's
            // own UVs (a standard latitude/longitude unwrap) are reused unchanged --
            // displacing vertex positions does not invalidate them.
            mesh.SetUVs(0, baseMesh.uv);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(baseMesh);
            return mesh;
        }

        private static Mesh BuildBaseSphere()
        {
            // DestroyImmediate (not Destroy): this runs in EditMode tests too (mesh
            // determinism is checked without Play mode), and Destroy() is only valid during
            // Play mode.
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = UnityEngine.Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.DestroyImmediate(temp);
            return mesh;
        }
    }
}
