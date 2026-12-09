using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using CogniVision.Core.Config;
using CogniVision.Core.Json;
using CogniVision.Input;
using CogniVision.Scene;
using CogniVision.Scene.UI;
using CogniVision.Scene.Galaxy;

namespace CogniVision.Session.UI
{
    /// <summary>SPEC.md section 13.1-13.3: the patient-facing screen flow, for one galaxy
    /// (SPEC section 22 Step 12 row). Drives Welcome -> Galaxy Selection -> Mission Briefing
    /// -> [Instructions, if has_seen_tutorial = 0] -> Calibration -> Countdown, then raises
    /// `GameplayShouldStart` for the caller to hand off to the real trial engine, and later
    /// shows Paused / Confirmation-phase-start / Mission Complete / Mission Ended Early on
    /// request. One shared SpatialPanel + CogniButton per screen (section 14.5 "One fixation
    /// component. START and CONTINUE share one button component").
    ///
    /// Lives in CogniVision.Session (not CogniVision.Scene.UI, where SpatialPanel/CogniButton
    /// live) because it needs CogniVision.Scene.Galaxy's GalaxyCatalog, and
    /// CogniVision.Scene.Galaxy already depends on CogniVision.Scene -- putting this class in
    /// CogniVision.Scene itself would create a circular asmdef reference. CogniVision.Session
    /// already references both.
    ///
    /// Visual-polish items deliberately deferred within this step, tracked in DECISIONS.md
    /// (same honest-deferral pattern as SpatialPanel's background blur): Instructions' three
    /// steps are text-only for now (section 14.1's icon asset pipeline does not exist yet);
    /// the galaxy-card arc layout (section 14.2's focus-push/scale/arc math) is implemented
    /// for the general case but only ever renders a single centered card right now, because
    /// the catalog has exactly one galaxy until Step 16/18 add more.
    ///
    /// The hand-off to a production (non-test-gated) live session engine for actual gameplay
    /// is explicitly NOT solved by this controller -- see DECISIONS.md "Step 12: screens
    /// built, production session hand-off still open" -- `GameplayShouldStart` exists so
    /// that wiring can be added later without reworking this flow.</summary>
    public sealed class PatientFlowController : MonoBehaviour
    {
        public enum State
        {
            Welcome, GalaxySelection, MissionBriefing, Instructions, Calibration, Countdown,
            Paused, ConfirmationPhaseStart, MissionComplete, MissionEndedEarly,
        }

        public event Action GameplayShouldStart;

        public State CurrentState { get; private set; }

        private Camera _camera;
        private JsonValue _stringsJson;
        private JsonValue _designTokens;
        private SpatialUiTokens _spatialTokens;
        private Color _panelFill;
        private Color _rimColor;
        private Color _textPrimary;
        private Color _textSecondary;
        private TMP_FontAsset _font;
        private double _bodyFontPx;
        private double _headingFontPx;
        private bool _hasSeenTutorial;
        private string _responseKeyName;
        private string _menuPreviousKeyName;
        private string _menuNextKeyName;
        private int _countdownSeconds;
        private double _calibrationSuccessDisplayMs;
        private float _countdownTimer;
        private int _countdownValueShown;
        private float _calibrationSuccessTimer;
        private bool _calibrationArmed;

        // Button corner radius as a fraction of the button's own half-height: an
        // approximation of design_tokens.json's button_radius_px (SPEC 14.6, 8-12px) rather
        // than an exact pixel match, because a button's actual rendered pixel size depends
        // on its parent panel's world size and its own anchor fractions, computed per call
        // site -- 0.28 reads as clearly rounded-rectangle, not pill-shaped, at every button
        // size this controller actually uses. Tracked as a precision gap, not silently
        // assumed exact (see DECISIONS.md).
        private const float ButtonCornerRadiusFraction = 0.28f; // allow-literal: visual-design approximation, see comment above, not a literal SPEC value

