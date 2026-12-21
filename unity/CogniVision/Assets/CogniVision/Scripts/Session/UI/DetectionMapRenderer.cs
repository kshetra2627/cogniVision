using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Analysis;
using CogniVision.Analysis.Dashboard;
using CogniVision.Scene.UI;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.4: the 8-wedge radial detection-map widget, shared between
    /// Results Dashboard (full size) and Session Comparison (two mini copies, SPEC "two mini
    /// detection maps"). Extracted from `ResultsDashboardController.AddDetectionMap` (Step
    /// 13) rather than duplicated when Step 19 needed a second, smaller copy of the exact
    /// same widget.
    ///
    /// HUMAN_CHECKS redesign, 2026-12-21: "pixelated, no direction labels, no percentages, a
    /// black hole in the centre." Fixed, in order: the wedge fill/outline textures are now
    /// anti-aliased on their angular edges too (ProceduralUiTextures.BuildDonutWedgeFill's own
    /// doc comment); each region's short code is now labelled just outside the wheel (SPEC
    /// 13.4 "labels around"), with its own detection percentage inside the wedge; the
    /// previously-empty donut hole now holds a small procedural fixation cross (the same
    /// crosshair icon Instructions already uses) instead of reading as a bare hole.</summary>
    public static class DetectionMapRenderer
    {
        private static readonly IReadOnlyDictionary<string, float> RegionCenterAngleDeg = new Dictionary<string, float>
        {
            ["U"] = 0f, ["UR"] = 45f, ["R"] = 90f, ["BR"] = 135f,
            ["B"] = 180f, ["BL"] = 225f, ["L"] = 270f, ["UL"] = 315f,
        };
        private const float WedgeHalfWidthDeg = 18f; // allow-literal: half of the 45-degree-per-region slice minus a visible gap, a layout choice, not a SPEC value
        private const float InnerRadiusFraction = 0.17f; // allow-literal: donut-hole radius fraction, a layout choice, not a SPEC value
        private const float OuterLabelRadiusFraction = 1.16f; // allow-literal: region-code label distance beyond the wheel's own edge, a layout choice, not a SPEC value
        private const float PercentLabelRadiusFraction = 0.58f; // allow-literal: percentage label radius, midway between the donut hole and the outer edge, a layout choice, not a SPEC value

        public static void Draw(
            ClinicianScrollScreen screen, List<ResultsDashboardViewModel.DetectionMapWedge> wedges,
            (Color Higher, Color Mixed, Color Lower, Color None) bandColors, Color outlineColor,
            Color textPrimary, Color textSecondary, float sizePx)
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

                var wedgeTex = ProceduralUiTextures.BuildDonutWedgeFill(startAngle, endAngle, InnerRadiusFraction, 1f);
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

                AddRadialLabel(containerObject.transform, $"Label_{wedge.Region}", wedge.Region, centerAngle,
                    OuterLabelRadiusFraction, sizePx, textSecondary, fontSize: 13f, bold: true);

                string percentText = wedge.Value.HasValue
                    ? FormatPercent(wedge.Value.Value)
                    : "-"; // allow-literal: single no-data dash inside a wedge that has its own region/color context around it, not the ambiguous bare-dash pattern fixed elsewhere (HUMAN_CHECKS 2026-12-19)
                AddRadialLabel(containerObject.transform, $"Percent_{wedge.Region}", percentText, centerAngle,
                    PercentLabelRadiusFraction, sizePx, textPrimary, fontSize: 15f, bold: true);
            }

            AddCenterFixationCross(containerObject.transform, sizePx, textSecondary);
        }

        /// <summary>Places a small text label at `radiusFraction` of the wheel's own half-size,
        /// in the clockwise-from-top direction `angleDeg` (SPEC 13.4 "Upper at top" --
        /// matches RegionCenterAngleDeg's own convention exactly, so a label always sits on
        /// its own wedge's centerline).</summary>
        private static void AddRadialLabel(Transform parent, string name, string text, float angleDeg, float radiusFraction, float sizePx, Color color, float fontSize, bool bold)
        {
            float radiusPx = radiusFraction * sizePx / 2f;
            float angleRad = angleDeg * Mathf.Deg2Rad;
            float x = Mathf.Sin(angleRad) * radiusPx;
            float y = Mathf.Cos(angleRad) * radiusPx;

            var labelObject = new GameObject(name, typeof(RectTransform));
            labelObject.transform.SetParent(parent, false);
            var labelRt = (RectTransform)labelObject.transform;
            labelRt.anchorMin = new Vector2(0.5f, 0.5f);
            labelRt.anchorMax = new Vector2(0.5f, 0.5f);
            labelRt.pivot = new Vector2(0.5f, 0.5f);
            labelRt.sizeDelta = new Vector2(64f, 24f); // allow-literal: label hit/layout box, generously sized for an 8-wedge chart's short codes and percentages, a layout choice, not a SPEC value
            labelRt.anchoredPosition = new Vector2(x, y);

            var tmp = labelObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text; // allow-literal: caller-supplied region code/percentage, not a literal itself
            tmp.color = color;
            tmp.fontSize = fontSize;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
        }

        /// <summary>HUMAN_CHECKS bug fix, 2026-12-21: "a black hole in the centre" -- the
        /// donut hole previously showed nothing at all, reading as an unintentional gap
        /// rather than the deliberate "fixation cross in the centre" SPEC 13.4 asks for.
        /// Reuses the same procedural crosshair icon Instructions already draws (Step 12),
        /// not a new shape.</summary>
        private static void AddCenterFixationCross(Transform parent, float sizePx, Color color)
        {
            float iconSizePx = sizePx * InnerRadiusFraction * 1.1f; // allow-literal: fixation-cross icon size relative to the donut hole, a layout choice, not a SPEC value
            var iconObject = new GameObject("FixationCross", typeof(RectTransform));
            iconObject.transform.SetParent(parent, false);
            var iconRt = (RectTransform)iconObject.transform;
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(iconSizePx, iconSizePx);
            iconRt.anchoredPosition = Vector2.zero;
            var iconImage = iconObject.AddComponent<Image>();
            iconImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildCrosshairIcon(), 0f);
            iconImage.color = color;
            iconImage.raycastTarget = false;
        }

        private static string FormatPercent(decimal rate)
        {
            decimal whole = ReportStatistics.RoundHalfEven(rate * 100m, 0);
            return ((int)whole).ToString(CultureInfo.InvariantCulture) + "%"; // allow-literal: percent-sign unit suffix, not a tunable value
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
