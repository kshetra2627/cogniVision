using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TMPro;
using Microsoft.Data.Sqlite;
using CogniVision.Assessment;
using CogniVision.Analysis;
using CogniVision.Core.Config;
using CogniVision.Core.Constants;
using CogniVision.Core.Json;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;
using CogniVision.Core.Timing;
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Input;
using CogniVision.Scene;

namespace CogniVision.Session
{
    /// <summary>SPEC.md Step 8 (section 22): the real, live end-to-end vertical slice --
    /// fixation target, one target at a time (section 5.1), real Space-bar input through
    /// KeyboardResponseInput with Input System event timestamps (section 7.1), real onset/
    /// offset frame timing (section 7.2-7.4), focus-loss pause (section 7.5), encrypted
    /// storage, a real `analyze.py` run, and a minimal results display. Countdown/
    /// Calibration screens, Esc/clinician-password pause, and all galaxy art/cockpit
    /// content are deliberately out of scope here -- see DECISIONS.md -- this proves the
    /// trial engine, persistence and analysis pipeline live, with a plain background.
    ///
    /// The ENTIRE class is compiled only when the Unity Test Framework is present (Editor
    /// Play mode, and development players built with "Include Test Assemblies") -- never in
    /// a real release build. This is a disposable Step 8 dev/debug scene controller, not
    /// production code, and it holds a fixed test key (see below) for its own throwaway
    /// per-run encrypted DB; gating the whole class, not just its debug accessors, is the
    /// fix for a Step 8 independent-review finding (docs/reviews/review_after_step_08.md
    /// #1): without this, the class and its embedded key literal would compile into any
    /// release build that happened to include this script or scene, even though neither is
    /// in EditorBuildSettings today.</summary>
#if UNITY_INCLUDE_TESTS
    public sealed class LiveSessionController : MonoBehaviour
    {
        private enum Phase { Trial, InterTrial, Paused, Complete }

        [Tooltip("Editor convenience only, not a SPEC value: which StreamingAssets config file to run.")]
        [SerializeField] private string _configFileName = "assessment_laptop_quicktest.json";

        /// <summary>Test setup only (DECISIONS.md 2026-11-26): a long automated batch-mode
        /// test run cannot guarantee the process keeps real OS window focus throughout (any
        /// other window on the machine can steal it mid-run), which would make
        /// KeyboardResponseInput's real Application.isFocused check flaky in exactly the
        /// full-suite context, not isolated runs. Set by a test, before this component's
        /// Start() runs, to bypass that real-focus dependency -- production code never sets
        /// this, so the real app always uses genuine OS focus.</summary>
        public System.Func<bool> DebugIsApplicationFocusedOverride;

        /// <summary>Test setup only (DECISIONS.md 2026-11-27, queued-fix 1): the scene's own
        /// `_configFileName` default is real SPEC 3.1 timing, meant for a person pressing
        /// Space during a manual Play-mode check. Automated PlayMode tests set this to a
        /// separate fast-timing config instead, so the full test suite doesn't have to wait
        /// out real exposure/grace/timeout/ITI values for every simulated trial. Production
        /// code never sets this. [NonSerialized]: being a plain public string, Unity would
        /// otherwise serialize it -- an already-open Editor scene can then round-trip an
        /// unset string field to "" (not null) across a domain reload, which a "??" null
        /// check would miss and silently resolve to an empty config file name.</summary>
        [System.NonSerialized] public string DebugConfigFileNameOverride;

        /// <summary>Test setup only, same null-safety pattern as DebugConfigFileNameOverride
        /// above: null/empty means the real default ("assessment"). Set by a test to "training"
        /// to exercise SPEC.md section 19's rehabilitation-training mode through this same
        /// live controller -- there is no production UI yet to choose Session.mode (see
        /// DECISIONS.md "production session hand-off still open"), so this is the only way
        /// to run a real, live training session end to end today.</summary>
        [System.NonSerialized] public string DebugModeOverride;

        /// <summary>Preview-scene hook (Step 9 visual-quality pass, 2026-12-08): when set
        /// before Start() runs, the trial engine renders into this already-built environment
        /// (cockpit, starfield, Moon, real target asteroids) instead of building its own
        /// plain camera/fixation/target -- the only way to see a live session through the
        /// real environment without duplicating this whole class's trial-engine logic. The
        /// environment's own lifecycle is owned by whoever built it (the preview scene
        /// bootstrap), never by this controller, so OnDestroy must not destroy it.</summary>
        [System.NonSerialized] public CogniVision.Scene.Galaxy.LunarFrontierEnvironmentBuilder DebugEnvironmentOverride;

        // Dev/test-only scene: this component creates its own disposable encrypted DB under
        // a fresh GUID filename and deletes it in OnDestroy (see below). There is no real
        // keystore/login flow yet (Step 11+), so a fixed key is used for this throwaway DB
        // only -- it is never used for, and never touches, a real patient database.
        [SerializeField] private string _testKeyHex = "2d8f4a6c1e3b5907af2c4e6b8d0f2a4c6e8b0d2f4a6c8e0b2d4f6a8c0e2b4d6f"; // allow-literal: disposable per-run throwaway DB key, never real patient data; this whole class is gated out of release builds (see class doc comment)

        private SqliteConnection _conn;
        private string _dbPath;
        private string _sessionId;
        private IClock _clock;
        private SessionTimeline _timeline;
        private KeyboardResponseInput _input;
        private KeyEventFilter _keyFilter;
        private HoldTracker _holdTracker;
        private Camera _camera;
        private FixationTarget _fixation;
        private TargetAsteroidPlaceholder _targetPlaceholder;
        private TextMeshProUGUI _resultsText;
        private GameObject _resultsCanvasObject;

