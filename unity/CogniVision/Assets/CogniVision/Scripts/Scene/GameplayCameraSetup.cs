using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 11.3 (camera FOV from the display profile) and section 11.8
    /// ("the gameplay camera has no post-processing: no bloom, no tone mapping, no color
    /// grading, no auto-exposure, no vignette, no film grain"). Applying the profile is a
    /// plain method (not just an editor-time setup step) so a PlayMode test can call it
    /// directly and assert the resulting Camera state.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class GameplayCameraSetup : MonoBehaviour
    {
        // Engineering safety margins, not SPEC-measured values: every target sits at exactly
        // render_distance_m (G4), so the near/far clip planes only need enough headroom for
        // the fixation marker (very close to the camera) and future content (scenery,
        // destination body) placed around that same distance.
        private const float NearClipMeters = 0.05f; // allow-literal: engineering margin, not a SPEC value
        private const float FarClipDistanceMultiplier = 10.0f; // allow-literal: engineering margin, not a SPEC value

        public void Apply(DisplayProfile profile, Color background)
        {
            var cam = GetComponent<Camera>();

            // G1 (SPEC 5.1): eye point = camera position, forward = camera's forward axis.
            // The camera's own transform defines the convention; this component does not
            // move it -- only configures FOV and rendering settings.
            cam.fieldOfView = (float)profile.VerticalFovDeg;
            cam.usePhysicalProperties = false; // fieldOfView is the vertical FOV directly
            cam.aspect = (float)profile.PhysicalAspect;
            cam.nearClipPlane = NearClipMeters;
            cam.farClipPlane = (float)profile.RenderDistanceM * FarClipDistanceMultiplier;

            DisablePostProcessing(cam);

            // Fetching/creating UniversalAdditionalCameraData (inside DisablePostProcessing)
            // resets camera.clearFlags back to its own Skybox default -- set the real clear
            // state last so it is not silently overwritten by that side effect.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
        }

        private static void DisablePostProcessing(Camera cam)
        {
            var urpData = cam.GetUniversalAdditionalCameraData();
            if (urpData != null)
            {
                urpData.renderPostProcessing = false;
                urpData.antialiasing = AntialiasingMode.None;
            }
        }
    }
}
