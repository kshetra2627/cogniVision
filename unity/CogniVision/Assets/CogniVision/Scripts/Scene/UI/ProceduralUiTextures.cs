using UnityEngine;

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