        private List<TrialStimulus> _stimuli;
        private ResponseWindowMode _mode;
        private long _responseGraceMs;
        private long _timeoutMs;
        private long _interTrialIntervalMsForClosedTrial;
        private double _eccentricityRangeMaxDeg;
        private double _renderDistanceM;
        private long _resumeCountdownMs;
        private decimal _maxInvalidRatio;
        private int _maxFocusLosses;
        private int _maxStrayPresses;
        private int _maxLongHolds;
        private int _analysisTimeoutSeconds;

        // SPEC 18.2 confirmation retest: _stream1 is the SAME IRandom instance used to
        // generate the main-phase stimuli (never re-seeded), so continuing to draw from it
        // after the main phase satisfies "continuing PRNG stream 1 immediately after the
        // main-phase sequence". _mainPhaseTrialCount is the main-phase-only count, fixed
        // once at Start() and never changed by the confirmation phase.
        private IRandom _stream1;
        private List<string> _canonicalRegions;
        private int _mainPhaseTrialCount;
        private readonly Dictionary<string, int> _mainPhaseNotDetectedByRegion = new Dictionary<string, int>();
        private Dictionary<string, string> _extraPhaseByRegion;
        private bool _confirmationPhaseChecked;
        private double[] _eccentricityRangeDeg;
        private double[] _sizeRangeDeg;
        private double[] _brightnessRange;
        private int[] _exposureMsRange;
        private int[] _interTrialIntervalMsRange;
        private double _angularJitterDeg;
        private int _maxConsecutiveSameRegion;
        private int _confirmationTriggerMinNotDetected;
        private int _confirmationTrialsPerRegion;
        private int _confirmationControlTrialsTotal;
        private int _confirmationMaxExtraTrials;

        /// <summary>Test/diagnostic observability only (Step 10): true once at least one
        /// confirmation/control trial has been added to this session.</summary>
        public bool DebugConfirmationPhaseAdded { get; private set; }

        // SPEC 19: rehabilitation training mode. _isTraining is resolved once in Start() from
        // DebugModeOverride; every other training field is only ever populated/used when it
        // is true. Training never runs the confirmation phase (SPEC 19.3) and never shells
        // out to analyze.py (DECISIONS.md "training reports bypass analyze.py entirely").
        private bool _isTraining;
        private string _patientId;
        private TrainingConfig _trainingConfig;
        private Dictionary<string, double> _trainingWeights;
        private TrainingLevelSessionBuffer _trainingBuffer;
        private IRandom _trainingStream;

        private Phase _phase;
        private int _trialIndex;
        private long _onsetMs;
        private long? _firstEligiblePressMsThisTrial;
        private long _interTrialReadyAtMs;
        private double? _pauseStartedMono;
        private bool _wasKeyHeldLastFrame;

        private int _focusLossCount;
        private int _strayPressCount;
        private int _longHoldCount;
        private int _invalidTrialCount;

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
        private static string StreamingAssetsDir => Path.Combine(Application.dataPath, "StreamingAssets", "CogniVision");

        private void Start()
        {
            // string.IsNullOrEmpty, not "??": DebugConfigFileNameOverride is a plain public
            // field, which Unity serializes -- after a domain reload in an already-open
            // Editor scene, an unset string field can come back as "" rather than null
            // (confirmed: this silently resolved to the StreamingAssets/config folder itself
            // with no filename, and File.ReadAllText on a directory throws
            // UnauthorizedAccessException, not the more obvious "file not found"). A plain
            // "??" null-check does not catch that case.
            string configFileName = string.IsNullOrEmpty(DebugConfigFileNameOverride) ? _configFileName : DebugConfigFileNameOverride;
            string configText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", configFileName));
            string profileText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "profiles", "laptop_display_default.json"));
            string tokensText = File.ReadAllText(Path.Combine(StreamingAssetsDir, "config", "design_tokens.json"));
            var config = JsonValue.Parse(configText);
            var profileJson = JsonValue.Parse(profileText);
            var tokensJson = JsonValue.Parse(tokensText);
            var profile = DisplayProfile.FromJson(profileJson);

            var regions = config.AsObject()["regions"].AsArray().Select(r => r.AsString()).ToList();
            var regionGeometry = config.AsObject()["region_geometry"].AsObject();
            double[] eccentricityRange = regionGeometry["eccentricity_range_deg"].AsArray().Select(v => v.AsNumber()).ToArray();
            double[] sizeRange = config.AsObject()["size_range_deg"].AsArray().Select(v => v.AsNumber()).ToArray();
            double[] brightnessRange = config.AsObject()["brightness_range"].AsArray().Select(v => v.AsNumber()).ToArray();
            int[] exposureRange = config.AsObject()["exposure_ms_range"].AsArray().Select(v => (int)v.AsNumber()).ToArray();
            int[] itiRange = config.AsObject()["inter_trial_interval_ms"].AsArray().Select(v => (int)v.AsNumber()).ToArray();
            double angularJitter = regionGeometry["angular_jitter_deg"].AsNumber();
            int maxConsecutive = (int)config.AsObject()["max_consecutive_same_region"].AsNumber();
            int trialCount = (int)config.AsObject()["trial_count"].AsNumber();
            var seedField = config.AsObject()["random_seed"];
            uint seed = seedField.Kind == JsonKind.Number ? (uint)seedField.AsNumber() : (uint)Environment.TickCount;

