using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Core.Json;
using CogniVision.Core.Strings;
using CogniVision.Input;
using CogniVision.Scene;
using CogniVision.Scene.UI;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 12: Pre-Session System Check, the clinician-facing gate
    /// before the patient flow. Flat/minimal/bento-grid art direction (section 14.2
    /// "clinician screens"), light background -- a plain ScreenSpaceOverlay canvas with
    /// panel-light cards, deliberately NOT SpatialPanel (that is patient-menu-only styling).
    ///
    /// Data checks (display ready, DB unlocked, config valid, settings approved, catalog
    /// valid, patient/consent, analysis available) are computed by the caller from the
    /// already-existing Step 2/5/6/9 checkers and passed in as `CheckItem`s -- this
    /// controller only renders them and gates Start on them; it does not re-implement any
    /// of those checks itself. Two items are genuinely interactive here: the "patient
    /// seated" and "other eye patched" clinician ticks (section 12's checklist; there is no
    /// stored column for either, same reasoning as SessionRepository's eye-patch gate), and
    /// the "press SPACE once" response-key test.</summary>
    public sealed class SystemCheckController : MonoBehaviour
    {
        public sealed class CheckItem
        {
            public readonly string LabelKey;
            public readonly bool Passed;
            public readonly bool IsWarningOnly;

            public CheckItem(string labelKey, bool passed, bool isWarningOnly = false)
            {
                LabelKey = labelKey;
                Passed = passed;
                IsWarningOnly = isWarningOnly;
            }
        }

        public event Action StartSessionRequested;

        public bool SeatedConfirmed { get; private set; }
        public bool EyePatchConfirmed { get; private set; }
        public bool ResponseKeyTested { get; private set; }
        public Toggle SeatedToggle => _seatedToggle;
        public Toggle EyePatchToggle => _eyePatchToggle;
        public bool IsReadyToStart => AllRequiredChecksPass();

        private StringTable _strings;
        private Color _panelLightFill;
        private Color _textPrimary;
        private Color _textSecondary;
        private Color _accentSolid;
        private string _responseKeyName;
        private Toggle _seatedToggle;
        private Toggle _eyePatchToggle;
        private TextMeshProUGUI _responseKeyStatusText;
        private CogniButton _startButton;
        private IReadOnlyList<CheckItem> _dataChecks;

        // Event-based (InputSystem.onEvent) via KeyboardResponseInput, not frame-polled --
        // see PatientFlowController's identical field for why polling
        // Keyboard.current[key].wasPressedThisFrame proved unreliable in PlayMode tests.
        private KeyboardResponseInput _responseKeyProbe;

        /// <summary>Test setup only, same pattern/reason as PatientFlowController's field of
        /// the same name. Production code never sets this. Must be set before Build() is
        /// called, since KeyboardResponseInput captures it at construction time.</summary>
        [NonSerialized] public Func<bool> DebugIsApplicationFocusedOverride;

        public void Build(StringTable strings, JsonValue designTokens, string sessionMode, string eye, string responseKeyName, IReadOnlyList<CheckItem> dataChecks)
        {
            _strings = strings;
            _responseKeyName = responseKeyName;
            _dataChecks = dataChecks;
            (_panelLightFill, _) = DesignTokensLoader.LoadPanelLightColors(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryLightColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            _accentSolid = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);

            var canvasObject = new GameObject("SystemCheckCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>();
            // BLOCKING BUG found 2026-12-18 (HUMAN_CHECKS): this screen builds its own canvas
            // from scratch instead of reusing ClinicianScrollScreen (which always adds one) --
            // without a GraphicRaycaster, EventSystem can never route a click to anything on
            // this whole screen, so neither the confirmation toggles nor START SESSION ever
            // responded to a click, with no error because the click was never even delivered.
            canvasObject.AddComponent<GraphicRaycaster>();

            var background = canvasObject.AddComponent<Image>();
            background.color = _panelLightFill;

            float y = 0.95f;
            AddHeading(canvasObject.transform, _strings.GetRaw("clinician.system_check.title"), ref y);
            AddBodyRow(canvasObject.transform, $"{sessionMode} — {eye}", ref y); // allow-literal: en-dash-free separator between two already-looked-up values, not user-facing copy text

            foreach (var item in _dataChecks)
            {
                AddCheckRow(canvasObject.transform, _strings.GetRaw(item.LabelKey), item.Passed, item.IsWarningOnly, ref y);
            }

            AddInteractiveCheckRow(canvasObject.transform, _strings.GetRaw("clinician.system_check.seated"), ref y, out _seatedToggle);
            _seatedToggle.onValueChanged.AddListener(v => { SeatedConfirmed = v; RefreshReadyState(); });

            AddInteractiveCheckRow(canvasObject.transform, _strings.GetRaw("clinician.system_check.eye_patch"), ref y, out _eyePatchToggle);
            _eyePatchToggle.onValueChanged.AddListener(v => { EyePatchConfirmed = v; RefreshReadyState(); });

            _responseKeyStatusText = AddBodyRow(canvasObject.transform,
                _strings.GetRaw("clinician.system_check.response_key") + ": " + _strings.GetRaw("clinician.system_check.response_key_hint"),
                ref y);

            // Real gate, not just the CanvasGroup.interactable toggle below: CogniButton
            // implements IPointerClickHandler directly (not Selectable), so CanvasGroup.
            // interactable alone never actually stopped a click from firing -- found while
            // fixing the GraphicRaycaster bug above, same "check every clickable element"
            // pass. CanvasGroup.interactable is kept for RefreshReadyState's visual dimming
            // (Part 2's disabled-look work builds on it); this check is the actual gate.
            _startButton = AddButton(canvasObject.transform, _strings.GetRaw("clinician.system_check.start_session"), ref y, () =>
            {
                if (!AllRequiredChecksPass()) return;
                StartSessionRequested?.Invoke();
            });

            _responseKeyProbe = new KeyboardResponseInput("<Keyboard>/" + _responseKeyName.ToLowerInvariant(), DebugIsApplicationFocusedOverride); // allow-literal: Input System binding path syntax, not a tunable value
            _responseKeyProbe.ResponseReceived += _ => OnResponseKeyPressed();

            RefreshReadyState();
        }

        private void OnDestroy()
        {
            _responseKeyProbe?.Dispose();
        }

        /// <summary>EditMode tests have no frame loop to deliver a real keypress event, so
        /// this marks the same state OnResponseKeyPressed would -- used only by tests to
        /// prove the Start-gate logic; a PlayMode test separately proves a real keypress
        /// reaches OnResponseKeyPressed and sets ResponseKeyTested the normal way.</summary>
        public void DebugMarkResponseKeyTested()
        {
            ResponseKeyTested = true;
            RefreshReadyState();
        }

        private void OnResponseKeyPressed()
        {
            if (ResponseKeyTested) return;
            ResponseKeyTested = true;
            if (_responseKeyStatusText != null)
            {
                _responseKeyStatusText.text = _strings.GetRaw("clinician.system_check.response_key") + ": OK"; // allow-literal: short inline status suffix, not user-facing copy text on its own
            }
            RefreshReadyState();
        }

        private bool AllRequiredChecksPass()
        {
            foreach (var item in _dataChecks)
            {
                if (!item.Passed && !item.IsWarningOnly) return false;
            }
            return SeatedConfirmed && EyePatchConfirmed && ResponseKeyTested;
        }

        private void RefreshReadyState()
        {
            if (_startButton != null)
            {
                _startButton.GetComponent<CanvasGroup>().interactable = AllRequiredChecksPass();
            }
        }

        // ---- Layout helpers (plain screen-space, panel-light cards, no SpatialPanel) ----

        private const float RowHeightFraction = 0.045f; // allow-literal: screen-space row height as a fraction of canvas height, a layout choice, not a SPEC value

        private void AddHeading(Transform parent, string text, ref float y)
        {
            var text_ = CreateRow(parent, "Heading", ref y, RowHeightFraction * 1.4f); // allow-literal: heading row is 1.4x a normal row, a layout choice, not a SPEC value
            text_.text = text; // allow-literal: string-table value, not a literal itself
            text_.color = _textPrimary;
            text_.fontStyle = FontStyles.Bold;
            text_.alignment = TextAlignmentOptions.Center;
        }

        private TextMeshProUGUI AddBodyRow(Transform parent, string text, ref float y)
        {
            var text_ = CreateRow(parent, "BodyRow", ref y, RowHeightFraction);
            text_.text = text; // allow-literal: string-table value (optionally with a short status suffix), not a literal itself
            text_.color = _textSecondary;
            text_.alignment = TextAlignmentOptions.Left;
            return text_;
        }

        private void AddCheckRow(Transform parent, string label, bool passed, bool isWarningOnly, ref float y)
        {
            var text_ = CreateRow(parent, "CheckRow", ref y, RowHeightFraction);
            string mark = passed ? "OK" : (isWarningOnly ? "!" : "X"); // allow-literal: plain ASCII status marks, not emoji (SPEC 14.6 "no emoji"), not user-facing copy text
            text_.text = $"[{mark}] {label}"; // allow-literal: composed from the mark above and the caller's string-table label, not a literal itself
            text_.color = passed ? _textPrimary : (isWarningOnly ? _textSecondary : _accentSolid);
            text_.alignment = TextAlignmentOptions.Left;
        }

        private void AddInteractiveCheckRow(Transform parent, string label, ref float y, out Toggle toggle)
        {
            var rowObject = new GameObject("InteractiveCheckRow", typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var rt = (RectTransform)rowObject.transform;
            rt.anchorMin = new Vector2(0.05f, y - RowHeightFraction); // allow-literal: left margin as a fraction of canvas width, a layout choice, not a SPEC value
            rt.anchorMax = new Vector2(0.95f, y); // allow-literal: right margin as a fraction of canvas width, a layout choice, not a SPEC value
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            y -= RowHeightFraction;

            var toggleObject = new GameObject("Toggle", typeof(RectTransform));
            toggleObject.transform.SetParent(rowObject.transform, false);
            var toggleRt = (RectTransform)toggleObject.transform;
            toggleRt.anchorMin = new Vector2(0f, 0f);
            toggleRt.anchorMax = new Vector2(0.05f, 1f); // allow-literal: toggle-box width as a fraction of the row, a layout choice, not a SPEC value
            toggleRt.offsetMin = Vector2.zero;
            toggleRt.offsetMax = Vector2.zero;
            var toggleImage = toggleObject.AddComponent<Image>();
            toggleImage.color = Color.white;

            // BLOCKING BUG found 2026-12-18 (HUMAN_CHECKS): Toggle.graphic (the checkmark
            // Unity shows/hides based on isOn) was never assigned, so clicking this
            // confirmation changed its value correctly but never showed a tick.
            var checkmarkObject = new GameObject("Checkmark", typeof(RectTransform));
            checkmarkObject.transform.SetParent(toggleObject.transform, false);
            var checkmarkRt = (RectTransform)checkmarkObject.transform;
            checkmarkRt.anchorMin = new Vector2(0.2f, 0.2f); // allow-literal: checkmark inset fraction within the checkbox, a visual-design choice, not a SPEC value
            checkmarkRt.anchorMax = new Vector2(0.8f, 0.8f); // allow-literal: checkmark inset fraction within the checkbox, a visual-design choice, not a SPEC value
            checkmarkRt.offsetMin = Vector2.zero;
            checkmarkRt.offsetMax = Vector2.zero;
            var checkmarkImage = checkmarkObject.AddComponent<Image>();
            checkmarkImage.color = _accentSolid;
            checkmarkImage.raycastTarget = false;

            toggle = toggleObject.AddComponent<Toggle>();
            toggle.targetGraphic = toggleImage;
            toggle.graphic = checkmarkImage;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            labelObject.transform.SetParent(rowObject.transform, false);
            var labelRt = (RectTransform)labelObject.transform;
            labelRt.anchorMin = new Vector2(0.07f, 0f); // allow-literal: label left margin as a fraction of the row, a layout choice, not a SPEC value
            labelRt.anchorMax = new Vector2(1f, 1f);
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var labelText = labelObject.AddComponent<TextMeshProUGUI>();
            labelText.text = label; // allow-literal: caller's string-table value, not a literal itself
            labelText.color = _textPrimary;
            labelText.alignment = TextAlignmentOptions.Left;
        }

        private CogniButton AddButton(Transform parent, string label, ref float y, Action onClick)
        {
            var buttonObject = new GameObject("StartSessionButton", typeof(RectTransform));
            buttonObject.transform.SetParent(parent, false);
            var rt = (RectTransform)buttonObject.transform;
            rt.anchorMin = new Vector2(0.35f, y - RowHeightFraction * 2f); // allow-literal: button width/height as fractions of the canvas, a layout choice, not a SPEC value
            rt.anchorMax = new Vector2(0.65f, y);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            buttonObject.AddComponent<CanvasGroup>();
            var button = buttonObject.AddComponent<CogniButton>();
            button.Build(label, _accentSolid, Color.white, null, 0.28f, 16f, flat: true); // allow-literal: corner-radius fraction and font size, visual-design choices matching PatientFlowController's own button convention, not SPEC values; flat per CLAUDE.md "clinician screens = flat minimal bento grid"
            button.Clicked += () => onClick();
            return button;
        }

        private TextMeshProUGUI CreateRow(Transform parent, string name, ref float y, float height)
        {
            var rowObject = new GameObject(name, typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var rt = (RectTransform)rowObject.transform;
            rt.anchorMin = new Vector2(0.05f, y - height); // allow-literal: left margin as a fraction of canvas width, a layout choice, not a SPEC value
            rt.anchorMax = new Vector2(0.95f, y); // allow-literal: right margin as a fraction of canvas width, a layout choice, not a SPEC value
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            y -= height;

            var text = rowObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = 16f; // allow-literal: clinician-screen body text size, a visual-design choice, not a SPEC-mandated patient-screen minimum
            return text;
        }
    }
}