        private readonly Dictionary<State, GameObject> _screenRoots = new Dictionary<State, GameObject>();
        private GalaxyEntry _selectedGalaxy;
        private Mission _selectedMission;

        // Event-based (InputSystem.onEvent), not frame-polled: the same mechanism as the
        // already-tested KeyboardResponseInput (the real gameplay response key), chosen
        // deliberately over polling Keyboard.current[key].wasPressedThisFrame in Update()
        // after that approach proved unreliable in PlayMode tests that queue a simulated
        // key event and advance one frame -- wasPressedThisFrame's "this frame" did not
        // reliably line up with this MonoBehaviour's own Update() in that test harness,
        // while the event-based path (identical to KeyboardResponseInput's own proven
        // pattern) is immune to that ordering question.
        private KeyboardResponseInput _selectInput;

        /// <summary>Test setup only (same pattern and reason as LiveSessionController's
        /// field of the same name, DECISIONS.md 2026-11-26): KeyboardResponseInput's default
        /// focus check is the real Application.isFocused, which an automated batch-mode test
        /// run cannot guarantee stays true. Production code never sets this.</summary>
        [NonSerialized] public System.Func<bool> DebugIsApplicationFocusedOverride;

        public void Build(Camera camera, JsonValue config, JsonValue stringsJson, JsonValue designTokens, GalaxyCatalog catalog, bool hasSeenTutorial)
        {
            _camera = camera;
            _stringsJson = stringsJson;
            _designTokens = designTokens;
            _spatialTokens = DesignTokensLoader.LoadSpatialUiTokens(designTokens);
            (_panelFill, _) = DesignTokensLoader.LoadPanelNavyColors(designTokens);
            _rimColor = DesignTokensLoader.LoadAccentBlueSolidColor(designTokens);
            _textPrimary = DesignTokensLoader.LoadTextPrimaryDarkColor(designTokens);
            _textSecondary = DesignTokensLoader.LoadTextSecondaryColor(designTokens);
            (_bodyFontPx, _headingFontPx) = DesignTokensLoader.LoadPatientMinFontSizes(designTokens);
            _hasSeenTutorial = hasSeenTutorial;

            var input = config.AsObject()["input"];
            _responseKeyName = input.AsObject()["response_key"].AsString();
            _menuPreviousKeyName = input.AsObject()["menu_previous_key"].AsString();
            _menuNextKeyName = input.AsObject()["menu_next_key"].AsString();
            _countdownSeconds = (int)config.AsObject()["countdown_seconds"].AsNumber();
            _calibrationSuccessDisplayMs = config.AsObject()["calibration"].AsObject()["success_display_ms"].AsNumber();

            _selectedGalaxy = catalog.Galaxies[0];
            foreach (var m in catalog.Missions)
            {
                if (m.Id == _selectedGalaxy.MissionId) { _selectedMission = m; break; }
            }

            BuildWelcomeScreen();
            BuildGalaxySelectionScreen();
            BuildMissionBriefingScreen();
            BuildInstructionsScreen();
            BuildCalibrationScreen();
            BuildCountdownScreen();
            BuildPausedScreen();
            BuildConfirmationPhaseStartScreen();
            BuildMissionCompleteScreen();
            BuildMissionEndedEarlyScreen();

            _selectInput = new KeyboardResponseInput("<Keyboard>/" + _responseKeyName.ToLowerInvariant(), DebugIsApplicationFocusedOverride); // allow-literal: Input System binding path syntax, not a tunable value
            _selectInput.ResponseReceived += _ => OnSelectPressed();

            ShowOnly(State.Welcome);
        }

        private void OnDestroy()
        {
            _selectInput?.Dispose();
        }

        private void Update()
        {
            if (CurrentState == State.Countdown) UpdateCountdown();
            else if (CurrentState == State.Calibration && _calibrationArmed) UpdateCalibrationSuccess();
        }