            _canonicalRegions = regions;
            _eccentricityRangeDeg = eccentricityRange;
            _sizeRangeDeg = sizeRange;
            _brightnessRange = brightnessRange;
            _exposureMsRange = exposureRange;
            _interTrialIntervalMsRange = itiRange;
            _angularJitterDeg = angularJitter;
            _maxConsecutiveSameRegion = maxConsecutive;
            var confirmationConfig = config.AsObject()["confirmation"].AsObject();
            _confirmationTriggerMinNotDetected = (int)confirmationConfig["trigger_min_not_detected"].AsNumber();
            _confirmationTrialsPerRegion = (int)confirmationConfig["trials_per_region"].AsNumber();
            _confirmationControlTrialsTotal = (int)confirmationConfig["control_trials"].AsNumber();
            _confirmationMaxExtraTrials = (int)confirmationConfig["max_extra_trials"].AsNumber();

            _timeoutMs = (long)config.AsObject()["timeout_ms"].AsNumber();
            _responseGraceMs = (long)config.AsObject()["response_grace_ms"].AsNumber();
            long debounceMs = (long)config.AsObject()["debounce_ms"].AsNumber();
            var qualityConfig = config.AsObject()["quality"].AsObject();
            long longHoldMs = (long)qualityConfig["long_hold_ms"].AsNumber();
            _maxInvalidRatio = (decimal)qualityConfig["max_invalid_ratio"].AsNumber();
            _maxFocusLosses = (int)qualityConfig["max_focus_losses"].AsNumber();
            _maxStrayPresses = (int)qualityConfig["max_stray_presses"].AsNumber();
            _maxLongHolds = (int)qualityConfig["max_long_holds"].AsNumber();
            _analysisTimeoutSeconds = (int)config.AsObject()["analysis"].AsObject()["timeout_s"].AsNumber();
            _resumeCountdownMs = (long)config.AsObject()["failure_handling"].AsObject()["resume_countdown_seconds"].AsNumber() * UnitConstants.MillisecondsPerSecond;
            _mode = config.AsObject()["response_window_mode"].AsString() == "full_timeout_window"
                ? ResponseWindowMode.FullTimeoutWindow : ResponseWindowMode.ExposureOnly;
            _eccentricityRangeMaxDeg = eccentricityRange[1];
            _renderDistanceM = profile.RenderDistanceM;

            _isTraining = DebugModeOverride == "training";

            string dataDir = Path.Combine(Application.persistentDataPath, "data");
            Directory.CreateDirectory(dataDir);
            _dbPath = Path.Combine(dataDir, $"cognivision_live_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, _testKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _patientId = PatientRepository.Create(_conn, "live_test_clinician", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            PatientRepository.RecordConsent(_conn, _patientId, "consent-2026-10", "live_test_clinician", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            if (_isTraining)
            {
                // SPEC 19.2: weighting source is the most recent eligible assessment session
                // for the same patient/eye/platform -- none can exist yet for a brand-new
                // patient (created just above), so this always falls back to EqualWeights()
                // in this dev/test scene; the query itself is real and already proven against
                // a populated DB by ExportVisitScreeningAugmenterTests-style persistence tests.
                var regionInputs = TrainingWeightingSource.FindRegionInputs(_conn, _patientId, "left", "laptop_display");
                _trainingConfig = TrainingConfig.FromRootOrDefault(config);
                _trainingWeights = regionInputs.Count > 0
                    ? TrainingWeighting.ComputeWeights(regionInputs, _trainingConfig.ConfirmedRegionMultiplier, _trainingConfig.MinRegionWeightFraction)
                    : TrainingWeighting.EqualWeights();
                _trainingBuffer = new TrainingLevelSessionBuffer(_conn, _patientId, "left", "laptop_display");
                _trainingStream = new Pcg32(seed, 5); // allow-literal: SPEC 19.2 training PRNG stream id (DECISIONS.md "training PRNG stream id"), never stream 1
                _stimuli = new List<TrialStimulus>(trialCount);
                _mainPhaseTrialCount = trialCount;
            }
            else
            {
                var orderStream = new Pcg32(seed, 1);
                var counts = RegionAllocator.AllocateCounts(trialCount, regions, orderStream);
                var ordered = RegionAllocator.BuildOrderedList(counts, regions, orderStream, maxConsecutive, maxReshuffleAttempts: 100); // allow-literal: retry-attempt cap, an engineering limit, not a SPEC-tunable value
                _stream1 = new Pcg32(seed, 1);
                _stimuli = StimulusSequenceGenerator.Generate(ordered, _stream1, eccentricityRange, sizeRange, brightnessRange, exposureRange, itiRange, angularJitter);
                _mainPhaseTrialCount = _stimuli.Count;
            }

            string configSnapshot = SessionConfigSnapshotBuilder.Build(
                configText, profileJson, "laptop_display_default", seed, eye: "left",
                catalogVersion: "1.0", assetLibraryVersion: "1.0", procgenAlgorithmVersion: "1.0",
                unityVersion: Application.unityVersion, appVersion: "0.1.0"); // allow-literal: fixed app version string, not a tunable value

            _sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(
                _conn, _sessionId, _patientId, _isTraining ? "training" : "assessment", "left", "laptop_display", true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), configSnapshot, "laptop_display_default",
                "live_test_clinician", _mainPhaseTrialCount);

