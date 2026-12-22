using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Scene.UI;

namespace CogniVision.Session.UI
{
    /// <summary>Shared scaffolding for the clinician desktop screens that are too long for a
    /// fixed set of fractional rows (unlike SystemCheckController's short fixed checklist):
    /// Results Dashboard, Session Quality, Training Report (SPEC.md section 13.4). A plain
    /// ScreenSpaceOverlay canvas with panel-light cards, a scroll view and a vertically
    /// auto-sized content column -- same "flat/bento, not SpatialPanel" art direction as
    /// SystemCheckController (section 14.2: SpatialPanel is patient-menu-only). Content grows
    /// downward and scrolls rather than assuming everything fits one screen height, since the
    /// Results Dashboard in particular has an unbounded number of rows (direction bars,
    /// confirmation table rows, unlock lines).</summary>
    public sealed class ClinicianScrollScreen : MonoBehaviour
    {
        public RectTransform Content { get; private set; }

        /// <summary>A dedicated orthographic camera facing this screen's own canvas, so a
        /// screenshot test can capture it with the exact same camera.Render()-into-
        /// RenderTexture technique already proven to work in batchmode for every other
        /// screen (ScreenCapture's WaitForEndOfFrame API does not work in batchmode, per
        /// Step 12's own screenshot-capture tool). [Found 2026-12-09, DECISIONS.md "Step 13
        /// screenshot bug": a ScreenSpaceCamera canvas rendered blank under this manual-
        /// render technique -- its RectTransform/draw calls depend on the camera's normal
        /// per-frame render loop in a way the manual capture path does not trigger. Switched
        /// to the same RenderMode.WorldSpace technique SpatialPanel already uses (section
        /// 14.2's PixelsPerMeter convention), which is a plain 3D object any camera renders
        /// normally -- proven correct by every existing Step 8/9/12 screenshot test.</summary>
        public Camera RenderCamera { get; private set; }

        // Same world-canvas pixel/meter convention as SpatialPanel.PixelsPerMeter (not
        // shared as a public constant there -- this screen has no SpatialPanel dependency
        // otherwise, so it is simplest to fix the same numeric convention here too).
        private const float PixelsPerMeter = 1000f; // allow-literal: world-canvas pixel/meter convention, a UI engineering constant, not a SPEC value
        private const float CanvasDistanceM = 2f; // allow-literal: arbitrary distance in front of the camera, only needs to clear the near clip plane, not a SPEC value

        private Color _textPrimary;
        private Color _textSecondary;
        private Color _accentSolid;
        private Color _panelLightFill;

        private const float RowSpacing = 4f; // allow-literal: vertical gap between stacked rows, a layout choice, not a SPEC value
        private const float ContentPaddingPx = 24f; // allow-literal: scroll content side padding, a layout choice, not a SPEC value
        private const float MaxContentWidthPx = 1100f; // allow-literal: contained "bento card" content width (CLAUDE.md "flat minimal bento grid"), a layout choice, not a SPEC value

        public void Build(Color panelNavyFill, Color textPrimary, Color textSecondary, Color accentSolid)
        {
            _panelLightFill = panelNavyFill;
            _textPrimary = textPrimary;
            _textSecondary = textSecondary;
            _accentSolid = accentSolid;

            float heightM = 1080f / PixelsPerMeter;

            var cameraObject = new GameObject("ClinicianScreenCamera", typeof(Camera));
            cameraObject.transform.SetParent(transform, false);
            RenderCamera = cameraObject.GetComponent<Camera>();
            RenderCamera.orthographic = true;
            RenderCamera.orthographicSize = heightM / 2f;
            RenderCamera.clearFlags = CameraClearFlags.SolidColor;
            RenderCamera.backgroundColor = new Color(5f / 255f, 9f / 255f, 21f / 255f); // allow-literal: design_tokens.json bg-deep-space "from" (#050915); the starfield Image below covers the visible area, this is only the camera's own clear color at the very edges
            RenderCamera.cullingMask = ~0; // allow-literal: this camera exists solely to frame its own canvas; nothing else is ever placed in front of it

            var canvasObject = new GameObject("ClinicianCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = RenderCamera;
            var canvasRt = (RectTransform)canvasObject.transform;
            canvasRt.sizeDelta = new Vector2(1920f, 1080f); // allow-literal: matches every other screen's 1080p reference, a layout choice, not a SPEC value
            canvasObject.transform.position = RenderCamera.transform.position + RenderCamera.transform.forward * CanvasDistanceM;
            canvasObject.transform.rotation = RenderCamera.transform.rotation;
            canvasObject.transform.localScale = Vector3.one / PixelsPerMeter;
            canvasObject.AddComponent<GraphicRaycaster>();

            // User request, 2026-12-18: "dark deep-space theme... with a subtle starfield"
            // on every screen, matching docs/ui_reference/cognivision_reference.png --
            // clinician screens get the same background patient screens already see through
            // the cockpit, plus a contained translucent navy card with a glowing rim behind
            // the content column (CLAUDE.md "flat minimal bento grid" -- still a contained
            // card, now styled like the rest of the app instead of a flat white page).
            var backgroundObject = new GameObject("StarfieldBackground", typeof(RectTransform));
            backgroundObject.transform.SetParent(canvasObject.transform, false);
            var backgroundRt = (RectTransform)backgroundObject.transform;
            backgroundRt.anchorMin = Vector2.zero;
            backgroundRt.anchorMax = Vector2.one;
            backgroundRt.offsetMin = Vector2.zero;
            backgroundRt.offsetMax = Vector2.zero;
            var backgroundImage = backgroundObject.AddComponent<Image>();
            var starfieldTexture = ProceduralUiTextures.BuildStarfieldBackground();
            backgroundImage.sprite = Sprite.Create(starfieldTexture, new Rect(0, 0, starfieldTexture.width, starfieldTexture.height), new Vector2(0.5f, 0.5f));
            backgroundImage.raycastTarget = false;

            var cardObject = new GameObject("Card", typeof(RectTransform));
            cardObject.transform.SetParent(canvasObject.transform, false);
            var cardRt = (RectTransform)cardObject.transform;
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 1f);
            cardRt.offsetMin = new Vector2(-(MaxContentWidthPx / 2f + ContentPaddingPx), 24f); // allow-literal: card margin beyond the content column, a layout choice, not a SPEC value
            cardRt.offsetMax = new Vector2(MaxContentWidthPx / 2f + ContentPaddingPx, -24f); // allow-literal: card margin beyond the content column, a layout choice, not a SPEC value
            var cardFill = cardObject.AddComponent<Image>();
            cardFill.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.08f), 0.08f); // allow-literal: corner-radius fraction, matches SpatialPanel's own rounding convention, not a SPEC value
            cardFill.type = Image.Type.Sliced;
            cardFill.color = new Color(_panelLightFill.r, _panelLightFill.g, _panelLightFill.b, 0.88f); // allow-literal: translucent panel opacity, a visual-design choice, not a SPEC value
            cardFill.raycastTarget = false;