        private void OnSelectPressed()
        {
            if (CurrentState == State.Countdown) return;
            if (CurrentState == State.Calibration && _calibrationArmed) return;

            switch (CurrentState)
            {
                case State.Welcome: ShowOnly(State.GalaxySelection); break;
                case State.GalaxySelection: ShowOnly(State.MissionBriefing); break;
                case State.MissionBriefing: ShowOnly(_hasSeenTutorial ? State.Calibration : State.Instructions); break;
                case State.Instructions: ShowOnly(State.Calibration); break;
                case State.Calibration: ArmCalibrationSuccess(); break;
                case State.MissionComplete:
                case State.MissionEndedEarly:
                    ShowOnly(State.Welcome);
                    break;
            }
        }

        private void ArmCalibrationSuccess()
        {
            _calibrationArmed = true;
            _calibrationSuccessTimer = 0f;
            SetCalibrationCaptionVisible(false);
            SetCalibrationSuccessVisible(true);
        }

        private void UpdateCalibrationSuccess()
        {
            _calibrationSuccessTimer += Time.deltaTime * 1000f; // allow-literal: seconds-to-ms conversion, not a tunable value
            if (_calibrationSuccessTimer >= _calibrationSuccessDisplayMs)
            {
                _calibrationArmed = false;
                ShowOnly(State.Countdown);
            }
        }

        private void UpdateCountdown()
        {
            _countdownTimer += Time.deltaTime;
            int remaining = _countdownSeconds - Mathf.FloorToInt(_countdownTimer);
            if (remaining != _countdownValueShown && remaining >= 0)
            {
                _countdownValueShown = remaining;
                SetCountdownNumber(remaining);
            }
            if (remaining < 0)
            {
                GameplayShouldStart?.Invoke();
            }
        }

        // ---- Public hooks the hosting session controller calls ----

        public void ShowPaused() => ShowOnly(State.Paused);
        public void ResumeFromPaused() => ShowOnly(State.Countdown, resetCountdown: true);
        public void ShowConfirmationPhaseStart() => ShowOnly(State.ConfirmationPhaseStart);
        public void HideConfirmationPhaseStart() => HideAll();

        public void ShowMissionComplete(int asteroidsFlownPast, string newGalaxyUnlockedName, string newShipUnlockedName)
        {
            var root = _screenRoots[State.MissionComplete];
            var flewPastText = root.transform.Find("PanelCanvas/PanelContent/FlewPast").GetComponent<TextMeshProUGUI>();
            flewPastText.text = StringTable.Get(_stringsJson, "patient.mission_complete.flew_past", ("count", asteroidsFlownPast.ToString())); // allow-literal: string-table value with a runtime count substitution, not a literal itself

            var unlockText = root.transform.Find("PanelCanvas/PanelContent/Unlocks").GetComponent<TextMeshProUGUI>();
            string unlocks = "";
            if (!string.IsNullOrEmpty(newGalaxyUnlockedName))
            {
                unlocks += StringTable.Get(_stringsJson, "patient.mission_complete.new_galaxy_unlocked", ("name", newGalaxyUnlockedName)) + "\n";
            }
            if (!string.IsNullOrEmpty(newShipUnlockedName))
            {
                unlocks += StringTable.Get(_stringsJson, "patient.mission_complete.new_ship_unlocked", ("name", newShipUnlockedName));
            }
            unlockText.text = unlocks; // allow-literal: built above entirely from string-table values, not a literal itself
            ShowOnly(State.MissionComplete);
        }

        public void ShowMissionEndedEarly() => ShowOnly(State.MissionEndedEarly);

        // ---- Screen builders ----

        private void BuildWelcomeScreen()
        {
            var (root, panel) = CreateScreen("WelcomeScreen", widthM: 1.0, heightM: 0.6); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.welcome.title"), TextAlignmentOptions.Center, 0f, 1f, 0.45f, 1f);
            AddButton(panel.Content, "StartButton", StringTable.Get(_stringsJson, "patient.button.start"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.GalaxySelection));
            _screenRoots[State.Welcome] = root;
        }

