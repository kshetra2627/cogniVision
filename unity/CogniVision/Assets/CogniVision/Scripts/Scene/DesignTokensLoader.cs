using System;
using System.Globalization;
using UnityEngine;
using CogniVision.Core.Json;

namespace CogniVision.Scene
{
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