            _clock = new RealtimeClock();
            _timeline = new SessionTimeline(_clock.MonotonicSeconds, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            BuildScene(profile, tokensJson);

            string responseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["response_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value
            _input = new KeyboardResponseInput(responseKeyBindingPath, DebugIsApplicationFocusedOverride);
            _input.ResponseReceived += OnResponseReceived;
            _keyFilter = new KeyEventFilter(debounceMs);
            _holdTracker = new HoldTracker(longHoldMs);

            _trialIndex = 0;
            StartTrial();
        }

        private void BuildScene(DisplayProfile profile, JsonValue tokensJson)
        {
            if (DebugEnvironmentOverride != null)
            {
                // Preview scene: the environment (camera, fixation, target) already exists
                // and is owned by whoever built it -- reuse its objects instead of building
                // a second, competing set, and never destroy them from this class.
                _camera = DebugEnvironmentOverride.MainCamera;
                _fixation = DebugEnvironmentOverride.Fixation;
                _targetPlaceholder = DebugEnvironmentOverride.Target;
                _targetPlaceholder.gameObject.SetActive(false);
                BuildResultsCanvas();
                return;
            }

            var cameraObject = new GameObject("LiveGameplayCamera");
            _camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<GameplayCameraSetup>().Apply(profile, DesignTokensLoader.LoadDeepSpaceBackgroundColor(tokensJson));

            var overlayObject = new GameObject("LiveFixationOverlayCamera");
            overlayObject.transform.SetParent(cameraObject.transform, worldPositionStays: false);
            overlayObject.AddComponent<Camera>();
            overlayObject.AddComponent<FixationOverlayCameraSetup>().Apply(_camera);

            var fixationObject = new GameObject("LiveFixation");
            fixationObject.transform.position = new Vector3(0, 0, (float)_renderDistanceM);
            _fixation = fixationObject.AddComponent<FixationTarget>();
            _fixation.Build(DesignTokensLoader.LoadFixationTokens(tokensJson), _renderDistanceM);

            var targetObject = new GameObject("LiveTarget");
            _targetPlaceholder = targetObject.AddComponent<TargetAsteroidPlaceholder>();
            targetObject.SetActive(false);

            BuildResultsCanvas();
        }

        private void BuildResultsCanvas()
        {
            _resultsCanvasObject = new GameObject("ResultsCanvas", typeof(RectTransform));
            var canvas = _resultsCanvasObject.AddComponent<Canvas>();
            // ScreenSpaceCamera (not Overlay): an overlay canvas draws straight to the
            // backbuffer outside any camera's Render() call, so a manual-render screenshot
            // (ScreenCapture.CaptureScreenshotAsTexture needs WaitForEndOfFrame, which does
            // not run in batchmode) would never see it. Rendering through the camera makes
            // it part of that camera's own output, capturable the same way as the gameplay
            // scene (see Step07/Step08 screenshot capture tests).
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _camera;
            canvas.planeDistance = 1f;

            var textObject = new GameObject("ResultsText", typeof(RectTransform));
            textObject.transform.SetParent(_resultsCanvasObject.transform, worldPositionStays: false);
            _resultsText = textObject.AddComponent<TextMeshProUGUI>();
            var rect = _resultsText.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            // SPEC 2.2 requires TextMeshPro. The user imported TMP Essential Resources in
            // the Editor (2026-11-26), so TextMeshProUGUI now renders correctly -- see
            // DECISIONS.md for the earlier legacy-Text workaround this replaces.
            _resultsText.alignment = TextAlignmentOptions.TopLeft;
            _resultsText.fontSize = 24; // allow-literal: Step 8 diagnostic display only, replaced by the real Results Dashboard (later step)
            _resultsText.color = Color.white;

            _resultsCanvasObject.SetActive(false);
        }

        private long NowMs() => _timeline.ToSessionMs(_clock.MonotonicSeconds);

        private void StartTrial()
        {
            if (_isTraining && _trialIndex >= _stimuli.Count)
            {
                // Drawn lazily, one trial at a time, right before it starts -- never
                // pre-generated for the whole session -- because each draw must see the
                // CURRENT per-region level, which only this trial's own prior outcomes can
                // have changed (SPEC 19.2: level changes apply "per region, per eye", trial
                // by trial, not frozen at session start).
                var drawn = TrainingTrialGenerator.Generate(
                    1, _trainingBuffer.CurrentLevel, _trainingWeights, _trainingConfig, _trainingStream,
                    _eccentricityRangeDeg, _angularJitterDeg, _interTrialIntervalMsRange, DrawTrainingAsteroidId)[0];
                _stimuli.Add(drawn.Stimulus);
            }

            var stim = _stimuli[_trialIndex];
            _onsetMs = NowMs();
            _firstEligiblePressMsThisTrial = null;
            int asteroidIndex = TargetAsteroidMeshLibrary.ParseIndexFromAsteroidId(stim.AsteroidId);
            _targetPlaceholder.Place(asteroidIndex, stim.AngleDeg, stim.EccentricityDeg, stim.SizeDeg, stim.Brightness, _renderDistanceM);
            _targetPlaceholder.gameObject.SetActive(true);
            _phase = Phase.Trial;
            _keyFilter.SetPhase();
        }

        private void Update()
        {
            if (_conn == null) return; // not yet initialized (Start() still running) or already torn down

            PollHoldKey();

            long now = NowMs();
            switch (_phase)
            {
                case Phase.Trial:
                    var stim = _stimuli[_trialIndex];
                    if (_targetPlaceholder.gameObject.activeSelf && now >= _onsetMs + stim.ExposureMs)
                    {
                        _targetPlaceholder.gameObject.SetActive(false); // stimulus offset
                    }
                    if (now >= _onsetMs + _timeoutMs)
                    {
                        CloseTrialAndAdvance(stim);
                    }
                    break;

                case Phase.InterTrial:
                    if (now >= _interTrialReadyAtMs)
                    {
                        AdvanceToNextTrialOrComplete();
                    }
                    break;

                case Phase.Paused:
                    break; // resumes from OnApplicationFocus(true); see ResumeAfterFocusRegained

                case Phase.Complete:
                    break;
            }
        }

        private void PollHoldKey()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            bool held = keyboard.spaceKey.isPressed;
            long now = NowMs();

            if (held && !_wasKeyHeldLastFrame) _holdTracker.KeyDown(now);
            else if (!held && _wasKeyHeldLastFrame) _holdTracker.KeyUp();
            else if (held && _holdTracker.CheckForLongHold(now))
            {
                _longHoldCount++;
                LogSessionEvent("key_held_long", PhaseString());
            }
            _wasKeyHeldLastFrame = held;
        }

