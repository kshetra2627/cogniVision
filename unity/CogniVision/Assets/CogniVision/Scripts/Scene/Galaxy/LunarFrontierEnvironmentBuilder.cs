using UnityEngine;
using CogniVision.Core.Json;
using CogniVision.Scene;

namespace CogniVision.Scene.Galaxy
{
    /// <summary>SPEC.md section 22 Step 9: "Lunar Frontier environment: shared cockpit
    /// interior with clear window, forward-motion starfield, Moon, fixed target set, Scout
    /// skin, catalog with one galaxy; luminance reference." Composes the pieces built for
    /// this step (CockpitInterior, StarfieldController, DestinationBodyMoon,
    /// TargetAsteroidPlaceholder, plus the Step 7 camera/fixation wiring) into one real
    /// scene, so both a PlayMode test and the actual Editor scene build it exactly the same
    /// way -- the same pattern LiveSessionController.BuildScene() already established for
    /// Step 8's live session.</summary>
    public sealed class LunarFrontierEnvironmentBuilder : MonoBehaviour
    {
        public Camera MainCamera { get; private set; }
        public CockpitInterior Cockpit { get; private set; }
        public StarfieldController Starfield { get; private set; }
        public DestinationBodyMoon Moon { get; private set; }
        public TargetAsteroidPlaceholder Target { get; private set; }
        public FixationTarget Fixation { get; private set; }
        public BackgroundDressing Background { get; private set; }

        public static string StreamingAssetsDir =>
            System.IO.Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        public GalaxyEntry Galaxy { get; private set; }

        public void Build(JsonValue assessmentConfig, JsonValue displayProfileJson, JsonValue designTokensJson, GalaxyEntry galaxy)
        {
            Galaxy = galaxy;
            gameObject.name = $"Environment_{galaxy.Id}";
            var profile = DisplayProfile.FromJson(displayProfileJson);
            var deepSpaceColor = DesignTokensLoader.LoadDeepSpaceBackgroundColor(designTokensJson);
            var accentBlue = DesignTokensLoader.LoadAccentBlueGlowColor(designTokensJson);

            var sceneLimits = assessmentConfig.AsObject()["scene_limits"].AsObject();
            var destinationBody = sceneLimits["destination_body"].AsObject();
            var forwardMotion = sceneLimits["forward_motion"].AsObject();
            double renderDistanceM = profile.RenderDistanceM;

            var cameraObject = new GameObject("GameplayCamera");
            cameraObject.transform.SetParent(transform, worldPositionStays: false);
            MainCamera = cameraObject.AddComponent<Camera>();
            var cameraSetup = cameraObject.AddComponent<GameplayCameraSetup>();
            cameraSetup.Apply(profile, deepSpaceColor);

            var overlayObject = new GameObject("FixationOverlayCamera");
            overlayObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            overlayObject.AddComponent<Camera>();
            var overlaySetup = overlayObject.AddComponent<FixationOverlayCameraSetup>();
            overlaySetup.Apply(MainCamera);

            // Cockpit interior: SPEC 14.1 "window frame, side struts, low dashboard".
            var cockpitObject = new GameObject("CockpitInterior");
            cockpitObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            Cockpit = cockpitObject.AddComponent<CockpitInterior>();
            Cockpit.Build(profile,
                frameColor: new Color(0.08f, 0.09f, 0.12f, 1f), // allow-literal: dark visor frame tone, a fixed art color, not a tunable value
                bevelHighlightColor: new Color(0.3f, 0.34f, 0.42f, 1f), // allow-literal: bevel highlight tone, a fixed art color, not a tunable value
                dashboardGlowColor: accentBlue);

            // Starfield: SPEC 5.3 "forward motion... streams gently outward".
            var starfieldObject = new GameObject("Starfield");
            starfieldObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            Starfield = starfieldObject.AddComponent<StarfieldController>();
            float outerRadiusM = (float)renderDistanceM * 2f; // allow-literal: star shell radius relative to render distance, an engineering choice, not a SPEC value
            Starfield.Build(
                outerRadiusM: outerRadiusM,
                speedMPerSecond: (float)forwardMotion["speed_m_per_s"].AsNumber(),
                maxBrightness: (float)forwardMotion["star_streak_max_brightness"].AsNumber(),
                baseColor: Color.white);

            // Destination body (the Moon): SPEC 11.5.
            var moonObject = new GameObject("DestinationBodyMoon");
            moonObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            Moon = moonObject.AddComponent<DestinationBodyMoon>();
            Moon.Build(
                diameterDeg: destinationBody["max_diameter_deg"].AsNumber(),
                brightness: destinationBody["max_brightness"].AsNumber(),
                renderDistanceM: renderDistanceM,
                baseColor: new Color(0.75f, 0.75f, 0.78f, 1f)); // allow-literal: Moon's neutral grey base tone, a fixed art color, not a tunable value

            // Background dressing (nebula wash + distant planets): SPEC 14.1, strictly
            // between the assessment field's outer edge and the window edge (see
            // BackgroundDressing's doc comment for why).
            var regionGeometry = assessmentConfig.AsObject()["region_geometry"].AsObject();
            double eccMaxDeg = regionGeometry["eccentricity_range_deg"].AsArray()[1].AsNumber();
            double sizeMaxDeg = assessmentConfig.AsObject()["size_range_deg"].AsArray()[1].AsNumber();
            double assessmentFieldOuterEdgeDeg = eccMaxDeg + sizeMaxDeg / 2.0;

            var backgroundObject = new GameObject("BackgroundDressing");
            backgroundObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            Background = backgroundObject.AddComponent<BackgroundDressing>();
            Background.Build(assessmentFieldOuterEdgeDeg, profile.CockpitWindowRightDeg, profile.CockpitWindowUpDeg, renderDistanceM, accentBlue);

            // Fixation target: section 14.1, same component every step uses.
            var fixationObject = new GameObject("Fixation");
            fixationObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            fixationObject.transform.localPosition = new Vector3(0f, 0f, (float)renderDistanceM);
            Fixation = fixationObject.AddComponent<FixationTarget>();
            Fixation.Build(DesignTokensLoader.LoadFixationTokens(designTokensJson), renderDistanceM);

            // Target asteroid (placeholder-named component, real six-shape asset set as of
            // Step 9 -- see TargetAsteroidPlaceholder's doc comment).
            var targetObject = new GameObject("Target");
            targetObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            targetObject.SetActive(false);
            Target = targetObject.AddComponent<TargetAsteroidPlaceholder>();
        }
    }
}
