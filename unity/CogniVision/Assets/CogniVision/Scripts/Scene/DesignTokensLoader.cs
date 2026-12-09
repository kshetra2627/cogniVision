using System;
using System.Globalization;
using UnityEngine;
using CogniVision.Core.Json;

namespace CogniVision.Scene
{
    /// <summary>SPEC 14.2 "Spatial-style patient UI" -- every spatial_ui.* config value.</summary>
    public struct SpatialUiTokens
    {
        public double PanelDistanceM;
        public double PanelCurveDeg;
        public double CardArcRadiusM;
        public double CardSpacingDeg;
        public double FocusPushM;
        public double FocusScale;
        public double IdleFloatAmplitudeM;
        public double IdleFloatPeriodS;
        public double PanelRadiusPx;
        public double PanelOpacity;
        public double PanelBlurPx;
        public double TransitionMs;
    }

    /// <summary>SPEC 14.3 radius block + 14.6 button_radius_px.</summary>
    public struct RadiusTokens
    {
        public double CornerOuterPx;
        public double CornerInnerPx;
        public double ButtonRadiusPx;
    }

    /// <summary>Reads the handful of design_tokens.json fields the gameplay scene needs
    /// (SPEC.md section 14.3/0.3: no hard-coded design values). The full design-token model
    /// (every color/radius/spacing field) belongs to the UI steps that actually use them.</summary>
    public static class DesignTokensLoader
    {
        public static FixationTarget.Tokens LoadFixationTokens(JsonValue designTokens)
        {
            var fixation = RequireObject(designTokens, "fixation");
            var accentBlue = RequireObject(RequireObject(designTokens, "colors"), "accent-blue");
            var color = ParseHexColor(RequireString(accentBlue, "glow"));

            return new FixationTarget.Tokens(
                coreDiameterDeg: RequireNumber(fixation, "core_diameter_deg"),
                crossArmLengthDeg: RequireNumber(fixation, "cross_arm_length_deg"),
                crossThicknessDeg: RequireNumber(fixation, "cross_thickness_deg"),
                ringInnerDiameterDeg: RequireNumber(fixation, "ring_inner_diameter_deg"),
                ringOuterDiameterDeg: RequireNumber(fixation, "ring_outer_diameter_deg"),
                color: color);
        }

        /// <summary>SPEC.md section 14.3 "accent-blue", glow stop. Reused for the Step 9
        /// cockpit dashboard's static glow panel (section 14.1: "softly glowing (non-
        /// flashing, static) panels") so its color is not hard-coded (section 0.3).</summary>
        public static Color LoadAccentBlueGlowColor(JsonValue designTokens)
        {
            var accentBlue = RequireObject(RequireObject(designTokens, "colors"), "accent-blue");
            return ParseHexColor(RequireString(accentBlue, "glow"));
        }

        /// <summary>SPEC.md section 14.3 design token bg-deep-space, "from" stop: the
        /// darkest point of the child-screen background gradient. Step 7 has no galaxy art
        /// or cockpit yet (deferred to Steps 9/10 -- see DECISIONS.md), so the gameplay
        /// camera clears to this flat color rather than a hard-coded black.</summary>
        public static Color LoadDeepSpaceBackgroundColor(JsonValue designTokens)
        {
            var bgDeepSpace = RequireObject(RequireObject(designTokens, "colors"), "bg-deep-space");
            return ParseHexColor(RequireString(bgDeepSpace, "from"));
        }

        /// <summary>SPEC 14.3 "panel-navy": fill + border, used by every spatial glass panel
        /// (patient menus, section 14.2) and dark clinician-adjacent cards.</summary>
        public static (Color Fill, Color Border) LoadPanelNavyColors(JsonValue designTokens)
        {
            var panelNavy = RequireObject(RequireObject(designTokens, "colors"), "panel-navy");
            return (ParseHexColor(RequireString(panelNavy, "fill")), ParseHexColor(RequireString(panelNavy, "border")));
        }

        /// <summary>SPEC 14.3 "panel-light": fill + border, clinician screens only.</summary>
        public static (Color Fill, Color Border) LoadPanelLightColors(JsonValue designTokens)
        {
            var panelLight = RequireObject(RequireObject(designTokens, "colors"), "panel-light");
            return (ParseHexColor(RequireString(panelLight, "fill")), ParseHexColor(RequireString(panelLight, "border")));
        }

        /// <summary>SPEC 14.3 "accent-blue", solid stop -- buttons, titles, fixation, progress
        /// (as opposed to LoadAccentBlueGlowColor's glow stop, used for the fixation glow and
        /// static dashboard panels).</summary>
        public static Color LoadAccentBlueSolidColor(JsonValue designTokens)
        {
            var accentBlue = RequireObject(RequireObject(designTokens, "colors"), "accent-blue");
            return ParseHexColor(RequireString(accentBlue, "solid"));
        }

        public static Color LoadTextPrimaryDarkColor(JsonValue designTokens) =>
            ParseHexColor(RequireString(RequireObject(designTokens, "colors"), "text-primary-dark"));

        public static Color LoadTextSecondaryColor(JsonValue designTokens) =>
            ParseHexColor(RequireString(RequireObject(designTokens, "colors"), "text-secondary"));