        private void BuildGalaxySelectionScreen()
        {
            var (root, panel) = CreateScreen("GalaxySelectionScreen", widthM: 1.1, heightM: 0.6); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, _selectedGalaxy.DisplayName, TextAlignmentOptions.Center, 0f, 1f, 0.7f, 1f);
            AddBodyText(panel.Content, StringTable.Get(_stringsJson, "patient.galaxy_selection.change_ship"), TextAlignmentOptions.Center, 0f, 1f, 0.45f, 0.65f, _textSecondary);
            AddButton(panel.Content, "StartButton", StringTable.Get(_stringsJson, "patient.button.start"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.MissionBriefing));
            _screenRoots[State.GalaxySelection] = root;
        }

        private void BuildMissionBriefingScreen()
        {
            var (root, panel) = CreateScreen("MissionBriefingScreen", widthM: 1.2, heightM: 0.65); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            string briefingText = StringTable.Get(_stringsJson, _selectedMission.BriefingKey);
            AddBodyText(panel.Content, briefingText, TextAlignmentOptions.Center, 0f, 1f, 0.55f, 0.95f, _textPrimary);
            AddBodyText(panel.Content, StringTable.Get(_stringsJson, "patient.briefing.controls_reminder"), TextAlignmentOptions.Center, 0f, 1f, 0.35f, 0.5f, _textSecondary);
            AddButton(panel.Content, "StartButton", StringTable.Get(_stringsJson, "patient.button.start"), 0.35f, 0f, 0.65f, 0.28f,
                () => ShowOnly(_hasSeenTutorial ? State.Calibration : State.Instructions));
            _screenRoots[State.MissionBriefing] = root;
        }

        private void BuildInstructionsScreen()
        {
            var (root, panel) = CreateScreen("InstructionsScreen", widthM: 1.2, heightM: 0.7); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddBodyText(panel.Content, "1. " + StringTable.Get(_stringsJson, "patient.instructions.step1"), TextAlignmentOptions.Center, 0f, 1f, 0.75f, 0.92f, _textPrimary); // allow-literal: step-number prefix, not a SPEC-tunable value
            AddBodyText(panel.Content, "2. " + StringTable.Get(_stringsJson, "patient.instructions.step2"), TextAlignmentOptions.Center, 0f, 1f, 0.58f, 0.75f, _textPrimary); // allow-literal: step-number prefix, not a SPEC-tunable value
            AddBodyText(panel.Content, "3. " + StringTable.Get(_stringsJson, "patient.instructions.step3"), TextAlignmentOptions.Center, 0f, 1f, 0.41f, 0.58f, _textPrimary); // allow-literal: step-number prefix, not a SPEC-tunable value
            AddButton(panel.Content, "StartButton", StringTable.Get(_stringsJson, "patient.button.start"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.Calibration));
            _screenRoots[State.Instructions] = root;
        }

        private void BuildCalibrationScreen()
        {
            var (root, panel) = CreateScreen("CalibrationScreen", widthM: 1.0, heightM: 0.5); // allow-literal: panel size in world meters, a layout choice, not a SPEC value

            var fixationObject = new GameObject("CalibrationFixation");
            fixationObject.transform.SetParent(root.transform, false);
            fixationObject.transform.position = _camera.transform.position + _camera.transform.forward * (float)_spatialTokens.PanelDistanceM;
            var fixation = fixationObject.AddComponent<FixationTarget>();
            fixation.Build(DesignTokensLoader.LoadFixationTokens(_designTokens), _spatialTokens.PanelDistanceM);

            AddBodyText(panel.Content, StringTable.Get(_stringsJson, "patient.calibration.caption"), TextAlignmentOptions.Bottom, 0f, 1f, 0f, 0.4f, _textPrimary, name: "Caption");
            var successText = AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.calibration.success"), TextAlignmentOptions.Center, 0f, 1f, 0.4f, 0.6f, name: "Success");
            successText.gameObject.SetActive(false);

            _screenRoots[State.Calibration] = root;
        }

