using UnityEngine;
using UnityEngine.UI;

namespace CogniVision.Scene.UI
{
    /// <summary>SPEC.md section 14.2 "Spatial-style patient UI": a world-space glass panel
    /// floating inside the cockpit, in front of the windscreen -- real depth instead of a
    /// flat overlay, ready to become true spatial UI on a future headset without redesign.
    ///
    /// Deliberately NOT implemented yet: the background blur (`spatial_ui.panel_blur_px`).
    /// A real blur needs either a URP Renderer Feature (grabbing `_CameraOpaqueTexture`) or
    /// a custom clip-space-sampling UI shader; both are real engineering, not a quick add,
    /// and a broken custom shader would show as a pink/error material on every patient
    /// screen -- far worse than a panel that is merely less blurred. Tracked as a follow-up
    /// within this step (see docs/DECISIONS.md), not a silent scope cut: everything else in
    /// this spec paragraph (distance, curve placement, opacity, rounded corners, accent-blue
    /// rim, contact shadow, idle float) is implemented for real below.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SpatialPanel : MonoBehaviour
    {
        // World-space Canvas pixel/meter convention: an arbitrary but fixed scale (not a
        // SPEC value) so sizeDelta can be specified in ordinary UI pixels while the panel's
        // real-world size is driven by widthM/heightM in Build().
        private const float PixelsPerMeter = 1000f; // allow-literal: world-canvas pixel/meter convention, a UI engineering constant, not a SPEC value
        private const float RingStrokePx = 2f; // allow-literal: rim stroke thickness, a visual-design choice, not a SPEC value
        private const float ShadowOffsetFraction = 0.04f; // allow-literal: contact-shadow vertical offset as a fraction of panel height, a visual-design choice, not a SPEC value
        private const float ShadowAlpha = 0.35f; // allow-literal: contact-shadow opacity, a visual-design choice, not a SPEC value
        private const float ShadowScalePadding = 0.08f; // allow-literal: contact-shadow grows slightly past the panel edge, a visual-design choice, not a SPEC value

        /// <summary>The area screens add their own content to (text, buttons, cards),
        /// already inset from the panel edge.</summary>
        public RectTransform Content { get; private set; }

        private SpatialUiTokens _tokens;
        private Vector3 _basePosition;
        private float _phaseOffset;

        /// <summary>Builds the panel at `spatial_ui.panel_distance_m` in front of `forCamera`,
        /// facing it, sized widthM x heightM (world meters). `panelFill`/`rimColor` come from
        /// DesignTokensLoader (section 0.3: no hard-coded colors). `contentPaddingM` insets
        /// the Content area from the panel's rounded edge.</summary>
        public void Build(
            Camera forCamera, SpatialUiTokens tokens, Color panelFill, Color rimColor,
            float widthM, float heightM, float contentPaddingM)
        {
            _tokens = tokens;

            // Deliberately NOT reparenting here: Transform.position/rotation set world-space
            // values regardless of parent, so a caller can keep this panel organized under
            // its own hierarchy (e.g. PatientFlowController parents every screen under
            // itself so destroying one GameObject cleans up all of them) without affecting
            // where the panel actually appears.
            transform.position = forCamera.transform.position + forCamera.transform.forward * (float)tokens.PanelDistanceM;
            transform.rotation = forCamera.transform.rotation;
            _basePosition = transform.position;
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);

            float radiusFraction = Mathf.Clamp01((float)(tokens.PanelRadiusPx / (Mathf.Min(widthM, heightM) * PixelsPerMeter / 2f)));

            BuildShadow(widthM, heightM, radiusFraction);
            BuildBackground(forCamera, tokens, panelFill, widthM, heightM, radiusFraction);
            BuildRim(rimColor, widthM, heightM, radiusFraction);
            BuildContentArea(widthM, heightM, contentPaddingM);
        }

        private void Update()
        {
            if (_tokens.IdleFloatPeriodS <= 0) return;
            float y = Mathf.Sin((Time.time / (float)_tokens.IdleFloatPeriodS + _phaseOffset) * 2f * Mathf.PI) * (float)_tokens.IdleFloatAmplitudeM;
            transform.position = _basePosition + transform.up * y;
        }

