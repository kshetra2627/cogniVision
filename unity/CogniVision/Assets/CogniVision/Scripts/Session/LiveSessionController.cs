using System;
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
using CogniVision.Data;
using CogniVision.Data.Migrations;
using CogniVision.Data.Repositories;
using CogniVision.Scene;

namespace CogniVision.Session
{
    /// <summary>SPEC.md Step 8 (section 22): the real, live end-to-end vertical slice --
    /// fixation target, one target at a time (section 5.1), real Space-bar input through
    /// KeyboardResponseInput with Input System event timestamps (section 7.1), real onset/
    /// offset frame timing (section 7.2-7.4), focus-loss pause (section 7.5), encrypted
    /// storage, a real `analyze.py` run, and a minimal results display. Countdown/
    /// Calibration screens and all galaxy art/cockpit content are deliberately out of scope
    /// here -- see DECISIONS.md -- this proves the trial engine, persistence and analysis
    /// pipeline live, with a plain background.
    ///
    /// The actual trial-by-trial mechanics (SessionEngine) are shared with
    /// `ProductionSessionController` (Step 13b, the real shipped session driver) -- this
    /// class only supplies what genuinely differs for a disposable dev/test run: a
    /// throwaway encrypted DB and patient, a plain or preview-scene camera, and a plain
    /// diagnostic results screen instead of the real Results Dashboard.
    ///
    /// The ENTIRE class is compiled only when the Unity Test Framework is present (Editor
    /// Play mode, and development players built with "Include Test Assemblies") -- never in
    /// a real release build. This is a disposable dev/debug scene controller, not production
    /// code, and it holds a fixed test key (see below) for its own throwaway per-run
    /// encrypted DB; gating the whole class, not just its debug accessors, is the fix for a
    /// Step 8 independent-review finding (docs/reviews/review_after_step_08.md #1): without
    /// this, the class and its embedded key literal would compile into any release build
    /// that happened to include this script or scene, even though neither is in
    /// EditorBuildSettings today. A dedicated test (Step 13b,
    /// ReleaseBuildCleanlinessTests.cs) proves a release build contains no test-gated code,
    /// no test DB key and no _fast.json config.</summary>
#if UNITY_INCLUDE_TESTS
    public sealed class LiveSessionController : MonoBehaviour
    {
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

        /// <summary>Test setup only, same null-safety pattern as DebugConfigFileNameOverride:
        /// the folder to read DebugConfigFileNameOverride from, instead of the real
        /// StreamingAssets/config folder. The fast-timing test configs live under
        /// Tests/PlayMode/TestData/config/ rather than StreamingAssets so they are never
        /// packaged into any Player build, release or otherwise (Step 13b,
        /// ReleaseBuildCleanlinessTests.cs enforces this). Null/empty means the real
        /// StreamingAssets/config folder.</summary>
        [System.NonSerialized] public string DebugConfigDirectoryOverride;

        /// <summary>Test setup only, same null-safety pattern as DebugConfigFileNameOverride
        /// above: null/empty means the real default ("assessment"). Set by a test to "training"
        /// to exercise SPEC.md section 19's rehabilitation-training mode through this same
        /// live controller.</summary>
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
        // keystore/login flow driving this scene, so a fixed key is used for this throwaway
        // DB only -- it is never used for, and never touches, a real patient database.
        [SerializeField] private string _testKeyHex = "2d8f4a6c1e3b5907af2c4e6b8d0f2a4c6e8b0d2f4a6c8e0b2d4f6a8c0e2b4d6f"; // allow-literal: disposable per-run throwaway DB key, never real patient data; this whole class is gated out of release builds (see class doc comment)

        private SqliteConnection _conn;
        private string _dbPath;
        private string _sessionId;
        private string _patientId;
        private SessionEngine _engine;
        private Camera _camera;
        private FixationTarget _fixation;
        private TargetAsteroidPlaceholder _targetPlaceholder;
        private TextMeshProUGUI _resultsText;
        private GameObject _resultsCanvasObject;
        private double _renderDistanceM;
        private int _strayPressCountAtCompletion; // snapshot for ShowResults' diagnostic text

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
            string configDir = string.IsNullOrEmpty(DebugConfigDirectoryOverride) ? Path.Combine(StreamingAssetsDir, "config") : DebugConfigDirectoryOverride;
            string configText = File.ReadAllText(Path.Combine(configDir, configFileName));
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

