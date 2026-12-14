using UnityEngine;

namespace CogniVision.Session
{
    /// <summary>User request (2026-12-08): "In the Editor, if the Game view is not
    /// 1920x1080 or the native resolution, show a clear notice: 'Set Game view to 1920x1080
    /// for a correct preview'." Several of this project's section 11 checks (FOV, cockpit
    /// window, luminance) are computed for a specific resolution; previewing at some other
    /// arbitrary Game-view size can look subtly wrong (wrong aspect/crop) without being an
    /// actual bug, so this only exists to stop that from being mistaken for one. Editor-only
    /// (and gated behind UNITY_INCLUDE_TESTS like the rest of this preview scene) -- never
    /// shown in a real build, which always runs at native resolution anyway (SPEC 11.3).
    /// Gated the same way as the rest of this preview scene (UNITY_INCLUDE_TESTS, not
    /// additionally UNITY_EDITOR) so this type always compiles alongside
    /// PreviewLunarFrontierLiveSessionBootstrap, which references it unconditionally; the
    /// "Editor only" part of the requirement is enforced at runtime below instead, via
    /// Application.isEditor.</summary>
#if UNITY_INCLUDE_TESTS
    public sealed class GameViewResolutionNotice : MonoBehaviour
    {
        private const int ExpectedWidth = 1920; // allow-literal: SPEC 11.3's native/reference resolution for this display profile, not a tunable value
        private const int ExpectedHeight = 1080; // allow-literal: SPEC 11.3's native/reference resolution for this display profile, not a tunable value

        public Camera TargetCamera;

        private void OnGUI()
        {
            if (!Application.isEditor) return;

            bool isExpected = Screen.width == ExpectedWidth && Screen.height == ExpectedHeight;
            bool isNative = Screen.width == Display.main.systemWidth && Screen.height == Display.main.systemHeight;
            if (isExpected || isNative) return;

            const string message = "Set Game view to 1920x1080 for a correct preview";
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18, // allow-literal: dev-tool notice readability, not a SPEC value
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
            };
            style.normal.background = Texture2D.whiteTexture;
            GUI.color = new Color(0.7f, 0.1f, 0.1f, 0.85f); // allow-literal: dev-tool warning banner color, not a SPEC value
            GUI.Box(new Rect(0, 0, Screen.width, 32), message, style); // allow-literal: dev-tool notice banner height in pixels, not a SPEC value
            GUI.color = Color.white;
        }
    }
#endif
}
