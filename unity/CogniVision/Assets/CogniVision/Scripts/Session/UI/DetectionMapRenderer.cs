using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Analysis.Dashboard;
using CogniVision.Scene.UI;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4: the 8-wedge radial detection-map widget, shared between
    /// Results Dashboard (full size) and Session Comparison (two mini copies, SPEC "two mini
    /// detection maps"). Extracted from `ResultsDashboardController.AddDetectionMap` (Step
    /// 13) rather than duplicated when Step 19 needed a second, smaller copy of the exact
    /// same widget.</summary>
    public static class DetectionMapRenderer
    {
        private static readonly IReadOnlyDictionary<string, float> RegionCenterAngleDeg = new Dictionary<string, float>
        {
            ["U"] = 0f, ["UR"] = 45f, ["R"] = 90f, ["BR"] = 135f,
            ["B"] = 180f, ["BL"] = 225f, ["L"] = 270f, ["UL"] = 315f,
        };
        private const float WedgeHalfWidthDeg = 18f; // allow-literal: half of the 45-degree-per-region slice minus a visible gap, a layout choice, not a SPEC value

        public static void Draw(
            ClinicianScrollScreen screen, List<ResultsDashboardViewModel.DetectionMapWedge> wedges,
            (Color Higher, Color Mixed, Color Lower, Color None) bandColors, Color outlineColor, float sizePx)
        {
            if (wedges == null || wedges.Count == 0) return;

            var containerRt = screen.AddFixedSizeCenteredContainer(sizePx, sizePx);
            var containerObject = containerRt.gameObject;
            containerRt.pivot = new Vector2(0.5f, 0.5f);

            foreach (var wedge in wedges)
            {
                if (!RegionCenterAngleDeg.TryGetValue(wedge.Region, out var centerAngle)) continue;
                float startAngle = centerAngle - WedgeHalfWidthDeg;
                float endAngle = centerAngle + WedgeHalfWidthDeg;
                if (startAngle < 0f) startAngle += 360f;
                if (endAngle < 0f) endAngle += 360f;

                var wedgeTex = ProceduralUiTextures.BuildDonutWedgeFill(startAngle, endAngle, 0.15f, 1f); // allow-literal: inner-hole/outer-radius fractions, a layout choice, not a SPEC value
                var wedgeObject = new GameObject($"Wedge_{wedge.Region}", typeof(RectTransform));
                wedgeObject.transform.SetParent(containerObject.transform, false);
                var wedgeRt = (RectTransform)wedgeObject.transform;
                wedgeRt.anchorMin = Vector2.zero;
                wedgeRt.anchorMax = Vector2.one;
                wedgeRt.offsetMin = Vector2.zero;
                wedgeRt.offsetMax = Vector2.zero;
                var wedgeImage = wedgeObject.AddComponent<Image>();
                wedgeImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(wedgeTex, 0f);
                wedgeImage.color = BandColor(bandColors, wedge.Band);
                wedgeImage.type = Image.Type.Simple;

                if (wedge.Confirmed)
                {
                    var ringTex = ProceduralUiTextures.BuildDonutWedgeOuterRing(startAngle, endAngle, 1f, 2f); // allow-literal: outline stroke thickness in texels, a layout choice, not a SPEC value
                    var ringObject = new GameObject($"Confirmed_{wedge.Region}", typeof(RectTransform));
                    ringObject.transform.SetParent(containerObject.transform, false);
                    var ringRt = (RectTransform)ringObject.transform;
                    ringRt.anchorMin = Vector2.zero;
                    ringRt.anchorMax = Vector2.one;
                    ringRt.offsetMin = Vector2.zero;
                    ringRt.offsetMax = Vector2.zero;
                    var ringImage = ringObject.AddComponent<Image>();
                    ringImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ringTex, 0f);
                    ringImage.color = outlineColor;
                }
            }
        }

        private static Color BandColor((Color Higher, Color Mixed, Color Lower, Color None) bandColors, string band)
        {
            switch (band)
            {
                case "higher": return bandColors.Higher;
                case "mixed": return bandColors.Mixed;
                case "lower": return bandColors.Lower;
                default: return bandColors.None;
            }
        }
    }
}