        private void SetCalibrationCaptionVisible(bool visible) =>
            _screenRoots[State.Calibration].transform.Find("PanelCanvas/PanelContent/Caption")?.gameObject.SetActive(visible);

        private void SetCalibrationSuccessVisible(bool visible) =>
            _screenRoots[State.Calibration].transform.Find("PanelCanvas/PanelContent/Success")?.gameObject.SetActive(visible);

        private void BuildCountdownScreen()
        {
            var (root, panel) = CreateScreen("CountdownScreen", widthM: 0.7, heightM: 0.5); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.countdown.get_ready"), TextAlignmentOptions.Center, 0f, 1f, 0.55f, 0.85f);
            AddHeading(panel.Content, _countdownSeconds.ToString(), TextAlignmentOptions.Center, 0f, 1f, 0.15f, 0.5f, name: "Number");
            _screenRoots[State.Countdown] = root;
        }

        private void SetCountdownNumber(int value)
        {
            var text = _screenRoots[State.Countdown].transform.Find("PanelCanvas/PanelContent/Number")?.GetComponent<TextMeshProUGUI>();
            if (text != null) text.text = value.ToString(); // allow-literal: the live countdown number, not a literal itself
        }

        private void BuildPausedScreen()
        {
            var (root, panel) = CreateScreen("PausedScreen", widthM: 0.9, heightM: 0.4); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.paused.message"), TextAlignmentOptions.Center, 0f, 1f, 0f, 1f);
            _screenRoots[State.Paused] = root;
        }

        private void BuildConfirmationPhaseStartScreen()
        {
            var (root, panel) = CreateScreen("ConfirmationPhaseStartScreen", widthM: 0.9, heightM: 0.4); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.confirmation_phase_start"), TextAlignmentOptions.Center, 0f, 1f, 0f, 1f);
            _screenRoots[State.ConfirmationPhaseStart] = root;
        }