            var confirmationConfig = config.AsObject()["confirmation"].AsObject();
            long timeoutMs = (long)config.AsObject()["timeout_ms"].AsNumber();
            long responseGraceMs = (long)config.AsObject()["response_grace_ms"].AsNumber();
            long debounceMs = (long)config.AsObject()["debounce_ms"].AsNumber();
            var qualityConfig = config.AsObject()["quality"].AsObject();
            long longHoldMs = (long)qualityConfig["long_hold_ms"].AsNumber();
            decimal maxInvalidRatio = (decimal)qualityConfig["max_invalid_ratio"].AsNumber();
            int maxFocusLosses = (int)qualityConfig["max_focus_losses"].AsNumber();
            int maxStrayPresses = (int)qualityConfig["max_stray_presses"].AsNumber();
            int maxLongHolds = (int)qualityConfig["max_long_holds"].AsNumber();
            int analysisTimeoutSeconds = (int)config.AsObject()["analysis"].AsObject()["timeout_s"].AsNumber();
            long resumeCountdownMs = (long)config.AsObject()["failure_handling"].AsObject()["resume_countdown_seconds"].AsNumber() * UnitConstants.MillisecondsPerSecond;
            var responseWindowMode = config.AsObject()["response_window_mode"].AsString() == "full_timeout_window"
                ? ResponseWindowMode.FullTimeoutWindow : ResponseWindowMode.ExposureOnly;
            double eccentricityRangeMaxDeg = eccentricityRange[1];
            _renderDistanceM = profile.RenderDistanceM;

            var sceneryConfig = config.AsObject()["scene_limits"].AsObject()["scenery_asteroids"].AsObject();
            double[] sceneryScaleRange = sceneryConfig["size_scale_range"].AsArray().Select(v => v.AsNumber()).ToArray();

            bool isTraining = DebugModeOverride == "training";

            string dataDir = Path.Combine(Application.persistentDataPath, "data");
            Directory.CreateDirectory(dataDir);
            _dbPath = Path.Combine(dataDir, $"cognivision_live_{Guid.NewGuid():N}.db");
            _conn = EncryptedConnection.Open(_dbPath, _testKeyHex, isWriter: true);
            MigrationRunner.RunAll(_conn, AllMigrations.List);