        private string PhaseString()
        {
            switch (_phase)
            {
                case Phase.Trial: return "trial";
                case Phase.InterTrial: return "inter_trial";
                case Phase.Paused: return "paused";
                default: return "pre_first_trial";
            }
        }

        private void OnResponseReceived(double monotonicSeconds)
        {
            if (_conn == null) return;
            long tMs = _timeline.ToSessionMs(monotonicSeconds);
            bool eligible = _keyFilter.RegisterKeyDown(tMs);
            if (!eligible) return;

            if (_phase == Phase.Trial)
            {
                if (_firstEligiblePressMsThisTrial.HasValue) return; // first-response rule: later presses in this window are ignored, not stray
                _firstEligiblePressMsThisTrial = tMs;
                return;
            }

            // Any eligible press outside an active trial window is a stray press (section 8).
            LogStrayPress(tMs);
        }

        private void LogStrayPress(long tMs)
        {
            string phase = PhaseString();
            if (phase == "inter_trial" || phase == "pre_first_trial")
            {
                _strayPressCount++; // section 10: counted only in these two phases
            }
            LogSessionEvent("stray_press", phase, tMs);
        }

        private void LogSessionEvent(string eventType, string phase, long? atMs = null)
        {
            SessionEventRepository.InsertIdempotent(_conn, new SessionEventRecord
            {
                EventUuid = Guid.NewGuid().ToString(),
                SessionId = _sessionId,
                Timestamp = atMs ?? NowMs(),
                Phase = phase,
                EventType = eventType,
            });
        }

        private void CloseTrialAndAdvance(TrialStimulus stim)
        {
            long onset = _onsetMs;
            long offset = onset + stim.ExposureMs;
            long? press = _firstEligiblePressMsThisTrial;

            var responseValidity = TrialClassifier.Classify(_mode, onset, offset, _responseGraceMs, _timeoutMs, press);
            bool detected = TrialClassifier.IsDetected(TrialValidity.Valid, responseValidity);
            int? reactionTimeMs = detected ? (int?)(press.Value - onset) : null;

            WriteTrial(stim, onset, offset, "valid", null, responseValidity, detected, reactionTimeMs, press);

            _trialIndex++;
            _interTrialIntervalMsForClosedTrial = stim.InterTrialIntervalMs;
            _phase = Phase.InterTrial;
            _keyFilter.SetPhase();
            _interTrialReadyAtMs = NowMs() + _interTrialIntervalMsForClosedTrial;
        }

        /// <summary>SPEC 18.2: a trial's phase is "main" while _trialIndex is below the
        /// fixed main-phase count, and "confirmation"/"control" (per the region's role in
        /// the extra-trial plan) past that point.</summary>
        private string PhaseForCurrentTrial(string region)
        {
            if (_trialIndex < _mainPhaseTrialCount) return "main";
            return _extraPhaseByRegion != null && _extraPhaseByRegion.TryGetValue(region, out var p) ? p : "main";
        }

        private void WriteTrial(
            TrialStimulus stim, long onset, long offset, string trialValidity, string invalidReason,
            ResponseValidity responseValidity, bool detected, int? reactionTimeMs, long? responseTime)
        {
            double xPos = stim.EccentricityDeg * Math.Cos(stim.AngleDeg * CogniVision.Core.Constants.UnitConstants.DegToRad) / _eccentricityRangeMaxDeg;
            double yPos = stim.EccentricityDeg * Math.Sin(stim.AngleDeg * CogniVision.Core.Constants.UnitConstants.DegToRad) / _eccentricityRangeMaxDeg;

            string phase = PhaseForCurrentTrial(stim.Region);
            // SPEC 18.2 step 1 flagging reads main-phase valid trials only (missed + late,
            // same as section 9's not_detected(r)) -- invalid trials (e.g. focus_lost) are
            // excluded here exactly as section 9 excludes them from every statistic.
            if (phase == "main" && trialValidity == "valid" && !detected)
            {
                _mainPhaseNotDetectedByRegion[stim.Region] = _mainPhaseNotDetectedByRegion.TryGetValue(stim.Region, out var c) ? c + 1 : 1;
            }

            var record = new TrialRecord
            {
                SessionId = _sessionId,
                TrialId = _trialIndex + 1,
                AsteroidId = stim.AsteroidId,
                Region = stim.Region,
                AngleDeg = stim.AngleDeg,
                EccentricityDeg = stim.EccentricityDeg,
                XPos = xPos,
                YPos = yPos,
                SizeDeg = stim.SizeDeg,
                Brightness = stim.Brightness,
                ExposureMs = stim.ExposureMs,
                TimeoutMs = _timeoutMs,
                StimulusOnsetTimestamp = onset,
                StimulusOffsetTimestamp = offset,
                ResponseTime = responseTime,
                ReactionTimeMs = reactionTimeMs,
                TrialValidity = trialValidity,
                InvalidReason = invalidReason,
                ResponseValidity = ResponseValidityToString(responseValidity),
                Detected = detected,
                ResponseSource = "keyboard",
                Phase = phase,
            };
            TrialRepository.InsertIdempotent(_conn, record);
            if (trialValidity == "invalid") _invalidTrialCount++;

            if (_isTraining)
            {
                var outcome = trialValidity == "invalid" ? TrainingTrialOutcome.Invalid
                    : detected ? TrainingTrialOutcome.ValidDetected
                    : responseValidity == ResponseValidity.Late ? TrainingTrialOutcome.ValidLate
                    : TrainingTrialOutcome.ValidMissed;
                _trainingBuffer.RecordTrial(stim.Region, outcome);
            }
        }