        private void BuildMissionCompleteScreen()
        {
            var (root, panel) = CreateScreen("MissionCompleteScreen", widthM: 1.2, heightM: 0.8); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, _selectedGalaxy.DisplayName, TextAlignmentOptions.Center, 0f, 1f, 0.85f, 1f);
            AddHeading(panel.Content, StringTable.Get(_stringsJson, "patient.mission_complete.title"), TextAlignmentOptions.Center, 0f, 1f, 0.68f, 0.85f);
            AddBodyText(panel.Content, StringTable.Get(_stringsJson, "patient.mission_complete.subtitle"), TextAlignmentOptions.Center, 0f, 1f, 0.56f, 0.68f, _textPrimary);
            AddBodyText(panel.Content, "", TextAlignmentOptions.Center, 0f, 1f, 0.44f, 0.56f, _textPrimary, name: "FlewPast");
            AddBodyText(panel.Content, "", TextAlignmentOptions.Center, 0f, 1f, 0.28f, 0.44f, _textSecondary, name: "Unlocks");
            AddButton(panel.Content, "ContinueButton", StringTable.Get(_stringsJson, "patient.button.continue"), 0.35f, 0f, 0.65f, 0.2f, () => ShowOnly(State.Welcome));
            _screenRoots[State.MissionComplete] = root;
        }

        private void BuildMissionEndedEarlyScreen()
        {
            var (root, panel) = CreateScreen("MissionEndedEarlyScreen", widthM: 1.1, heightM: 0.55); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddBodyText(panel.Content, StringTable.Get(_stringsJson, "patient.mission_ended_early.message"), TextAlignmentOptions.Center, 0f, 1f, 0.4f, 0.9f, _textPrimary);
            AddButton(panel.Content, "ContinueButton", StringTable.Get(_stringsJson, "patient.button.continue"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.Welcome));
            _screenRoots[State.MissionEndedEarly] = root;
        }

        // ---- Shared screen-building helpers ----

        private (GameObject Root, SpatialPanel Panel) CreateScreen(string name, double widthM, double heightM)
        {
            var root = new GameObject(name);
            // Parented under this controller's own GameObject (not reparented away by
            // SpatialPanel.Build -- see that method's doc comment) so destroying this
            // controller destroys every screen with it. Found as a real bug via a Step 12
            // screenshot: before this fix, screens were independent root-level GameObjects
            // that a test's TearDown never destroyed, so leftover screens from earlier tests
            // bled visually into later ones (DECISIONS.md has the full story).
            root.transform.SetParent(transform, false);
            root.SetActive(false);
            var panel = root.AddComponent<SpatialPanel>();
            double contentPaddingM = Math.Min(widthM, heightM) * 0.08; // allow-literal: content inset as a fraction of the smaller panel dimension, a layout choice, not a SPEC value
            panel.Build(_camera, _spatialTokens, _panelFill, _rimColor, (float)widthM, (float)heightM, (float)contentPaddingM);
            return (root, panel);
        }

        private TextMeshProUGUI AddHeading(RectTransform parent, string text, TextAlignmentOptions alignment, float anchorMinX, float anchorMaxX, float anchorMinY, float anchorMaxY, string name = "Heading") =>
            AddText(parent, name, text, alignment, anchorMinX, anchorMaxX, anchorMinY, anchorMaxY, _textPrimary, (float)_headingFontPx);

        private TextMeshProUGUI AddBodyText(RectTransform parent, string text, TextAlignmentOptions alignment, float anchorMinX, float anchorMaxX, float anchorMinY, float anchorMaxY, Color color, string name = "Body") =>
            AddText(parent, name, text, alignment, anchorMinX, anchorMaxX, anchorMinY, anchorMaxY, color, (float)_bodyFontPx);

        private TextMeshProUGUI AddText(RectTransform parent, string name, string text, TextAlignmentOptions alignment, float anchorMinX, float anchorMaxX, float anchorMinY, float anchorMaxY, Color color, float fontSizePx)
        {
            var textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            var rt = (RectTransform)textObject.transform;
            rt.anchorMin = new Vector2(anchorMinX, anchorMinY);
            rt.anchorMax = new Vector2(anchorMaxX, anchorMaxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text; // allow-literal: the caller's string-table value, not a literal itself
            if (_font != null) tmp.font = _font; // null leaves TextMeshProUGUI's own default font asset, never an invalid null assignment
            tmp.color = color;
            tmp.fontSize = fontSizePx;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = true;
            return tmp;
        }

        private void AddButton(RectTransform parent, string name, string label, float anchorMinX, float anchorMinY, float anchorMaxX, float anchorMaxY, Action onClick)
        {
            var buttonObject = new GameObject(name, typeof(RectTransform));
            buttonObject.transform.SetParent(parent, false);
            var rt = (RectTransform)buttonObject.transform;
            rt.anchorMin = new Vector2(anchorMinX, anchorMinY);
            rt.anchorMax = new Vector2(anchorMaxX, anchorMaxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var button = buttonObject.AddComponent<CogniButton>();
            button.Build(label, _rimColor, Color.white, _font, ButtonCornerRadiusFraction, (float)_bodyFontPx);
            button.Clicked += () => onClick();
        }

        private void ShowOnly(State state, bool resetCountdown = false)
        {
            CurrentState = state;
            foreach (var kvp in _screenRoots)
            {
                kvp.Value.SetActive(kvp.Key == state);
            }
            if (state == State.Calibration)
            {
                _calibrationArmed = false;
                SetCalibrationCaptionVisible(true);
                SetCalibrationSuccessVisible(false);
            }
            if (state == State.Countdown || resetCountdown)
            {
                _countdownTimer = 0f;
                _countdownValueShown = _countdownSeconds;
                SetCountdownNumber(_countdownSeconds);
            }
        }

        private void HideAll()
        {
            foreach (var kvp in _screenRoots) kvp.Value.SetActive(false);
        }
    }
}
