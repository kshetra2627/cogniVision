using System;
using CogniVision.Core.Constants;
using CogniVision.Core.Json;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 11.1/11.3: the laptop display profile's fields needed to
    /// configure the gameplay camera (screen physical size, viewing distance, render
    /// distance for targets). Loaded from the profile JSON (already schema-validated by
    /// ConfigLoader before this runs); this struct only reads the handful of fields the
    /// scene needs.</summary>
    public readonly struct DisplayProfile
    {
        public readonly double WidthCm;
        public readonly double HeightCm;
        public readonly double ViewingDistanceCm;
        public readonly double RenderDistanceM;
        public readonly double CockpitWindowLeftDeg;
        public readonly double CockpitWindowRightDeg;
        public readonly double CockpitWindowUpDeg;
        public readonly double CockpitWindowDownDeg;

        public DisplayProfile(double widthCm, double heightCm, double viewingDistanceCm, double renderDistanceM,
            double cockpitWindowLeftDeg, double cockpitWindowRightDeg, double cockpitWindowUpDeg, double cockpitWindowDownDeg)
        {
            WidthCm = widthCm;
            HeightCm = heightCm;
            ViewingDistanceCm = viewingDistanceCm;
            RenderDistanceM = renderDistanceM;
            CockpitWindowLeftDeg = cockpitWindowLeftDeg;
            CockpitWindowRightDeg = cockpitWindowRightDeg;
            CockpitWindowUpDeg = cockpitWindowUpDeg;
            CockpitWindowDownDeg = cockpitWindowDownDeg;
        }

        public static DisplayProfile FromJson(JsonValue profileJson)
        {
            var cockpitWindow = RequireObject(profileJson, "cockpit_window");
            return new DisplayProfile(
                widthCm: RequireNumber(profileJson, "screen_width_cm"),
                heightCm: RequireNumber(profileJson, "screen_height_cm"),
                viewingDistanceCm: RequireNumber(profileJson, "viewing_distance_cm"),
                renderDistanceM: RequireNumber(profileJson, "render_distance_m"),
                cockpitWindowLeftDeg: RequireNumber(cockpitWindow, "left_deg"),
                cockpitWindowRightDeg: RequireNumber(cockpitWindow, "right_deg"),
                cockpitWindowUpDeg: RequireNumber(cockpitWindow, "up_deg"),
                cockpitWindowDownDeg: RequireNumber(cockpitWindow, "down_deg"));
        }

        private static JsonValue RequireObject(JsonValue obj, string key)
        {
            if (!obj.TryGet(key, out var value) || value.Kind != JsonKind.Object)
            {
                throw new ArgumentException($"display profile missing object '{key}'");
            }
            return value;
        }

        private static double RequireNumber(JsonValue obj, string key)
        {
            if (!obj.TryGet(key, out var value) || value.Kind != JsonKind.Number)
            {
                throw new ArgumentException($"display profile missing numeric field '{key}'");
            }
            return value.AsNumber();
        }

        /// <summary>SPEC 11.3: "Camera vertical FOV = 2 x atan((height_cm/2) / viewing_distance_cm)".</summary>
        public double VerticalFovDeg => 2.0 * Math.Atan((HeightCm / 2.0) / ViewingDistanceCm) * UnitConstants.RadToDeg;

        /// <summary>SPEC 11.3: the horizontal FOV Unity's camera.aspect must reproduce, within
        /// 0.1 degrees, when aspect is set to the profile's physical width/height ratio.</summary>
        public double HorizontalFovDeg => 2.0 * Math.Atan((WidthCm / 2.0) / ViewingDistanceCm) * UnitConstants.RadToDeg;

        public double PhysicalAspect => WidthCm / HeightCm;
    }
}