        private static string ResponseValidityToString(ResponseValidity v)
        {
            switch (v)
            {
                case ResponseValidity.Valid: return "valid";
                case ResponseValidity.Late: return "late";
                default: return "none";
            }
        }

        /// <summary>Mirrors StimulusSequenceGenerator.Generate's own asteroid-id draw exactly
        /// (SPEC 19.1: "the same gameplay... the difference is entirely in which trial
        /// parameters are drawn and from which region" -- not in how the asteroid variant
        /// itself is chosen).</summary>
        private static string DrawTrainingAsteroidId(IRandom stream)
        {
            int asteroidIndex = stream.UniformInt(1, UnitConstants.TargetAsteroidVariantCount);
            return $"asteroid_{asteroidIndex:D2}"; // allow-literal: matches StimulusSequenceGenerator's own asteroid-id format exactly, not a tunable value
        }

        private void AdvanceToNextTrialOrComplete()
        {
            if (_isTraining)
            {
                // SPEC 19.3: training is excluded from confirmation calculation entirely --
                // never even checked, let alone scheduled. _mainPhaseTrialCount is this
                // session's fixed planned trial count (never extended, unlike assessment).
                if (_trialIndex >= _mainPhaseTrialCount) CompleteSession();
                else StartTrial();
                return;
            }

            if (_trialIndex >= _stimuli.Count && !_confirmationPhaseChecked)
            {
                _confirmationPhaseChecked = true;
                TryAddConfirmationPhase();
            }

            if (_trialIndex >= _stimuli.Count) CompleteSession();
            else StartTrial();
        }

        /// <summary>SPEC 18.2: after all main-phase trials are logged, check for flagged
        /// regions and (if any) append confirmation + control trials, continuing stream 1
        /// from exactly where main-phase generation left it. A no-op when no region was
        /// flagged -- the session then proceeds to Mission Complete exactly as before.</summary>
        private void TryAddConfirmationPhase()
        {
            var plan = ConfirmationScheduler.Plan(
                _mainPhaseNotDetectedByRegion, _canonicalRegions, _confirmationTriggerMinNotDetected,
                _confirmationTrialsPerRegion, _confirmationControlTrialsTotal, _confirmationMaxExtraTrials,
                _maxConsecutiveSameRegion, maxReshuffleAttempts: 100, _stream1); // allow-literal: retry-attempt cap, an engineering limit, not a SPEC-tunable value (same value as the main-phase call in Start())

            if (plan.OrderedRegions.Count == 0) return;

            var extraStimuli = StimulusSequenceGenerator.Generate(
                plan.OrderedRegions, _stream1, _eccentricityRangeDeg, _sizeRangeDeg, _brightnessRange,
                _exposureMsRange, _interTrialIntervalMsRange, _angularJitterDeg);

            _extraPhaseByRegion = plan.PhaseByRegion;
            _stimuli.AddRange(extraStimuli);
            DebugConfirmationPhaseAdded = true;

            // SPEC 18.2 step 6: planned_trial_count is finalized once, right after flagging
            // decides whether (and how many) extra trials were added.
            SessionRepository.FinalizePlannedTrialCount(_conn, _sessionId, _stimuli.Count);

            // SPEC 18.2 step 5: a short neutral transition message, shown only when at
            // least one extra trial was added. The real patient-facing screen and
            // string-table entry are a later step (galaxy art and patient-facing screens,
            // Steps 11-12). Not logged as a SessionEvent: event_type there is a fixed
            // schema CHECK-constraint enum (Step 6) that does not include a
            // confirmation-transition marker, and widening it is out of this step's scope.
            // DebugConfirmationPhaseAdded (above) is this step's own observability hook for
            // the PlayMode test that needs to know whether the transition happened.
        }

        /// <summary>SPEC 7.5: window focus lost pauses the session; an in-flight trial is
        /// invalidated (focus_lost); on regain, a resume_countdown_seconds wait then the
        /// next planned trial (not repeated).</summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (_conn == null) return;

