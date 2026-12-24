using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CogniVision.Core.Strings;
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
    /// steps now each show a small procedurally-drawn icon (2026-12-18, see
    /// ProceduralUiTextures.BuildCrosshairIcon's own doc comment) rather than a bare number
    /// prefix; the galaxy-card arc layout (section 14.2's focus-push/scale/arc math) is implemented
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

        /// <summary>Fired once the patient actually leaves Instructions ("How to play") for
        /// Calibration -- the real moment "has_seen_tutorial" should become true, not merely
        /// "a session started" (BLOCKING BUG found 2026-12-20, HUMAN_CHECKS: the caller used
        /// to mark has_seen_tutorial the instant Build() returned, before the patient had
        /// even reached Instructions -- an aborted or crashed session before this point would
        /// still wrongly skip Instructions on the patient's next real session).</summary>
        public event Action InstructionsCompleted;

        public State CurrentState { get; private set; }

        private Camera _camera;
        private StringTable _strings;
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
        private bool _gameplayStartInvoked;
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

        public void Build(Camera camera, JsonValue config, StringTable strings, JsonValue designTokens, GalaxyCatalog catalog, bool hasSeenTutorial)
        {
            _camera = camera;
            _strings = strings;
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
                case State.Instructions:
                    InstructionsCompleted?.Invoke();
                    ShowOnly(State.Calibration);
                    break;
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

        /// <summary>BLOCKING BUG found 2026-12-19 (HUMAN_CHECKS): this never used to hide
        /// the Countdown screen or stop re-firing once it reached zero -- "GET READY 0"
        /// stayed on screen, bouncing, for the rest of the session, and GameplayShouldStart
        /// fired every single frame from then on (harmless only because
        /// ProductionSessionController unsubscribes after the first call). The scenery "rock
        /// over GET READY" report was the same bug's downstream symptom: gameplay (and
        /// Scenery Director) had genuinely already started underneath the stuck overlay,
        /// which was simply never told to get out of the way.
        ///
        /// SECOND BUG found 2026-12-20 (HUMAN_CHECKS, same report): SPEC 13.3 says the
        /// countdown is exactly "3 -> 2 -> 1", never 0 -- the fix above still displayed "0"
        /// for a full second before hiding (remaining >= 0 included 0 itself). Now the
        /// overlay is hidden and gameplay starts the instant the count would reach 0,
        /// instead of displaying it first.</summary>
        private void UpdateCountdown()
        {
            _countdownTimer += Time.deltaTime;
            int remaining = _countdownSeconds - Mathf.FloorToInt(_countdownTimer);
            if (remaining > 0 && remaining != _countdownValueShown)
            {
                _countdownValueShown = remaining;
                SetCountdownNumber(remaining);
            }
            if (remaining <= 0 && !_gameplayStartInvoked)
            {
                _gameplayStartInvoked = true;
                HideAll();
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
            flewPastText.text = _strings.Render("patient.mission_complete.flew_past", new Dictionary<string, object> { ["count"] = asteroidsFlownPast }); // allow-literal: string-table value with a runtime count substitution, not a literal itself

            var unlockText = root.transform.Find("PanelCanvas/PanelContent/Unlocks").GetComponent<TextMeshProUGUI>();
            string unlocks = "";
            if (!string.IsNullOrEmpty(newGalaxyUnlockedName))
            {
                unlocks += _strings.Render("patient.mission_complete.new_galaxy_unlocked", new Dictionary<string, object> { ["name"] = newGalaxyUnlockedName }) + "\n";
            }
            if (!string.IsNullOrEmpty(newShipUnlockedName))
            {
                unlocks += _strings.Render("patient.mission_complete.new_ship_unlocked", new Dictionary<string, object> { ["name"] = newShipUnlockedName });
            }
            unlockText.text = unlocks; // allow-literal: built above entirely from string-table values, not a literal itself
            ShowOnly(State.MissionComplete);
        }

        public void ShowMissionEndedEarly() => ShowOnly(State.MissionEndedEarly);

        // ---- Screen builders ----

        private void BuildWelcomeScreen()
        {
            // HUMAN_CHECKS 2026-12-24 (reference panel-by-panel match): the panel was a wide
            // landscape shape (1.0 x 0.6 m) while the reference's Welcome panel is close to
            // square/portrait, and "CogniVision" was squeezed into the panel's own top 15%
            // band -- too thin for its font size, so the text overflowed above the panel's
            // own rounded top edge (TextMeshPro does not clip to its RectTransform without an
            // explicit mask). The START button had the same problem at the bottom. Made the
            // panel taller, gave every band enough room, and swapped which line is the
            // prominent heading: the reference shows "COGNIVISION" large with "SPACE ESCAPE"
            // smaller below it, the opposite of what was here (a tiny brand line above a big
            // "SPACE ESCAPE" heading).
            var (root, panel) = CreateScreen("WelcomeScreen", widthM: 1.0, heightM: 0.6); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddStarfieldBackground(panel.Content);
            AddHeading(panel.Content, _strings.GetRaw("patient.welcome.brand"), TextAlignmentOptions.Center, 0f, 1f, 0.76f, 0.96f);
            AddBodyText(panel.Content, _strings.GetRaw("patient.welcome.title"), TextAlignmentOptions.Center, 0f, 1f, 0.64f, 0.75f, _rimColor);
            AddBodyText(panel.Content, _strings.GetRaw("patient.welcome.tagline"), TextAlignmentOptions.Center, 0f, 1f, 0.4f, 0.52f, _textSecondary);
            AddButton(panel.Content, "StartButton", _strings.GetRaw("patient.button.start"), 0.3f, 0.06f, 0.7f, 0.24f, () => ShowOnly(State.GalaxySelection));
            _screenRoots[State.Welcome] = root;
        }

        /// <summary>A flat, procedural star-dot layer behind a patient-menu panel's own
        /// content, reusing the exact texture clinician screens already use
        /// (`ProceduralUiTextures.BuildStarfieldBackground`) -- 2D and code-drawn, never a
        /// 3D scene change, so it carries none of the §11.8/assessment-field risk a change to
        /// the live cockpit/gameplay background would (see docs/DECISIONS.md 2026-12-24).
        /// Added first so every later child in `parent` draws on top of it.</summary>
        private void AddStarfieldBackground(RectTransform parent)
        {
            var bgObject = new GameObject("Starfield", typeof(RectTransform));
            bgObject.transform.SetParent(parent, false);
            var rt = (RectTransform)bgObject.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsFirstSibling();
            var image = bgObject.AddComponent<Image>();
            var texture = ProceduralUiTextures.BuildStarfieldBackground();
            image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
        }

        private void BuildGalaxySelectionScreen()
        {
            var (root, panel) = CreateScreen("GalaxySelectionScreen", widthM: 1.1, heightM: 0.6); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, _selectedGalaxy.DisplayName, TextAlignmentOptions.Center, 0f, 1f, 0.7f, 1f);
            AddBodyText(panel.Content, _strings.GetRaw("patient.galaxy_selection.change_ship"), TextAlignmentOptions.Center, 0f, 1f, 0.45f, 0.65f, _textSecondary);
            AddButton(panel.Content, "StartButton", _strings.GetRaw("patient.button.start"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.MissionBriefing));
            _screenRoots[State.GalaxySelection] = root;
        }

        private void BuildMissionBriefingScreen()
        {
            var (root, panel) = CreateScreen("MissionBriefingScreen", widthM: 1.2, heightM: 0.65); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            string briefingText = _strings.GetRaw(_selectedMission.BriefingKey);
            AddBodyText(panel.Content, briefingText, TextAlignmentOptions.Center, 0f, 1f, 0.55f, 0.95f, _textPrimary);
            AddBodyText(panel.Content, _strings.GetRaw("patient.briefing.controls_reminder"), TextAlignmentOptions.Center, 0f, 1f, 0.35f, 0.5f, _textSecondary);
            AddButton(panel.Content, "StartButton", _strings.GetRaw("patient.button.start"), 0.35f, 0f, 0.65f, 0.28f,
                () => ShowOnly(_hasSeenTutorial ? State.Calibration : State.Instructions));
            _screenRoots[State.MissionBriefing] = root;
        }

        /// <summary>User request, 2026-12-18 (reference image): "How to play (3 drawn icon
        /// steps: look at the centre, see an asteroid, press the button)" -- each step now
        /// shows a small procedurally-drawn icon beside its text instead of a bare number
        /// prefix (CLAUDE.md: drawn icons only, never emoji).</summary>
        private void BuildInstructionsScreen()
        {
            var (root, panel) = CreateScreen("InstructionsScreen", widthM: 1.2, heightM: 0.7); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddIconedStep(panel.Content, ProceduralUiTextures.BuildCrosshairIcon(), _rimColor, _strings.GetRaw("patient.instructions.step1"), 0.75f, 0.92f);
            AddIconedStep(panel.Content, ProceduralUiTextures.BuildDonutWedgeFill(0f, 360f, 0f, 0.9f), _textSecondary, _strings.GetRaw("patient.instructions.step2"), 0.58f, 0.75f);
            AddIconedStep(panel.Content, ProceduralUiTextures.BuildRoundedRectFill(0.4f), _rimColor, _strings.GetRaw("patient.instructions.step3"), 0.41f, 0.58f);
            AddButton(panel.Content, "StartButton", _strings.GetRaw("patient.button.start"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.Calibration));
            _screenRoots[State.Instructions] = root;
        }

        private void AddIconedStep(RectTransform parent, Texture2D iconTexture, Color iconColor, string text, float anchorMinY, float anchorMaxY)
        {
            var rowObject = new GameObject("IconedStep", typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowObject.transform;
            rowRt.anchorMin = new Vector2(0.1f, anchorMinY); // allow-literal: row side margin as a fraction of panel width, a layout choice, not a SPEC value
            rowRt.anchorMax = new Vector2(0.9f, anchorMaxY); // allow-literal: row side margin as a fraction of panel width, a layout choice, not a SPEC value
            rowRt.offsetMin = Vector2.zero;
            rowRt.offsetMax = Vector2.zero;

            var iconObject = new GameObject("Icon", typeof(RectTransform));
            iconObject.transform.SetParent(rowObject.transform, false);
            var iconRt = (RectTransform)iconObject.transform;
            iconRt.anchorMin = new Vector2(0f, 0.1f); // allow-literal: icon column proportions within the row, a layout choice, not a SPEC value
            iconRt.anchorMax = new Vector2(0.18f, 0.9f); // allow-literal: icon column proportions within the row, a layout choice, not a SPEC value
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            var iconImage = iconObject.AddComponent<Image>();
            iconImage.sprite = ProceduralUiTextures.ToNineSlicedSprite(iconTexture, 0f); // allow-literal: no 9-slice border needed, this icon is never stretched beyond its own aspect ratio
            iconImage.color = iconColor;
            iconImage.raycastTarget = false;

            AddText(rowObject.transform as RectTransform, "Label", text, TextAlignmentOptions.MidlineLeft, 0.24f, 1f, 0f, 1f, _textPrimary, (float)_bodyFontPx);
        }

        private void BuildCalibrationScreen()
        {
            var (root, panel) = CreateScreen("CalibrationScreen", widthM: 1.35, heightM: 0.55); // allow-literal: panel size in world meters, a layout choice, not a SPEC value

            var fixationObject = new GameObject("CalibrationFixation");
            fixationObject.transform.SetParent(root.transform, false);
            fixationObject.transform.position = _camera.transform.position + _camera.transform.forward * (float)_spatialTokens.PanelDistanceM;
            var fixation = fixationObject.AddComponent<FixationTarget>();
            fixation.Build(DesignTokensLoader.LoadFixationTokens(_designTokens), _spatialTokens.PanelDistanceM);

            // HUMAN_CHECKS 2026-12-24 (reference panel-by-panel match): TextAlignmentOptions.Bottom
            // anchored the caption's own baseline at Y=0 (the panel's bottom edge) with zero
            // margin, so TextMeshPro's uncapped overflow pushed it below the panel in the
            // 1920x1080 capture -- same class of bug as the Welcome screen's title band.
            AddBodyText(panel.Content, _strings.GetRaw("patient.calibration.caption"), TextAlignmentOptions.Center, 0f, 1f, 0.08f, 0.32f, _textPrimary, name: "Caption");
            var successText = AddHeading(panel.Content, _strings.GetRaw("patient.calibration.success"), TextAlignmentOptions.Center, 0f, 1f, 0.4f, 0.6f, name: "Success");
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
            AddHeading(panel.Content, _strings.GetRaw("patient.countdown.get_ready"), TextAlignmentOptions.Center, 0f, 1f, 0.55f, 0.85f);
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
            AddHeading(panel.Content, _strings.GetRaw("patient.paused.message"), TextAlignmentOptions.Center, 0f, 1f, 0f, 1f);
            _screenRoots[State.Paused] = root;
        }

        private void BuildConfirmationPhaseStartScreen()
        {
            var (root, panel) = CreateScreen("ConfirmationPhaseStartScreen", widthM: 0.9, heightM: 0.4); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, _strings.GetRaw("patient.confirmation_phase_start"), TextAlignmentOptions.Center, 0f, 1f, 0f, 1f);
            _screenRoots[State.ConfirmationPhaseStart] = root;
        }

        private void BuildMissionCompleteScreen()
        {
            var (root, panel) = CreateScreen("MissionCompleteScreen", widthM: 1.2, heightM: 0.8); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddHeading(panel.Content, _selectedGalaxy.DisplayName, TextAlignmentOptions.Center, 0f, 1f, 0.85f, 1f);
            AddHeading(panel.Content, _strings.GetRaw("patient.mission_complete.title"), TextAlignmentOptions.Center, 0f, 1f, 0.68f, 0.85f);
            AddBodyText(panel.Content, _strings.GetRaw("patient.mission_complete.subtitle"), TextAlignmentOptions.Center, 0f, 1f, 0.56f, 0.68f, _textPrimary);
            AddBodyText(panel.Content, "", TextAlignmentOptions.Center, 0f, 1f, 0.44f, 0.56f, _textPrimary, name: "FlewPast");
            AddBodyText(panel.Content, "", TextAlignmentOptions.Center, 0f, 1f, 0.28f, 0.44f, _textSecondary, name: "Unlocks");
            // HUMAN_CHECKS 2026-12-24: margin from the panel's own bottom edge -- same bug
            // class as the Welcome/Calibration buttons, which had zero margin and bled past
            // the panel's rounded bottom corner in the 1920x1080 reference-match capture.
            AddButton(panel.Content, "ContinueButton", _strings.GetRaw("patient.button.continue"), 0.3f, 0.06f, 0.7f, 0.22f, () => ShowOnly(State.Welcome));
            _screenRoots[State.MissionComplete] = root;
        }

        private void BuildMissionEndedEarlyScreen()
        {
            var (root, panel) = CreateScreen("MissionEndedEarlyScreen", widthM: 1.1, heightM: 0.55); // allow-literal: panel size in world meters, a layout choice, not a SPEC value
            AddBodyText(panel.Content, _strings.GetRaw("patient.mission_ended_early.message"), TextAlignmentOptions.Center, 0f, 1f, 0.4f, 0.9f, _textPrimary);
            AddButton(panel.Content, "ContinueButton", _strings.GetRaw("patient.button.continue"), 0.35f, 0f, 0.65f, 0.3f, () => ShowOnly(State.Welcome));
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
            tmp.textWrappingMode = TextWrappingModes.Normal;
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
            // HUMAN_CHECKS bug fix, 2026-12-20: "the patient START button still has a
            // two-tone stripe; make it flat" -- CogniButton's puffy highlight/shadow
            // overlay (flat: false, the previous default here) is two hard-edged halves,
            // not a soft gradient, and reads as a jarring two-tone block rather than the
            // subtle "slightly puffy" look it's meant to approximate. The reference image's
            // own START button is a plain flat fill with no stripe.
            button.Build(label, _rimColor, Color.white, _font, ButtonCornerRadiusFraction, (float)_bodyFontPx, flat: true);
            button.Clicked += () => onClick();
        }

        /// <summary>Fired synchronously, in the same call that changes CurrentState -- the
        /// hosting session controller uses this to show/hide the environment's own Fixation
        /// crosshair (visible only during Countdown/gameplay, hidden for every patient-menu
        /// screen) without a one-frame lag a polled Update() check would have (HUMAN_CHECKS
        /// 2026-12-20: "the fixation circle overlaps the text").</summary>
        public event Action<State> StateChanged;

        private void ShowOnly(State state, bool resetCountdown = false)
        {
            CurrentState = state;
            foreach (var kvp in _screenRoots)
            {
                kvp.Value.SetActive(kvp.Key == state);
            }
            StateChanged?.Invoke(state);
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
                _gameplayStartInvoked = false;
                SetCountdownNumber(_countdownSeconds);
            }
        }

        private void HideAll()
        {
            foreach (var kvp in _screenRoots) kvp.Value.SetActive(false);
        }
    }
}