        /// <summary>SPEC 14.3 "text-primary-light" -- heading/body text on clinician screens
        /// (panel-light background), as opposed to LoadTextPrimaryDarkColor's patient-screen
        /// (dark-background) color.</summary>
        public static Color LoadTextPrimaryLightColor(JsonValue designTokens) =>
            ParseHexColor(RequireString(RequireObject(designTokens, "colors"), "text-primary-light"));

        /// <summary>SPEC 14.2 "Spatial-style patient UI" -- every spatial_ui.* value, used by
        /// SpatialPanel and the galaxy-card arc layout. Never hard-coded in code (section 0.3).</summary>
        public static SpatialUiTokens LoadSpatialUiTokens(JsonValue designTokens)
        {
            var s = RequireObject(designTokens, "spatial_ui");
            return new SpatialUiTokens
            {
                PanelDistanceM = RequireNumber(s, "panel_distance_m"),
                PanelCurveDeg = RequireNumber(s, "panel_curve_deg"),
                CardArcRadiusM = RequireNumber(s, "card_arc_radius_m"),
                CardSpacingDeg = RequireNumber(s, "card_spacing_deg"),
                FocusPushM = RequireNumber(s, "focus_push_m"),
                FocusScale = RequireNumber(s, "focus_scale"),
                IdleFloatAmplitudeM = RequireNumber(s, "idle_float_amplitude_m"),
                IdleFloatPeriodS = RequireNumber(s, "idle_float_period_s"),
                PanelRadiusPx = RequireNumber(s, "panel_radius_px"),
                PanelOpacity = RequireNumber(s, "panel_opacity"),
                PanelBlurPx = RequireNumber(s, "panel_blur_px"),
                TransitionMs = RequireNumber(s, "transition_ms"),
            };
        }

        /// <summary>SPEC 14.3 radius block and 14.6 button_radius_px.</summary>
        public static RadiusTokens LoadRadiusTokens(JsonValue designTokens)
        {
            var r = RequireObject(designTokens, "radius");
            return new RadiusTokens
            {
                CornerOuterPx = RequireNumber(r, "corner_outer_px"),
                CornerInnerPx = RequireNumber(r, "corner_inner_px"),
                ButtonRadiusPx = RequireNumber(r, "button_radius_px"),
            };
        }

        /// <summary>SPEC 14.3 "[v2.12] Readability for older adult patients" -- the minimum
        /// body/heading text sizes every patient screen must meet at 1080p.</summary>
        public static (double BodyMinPx, double HeadingMinPx) LoadPatientMinFontSizes(JsonValue designTokens)
        {
            if (!designTokens.TryGet("patient_body_font_size_px_min", out var body) || body.Kind != JsonKind.Number ||
                !designTokens.TryGet("patient_heading_font_size_px_min", out var heading) || heading.Kind != JsonKind.Number)
            {
                throw new ArgumentException("design_tokens.json missing patient_body_font_size_px_min/patient_heading_font_size_px_min"); // allow-literal: message text, not a tunable value
            }
            return (body.AsNumber(), heading.AsNumber());
        }

        /// <summary>SPEC 14.3 band colors (Results Dashboard direction bars/detection map).
        /// "none" is the no-data color, never a 5th band value.</summary>
        public static (Color Higher, Color Mixed, Color Lower, Color None) LoadBandColors(JsonValue designTokens)
        {
            var colors = RequireObject(designTokens, "colors");
            return (
                ParseHexColor(RequireString(colors, "band-higher")),
                ParseHexColor(RequireString(colors, "band-mixed")),
                ParseHexColor(RequireString(colors, "band-lower")),
                ParseHexColor(RequireString(colors, "band-none")));
        }

        public static Color ParseHexColor(string hex)
        {
            const int expectedLength = 7; // allow-literal: "#rrggbb" string length, a format constant, not a tunable value
            if (hex == null || hex.Length != expectedLength || hex[0] != '#')
            {
                throw new ArgumentException($"expected a 7-character hex color like #4fb3ff, got '{hex}'"); // allow-literal: message text, not a tunable value
            }
            float r = byte.Parse(hex.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            float g = byte.Parse(hex.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f; // allow-literal: "#rrggbb" byte offset, a format constant, not a tunable value
            float b = byte.Parse(hex.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f; // allow-literal: "#rrggbb" byte offset, a format constant, not a tunable value
            return new Color(r, g, b, 1f);
        }

        private static JsonValue RequireObject(JsonValue parent, string key)
        {
            if (!parent.TryGet(key, out var value) || value.Kind != JsonKind.Object)
            {
                throw new ArgumentException($"design_tokens.json missing object '{key}'");
            }
            return value;
        }

        private static string RequireString(JsonValue parent, string key)
        {
            if (!parent.TryGet(key, out var value) || value.Kind != JsonKind.String)
            {
                throw new ArgumentException($"design_tokens.json missing string '{key}'");
            }
            return value.AsString();
        }

        private static double RequireNumber(JsonValue parent, string key)
        {
            if (!parent.TryGet(key, out var value) || value.Kind != JsonKind.Number)
            {
                throw new ArgumentException($"design_tokens.json missing numeric field '{key}'");
            }
            return value.AsNumber();
        }
    }
}
