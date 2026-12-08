using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1 (Step 9 visual-quality pass, 2026-12-03): "genuinely
    /// rocky" target asteroids (irregular silhouette -- already done by
    /// TargetAsteroidMeshLibrary's vertex displacement -- plus craters/rough surface) and a
    /// real lunar surface for the Moon (maria and craters), all as baked detail textures
    /// sampled by CvFixedUnlit/CvSolidUnlit's `_MainTex` and multiplied by `_Color` --
    /// original, procedurally generated at runtime, never an imported image or AI-generated
    /// art (recorded in docs/asset_licenses.md).
    ///
    /// Every pixel is a plain brightness multiplier (not a separate RGB "albedo" — see
    /// TargetAsteroidMeshLibrary's doc comment on why a single flat material color already
    /// satisfies section 14.1's normalized-luminance rule): R=G=B=the multiplier, A=1.
    public static class ProceduralTextures
    {
        private const int TextureSize = 64; // allow-literal: baked-texture resolution, a rendering engineering choice, not a SPEC value

        /// <summary>Target-asteroid rock/crater detail. Mean pixel value is normalized to
        /// exactly 1.0 so SPEC 11.8's target-consistency test ("mean linear Y must equal
        /// brightness * normalized_albedo_Y") still holds over the whole rendered shape,
        /// even though individual pixels now vary (craters darker, rims brighter) instead of
        /// being perfectly flat -- "a texture whose own contrast is normalized across all six
        /// shapes" (section 14.1) means every shape's texture shares this same mean, not that
        /// every pixel is identical.</summary>
        public static Texture2D BuildAsteroidCraterTexture(int seed)
        {
            var rng = new System.Random(seed);
            float[,] buffer = new float[TextureSize, TextureSize];
            FillBase(buffer, 1.0f);
            // Modest contrast, not dramatic: the projected screen-space mean of a per-pixel
            // texture on a sphere is not exactly equal to its flat per-texel mean (foreshort-
            // ening near the visible limb skews it slightly), and that mismatch grows with
            // how much the texture varies -- keeping craters/speckle modest keeps the
            // mismatch comfortably inside SPEC 11.8's 1% tolerance while still reading as
            // real surface detail (confirmed empirically, see DECISIONS.md).
            ApplyCraters(buffer, rng, craterCount: 10, minRadius: 0.06f, maxRadius: 0.22f, depth: 0.22f, rimBoost: 0.1f); // allow-literal: procedural rock-texture art parameters, not SPEC values
            ApplySpeckle(buffer, rng, amplitude: 0.05f); // allow-literal: procedural rock-texture grain amount, not a SPEC value
            ClampBuffer(buffer, 0.6f, 1.25f); // allow-literal: procedural rock-texture contrast clamp, not a SPEC value
            // Normalize LAST (after clamping, not before): clamping a few outlier pixels
            // would otherwise shift the mean slightly away from exactly 1.0, which SPEC
            // 11.8's target-consistency test checks within only 1% tolerance.
            NormalizeMeanTo(buffer, 1.0f);
            return ToTexture(buffer, $"AsteroidCraterTex_{seed}");
        }

        /// <summary>Lunar surface: larger dark maria patches plus smaller craters. Peak pixel
        /// value is capped at exactly 1.0 (never brighter than the flat base color) so the
        /// already-validated SPEC 11.5 "measured peak luminance <= max_brightness" check
        /// (proven against a flat color in Step 9's destination-body test) can only get
        /// dimmer, never brighter, once this texture is applied -- real craters/maria make
        /// a surface look darker in places, never brighter than bare rock, so this matches
        /// the real Moon's own light-scattering behaviour, not just a safety margin.</summary>
        public static Texture2D BuildLunarSurfaceTexture(int seed)
        {
            var rng = new System.Random(seed);
            float[,] buffer = new float[TextureSize, TextureSize];
            FillBase(buffer, 1.0f);
            ApplyMaria(buffer, rng, mariaCount: 4, minRadius: 0.18f, maxRadius: 0.32f, depth: 0.35f); // allow-literal: procedural lunar-surface art parameters, not SPEC values
            ApplyCraters(buffer, rng, craterCount: 18, minRadius: 0.03f, maxRadius: 0.1f, depth: 0.3f, rimBoost: 0.0f); // allow-literal: procedural lunar-surface art parameters, not SPEC values
            ApplySpeckle(buffer, rng, amplitude: 0.05f); // allow-literal: procedural lunar-surface grain amount, not a SPEC value
            ClampBuffer(buffer, 0.25f, 1.0f); // allow-literal: peak pinned at 1.0 so brightness*texture never exceeds the already-validated flat-color peak (see doc comment)
            return ToTexture(buffer, $"LunarSurfaceTex_{seed}");
        }

        /// <summary>A soft radial gradient for background nebula/planet dressing (section
        /// 14.1's "galaxy-specific nebulae/planets... placed in the far periphery"): bright
        /// at the centre, fading to fully transparent-equivalent (0) at the edge, so it reads
        /// as a soft wash rather than a hard-edged disc.</summary>
        public static Texture2D BuildRadialGradientTexture(float hardnessExponent)
        {
            float[,] buffer = new float[TextureSize, TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float u = (x + 0.5f) / TextureSize * 2f - 1f;
                    float v = (y + 0.5f) / TextureSize * 2f - 1f;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                    buffer[x, y] = Mathf.Pow(Mathf.Clamp01(1f - dist), hardnessExponent);
                }
            }
            return ToTexture(buffer, "RadialGradientTex");
        }

        private static void FillBase(float[,] buffer, float value)
        {
            for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                    buffer[x, y] = value;
        }

        private static void ApplyCraters(float[,] buffer, System.Random rng, int craterCount, float minRadius, float maxRadius, float depth, float rimBoost)
        {
            for (int c = 0; c < craterCount; c++)
            {
                float cu = (float)rng.NextDouble();
                float cv = (float)rng.NextDouble();
                float radius = minRadius + (float)rng.NextDouble() * (maxRadius - minRadius);

                for (int y = 0; y < TextureSize; y++)
                {
                    float v = (y + 0.5f) / TextureSize;
                    for (int x = 0; x < TextureSize; x++)
                    {
                        float u = (x + 0.5f) / TextureSize;
                        float d = WrappedDistance(u, v, cu, cv) / radius;
                        if (d >= 1f) continue;

                        if (d > 0.75f)
                        {
                            // Thin brighter rim just inside the crater edge.
                            float rimT = (d - 0.75f) / 0.25f;
                            buffer[x, y] += rimBoost * (1f - Mathf.Abs(rimT * 2f - 1f));
                        }
                        else
                        {
                            float bowl = 1f - (d / 0.75f);
                            buffer[x, y] -= depth * bowl;
                        }
                    }
                }
            }
        }

        private static void ApplyMaria(float[,] buffer, System.Random rng, int mariaCount, float minRadius, float maxRadius, float depth)
        {
            for (int m = 0; m < mariaCount; m++)
            {
                float cu = (float)rng.NextDouble();
                float cv = (float)rng.NextDouble();
                float radius = minRadius + (float)rng.NextDouble() * (maxRadius - minRadius);

                for (int y = 0; y < TextureSize; y++)
                {
                    float v = (y + 0.5f) / TextureSize;
                    for (int x = 0; x < TextureSize; x++)
                    {
                        float u = (x + 0.5f) / TextureSize;
                        float d = WrappedDistance(u, v, cu, cv) / radius;
                        if (d >= 1f) continue;

                        float soft = 1f - Mathf.SmoothStep(0f, 1f, d);
                        buffer[x, y] -= depth * soft;
                    }
                }
            }
        }

        private static void ApplySpeckle(float[,] buffer, System.Random rng, float amplitude)
        {
            for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                    buffer[x, y] += ((float)rng.NextDouble() * 2f - 1f) * amplitude;
        }

        private static float WrappedDistance(float u, float v, float cu, float cv)
        {
            // UV-sphere texture wraps around horizontally; wrapping the shorter horizontal
            // distance avoids a visible seam of half-cut craters at u=0/u=1.
            float du = Mathf.Abs(u - cu);
            du = Mathf.Min(du, 1f - du);
            float dv = v - cv;
            return Mathf.Sqrt(du * du + dv * dv);
        }

        /// <summary>Normalizes the flat per-texel mean to targetMean. (A first version of
        /// this tried area-weighting by latitude row, reasoning that a UV-sphere's poles
        /// cover less real surface area than its equator -- but the camera only ever sees
        /// this target face-on (TargetAsteroidPlaceholder never rotates it), which splits
        /// the visible hemisphere by LONGITUDE, not latitude, so that weighting was
        /// weighting the wrong axis and measurably made the mismatch slightly worse, not
        /// better. See the class doc comment and DECISIONS.md for the full reasoning and why
        /// a flat mean plus modest texture contrast is the practical choice here, not an
        /// exact per-axis analytic correction.)</summary>
        private static void NormalizeMeanTo(float[,] buffer, float targetMean)
        {
            double sum = 0;
            foreach (var value in buffer) sum += value;
            double mean = sum / (TextureSize * TextureSize);
            if (mean <= 0) return;
            float scale = (float)(targetMean / mean);
            for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                    buffer[x, y] *= scale;
        }

        private static void ClampBuffer(float[,] buffer, float min, float max)
        {
            for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                    buffer[x, y] = Mathf.Clamp(buffer[x, y], min, max);
        }

        private static Texture2D ToTexture(float[,] buffer, string name)
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBAFloat, false, true) { name = name };
            var pixels = new Color[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float value = buffer[x, y];
                    pixels[y * TextureSize + x] = new Color(value, value, value, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            return tex;
        }
    }
}
