using UnityEngine;
using CogniVision.Core.Random;

namespace CogniVision.Scene.UI
{
    /// <summary>SPEC.md section 14.2 "Spatial-style patient UI": rounded-corner panel/rim/
    /// shadow shapes, baked as alpha masks at runtime -- original, procedurally generated,
    /// never an imported image or AI-generated art (section 14.1's asset-origin rule applies
    /// here too; recorded in docs/asset_licenses.md). Used as 9-sliced sprites so one small
    /// texture covers any panel size without stretching the rounded corners.</summary>
    public static class ProceduralUiTextures
    {
        private const int TextureSize = 64; // allow-literal: baked-texture resolution, a rendering engineering choice, not a SPEC value

        /// <summary>A filled rounded rectangle: alpha 1 inside the rounded shape, 0 outside,
        /// with a short smoothed edge so the corner does not alias. radiusFraction is the
        /// corner radius as a fraction of the texture's half-size (so the same texture 9-
        /// slices correctly regardless of the panel's real-world size).</summary>
        public static Texture2D BuildRoundedRectFill(float radiusFraction)
        {
            var tex = NewTexture();
            float half = TextureSize / 2f;
            float radiusPx = Mathf.Clamp01(radiusFraction) * half;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float sd = RoundedRectSignedDistance(x, y, half, radiusPx);
                    float alpha = Mathf.Clamp01(0.5f - sd); // allow-literal: 1px-scale smoothstep edge, an anti-aliasing constant, not a tunable value
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>The same rounded-rect outline only (a thin stroke at the shape's edge),
        /// for the panel's accent-blue rim.</summary>
        public static Texture2D BuildRoundedRectRingMask(float radiusFraction, float strokePx)
        {
            var tex = NewTexture();
            float half = TextureSize / 2f;
            float radiusPx = Mathf.Clamp01(radiusFraction) * half;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float sd = RoundedRectSignedDistance(x, y, half, radiusPx);
                    float outer = Mathf.Clamp01(0.5f - sd);
                    float inner = Mathf.Clamp01(0.5f - (sd + strokePx));
                    float alpha = outer - inner;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>SPEC 13.4 "Detection map": one angular wedge of an 8-wedge radial chart.
        /// angleStart/EndDeg measured clockwise from straight up (0 deg), matching "Upper at
        /// top" (section 13.4). Soft-edged on its inner/outer radius only -- the angular
        /// edges are left hard because the caller already leaves a small gap between
        /// adjacent wedges, which reads as the wedge boundary without extra antialiasing.</summary>
        public static Texture2D BuildDonutWedgeFill(float angleStartDeg, float angleEndDeg, float innerRadiusFraction, float outerRadiusFraction)
        {
            var tex = NewTexture();
            float half = TextureSize / 2f;
            float aaPx = 1f; // allow-literal: 1-texel radial antialiasing band, not a tunable value

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = x + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float py = y + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float r = Mathf.Sqrt(px * px + py * py);
                    float angle = Mathf.Atan2(px, py) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f; // allow-literal: full-circle wrap, not a tunable value

                    bool inAngle = IsAngleInRange(angle, angleStartDeg, angleEndDeg);
                    float radialAlpha = Mathf.Clamp01((r - innerRadiusFraction * half) / aaPx) *
                                         Mathf.Clamp01((outerRadiusFraction * half - r) / aaPx);
                    float alpha = inAngle ? radialAlpha : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>The same wedge's outer-radius edge only, as a thin stroke -- used to mark
        /// a CONFIRMED region on the detection map (section 13.4 "CONFIRMED regions
        /// outlined").</summary>
        public static Texture2D BuildDonutWedgeOuterRing(float angleStartDeg, float angleEndDeg, float outerRadiusFraction, float strokePx)
        {
            var tex = NewTexture();
            float half = TextureSize / 2f;

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = x + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float py = y + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float r = Mathf.Sqrt(px * px + py * py);
                    float angle = Mathf.Atan2(px, py) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f; // allow-literal: full-circle wrap, not a tunable value

                    bool inAngle = IsAngleInRange(angle, angleStartDeg, angleEndDeg);
                    float outerPx = outerRadiusFraction * half;
                    float alpha = (inAngle && r <= outerPx && r >= outerPx - strokePx) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static bool IsAngleInRange(float angle, float startDeg, float endDeg)
        {
            if (startDeg <= endDeg) return angle >= startDeg && angle <= endDeg;
            return angle >= startDeg || angle <= endDeg; // wraps past 360/0
        }

        private static Texture2D NewTexture()
        {
            return new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
        }

        /// <summary>Signed distance (texels) from a point to the edge of a centered rounded
        /// rectangle of half-size `half` and corner radius `radiusPx`: negative inside,
        /// positive outside, 0 at the edge -- the standard rounded-box SDF formula.</summary>
        private static float RoundedRectSignedDistance(int x, int y, float half, float radiusPx)
        {
            float px = x + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
            float py = y + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
            float qx = Mathf.Abs(px) - (half - radiusPx);
            float qy = Mathf.Abs(py) - (half - radiusPx);
            float outside = Mathf.Sqrt(Mathf.Pow(Mathf.Max(qx, 0f), 2) + Mathf.Pow(Mathf.Max(qy, 0f), 2));
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radiusPx;
        }

        private static Texture2D _cachedStarfieldBackground;

        /// <summary>User request, 2026-12-18: "dark deep-space theme... with a subtle
        /// starfield" behind every clinician screen's panels, matching
        /// docs/ui_reference/cognivision_reference.png. Built once and cached (not per
        /// screen) -- 480x270 is plenty for a full-screen stretched background and avoids
        /// re-running a 100k+-pixel SetPixel loop every time a clinician screen opens. PCG32
        /// with a fixed seed, never UnityEngine.Random (CLAUDE.md), even though this is
        /// decorative chrome rather than stimulus/scenery content covered by that rule --
        /// same determinism discipline either way, and the fixed seed means every clinician
        /// screen shows the identical starfield, by design (no reason for it to differ).</summary>
        public static Texture2D BuildStarfieldBackground()
        {
            if (_cachedStarfieldBackground != null) return _cachedStarfieldBackground;

            const int width = 480; // allow-literal: decorative background resolution, a rendering engineering choice, not a SPEC value
            const int height = 270; // allow-literal: decorative background resolution, a rendering engineering choice, not a SPEC value
            const int starCount = 220; // allow-literal: decorative star density, a visual-design choice, not a SPEC value
            var topColor = new Color(10f / 255f, 18f / 255f, 48f / 255f); // allow-literal: design_tokens.json bg-deep-space "to" (#0a1230), a visual-design color, not a SPEC value
            var bottomColor = new Color(5f / 255f, 9f / 255f, 21f / 255f); // allow-literal: design_tokens.json bg-deep-space "from" (#050915), a visual-design color, not a SPEC value

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            for (int y = 0; y < height; y++)
            {
                var rowColor = Color.Lerp(bottomColor, topColor, y / (float)(height - 1));
                for (int x = 0; x < width; x++) tex.SetPixel(x, y, rowColor);
            }

            var rng = new Pcg32(4242, 97); // allow-literal: fixed decorative seed, not a SPEC/stimulus value
            for (int i = 0; i < starCount; i++)
            {
                int sx = Mathf.Clamp((int)rng.UniformFloat(0, width), 0, width - 1);
                int sy = Mathf.Clamp((int)rng.UniformFloat(0, height), 0, height - 1);
                float brightness = rng.UniformFloat(0.25f, 0.9f); // allow-literal: star brightness range, a visual-design choice, not a SPEC value
                var existing = tex.GetPixel(sx, sy);
                tex.SetPixel(sx, sy, Color.Lerp(existing, Color.white, brightness));
            }
            tex.Apply();

            _cachedStarfieldBackground = tex;
            return tex;
        }

        /// <summary>User request, 2026-12-18 (reference image): "How to play (3 drawn icon
        /// steps: look at the centre, see an asteroid, press the button)". A ring with a
        /// thin cross through its center -- the same fixation-target shape
        /// FixationTarget.cs draws during a real session, reduced to a simple flat icon
        /// here (CLAUDE.md: drawn icons only, never emoji or imported art).</summary>
        public static Texture2D BuildCrosshairIcon()
        {
            var tex = NewTexture();
            float half = TextureSize / 2f;
            float ringInnerPx = half * 0.62f; // allow-literal: icon ring proportions, a visual-design choice, not a SPEC value
            float ringOuterPx = half * 0.82f; // allow-literal: icon ring proportions, a visual-design choice, not a SPEC value
            float armHalfLengthPx = half * 0.4f; // allow-literal: icon cross-arm length, a visual-design choice, not a SPEC value
            float armHalfThicknessPx = 1.5f; // allow-literal: icon cross-arm thickness, a visual-design choice, not a SPEC value

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float px = x + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float py = y + 0.5f - half; // allow-literal: pixel-center sampling offset, not a tunable value
                    float r = Mathf.Sqrt(px * px + py * py);
                    bool onRing = r >= ringInnerPx && r <= ringOuterPx;
                    bool onCross = (Mathf.Abs(px) <= armHalfThicknessPx && Mathf.Abs(py) <= armHalfLengthPx) ||
                                   (Mathf.Abs(py) <= armHalfThicknessPx && Mathf.Abs(px) <= armHalfLengthPx);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, (onRing || onCross) ? 1f : 0f));
                }
            }
            tex.Apply();
            return tex;
        }

        /// <summary>BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): "the tick shows as two
        /// blue squares, not a tick mark" -- SystemCheckController's confirmation checkboxes
        /// used a plain filled Image as their Toggle.graphic, which is a solid block, not a
        /// checkmark shape. A real two-stroke tick (short stroke down-right, long stroke
        /// up-right, the standard checkmark silhouette), drawn as a distance-to-line-segment
        /// mask so both strokes anti-alias cleanly.</summary>
        public static Texture2D BuildCheckmarkIcon()
        {
            var tex = NewTexture();
            float size = TextureSize;
            // allow-literal: checkmark vertex positions as fractions of the texture, a
            // visual-design choice (the standard checkmark silhouette proportions), not a
            // SPEC value.
            Vector2 p1 = new Vector2(0.16f, 0.52f) * size;
            Vector2 p2 = new Vector2(0.40f, 0.76f) * size;
            Vector2 p3 = new Vector2(0.84f, 0.22f) * size;
            float strokeHalfWidthPx = 3f; // allow-literal: checkmark stroke thickness, a visual-design choice, not a SPEC value

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f); // allow-literal: pixel-center sampling offset, not a tunable value
                    float distance = Mathf.Min(
                        DistanceToSegment(point, p1, p2),
                        DistanceToSegment(point, p2, p3));
                    float alpha = Mathf.Clamp01(1f - (distance - strokeHalfWidthPx)); // allow-literal: 1px-scale smoothstep edge, an anti-aliasing constant, not a tunable value
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Vector2.Dot(ab, ab));
            Vector2 closest = a + t * ab;
            return Vector2.Distance(point, closest);
        }

        public static Sprite ToNineSlicedSprite(Texture2D texture, float borderFraction)
        {
            float border = texture.width * Mathf.Clamp01(borderFraction);
            var rect = new Rect(0, 0, texture.width, texture.height);
            var pivot = new Vector2(0.5f, 0.5f);
            var border4 = new Vector4(border, border, border, border);
            return Sprite.Create(texture, rect, pivot, texture.width, 0, SpriteMeshType.FullRect, border4);
        }
    }
}