            if (!hasFocus)
            {
                if (_phase == Phase.Trial)
                {
                    var stim = _stimuli[_trialIndex];
                    long onset = _onsetMs;
                    long offset = onset + stim.ExposureMs;
                    var observedValidity = _firstEligiblePressMsThisTrial.HasValue ? ResponseValidity.Valid : ResponseValidity.None;
                    WriteTrial(stim, onset, offset, "invalid", "focus_lost", observedValidity, false, null, _firstEligiblePressMsThisTrial);
                    _targetPlaceholder.gameObject.SetActive(false);
                    _trialIndex++;
                }

                _focusLossCount++;
                LogSessionEvent("focus_lost", PhaseString());
                _phase = Phase.Paused;
                _keyFilter.SetPhase();
                _pauseStartedMono = _clock.MonotonicSeconds;
            }
            else if (_pauseStartedMono.HasValue)
            {
                double pausedSeconds = _clock.MonotonicSeconds - _pauseStartedMono.Value;
                _holdTracker.AddPausedDuration((long)(pausedSeconds * UnitConstants.MillisecondsPerSecond));
                _pauseStartedMono = null;
                LogSessionEvent("focus_regained", "paused");
                _interTrialReadyAtMs = NowMs() + _resumeCountdownMs;
                _phase = Phase.InterTrial; // reuses the InterTrial wait-then-advance path
                _keyFilter.SetPhase();
            }
        }

        private void CompleteSession()
        {
            _phase = Phase.Complete;

            var qualityInputs = new QualityFlagCalculator.Inputs
            {
                TotalTrials = _stimuli.Count,
                InvalidTrials = _invalidTrialCount,
                EarlyExit = false,
                FocusLosses = _focusLossCount,
                StrayPresses = _strayPressCount,
                LongHolds = _longHoldCount,
            };
            string qualityFlag = QualityFlagCalculator.ComputeQualityFlag(qualityInputs, _maxInvalidRatio, _maxFocusLosses, _maxStrayPresses, _maxLongHolds);

            SessionRepository.Complete(_conn, _sessionId, NowMs(), qualityFlag, earlyExit: false);

            if (_isTraining)
            {
                // SPEC 19.3 / DECISIONS.md "training reports bypass analyze.py entirely":
                // Unity builds and stores this report itself, never shells out to Python.
                TrainingSessionReportService.BuildAndStore(
                    _conn, _sessionId, _patientId, "left", "laptop_display",
                    _trainingBuffer, qualityFlag, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                ShowTrainingResults();
                return;
            }

            // Deliberately NOT using the loaded config's analysis.python_path/script_path
            // here (Step 8 independent review, finding #2): those values ("python" on PATH,
            // a path relative to the shipped app) are meant for a deployed install and are
            // not reliable for an in-repo dev/Editor session -- this dev-only scene needs
            // the project's own analysis/.venv, with matplotlib etc. actually installed, to
            // work the same way on every developer's machine. SessionAnalysisService itself
            // takes these paths as plain parameters and is config-path-agnostic; any real
            // production caller (a later step) must pass the config values, not copy this.
            string repoRoot = RepoRoot;
            string pythonExe = Path.Combine(repoRoot, "analysis", ".venv", "Scripts", "python.exe");
            string analyzeScript = Path.Combine(repoRoot, "analysis", "analyze.py");

            var result = SessionAnalysisService.RunAndStore(
                _conn, pythonExe, analyzeScript, _sessionId, _dbPath, _testKeyHex.ToCharArray(),
                timeoutSeconds: _analysisTimeoutSeconds, nowUtcMs: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            ShowResults(result);
        }

        private void ShowResults(SessionAnalysisResult result)
        {
            _targetPlaceholder.gameObject.SetActive(false);
            _resultsCanvasObject.SetActive(true);

            // Step 8 diagnostic text only, not the real localized Results Dashboard (a
            // later step reads these strings from the string table per SPEC 0.3).
            if (result.Outcome != AnalysisOutcome.Success)
            {
                _resultsText.text = $"Report generation pending\n\n{result.ErrorMessage}"; // allow-literal: Step 8 diagnostic text only
                return;
            }

            string reportJson = SessionReportRepository.GetReportJson(_conn, _sessionId);
            var report = JsonValue.Parse(reportJson);
            var obj = report.AsObject();

            // allow-literal: Step 8 diagnostic text only, not the real localized Results
            // Dashboard (queued-fix 2/3, DECISIONS.md 2026-11-27: adds the stray-press count
            // and a per-direction breakdown, both read from the already-stored report rather
            // than recomputed here, so this debug screen can never disagree with analyze.py).
            var text = new System.Text.StringBuilder();
            text.Append("Session complete\n\n");
            text.Append($"Total trials: {(int)obj["total_trials"].AsNumber()}\n");
            text.Append($"Detected: {(int)obj["detected_trials"].AsNumber()}\n");
            text.Append($"Missed: {(int)obj["missed_trials"].AsNumber()}\n");
            text.Append($"Late: {(int)obj["late_trials"].AsNumber()}\n");
            text.Append($"Invalid: {(int)obj["invalid_trials"].AsNumber()}\n");
            text.Append($"Stray presses: {_strayPressCount}\n");
            text.Append($"Quality: {obj["quality_flag"].AsString()}\n");
            text.Append("Report: ok\n");

            text.Append("\nPer direction (shown / detected / missed / late):\n");
            foreach (var regionEntry in obj["regions"].AsArray())
            {
                var r = regionEntry.AsObject();
                text.Append($"{r["region"].AsString()}: {(int)r["trials"].AsNumber()} / {(int)r["detected"].AsNumber()} / {(int)r["missed"].AsNumber()} / {(int)r["late"].AsNumber()}\n");
            }

            var missedPattern = obj["missed_pattern"].AsObject();
            int totalNotDetected = (int)missedPattern["total_not_detected"].AsNumber();
            if (totalNotDetected > 0)
            {
                var topRegions = missedPattern["top_regions"].AsArray().Select(v => v.AsString()).ToList();
                text.Append($"\nMost not-detected targets were in {string.Join(", ", topRegions)} ({totalNotDetected} not detected overall)\n");
            }

            _resultsText.text = text.ToString(); // allow-literal: Step 8 diagnostic text only, built above from report fields, not a literal itself
        }

        /// <summary>SPEC 19.3: the training report's own shape -- no bands, no detection
        /// map, no screening card, never the assessment-shaped text ShowResults builds.
        /// Step 8/14 diagnostic text only, same as ShowResults -- the real Training Report
        /// screen (Step 13's TrainingReportController) is not wired to a live session yet
        /// (DECISIONS.md "production session hand-off still open").</summary>
        private void ShowTrainingResults()
        {
            _targetPlaceholder.gameObject.SetActive(false);
            _resultsCanvasObject.SetActive(true);

            string reportJson = SessionReportRepository.GetReportJson(_conn, _sessionId);
            var report = JsonValue.Parse(reportJson);
            var obj = report.AsObject();

            var text = new System.Text.StringBuilder();
            text.Append("Training session complete\n\n");
            text.Append($"Total trials: {(int)obj["total_trials"].AsNumber()}\n");
            text.Append($"Valid: {(int)obj["valid_trials"].AsNumber()}\n");
            text.Append($"Invalid: {(int)obj["invalid_trials"].AsNumber()}\n");
            text.Append("Report: ok\n");

            text.Append("\nPer direction (trials / detected / missed / late):\n");
            foreach (var regionEntry in obj["regions"].AsArray())
            {
                var r = regionEntry.AsObject();
                text.Append($"{r["region"].AsString()}: {(int)r["trials"].AsNumber()} / {(int)r["detected"].AsNumber()} / {(int)r["missed"].AsNumber()} / {(int)r["late"].AsNumber()}\n");
            }

            var levelChanges = obj["level_changes"].AsArray();
            text.Append(levelChanges.Count == 0 ? "\nNo region difficulty level changed in this session.\n" : "\nLevel changes:\n");
            foreach (var changeEntry in levelChanges)
            {
                var c = changeEntry.AsObject();
                text.Append($"{c["region"].AsString()}: level {(int)c["old_level"].AsNumber()} to {(int)c["new_level"].AsNumber()} ({c["reason"].AsString()})\n");
            }

            _resultsText.text = text.ToString(); // allow-literal: Step 8/14 diagnostic text only, built above from report fields, not a literal itself
        }

        private void OnDestroy()
        {
            _input?.Dispose();
            _conn?.Dispose();
            if (_dbPath != null && File.Exists(_dbPath))
            {
                try { File.Delete(_dbPath); } catch { /* best effort cleanup for the live test scene */ }
            }

            // BuildScene() creates these as separate top-level GameObjects (not children of
            // this one), so destroying this GameObject alone would leave them running
            // forever -- a real leak that silently contaminated later PlayMode tests'
            // RenderTexture captures (stray camera + target still rendering). Must destroy
            // them explicitly here -- UNLESS they belong to an externally-built environment
            // (DebugEnvironmentOverride), which this controller never owns and must leave
            // running for whoever built it.
            if (DebugEnvironmentOverride == null)
            {
                if (_camera != null) UnityEngine.Object.DestroyImmediate(_camera.gameObject);
                if (_fixation != null) UnityEngine.Object.DestroyImmediate(_fixation.gameObject);
                if (_targetPlaceholder != null) UnityEngine.Object.DestroyImmediate(_targetPlaceholder.gameObject);
            }
            if (_resultsCanvasObject != null) UnityEngine.Object.DestroyImmediate(_resultsCanvasObject);
        }

        // ---- Test/diagnostic observability only (Step 8 dev scene, not shipped UI) ----
        public bool IsSessionComplete => _phase == Phase.Complete;
        public string DebugResultsText => _resultsText != null ? _resultsText.text : null;
        public Camera DebugCamera => _camera;

        public int DebugCountSessionEvents(string eventType)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM SessionEvent WHERE session_id = $session_id AND event_type = $event_type;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$event_type", eventType);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public int DebugCountTrialsWithValidity(string trialValidity)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id AND trial_validity = $trial_validity;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$trial_validity", trialValidity);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public int DebugCountDetectedTrials()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id AND detected = 1;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        /// <summary>SPEC 18.2 PlayMode exit criterion: proves a flagged region actually
        /// gets confirmation trials in a live session.</summary>
        public int DebugCountTrialsWithPhase(string phase)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id AND phase = $phase;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$phase", phase);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        /// <summary>SPEC 19 PlayMode exit criterion: proves a real live training session's
        /// per-region level is actually persisted (read back from TrainingRegionLevelRepository,
        /// not the in-memory buffer), not just computed.</summary>
        public int DebugTrainingRegionLevel(string region) =>
            TrainingRegionLevelRepository.GetLevel(_conn, _patientId, "left", "laptop_display", region).Level;

        public string DebugSessionMode()
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT mode FROM Session WHERE session_id = $session_id;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            return (string)cmd.ExecuteScalar();
        }

        public string DebugReportJson() => SessionReportRepository.GetReportJson(_conn, _sessionId);
    }
#endif
}
