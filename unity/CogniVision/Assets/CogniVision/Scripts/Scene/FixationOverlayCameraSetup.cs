using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CogniVision.Scene
{
    /// <summary>Renders only `SceneLayers.FixationLayer`, so it always draws on top of
    /// whatever the main camera already drew -- the reliable way to satisfy SPEC.md section
    /// 14.1's "always drawn on top" requirement under URP, found after two single-camera
    /// approaches proved unreliable (ZTest/queue tricks on one camera, then two independent
    /// `Camera.Render()` calls to the same RenderTexture -- URP's Render Graph does not
    /// reliably preserve color between two such calls, even with `clearFlags = Depth` on the
    /// second one; see DECISIONS.md). This uses URP's own, render-graph-safe camera stack:
    /// the overlay camera is added to the base camera's stack and only the base camera's
    /// Render() is ever called; URP composes both passes itself.
    /// Typically a child of the main gameplay camera so it always shares its transform and
    /// FOV.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FixationOverlayCameraSetup : MonoBehaviour
    {
        public void Apply(Camera mainCamera)
        {
            var overlay = GetComponent<Camera>();
            overlay.clearFlags = CameraClearFlags.Depth;
            overlay.cullingMask = 1 << SceneLayers.FixationLayer;
            overlay.fieldOfView = mainCamera.fieldOfView;
            overlay.aspect = mainCamera.aspect;
            overlay.nearClipPlane = mainCamera.nearClipPlane;
            overlay.farClipPlane = mainCamera.farClipPlane;

            var overlayData = overlay.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;

            var baseData = mainCamera.GetUniversalAdditionalCameraData();
            baseData.cameraStack.Add(overlay);

            mainCamera.cullingMask &= ~(1 << SceneLayers.FixationLayer);
        }
    }
}