            _patientId = PatientRepository.Create(_conn, "live_test_clinician", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            PatientRepository.RecordConsent(_conn, _patientId, "consent-2026-10", "live_test_clinician", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            System.Collections.Generic.List<TrialStimulus> initialStimuli;
            int mainPhaseTrialCount;
            IRandom stream1 = null;
            TrainingConfig trainingConfig = null;
            System.Collections.Generic.Dictionary<string, double> trainingWeights = null;
            TrainingLevelSessionBuffer trainingBuffer = null;
            IRandom trainingStream = null;

            if (isTraining)
            {
                var regionInputs = TrainingWeightingSource.FindRegionInputs(_conn, _patientId, "left", "laptop_display");
                trainingConfig = TrainingConfig.FromRootOrDefault(config);
                trainingWeights = regionInputs.Count > 0
                    ? TrainingWeighting.ComputeWeights(regionInputs, trainingConfig.ConfirmedRegionMultiplier, trainingConfig.MinRegionWeightFraction)
                    : TrainingWeighting.EqualWeights();
                trainingBuffer = new TrainingLevelSessionBuffer(_conn, _patientId, "left", "laptop_display");
                trainingStream = new Pcg32(seed, 5); // allow-literal: SPEC 19.2 training PRNG stream id (DECISIONS.md "training PRNG stream id"), never stream 1
                initialStimuli = new System.Collections.Generic.List<TrialStimulus>(trialCount);
                mainPhaseTrialCount = trialCount;
            }
            else
            {
                var orderStream = new Pcg32(seed, 1);
                var counts = RegionAllocator.AllocateCounts(trialCount, regions, orderStream);
                var ordered = RegionAllocator.BuildOrderedList(counts, regions, orderStream, maxConsecutive, maxReshuffleAttempts: 100); // allow-literal: retry-attempt cap, an engineering limit, not a SPEC-tunable value
                stream1 = new Pcg32(seed, 1);
                initialStimuli = StimulusSequenceGenerator.Generate(ordered, stream1, eccentricityRange, sizeRange, brightnessRange, exposureRange, itiRange, angularJitter);
                mainPhaseTrialCount = initialStimuli.Count;
            }

            string configSnapshot = SessionConfigSnapshotBuilder.Build(
                configText, profileJson, "laptop_display_default", seed, eye: "left",
                catalogVersion: "1.0", assetLibraryVersion: "1.0", procgenAlgorithmVersion: "1.0",
                unityVersion: Application.unityVersion, appVersion: "0.1.0"); // allow-literal: fixed app version string, not a tunable value

            _sessionId = Guid.NewGuid().ToString();
            SessionRepository.Create(
                _conn, _sessionId, _patientId, isTraining ? "training" : "assessment", "left", "laptop_display", true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), configSnapshot, "laptop_display_default",
                "live_test_clinician", mainPhaseTrialCount);

            BuildScene(profile, tokensJson);

            string responseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["response_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value
            string clinicianPauseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["clinician_pause_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value

            string repoRoot = RepoRoot;
            var engineConfig = new SessionEngine.Config
            {
                Connection = _conn,
                SessionId = _sessionId,
                PatientId = _patientId,
                Eye = "left",
                Platform = "laptop_display",
                IsTraining = isTraining,
                InitialStimuli = initialStimuli,
                MainPhaseTrialCount = mainPhaseTrialCount,
                CanonicalRegions = regions,
                ResponseWindowMode = responseWindowMode,
                ResponseGraceMs = responseGraceMs,
                TimeoutMs = timeoutMs,
                DebounceMs = debounceMs,
                LongHoldMs = longHoldMs,
                MaxInvalidRatio = maxInvalidRatio,
                MaxFocusLosses = maxFocusLosses,
                MaxStrayPresses = maxStrayPresses,
                MaxLongHolds = maxLongHolds,
                ResumeCountdownMs = resumeCountdownMs,
                EccentricityRangeMaxDeg = eccentricityRangeMaxDeg,
                RenderDistanceM = _renderDistanceM,
                Stream1 = stream1,
                EccentricityRangeDeg = eccentricityRange,
                SizeRangeDeg = sizeRange,
                BrightnessRange = brightnessRange,
                ExposureMsRange = exposureRange,
                InterTrialIntervalMsRange = itiRange,
                AngularJitterDeg = angularJitter,
                MaxConsecutiveSameRegion = maxConsecutive,
                ConfirmationTriggerMinNotDetected = (int)confirmationConfig["trigger_min_not_detected"].AsNumber(),
                ConfirmationTrialsPerRegion = (int)confirmationConfig["trials_per_region"].AsNumber(),
                ConfirmationControlTrialsTotal = (int)confirmationConfig["control_trials"].AsNumber(),
                ConfirmationMaxExtraTrials = (int)confirmationConfig["max_extra_trials"].AsNumber(),
                TrainingConfig = trainingConfig,
                TrainingWeights = trainingWeights,
                TrainingBuffer = trainingBuffer,
                TrainingStream = trainingStream,
                PythonExe = Path.Combine(repoRoot, "analysis", ".venv", "Scripts", "python.exe"),
                AnalyzeScript = Path.Combine(repoRoot, "analysis", "analyze.py"),
                AnalysisTimeoutSeconds = analysisTimeoutSeconds,
                DbPath = _dbPath,
                KeyHexChars = _testKeyHex.ToCharArray(),
                Camera = _camera,
                TargetPlaceholder = _targetPlaceholder,
                ResponseKeyBindingPath = responseKeyBindingPath,
                ClinicianPauseKeyBindingPath = clinicianPauseKeyBindingPath,
                IsApplicationFocusedOverride = DebugIsApplicationFocusedOverride,
                GalaxyId = "lunar_frontier", // allow-literal: test-only dev scene, the only galaxy that exists, matches galaxy_catalog.json
                RandomSeed = seed,
                MissionId = "mission_01", // allow-literal: test-only dev scene, matches galaxy_catalog.json's lunar_frontier mission
                RocketSkinId = "scout", // allow-literal: SPEC 5.4 exact default skin, test-only dev scene
                CatalogVersion = "1.0", // allow-literal: test-only dev scene, matches galaxy_catalog.json
                AssetLibraryVersion = "1.0", // allow-literal: test-only dev scene, matches galaxy_catalog.json
                ProcgenAlgorithmVersion = "1.0", // allow-literal: test-only dev scene, matches galaxy_catalog.json
                SceneryEnabled = sceneryConfig["enabled"].AsBool(),
                SceneryMaxConcurrent = (int)sceneryConfig["max_concurrent"].AsNumber(),
                SceneryMinGapBetweenMs = (long)sceneryConfig["min_gap_between_ms"].AsNumber(),
                SceneryPassDurationMs = (long)sceneryConfig["pass_duration_ms"].AsNumber(),
                SceneryClearBeforeOnsetMs = (long)sceneryConfig["clear_before_onset_ms"].AsNumber(),
                SceneryMinSizeScale = sceneryScaleRange[0],
                SceneryMaxSizeScale = sceneryScaleRange[1],
                SceneryMaxBrightness = sceneryConfig["max_brightness"].AsNumber(),
                SceneryCategories = new[] { "rocky", "cratered" }, // allow-literal: test-only dev scene, matches galaxy_catalog.json's lunar_frontier categories
            };

            _engine = new SessionEngine(engineConfig);
            _engine.Completed += OnEngineCompleted;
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
            _resultsText.alignment = TextAlignmentOptions.TopLeft;
            _resultsText.fontSize = 24; // allow-literal: Step 8 diagnostic display only, replaced by the real Results Dashboard (later step)
            _resultsText.color = Color.white;

            _resultsCanvasObject.SetActive(false);
        }

        private void Update()
        {
            _engine?.Tick();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _engine?.HandleApplicationFocus(hasFocus);
        }

        private void OnEngineCompleted(SessionEngine.Outcome outcome)
        {
            _strayPressCountAtCompletion = _engine.StrayPressCount;
            if (outcome.IsTraining) ShowTrainingResults();
            else ShowResults(outcome);
        }

        private void ShowResults(SessionEngine.Outcome outcome)
        {
            _targetPlaceholder.gameObject.SetActive(false);
            _resultsCanvasObject.SetActive(true);

            // Step 8 diagnostic text only, not the real localized Results Dashboard (a
            // later step reads these strings from the string table per SPEC 0.3).
            if (outcome.AssessmentOutcome != AnalysisOutcome.Success)
            {
                _resultsText.text = $"Report generation pending\n\n{outcome.ErrorMessage}"; // allow-literal: Step 8 diagnostic text only
                return;
            }

            string reportJson = SessionReportRepository.GetReportJson(_conn, _sessionId);
            var report = JsonValue.Parse(reportJson);
            var obj = report.AsObject();

            var text = new System.Text.StringBuilder();
            text.Append("Session complete\n\n");
            text.Append($"Total trials: {(int)obj["total_trials"].AsNumber()}\n");
            text.Append($"Detected: {(int)obj["detected_trials"].AsNumber()}\n");
            text.Append($"Missed: {(int)obj["missed_trials"].AsNumber()}\n");
            text.Append($"Late: {(int)obj["late_trials"].AsNumber()}\n");
            text.Append($"Invalid: {(int)obj["invalid_trials"].AsNumber()}\n");
            text.Append($"Stray presses: {_strayPressCountAtCompletion}\n");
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
        /// screen (Step 13's TrainingReportController) is not wired to a live session yet.</summary>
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
            _engine?.Dispose();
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

        // ---- Test/diagnostic observability only (dev scene, not shipped UI) ----
        public bool IsSessionComplete => _engine?.IsComplete ?? false;
        public bool DebugConfirmationPhaseAdded => _engine?.ConfirmationPhaseAdded ?? false;
        public string DebugResultsText => _resultsText != null ? _resultsText.text : null;
        public Camera DebugCamera => _camera;

        public bool DebugIsInActiveTrial => _engine?.IsInTrial ?? false;

        public int DebugCountGameplayEvents(string eventType)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM GameplayEvent WHERE session_id = $session_id AND event_type = $event_type;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$event_type", eventType);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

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

        public int DebugCountTrialsWithInvalidReason(string invalidReason)
        {
            using var cmd = _conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM Trial WHERE session_id = $session_id AND invalid_reason = $invalid_reason;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$invalid_reason", invalidReason);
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

        /// <summary>SPEC 7.5 Esc clinician-pause flow: a real test simulates the actual Esc
        /// key through the Input System (same as every other key test here), then calls
        /// this once it wants to simulate the clinician successfully re-entering their
        /// password -- there is no real password-overlay UI driving this in the test scene.</summary>
        public void DebugResumeAfterClinicianAuthenticated() => _engine?.ResumeAfterClinicianAuthenticated();
        public void DebugAbort() => _engine?.Abort();
    }
#endif
}