        private void BuildBackground(Camera forCamera, SpatialUiTokens tokens, Color panelFill, float widthM, float heightM, float radiusFraction)
        {
            var canvasObject = new GameObject("PanelCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = forCamera;
            // Same class of bug as SystemCheckController's (found 2026-12-18, HUMAN_CHECKS):
            // without a GraphicRaycaster, no CogniButton on any patient-facing panel (every
            // Welcome/Galaxy Selection/Mission Briefing/etc. screen uses SpatialPanel) could
            // ever be clicked with a mouse -- keyboard SPACE still worked (KeyboardResponseInput
            // bypasses the EventSystem entirely), which is why this was not yet reported.
            canvasObject.AddComponent<GraphicRaycaster>();

            var rt = (RectTransform)canvasObject.transform;
            rt.sizeDelta = new Vector2(widthM * PixelsPerMeter, heightM * PixelsPerMeter);
            canvasObject.transform.localScale = Vector3.one / PixelsPerMeter;

            var bgImage = canvasObject.AddComponent<Image>();
            bgImage.type = Image.Type.Sliced;
            bgImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(radiusFraction), radiusFraction);
            bgImage.color = new Color(panelFill.r, panelFill.g, panelFill.b, (float)tokens.PanelOpacity);

            Content = rt;
        }

        private void BuildRim(Color rimColor, float widthM, float heightM, float radiusFraction)
        {
            var rimObject = new GameObject("PanelRim", typeof(RectTransform));
            rimObject.transform.SetParent(transform, false);
            var rt = (RectTransform)rimObject.transform;
            rt.sizeDelta = new Vector2(widthM * PixelsPerMeter, heightM * PixelsPerMeter);
            rimObject.transform.localScale = Vector3.one / PixelsPerMeter;
            rimObject.transform.localPosition += Vector3.forward * -0.001f; // allow-literal: tiny z-nudge so the rim never z-fights the background, not a SPEC value

            var rimImage = rimObject.AddComponent<Image>();
            rimImage.type = Image.Type.Sliced;
            rimImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(
                ProceduralUiTextures.BuildRoundedRectRingMask(radiusFraction, RingStrokePx), radiusFraction);
            rimImage.color = rimColor;
            rimImage.raycastTarget = false;
        }

        private void BuildShadow(float widthM, float heightM, float radiusFraction)
        {
            var shadowObject = new GameObject("PanelContactShadow", typeof(RectTransform));
            shadowObject.transform.SetParent(transform, false);
            var rt = (RectTransform)shadowObject.transform;
            float shadowW = widthM * (1f + ShadowScalePadding);
            float shadowH = heightM * (1f + ShadowScalePadding);
            rt.sizeDelta = new Vector2(shadowW * PixelsPerMeter, shadowH * PixelsPerMeter);
            shadowObject.transform.localScale = Vector3.one / PixelsPerMeter;
            shadowObject.transform.localPosition += new Vector3(0, -heightM * ShadowOffsetFraction, 0.002f); // allow-literal: shadow sits slightly below and behind the panel, a visual-design choice, not a SPEC value

            var shadowImage = shadowObject.AddComponent<Image>();
            shadowImage.type = Image.Type.Sliced;
            shadowImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(radiusFraction), radiusFraction);
            shadowImage.color = new Color(0f, 0f, 0f, ShadowAlpha);
            shadowImage.raycastTarget = false;
        }

        private void BuildContentArea(float widthM, float heightM, float contentPaddingM)
        {
            if (Content == null) return;
            var contentObject = new GameObject("PanelContent", typeof(RectTransform));
            contentObject.transform.SetParent(Content, false);
            var contentRt = (RectTransform)contentObject.transform;
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            float paddingPx = contentPaddingM * PixelsPerMeter;
            contentRt.offsetMin = new Vector2(paddingPx, paddingPx);
            contentRt.offsetMax = new Vector2(-paddingPx, -paddingPx);
            Content = contentRt;
        }
    }
}