            var cardRimObject = new GameObject("CardRim", typeof(RectTransform));
            cardRimObject.transform.SetParent(cardObject.transform, false);
            var cardRimRt = (RectTransform)cardRimObject.transform;
            cardRimRt.anchorMin = Vector2.zero;
            cardRimRt.anchorMax = Vector2.one;
            cardRimRt.offsetMin = Vector2.zero;
            cardRimRt.offsetMax = Vector2.zero;
            var cardRim = cardRimObject.AddComponent<Image>();
            cardRim.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectRingMask(0.08f, 2f), 0.08f); // allow-literal: corner-radius fraction and stroke width, matching SpatialPanel's own rim convention, not a SPEC value
            cardRim.type = Image.Type.Sliced;
            cardRim.color = _accentSolid;
            cardRim.raycastTarget = false;

            var scrollObject = new GameObject("ScrollView", typeof(RectTransform));
            scrollObject.transform.SetParent(canvasObject.transform, false);
            var scrollRt = (RectTransform)scrollObject.transform;
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;
            var scrollRect = scrollObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            var viewportObject = new GameObject("Viewport", typeof(RectTransform));
            viewportObject.transform.SetParent(scrollObject.transform, false);
            var viewportRt = (RectTransform)viewportObject.transform;
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = Vector2.zero;
            viewportRt.offsetMax = Vector2.zero;
            // RectMask2D, not Mask: Mask clips via the stencil buffer, which silently clips
            // away everything when a screenshot test's RenderTexture target has no usable
            // stencil attachment (found 2026-12-09, DECISIONS.md "Step 13 screenshot bug" --
            // a plain Image elsewhere on the same canvas rendered fine, isolating the bug to
            // the masked hierarchy specifically). RectMask2D clips geometry directly instead
            // and has no such dependency, and is Unity's own recommended choice for a
            // ScrollRect viewport unless a non-rectangular mask shape is needed.
            viewportObject.AddComponent<RectMask2D>();
            scrollRect.viewport = viewportRt;

            var contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(viewportObject.transform, false);
            Content = (RectTransform)contentObject.transform;
            // HUMAN_CHECKS bug fix, 2026-12-17: Content used to span the full viewport width,
            // so on a real 1920px-wide window a simple form (First-time setup, Settings)
            // stretched text fields and buttons edge-to-edge -- reported as "full-width white
            // boxes," and a real CLAUDE.md "clinician screens = flat minimal bento grid"
            // violation (a bento grid is contained cards, not one full-bleed column). A fixed,
            // centered content width gives every clinician screen the same contained-card look
            // regardless of window size, while still leaving plenty of room for the Results
            // Dashboard's widest rows (the detection map's own fixed-size container is far
            // narrower than this).
            Content.anchorMin = new Vector2(0.5f, 1f);
            Content.anchorMax = new Vector2(0.5f, 1f);
            Content.pivot = new Vector2(0.5f, 1f);
            Content.sizeDelta = new Vector2(MaxContentWidthPx, 0f); // allow-literal: height is driven by ContentSizeFitter below; the 0 here is only a placeholder before the fitter runs, not a tunable value
            var layoutGroup = contentObject.AddComponent<VerticalLayoutGroup>();
            layoutGroup.childAlignment = TextAnchor.UpperCenter;
            layoutGroup.spacing = RowSpacing;
            layoutGroup.padding = new RectOffset(0, 0, (int)ContentPaddingPx, (int)ContentPaddingPx);
            layoutGroup.childControlHeight = true;
            layoutGroup.childControlWidth = true;
            layoutGroup.childForceExpandWidth = true;
            layoutGroup.childForceExpandHeight = false;
            var fitter = contentObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.content = Content;
        }

        /// <summary>An alternate entry point for a small modal overlay (the Esc clinician-pause
        /// password prompt, SPEC §7.5) that must render on top of a live 3D camera (the
        /// running session's own environment camera) rather than owning a dedicated camera
        /// the way every other clinician screen does. A ScreenSpaceOverlay canvas composites
        /// after every camera's render regardless of render-pipeline camera-stacking
        /// configuration, so this needs no camera of its own -- unlike Build() above, which
        /// specifically needs WorldSpace for the manual-RenderTexture screenshot-capture
        /// technique (see RenderCamera's doc comment); this overlay is never captured that
        /// way. Everything else (AddRow/AddHeading/AddTextField/AddButton/ClearContent) is
        /// unchanged and works identically against the Content this sets up.</summary>
        public void BuildAsScreenSpaceOverlay(Color panelLightFill, Color textPrimary, Color textSecondary, Color accentSolid, float cardWidthPx, float cardHeightPx)
        {
            _panelLightFill = panelLightFill;
            _textPrimary = textPrimary;
            _textSecondary = textSecondary;
            _accentSolid = accentSolid;

            var canvasObject = new GameObject("OverlayCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // allow-literal: must render above every other canvas in the scene, an engineering ordering choice, not a SPEC value
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); // allow-literal: matches every other screen's 1080p reference, a layout choice, not a SPEC value
            canvasObject.AddComponent<GraphicRaycaster>();

            var dimObject = new GameObject("Dim", typeof(RectTransform));
            dimObject.transform.SetParent(canvasObject.transform, false);
            var dimRt = (RectTransform)dimObject.transform;
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            dimObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f); // allow-literal: modal dimming opacity, a visual-design choice, not a SPEC value

            var cardObject = new GameObject("Card", typeof(RectTransform));
            cardObject.transform.SetParent(canvasObject.transform, false);
            var cardRt = (RectTransform)cardObject.transform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(cardWidthPx, cardHeightPx);
            var cardBackground = cardObject.AddComponent<Image>();
            cardBackground.color = new Color(panelLightFill.r, panelLightFill.g, panelLightFill.b, 0.92f); // allow-literal: translucent panel opacity, a visual-design choice, not a SPEC value
            cardBackground.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.08f), 0.08f); // allow-literal: corner-radius fraction, matches other panel conventions, not a SPEC value
            cardBackground.type = Image.Type.Sliced;

            var cardRimObject = new GameObject("CardRim", typeof(RectTransform));
            cardRimObject.transform.SetParent(cardObject.transform, false);
            var cardRimRt = (RectTransform)cardRimObject.transform;
            cardRimRt.anchorMin = Vector2.zero;
            cardRimRt.anchorMax = Vector2.one;
            cardRimRt.offsetMin = Vector2.zero;
            cardRimRt.offsetMax = Vector2.zero;
            var cardRim = cardRimObject.AddComponent<Image>();
            cardRim.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectRingMask(0.08f, 2f), 0.08f); // allow-literal: corner-radius fraction and stroke width, matching SpatialPanel's own rim convention, not a SPEC value
            cardRim.type = Image.Type.Sliced;
            cardRim.color = accentSolid;
            cardRim.raycastTarget = false;

            var contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.transform.SetParent(cardObject.transform, false);
            Content = (RectTransform)contentObject.transform;
            Content.anchorMin = Vector2.zero;
            Content.anchorMax = Vector2.one;
            Content.offsetMin = new Vector2(ContentPaddingPx, ContentPaddingPx);
            Content.offsetMax = new Vector2(-ContentPaddingPx, -ContentPaddingPx);
            var layoutGroup = contentObject.AddComponent<VerticalLayoutGroup>();
            layoutGroup.childAlignment = TextAnchor.UpperCenter;
            layoutGroup.spacing = RowSpacing * 2f; // allow-literal: a looser modal layout than the dense scroll screens, a visual-design choice, not a SPEC value
            layoutGroup.childControlHeight = true;
            layoutGroup.childControlWidth = true;
            layoutGroup.childForceExpandWidth = true;
            layoutGroup.childForceExpandHeight = false;
        }

        public TextMeshProUGUI AddRow(string text, Color color, float fontSize = 16f, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            var rowObject = new GameObject("Row", typeof(RectTransform));
            rowObject.transform.SetParent(Content, false);
            var text_ = rowObject.AddComponent<TextMeshProUGUI>();
            text_.text = text; // allow-literal: caller-supplied string-table/composed value, not a literal itself
            text_.color = color;
            text_.fontSize = fontSize; // allow-literal: clinician-screen body text size, a visual-design choice, not a SPEC-mandated patient-screen minimum
            text_.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text_.alignment = align;
            var layoutElement = rowObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = fontSize * 1.6f; // allow-literal: row height as a multiple of font size, a layout choice, not a SPEC value
            return text_;
        }

        public TextMeshProUGUI AddHeading(string text) => AddRow(text, _textPrimary, fontSize: 24f, bold: true); // allow-literal: clinician-screen heading size, a visual-design choice, not a SPEC-mandated patient-screen minimum

        /// <summary>Destroys every row/card/field added so far, so a multi-stage screen
        /// (SPEC 17.4 first-run setup: create admin -> show recovery key -> re-type it) can
        /// rebuild its content in place rather than needing a second canvas/camera.</summary>
        public void ClearContent()
        {
            for (int i = Content.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(Content.GetChild(i).gameObject);
            }
        }

        public RectTransform AddSpacer(float height)
        {
            var spacerObject = new GameObject("Spacer", typeof(RectTransform));
            spacerObject.transform.SetParent(Content, false);
            var layoutElement = spacerObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = height;
            return (RectTransform)spacerObject.transform;
        }

        /// <summary>A visually distinct card: its own background panel, with `cardFill` as the
        /// background color, holding its own vertically stacked rows. Returns the card's
        /// content transform -- callers add rows to it exactly like AddRow but scoped to
        /// `parent` instead of the screen's own Content.
        ///
        /// HUMAN_CHECKS 2026-12-22 (continued UI redesign, Part B item 7): rounded corners
        /// and a thin accent-colored rim, matching the reference image's own glowing-panel
        /// stat tiles/cards -- these used to be a plain flat rectangle with square corners.</summary>
        public RectTransform AddCard(Color cardFill)
        {
            var cardObject = new GameObject("Card", typeof(RectTransform));
            cardObject.transform.SetParent(Content, false);
            var background = cardObject.AddComponent<Image>();
            background.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.15f), 0.15f); // allow-literal: corner-radius fraction, matches other small rounded elements in this theme, not a SPEC value
            background.type = Image.Type.Sliced;
            background.color = cardFill;

            var rimObject = new GameObject("CardRim", typeof(RectTransform));
            rimObject.transform.SetParent(cardObject.transform, false);
            var rimRt = (RectTransform)rimObject.transform;
            rimRt.anchorMin = Vector2.zero;
            rimRt.anchorMax = Vector2.one;
            rimRt.offsetMin = Vector2.zero;
            rimRt.offsetMax = Vector2.zero;
            var rimImage = rimObject.AddComponent<Image>();
            rimImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectRingMask(0.15f, 1.5f), 0.15f); // allow-literal: matches the fill's own corner-radius fraction; thin 1.5px stroke, a layout choice, not a SPEC value
            rimImage.type = Image.Type.Sliced;
            rimImage.color = new Color(_accentSolid.r, _accentSolid.g, _accentSolid.b, 0.5f); // allow-literal: a subtle glow rim, not the full-strength accent color used for the screen's own outer card, a visual-design choice
            rimImage.raycastTarget = false;
            // BLOCKING BUG found 2026-12-22, caught before commit: cardObject's own
            // VerticalLayoutGroup (added below) treats every child as a stacked row unless
            // told otherwise -- without this, the rim rendered as its own thin row ABOVE the
            // real content instead of overlaying the whole card, since the layout group
            // overwrites a managed child's anchors/position every layout pass.
            rimObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var layoutElement = cardObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = 1f; // allow-literal: ContentSizeFitter inside drives the real height, this is just a non-zero floor, not a tunable value
            var cardLayoutGroup = cardObject.AddComponent<VerticalLayoutGroup>();
            cardLayoutGroup.childAlignment = TextAnchor.UpperCenter;
            cardLayoutGroup.spacing = RowSpacing;
            cardLayoutGroup.padding = new RectOffset(16, 16, 12, 12); // allow-literal: card inner padding, a layout choice, not a SPEC value
            cardLayoutGroup.childControlHeight = true;
            cardLayoutGroup.childControlWidth = true;
            cardLayoutGroup.childForceExpandWidth = true;
            cardLayoutGroup.childForceExpandHeight = false;
            var fitter = cardObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return (RectTransform)cardObject.transform;
        }

        public TextMeshProUGUI AddRowTo(RectTransform parent, string text, Color color, float fontSize = 16f, bool bold = false)
        {
            var rowObject = new GameObject("Row", typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var text_ = rowObject.AddComponent<TextMeshProUGUI>();
            text_.text = text; // allow-literal: caller-supplied string-table/composed value, not a literal itself
            text_.color = color;
            text_.fontSize = fontSize; // allow-literal: clinician-screen body text size, a visual-design choice, not a SPEC-mandated patient-screen minimum
            text_.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            var layoutElement = rowObject.AddComponent<LayoutElement>();
            layoutElement.minHeight = fontSize * 1.6f; // allow-literal: row height as a multiple of font size, a layout choice, not a SPEC value
            return text_;
        }

        /// <summary>A labelled horizontal bar whose filled width is proportional to `fraction`
        /// (0..1, or an empty gray bar when null) -- used by the direction-wise performance
        /// rows (SPEC 13.4). `rightLabel` is the small "missed / late" count shown at the
        /// bar's right edge.</summary>
        public void AddBarRow(string leftLabel, float? fraction, Color barColor, string rightLabel)
        {
            var rowObject = new GameObject("BarRow", typeof(RectTransform));
            rowObject.transform.SetParent(Content, false);
            var rowLayout = rowObject.AddComponent<LayoutElement>();
            rowLayout.minHeight = 28f; // allow-literal: bar row height, a layout choice, not a SPEC value
            var horizontalLayout = rowObject.AddComponent<HorizontalLayoutGroup>();
            horizontalLayout.spacing = 8f; // allow-literal: gap between label/bar/count, a layout choice, not a SPEC value
            horizontalLayout.childControlWidth = true;
            horizontalLayout.childControlHeight = true;
            horizontalLayout.childForceExpandHeight = true;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(rowObject.transform, false);
            var labelText = labelObject.AddComponent<TextMeshProUGUI>();
            labelText.text = leftLabel; // allow-literal: caller-supplied region full-name label, not a literal itself
            labelText.color = _textPrimary;
            labelText.fontSize = 14f; // allow-literal: bar-row label size, a visual-design choice, not a SPEC value
            labelObject.AddComponent<LayoutElement>().preferredWidth = 110f; // allow-literal: fixed label column width, a layout choice, not a SPEC value

            // HUMAN_CHECKS 2026-12-22 (continued UI redesign, Part B item 7): rounded bar
            // ends instead of hard rectangular corners, matching the reference image's own
            // smooth direction-wise performance bars.
            var trackObject = new GameObject("Track", typeof(RectTransform));
            trackObject.transform.SetParent(rowObject.transform, false);
            var trackImage = trackObject.AddComponent<Image>();
            trackImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.4f), 0.4f); // allow-literal: rounded (not pill-shaped) bar corner radius, a layout choice, not a SPEC value
            trackImage.type = Image.Type.Sliced;
            trackImage.color = new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.2f); // allow-literal: faint track background, a visual-design choice, not a SPEC value
            trackObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var fillObject = new GameObject("Fill", typeof(RectTransform));
            fillObject.transform.SetParent(trackObject.transform, false);
            var fillRt = (RectTransform)fillObject.transform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(Mathf.Clamp01(fraction ?? 0f), 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImage = fillObject.AddComponent<Image>();
            fillImage.sprite = trackImage.sprite;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = fraction.HasValue ? barColor : _textSecondary;

            var countObject = new GameObject("Count", typeof(RectTransform));
            countObject.transform.SetParent(rowObject.transform, false);
            var countText = countObject.AddComponent<TextMeshProUGUI>();
            countText.text = rightLabel; // allow-literal: caller-supplied composed count text, not a literal itself
            countText.color = _textSecondary;
            countText.fontSize = 12f; // allow-literal: bar-row count size, a visual-design choice, not a SPEC value
            countObject.AddComponent<LayoutElement>().preferredWidth = 90f; // allow-literal: fixed count column width, a layout choice, not a SPEC value
        }

        /// <summary>A fixed-size square container, horizontally centered in the content
        /// column -- unlike every other row, which stretches to the column's full width
        /// (Content's own VerticalLayoutGroup has childForceExpandWidth = true). Used by the
        /// Results Dashboard's detection map (SPEC 13.4): without this wrapper, the map's own
        /// fixed-size wedges would be force-stretched to the column's full width by the
        /// parent layout group regardless of their own LayoutElement size (found 2026-12-09,
        /// DECISIONS.md "Step 13 screenshot bug" -- the map rendered many times its intended
        /// size, overflowing the frame, until this nested layout group was added). A nested
        /// HorizontalLayoutGroup with childForceExpandWidth = false is the standard Unity UI
        /// way to carve out one fixed-size child inside an otherwise force-expanding column.</summary>
        public RectTransform AddFixedSizeCenteredContainer(float width, float height)
        {
            var wrapperObject = new GameObject("FixedSizeWrapper", typeof(RectTransform));
            wrapperObject.transform.SetParent(Content, false);
            wrapperObject.AddComponent<LayoutElement>().preferredHeight = height;
            var wrapperLayout = wrapperObject.AddComponent<HorizontalLayoutGroup>();
            wrapperLayout.childAlignment = TextAnchor.MiddleCenter;
            wrapperLayout.childControlWidth = false;
            wrapperLayout.childControlHeight = false;
            wrapperLayout.childForceExpandWidth = false;
            wrapperLayout.childForceExpandHeight = false;

            var containerObject = new GameObject("FixedSizeContent", typeof(RectTransform));
            containerObject.transform.SetParent(wrapperObject.transform, false);
            var containerRt = (RectTransform)containerObject.transform;
            containerRt.sizeDelta = new Vector2(width, height);
            containerObject.AddComponent<LayoutElement>().minWidth = width; // allow-literal: keeps the HorizontalLayoutGroup from shrinking this child, not a tunable value
            return containerRt;
        }

        /// <summary>A single-line text entry field (username, password, patient code, typed
        /// confirmation phrase, etc.) -- the one place a `TMP_InputField` is built in this
        /// codebase, so every clinician screen that needs typed input shares the same look
        /// and behavior. `isPassword` switches to `ContentType.Password` (masked characters);
        /// SPEC 17.1/17.5 never asks for anything fancier than that.</summary>
        public TMP_InputField AddTextField(string placeholder, bool isPassword = false)
        {
            // BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): the field kept a hardcoded
            // Color.white fill from before the dark-theme redesign, while the typed text
            // inside it used _textPrimary -- white, under the dark theme -- making every
            // field's own typed text invisible (white on white). The fill is now a dark
            // translucent tint consistent with every other dark panel/card in this theme,
            // so white text reads correctly again. Also adds a persistent label above the
            // field (user request, 2026-12-19: "add a visible label above every field") --
            // the placeholder text doubles as that label, so no call site needs to change.
            AddRow(placeholder, _textSecondary, fontSize: 12f);

            var fieldObject = new GameObject("TextField", typeof(RectTransform));
            fieldObject.transform.SetParent(Content, false);
            fieldObject.AddComponent<LayoutElement>().minHeight = 40f; // allow-literal: text field row height, a layout choice, not a SPEC value

            var background = fieldObject.AddComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.3f); // allow-literal: dark translucent field fill, consistent with every other dark panel/card in this theme, a visual-design choice not a SPEC value
            background.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.2f), 0.2f); // allow-literal: corner-radius fraction, matches CogniButton's own rounding convention, not a SPEC value
            background.type = Image.Type.Sliced;

            // HUMAN_CHECKS bug fix, 2026-12-17: a borderless field read as an unbounded,
            // "unfinished"-looking box with no visible edge. A thin border (text-secondary
            // at low alpha, not a new invented color) gives the field a clear boundary, the
            // same purpose panel-light.border serves for SpatialPanel -- not threaded
            // through here since every ClinicianScrollScreen caller would need a new
            // Build() parameter for one color.
            var borderObject = new GameObject("Border", typeof(RectTransform));
            borderObject.transform.SetParent(fieldObject.transform, false);
            var borderRt = (RectTransform)borderObject.transform;
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = Vector2.zero;
            borderRt.offsetMax = Vector2.zero;
            var borderImage = borderObject.AddComponent<Image>();
            borderImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectRingMask(0.2f, 2f), 0.2f); // allow-literal: matches the fill's own corner-radius fraction, 2px stroke is a layout choice, not a SPEC value
            borderImage.type = Image.Type.Sliced;
            borderImage.color = new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.5f); // allow-literal: soft border tint, a visual-design choice derived from the existing text-secondary token, not a new color
            borderImage.raycastTarget = false;

            var textAreaObject = new GameObject("TextArea", typeof(RectTransform));
            textAreaObject.transform.SetParent(fieldObject.transform, false);
            var textAreaRt = (RectTransform)textAreaObject.transform;
            textAreaRt.anchorMin = Vector2.zero;
            textAreaRt.anchorMax = Vector2.one;
            textAreaRt.offsetMin = new Vector2(12f, 6f); // allow-literal: text field inner padding, a layout choice, not a SPEC value
            textAreaRt.offsetMax = new Vector2(-12f, -6f); // allow-literal: text field inner padding, a layout choice, not a SPEC value
            textAreaObject.AddComponent<RectMask2D>();

            var placeholderObject = new GameObject("Placeholder", typeof(RectTransform));
            placeholderObject.transform.SetParent(textAreaObject.transform, false);
            var placeholderRt = (RectTransform)placeholderObject.transform;
            placeholderRt.anchorMin = Vector2.zero;
            placeholderRt.anchorMax = Vector2.one;
            placeholderRt.offsetMin = Vector2.zero;
            placeholderRt.offsetMax = Vector2.zero;
            var placeholderText = placeholderObject.AddComponent<TextMeshProUGUI>();
            placeholderText.text = placeholder; // allow-literal: caller-supplied string-table value, not a literal itself
            placeholderText.color = new Color(0.5f, 0.5f, 0.5f, 1f); // allow-literal: standard placeholder-text gray, a visual-design choice, not a SPEC value
            placeholderText.fontStyle = FontStyles.Italic;
            placeholderText.fontSize = 16f; // allow-literal: text field font size, a visual-design choice, not a SPEC value

            var textObject = new GameObject("Text", typeof(RectTransform));
            textObject.transform.SetParent(textAreaObject.transform, false);
            var textRt = (RectTransform)textObject.transform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            var inputText = textObject.AddComponent<TextMeshProUGUI>();
            inputText.color = _textPrimary;
            inputText.fontSize = 16f; // allow-literal: text field font size, a visual-design choice, not a SPEC value

            var inputField = fieldObject.AddComponent<TMP_InputField>();
            inputField.textViewport = textAreaRt;
            inputField.textComponent = inputText;
            inputField.placeholder = placeholderText;
            inputField.contentType = isPassword ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            return inputField;
        }

        /// <summary>A labelled checkbox row (e.g. SPEC 12/18.1's eye-patch confirmation).
        /// Same row-with-a-control layout as AddTextField, just a Toggle instead.</summary>
        public Toggle AddToggleRow(string label)
        {
            var rowObject = new GameObject("ToggleRow", typeof(RectTransform));
            rowObject.transform.SetParent(Content, false);
            rowObject.AddComponent<LayoutElement>().minHeight = 32f; // allow-literal: toggle row height, a layout choice, not a SPEC value
            var horizontalLayout = rowObject.AddComponent<HorizontalLayoutGroup>();
            horizontalLayout.spacing = 8f; // allow-literal: gap between checkbox and label, a layout choice, not a SPEC value
            horizontalLayout.childAlignment = TextAnchor.MiddleLeft;
            horizontalLayout.childControlWidth = true;
            horizontalLayout.childControlHeight = true;
            // BLOCKING BUG found 2026-12-18 (HUMAN_CHECKS): childForceExpandWidth defaults to
            // true, which stretched the 24px checkbox below into a "long white bar" spanning
            // most of the row instead of staying a small square (preferredWidth was silently
            // overridden by the expand).
            horizontalLayout.childForceExpandWidth = false;
            horizontalLayout.childForceExpandHeight = true;

            var toggleObject = new GameObject("Toggle", typeof(RectTransform));
            toggleObject.transform.SetParent(rowObject.transform, false);
            var toggleLayout = toggleObject.AddComponent<LayoutElement>();
            toggleLayout.preferredWidth = 24f; // allow-literal: checkbox width, a layout choice, not a SPEC value
            toggleLayout.preferredHeight = 24f; // allow-literal: checkbox height, a layout choice, not a SPEC value
            var toggleImage = toggleObject.AddComponent<Image>();
            toggleImage.color = Color.white;
            toggleImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.15f), 0.15f); // allow-literal: corner-radius fraction, matches CogniButton/AddTextField's own rounding convention, not a SPEC value
            toggleImage.type = Image.Type.Sliced;

            // BLOCKING BUG found 2026-12-18 (HUMAN_CHECKS): Toggle.graphic (the checkmark
            // Unity shows/hides based on isOn) was never assigned, so no toggle in this
            // codebase ever visibly showed a tick -- clicking changed isOn correctly (the
            // value itself worked), but nothing on screen ever reflected it. This specific
            // toggle is always used for a mutually-exclusive radio pair (StartSessionController's
            // eye/mode choice, the only AddToggleRow caller) -- a filled dot, not a tick mark
            // or a square, is the conventional radio-button "selected" indicator.
            var checkmarkObject = new GameObject("Checkmark", typeof(RectTransform));
            checkmarkObject.transform.SetParent(toggleObject.transform, false);
            var checkmarkRt = (RectTransform)checkmarkObject.transform;
            checkmarkRt.anchorMin = new Vector2(0.22f, 0.22f); // allow-literal: checkmark inset fraction within the checkbox, a visual-design choice, not a SPEC value
            checkmarkRt.anchorMax = new Vector2(0.78f, 0.78f); // allow-literal: checkmark inset fraction within the checkbox, a visual-design choice, not a SPEC value
            checkmarkRt.offsetMin = Vector2.zero;
            checkmarkRt.offsetMax = Vector2.zero;
            var checkmarkImage = checkmarkObject.AddComponent<Image>();
            checkmarkImage.color = _accentSolid;
            checkmarkImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildDonutWedgeFill(0f, 360f, 0f, 1f), 0f); // allow-literal: a full disc, the conventional radio-button "selected" dot shape, not a SPEC value
            checkmarkImage.raycastTarget = false;

            var toggle = toggleObject.AddComponent<Toggle>();
            toggle.targetGraphic = toggleImage;
            toggle.graphic = checkmarkImage;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(rowObject.transform, false);
            var labelText = labelObject.AddComponent<TextMeshProUGUI>();
            labelText.text = label; // allow-literal: caller-supplied string-table value, not a literal itself
            labelText.color = _textPrimary;
            labelText.fontSize = 16f; // allow-literal: toggle-row label size, a visual-design choice, not a SPEC value
            labelObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            return toggle;
        }

        public CogniButton AddButton(string label, Action onClick)
        {
            var buttonObject = new GameObject("Button", typeof(RectTransform));
            buttonObject.transform.SetParent(Content, false);
            buttonObject.AddComponent<LayoutElement>().minHeight = 48f; // allow-literal: button row height, a layout choice, matching PatientFlowController's own button convention, not a SPEC value
            buttonObject.AddComponent<CanvasGroup>();
            var button = buttonObject.AddComponent<CogniButton>();
            button.Build(label, _accentSolid, Color.white, null, 0.28f, 16f, flat: true); // allow-literal: corner-radius fraction and font size, matching SystemCheckController's own button convention, not a SPEC value; flat per CLAUDE.md "clinician screens = flat minimal bento grid"
            button.Clicked += () => onClick();
            return button;
        }

        /// <summary>User request, 2026-12-18: "Log out and Settings are small secondary
        /// buttons" -- a visually quieter variant of AddButton (smaller, muted fill instead
        /// of the solid accent) for actions that are not the primary thing on a screen,
        /// never used for an action's own importance/authorization (that is still the
        /// Authorization service's job, never a visual choice).</summary>
        public CogniButton AddSecondaryButton(string label, Action onClick)
        {
            var buttonObject = new GameObject("SecondaryButton", typeof(RectTransform));
            buttonObject.transform.SetParent(Content, false);
            buttonObject.AddComponent<LayoutElement>().minHeight = 34f; // allow-literal: secondary-button row height, smaller than AddButton's 48px, a layout choice, not a SPEC value
            buttonObject.AddComponent<CanvasGroup>();
            var button = buttonObject.AddComponent<CogniButton>();
            button.Build(label, new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.25f), _textPrimary, null, 0.3f, 13f, flat: true); // allow-literal: muted fill alpha, corner-radius fraction and smaller font, visual-design choices for a secondary action, not SPEC values
            button.Clicked += () => onClick();
            return button;
        }

        /// <summary>User request, 2026-12-18: "Delete must be separate, styled as a danger
        /// action." A solid-filled button in the caller's own danger color (e.g. the
        /// design tokens' band-lower red) instead of the ordinary accent blue -- styling
        /// only; the real admin-only/typed-confirmation gate stays the Authorization
        /// service's job (CLAUDE.md), never a visual choice.</summary>
        public CogniButton AddDangerButton(string label, Color dangerColor, Action onClick)
        {
            var buttonObject = new GameObject("DangerButton", typeof(RectTransform));
            buttonObject.transform.SetParent(Content, false);
            buttonObject.AddComponent<LayoutElement>().minHeight = 48f; // allow-literal: button row height, matching AddButton's own convention, not a SPEC value
            buttonObject.AddComponent<CanvasGroup>();
            var button = buttonObject.AddComponent<CogniButton>();
            button.Build(label, dangerColor, Color.white, null, 0.28f, 16f, flat: true); // allow-literal: corner-radius fraction and font size, matching AddButton's own convention, not SPEC values
            button.Clicked += () => onClick();
            return button;
        }

        /// <summary>User request, 2026-12-18: "patients must look like a list (code, session
        /// count, last session date), not identical big buttons." Three labelled columns in
        /// one clickable row, instead of one composed "code - N sessions - date" button
        /// label -- still the same single AddButton-style click target (SPEC 13.4 "patient
        /// code list"), just laid out so the three facts actually read as a list.</summary>
        public CogniButton AddPatientListRow(string code, string sessionCountText, string lastSessionText, Action onClick)
        {
            var rowObject = new GameObject("PatientListRow", typeof(RectTransform));
            rowObject.transform.SetParent(Content, false);
            rowObject.AddComponent<LayoutElement>().minHeight = 48f; // allow-literal: row height, matching AddButton's own convention, not a SPEC value
            var rowFill = rowObject.AddComponent<Image>();
            rowFill.sprite = ProceduralUiTextures.ToNineSlicedSprite(ProceduralUiTextures.BuildRoundedRectFill(0.2f), 0.2f); // allow-literal: corner-radius fraction, matches CogniButton/AddTextField's own rounding convention, not a SPEC value
            rowFill.type = Image.Type.Sliced;
            rowFill.color = new Color(_textSecondary.r, _textSecondary.g, _textSecondary.b, 0.12f); // allow-literal: faint row background, a visual-design choice, not a SPEC value
            var button = rowObject.AddComponent<CogniButton>();
            // CogniButton.Build() normally also builds its own fill/highlight/shadow/label --
            // not wanted here (this row has its own three-column layout instead of one
            // centered label), so only the click behavior is used; the Image above is this
            // row's targetGraphic-equivalent background instead.
            button.Clicked += () => onClick();

            var horizontalLayout = rowObject.AddComponent<HorizontalLayoutGroup>();
            horizontalLayout.padding = new RectOffset(16, 16, 0, 0); // allow-literal: row inner padding, a layout choice, not a SPEC value
            horizontalLayout.childAlignment = TextAnchor.MiddleLeft;
            horizontalLayout.childControlWidth = true;
            horizontalLayout.childControlHeight = true;
            horizontalLayout.childForceExpandHeight = true;

            AddPatientListColumn(rowObject.transform, code, bold: true, flexibleWidth: 1.4f);
            AddPatientListColumn(rowObject.transform, sessionCountText, bold: false, flexibleWidth: 1f);
            AddPatientListColumn(rowObject.transform, lastSessionText, bold: false, flexibleWidth: 1f);

            return button;
        }

        private void AddPatientListColumn(Transform parent, string text, bool bold, float flexibleWidth)
        {
            var columnObject = new GameObject("Column", typeof(RectTransform));
            columnObject.transform.SetParent(parent, false);
            var columnText = columnObject.AddComponent<TextMeshProUGUI>();
            columnText.text = text; // allow-literal: caller-supplied composed value (patient code / count / date), not a literal itself
            columnText.color = _textPrimary;
            columnText.fontSize = 16f; // allow-literal: list-row text size, a visual-design choice, not a SPEC value
            columnText.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            columnObject.AddComponent<LayoutElement>().flexibleWidth = flexibleWidth;
        }
    }
}
