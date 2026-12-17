using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CogniVision.Scene.UI
{
    /// <summary>SPEC.md section 14.5 "One fixation component. START and CONTINUE share one
    /// button component" and section 14.6 "No pill-shaped buttons. Buttons are rounded
    /// rectangles with corner radius design_tokens.button_radius_px (8-12 px)" -- this
    /// replaces the pill START/CONTINUE buttons in the reference image. Soft inner highlight
    /// on top + soft shadow below (section 14.2 "slightly puffy") are both baked into the
    /// same procedural rounded-rect texture as SpatialPanel's, just with a vertical
    /// brightness gradient instead of a flat fill, so there is no extra shader/asset.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class CogniButton : MonoBehaviour, IPointerClickHandler, ISubmitHandler
    {
        private const float PuffyHighlightAlpha = 0.18f; // allow-literal: inner-highlight strength, a visual-design choice, not a SPEC value
        private const float PuffyShadowAlpha = 0.18f; // allow-literal: inner-shadow strength, a visual-design choice, not a SPEC value

        public event Action Clicked;

        private Image _fillImage;
        private Color _baseColor;

        /// <summary>radiusFraction is button_radius_px expressed as a fraction of the
        /// button's own half-height (so the same procedural texture works at any button
        /// size, same convention as SpatialPanel). `flat`, added 2026-12-17 (HUMAN_CHECKS
        /// bug fix): CLAUDE.md's art direction splits patient screens ("slightly puffy",
        /// SPEC 14.2) from clinician screens ("flat minimal bento grid") -- this component
        /// was giving every caller the same puffy highlight/shadow overlay regardless, which
        /// read as an unintended two-tone stripe on a small flat clinician button rather than
        /// a subtle 3D highlight. `flat: true` (used by every clinician-screen caller) skips
        /// both overlays entirely; patient-screen callers are unaffected (default false).</summary>
        public void Build(string label, Color accentSolid, Color textColor, TMP_FontAsset font, float radiusFraction, float minBodyFontSizePx, bool flat = false)
        {
            var rt = (RectTransform)transform;

            _baseColor = accentSolid;
            _fillImage = gameObject.GetComponent<Image>();
            if (_fillImage == null) _fillImage = gameObject.AddComponent<Image>();
            _fillImage.type = Image.Type.Sliced;
            _fillImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(radiusFraction), radiusFraction);
            _fillImage.color = _baseColor;

            if (!flat)
            {
                var highlightObject = new GameObject("Highlight", typeof(RectTransform));
                highlightObject.transform.SetParent(transform, false);
                var highlightRt = (RectTransform)highlightObject.transform;
                highlightRt.anchorMin = new Vector2(0f, 0.5f);
                highlightRt.anchorMax = new Vector2(1f, 1f);
                highlightRt.offsetMin = Vector2.zero;
                highlightRt.offsetMax = Vector2.zero;
                var highlightImage = highlightObject.AddComponent<Image>();
                highlightImage.sprite = _fillImage.sprite;
                highlightImage.type = Image.Type.Sliced;
                highlightImage.color = new Color(1f, 1f, 1f, PuffyHighlightAlpha);
                highlightImage.raycastTarget = false;

                var shadowObject = new GameObject("InnerShadow", typeof(RectTransform));
                shadowObject.transform.SetParent(transform, false);
                var shadowRt = (RectTransform)shadowObject.transform;
                shadowRt.anchorMin = new Vector2(0f, 0f);
                shadowRt.anchorMax = new Vector2(1f, 0.5f);
                shadowRt.offsetMin = Vector2.zero;
                shadowRt.offsetMax = Vector2.zero;
                var shadowImage = shadowObject.AddComponent<Image>();
                shadowImage.sprite = _fillImage.sprite;
                shadowImage.type = Image.Type.Sliced;
                shadowImage.color = new Color(0f, 0f, 0f, PuffyShadowAlpha);
                shadowImage.raycastTarget = false;
            }

            var textObject = new GameObject("Label", typeof(RectTransform));
            textObject.transform.SetParent(transform, false);
            var textRt = (RectTransform)textObject.transform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            var tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.text = label; // allow-literal: the caller's string-table value, not a literal itself (CogniButton never owns its own copy)
            if (font != null) tmp.font = font; // null leaves TextMeshProUGUI's own default font asset, never an invalid null assignment
            tmp.color = textColor;
            tmp.fontSize = (float)minBodyFontSizePx;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
        }

        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();

        public void OnSubmit(BaseEventData eventData) => Clicked?.Invoke();
    }
}
