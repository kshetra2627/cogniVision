using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Microsoft.Data.Sqlite;
using CogniVision.Assessment;
using CogniVision.Analysis;
using CogniVision.Core.Config;
using CogniVision.Core.Constants;
using CogniVision.Core.Json;
using CogniVision.Core.Random;
using CogniVision.Core.Scheduling;
using CogniVision.Core.Strings;
using CogniVision.Data.ConfigIntegrity;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using CogniVision.Scene.Galaxy;
using CogniVision.Session.UI;

namespace CogniVision.Session
{
    /// <summary>SPEC.md Step 13b: the real, shipped session driver -- NOT gated behind
    /// `#if UNITY_INCLUDE_TESTS` (a dedicated test, ReleaseBuildCleanlinessTests, proves a
    /// release build contains no test-gated code, no test DB key and no _fast.json config).
    /// Shares every trial-by-trial mechanic with the test-only `LiveSessionController`
    /// through the same `SessionEngine` -- this class supplies only what genuinely differs
    /// for a real session: the already-logged-in clinician's real unwrapped master key, the
    /// real `&lt;data_dir&gt;` database and writer queue, the approved config with its
    /// integrity check (`ProtectedConfigLoader`), an already-selected real patient/eye/mode,
    /// and the real Lunar Frontier environment instead of a plain camera.
    ///
    /// Owns the full SPEC §13.1 patient-facing flow (`PatientFlowController`: Welcome ->
    /// Galaxy Selection -> Mission Briefing -> [Instructions] -> Calibration -> Countdown),
    /// not just the trial engine -- `Build()` constructs the environment and the patient
    /// flow immediately but defers constructing `SessionEngine` (whose constructor starts
    /// trial 1 right away) until the flow's own `GameplayShouldStart` fires at the end of
    /// Countdown. Found missing entirely during Step 13b's own review: the first version of
    /// this class skipped straight to trials the instant the clinician clicked through
    /// System Check, with no patient-facing screen at all (DECISIONS.md, same date).</summary>
    public sealed class ProductionSessionController : MonoBehaviour
    {
        private const long PostSessionPatientScreenDwellMs = 4000; // allow-literal: PROVISIONAL dwell so the patient actually sees Mission Complete/Ended Early before the clinician view takes over; SPEC does not specify this transition's timing, see DECISIONS.md

        private SessionEngine _engine;
        private LunarFrontierEnvironmentBuilder _environment;
        private PatientFlowController _patientFlow;
        private SessionEngine.Config _pendingEngineConfig;
        private long _pendingReturnAtMs = -1;
        private SessionEngine.Outcome _pendingOutcome;
        private bool _pendingIsAbort;
        private SqliteConnection _connection;
        private string _sessionId;

        /// <summary>Test setup only, same null-safety pattern as every other Debug*Override
        /// in this codebase: production never sets this, so it is always the real
        /// RealWindowModeController for an actual user. A test substitutes a fake to verify
        /// SetFullScreen()/SetWindowed() are called at the right moments without depending on
        /// this test process's own real OS window state.</summary>
        public IWindowModeController WindowMode = new RealWindowModeController();

        /// <summary>Test setup only, same null-safety pattern as every other Debug*Override
        /// in this codebase: production never sets this, so PatientFlowController's own
        /// response-key listener always uses the real Application.isFocused. Found missing
        /// entirely while building a real end-to-end PlayMode test for the patient flow
        /// (HUMAN_CHECKS 2026-12-20): without this, Build() below handed
        /// PatientFlowController a null override, so its KeyboardResponseInput fell back to
        /// the real Application.isFocused -- always false in a batch-mode test run -- and
        /// silently dropped every simulated key press, with no error.</summary>
        [NonSerialized] public System.Func<bool> DebugIsApplicationFocusedOverride;

        public event Action<SessionEngine.Outcome> Completed;
        public event Action Aborted;
        public event Action ClinicianPauseRequested;

        /// <summary>Forwards PatientFlowController's own event of the same name -- see its
        /// doc comment. The real moment the caller should mark has_seen_tutorial, instead of
        /// doing so unconditionally the instant Build() returns.</summary>
        public event Action InstructionsCompleted;

        /// <summary>The eye/mode this session actually started with -- lets a test confirm
        /// the real clinician-chosen selection reached here, without needing a second
        /// database connection (SQLCipher key handling makes a same-process second
        /// connection to a live writer's file needlessly fragile for a test to open just to
        /// read back what this object already knows).</summary>
        public string Eye { get; private set; }
        public string Mode { get; private set; }

        private static long NowUtcMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public void Build(
            SqliteConnection connection, string dataDir, string streamingAssetsDir,
            string patientId, string eye, string mode, string actorUsername,
            byte[] mk, string dbPath, StringTable strings, bool hasSeenTutorial)
        {
            Eye = eye;
            Mode = mode;
            long nowUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // SPEC 17.8: read only from <data_dir>/..., never StreamingAssets after setup;
            // every protected file is copied+approved on first use and integrity-checked on
            // every later one (ProtectedConfigLoader -- throws ConfigIntegrityException if a
            // protected file changed without being re-approved).
            string configFileName = "assessment_laptop.json"; // allow-literal: SPEC 3.1 fixed laptop config file name, not a tunable value
            var config = ProtectedConfigLoader.LoadOrInitialize(connection, dataDir, streamingAssetsDir, Path.Combine("config", configFileName), actorUsername, nowUtcMs);
            var profileJson = ProtectedConfigLoader.LoadOrInitialize(connection, dataDir, streamingAssetsDir, Path.Combine("profiles", "laptop_display_default.json"), actorUsername, nowUtcMs);
            var tokensJson = ProtectedConfigLoader.LoadOrInitialize(connection, dataDir, streamingAssetsDir, Path.Combine("config", "design_tokens.json"), actorUsername, nowUtcMs);
            var catalogJson = ProtectedConfigLoader.LoadOrInitialize(connection, dataDir, streamingAssetsDir, Path.Combine("config", "galaxy_catalog.json"), actorUsername, nowUtcMs);
            string configText = File.ReadAllText(Path.Combine(dataDir, "config", configFileName));

            var profile = DisplayProfile.FromJson(profileJson);
            var catalog = GalaxyCatalog.FromJson(catalogJson);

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

            var confirmationConfigValue = config.AsObject()["confirmation"];
            var confirmationConfig = confirmationConfigValue.AsObject();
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

            bool isTraining = mode == "training";

            System.Collections.Generic.List<TrialStimulus> initialStimuli;
            int mainPhaseTrialCount;
            IRandom stream1 = null;
            TrainingConfig trainingConfig = null;
            System.Collections.Generic.Dictionary<string, double> trainingWeights = null;
            TrainingLevelSessionBuffer trainingBuffer = null;
            IRandom trainingStream = null;

            if (isTraining)
            {
                var regionInputs = TrainingWeightingSource.FindRegionInputs(connection, patientId, eye, "laptop_display");
                trainingConfig = TrainingConfig.FromRootOrDefault(config);
                trainingWeights = regionInputs.Count > 0
                    ? TrainingWeighting.ComputeWeights(regionInputs, trainingConfig.ConfirmedRegionMultiplier, trainingConfig.MinRegionWeightFraction)
                    : TrainingWeighting.EqualWeights();
                trainingBuffer = new TrainingLevelSessionBuffer(connection, patientId, eye, "laptop_display");
                trainingStream = new Pcg32(seed, 5); // allow-literal: SPEC 19.2 training PRNG stream id, never stream 1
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
                configText, profileJson, "laptop_display_default", seed, eye,
                catalogVersion: catalog.CatalogVersion, assetLibraryVersion: "1.0", procgenAlgorithmVersion: "1.0",
                unityVersion: Application.unityVersion, appVersion: Application.version);

            string sessionId = Guid.NewGuid().ToString();
            _connection = connection;
            _sessionId = sessionId;
            SessionRepository.Create(
                connection, sessionId, patientId, mode, eye, "laptop_display", true,
                nowUtcMs, configSnapshot, "laptop_display_default", actorUsername, mainPhaseTrialCount);

            var galaxy = catalog.Galaxies[0]; // allow-literal: only one galaxy exists (lunar_frontier), Step 18 scope to choose among several

            var environmentObject = new GameObject("ProductionEnvironment");
            environmentObject.transform.SetParent(transform, false);
            _environment = environmentObject.AddComponent<LunarFrontierEnvironmentBuilder>();
            _environment.Build(config, profileJson, tokensJson, galaxy);
            _environment.Target.gameObject.SetActive(false);
            // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): "the fixation circle overlaps
            // the text (past 67)" on Mission Complete. The environment's own Fixation
            // (built once here) was never hidden for any patient-menu screen -- SPEC 13.4's
            // own split is "Gameplay | ... central fixation always visible" vs. every patient
            // menu screen (Welcome through Mission Complete) being its own spatial-style UI
            // with no fixation crosshair. Calibration already shows its own separate
            // FixationTarget instance, so hiding this one there too is correct, not a
            // regression. Synced every frame in Update() below against PatientFlowController.
            // CurrentState, which (by construction) stays Countdown for the whole trial
            // sequence once the countdown screen hides itself and hands off to gameplay --
            // simpler and more robust than adding a new event for every entry/exit point.
            _environment.Fixation.gameObject.SetActive(false);

            var sceneryConfig = config.AsObject()["scene_limits"].AsObject()["scenery_asteroids"].AsObject();
            double[] sceneryScaleRange = sceneryConfig["size_scale_range"].AsArray().Select(v => v.AsNumber()).ToArray();

            string responseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["response_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value
            string clinicianPauseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["clinician_pause_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value

            // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): "every session says Report:
            // Failed in the built app." These config values are relative to Builds/Windows/
            // (docs/DEMO_GUIDE.md), but used to be passed straight through to Process.Start
            // with no WorkingDirectory set -- resolution silently depended on whatever
            // directory the Player process happened to have as its current directory,
            // never guaranteed to be the exe's own folder. Resolved from Application.dataPath
            // instead, which Unity always sets correctly regardless of how the Player was
            // launched. See AnalysisPathResolver's own doc comment.
            string pythonExe = CogniVision.Analysis.AnalysisPathResolver.ResolveAbsolutePath(Application.dataPath, config.AsObject()["analysis"].AsObject()["python_path"].AsString());
            string analyzeScript = CogniVision.Analysis.AnalysisPathResolver.ResolveAbsolutePath(Application.dataPath, config.AsObject()["analysis"].AsObject()["script_path"].AsString());
            string keyHex = BitConverter.ToString(mk).Replace("-", string.Empty).ToLowerInvariant(); // allow-literal: MK-to-hex conversion, SPEC 17.3 "the raw SQLCipher key", not a tunable value

            var engineConfig = new SessionEngine.Config
            {
                Connection = connection,
                SessionId = sessionId,
                PatientId = patientId,
                Eye = eye,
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
                RenderDistanceM = profile.RenderDistanceM,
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
                ConfirmationTransitionDisplayMs = confirmationConfigValue.TryGet("transition_display_ms", out var transitionDisplayValue)
                    ? (long)transitionDisplayValue.AsNumber() : 2500L, // allow-literal: PROVISIONAL default, see DECISIONS.md -- matches a config_snapshot predating this field
                TrainingConfig = trainingConfig,
                TrainingWeights = trainingWeights,
                TrainingBuffer = trainingBuffer,
                TrainingStream = trainingStream,
                PythonExe = pythonExe,
                AnalyzeScript = analyzeScript,
                AnalysisTimeoutSeconds = analysisTimeoutSeconds,
                DbPath = dbPath,
                KeyHexChars = keyHex.ToCharArray(),
                Camera = _environment.MainCamera,
                TargetPlaceholder = _environment.Target,
                ResponseKeyBindingPath = responseKeyBindingPath,
                ClinicianPauseKeyBindingPath = clinicianPauseKeyBindingPath,
                // HUMAN_CHECKS 2026-12-22: this used to be hardcoded null ("production:
                // always the real Application.isFocused"), which was true for production but
                // silently defeated DebugIsApplicationFocusedOverride for anything downstream
                // of SessionEngine -- a batch-mode PlayMode test has no real OS window focus,
                // so KeyboardResponseInput's own Application.isFocused gate (see its doc
                // comment) discarded every single simulated key press, even during the main
                // phase, with no error of any kind. DebugIsApplicationFocusedOverride already
                // existed and was already wired to PatientFlowController below (line ~298) --
                // this was simply never also passed to the session engine itself. Still null
                // in real production (the field is only ever set by a test).
                IsApplicationFocusedOverride = DebugIsApplicationFocusedOverride,
                GalaxyId = galaxy.Id,
                RandomSeed = seed,
                MissionId = galaxy.MissionId,
                RocketSkinId = "scout", // allow-literal: SPEC 5.4 exact default skin; no chooser UI exists yet (Step 16/17 scope)
                CatalogVersion = catalog.CatalogVersion,
                AssetLibraryVersion = catalog.AssetLibraryVersion,
                ProcgenAlgorithmVersion = catalog.ProcgenAlgorithmVersion,
                SceneryEnabled = sceneryConfig["enabled"].AsBool(),
                SceneryMaxConcurrent = (int)sceneryConfig["max_concurrent"].AsNumber(),
                SceneryMinGapBetweenMs = (long)sceneryConfig["min_gap_between_ms"].AsNumber(),
                SceneryPassDurationMs = (long)sceneryConfig["pass_duration_ms"].AsNumber(),
                SceneryClearBeforeOnsetMs = (long)sceneryConfig["clear_before_onset_ms"].AsNumber(),
                SceneryMinSizeScale = sceneryScaleRange[0],
                SceneryMaxSizeScale = sceneryScaleRange[1],
                SceneryMaxBrightness = sceneryConfig["max_brightness"].AsNumber(),
                SceneryCategories = galaxy.SceneryAsteroidCategories,
            };
            _pendingEngineConfig = engineConfig;

            var flowObject = new GameObject("PatientFlow");
            flowObject.transform.SetParent(transform, false);
            _patientFlow = flowObject.AddComponent<PatientFlowController>();
            _patientFlow.DebugIsApplicationFocusedOverride = DebugIsApplicationFocusedOverride; // must be set before Build(); see that field's own doc comment
            _patientFlow.Build(_environment.MainCamera, config, strings, tokensJson, catalog, hasSeenTutorial);
            _patientFlow.GameplayShouldStart += OnFirstGameplayShouldStart;
            _patientFlow.InstructionsCompleted += () => InstructionsCompleted?.Invoke();
            // See the doc comment where Fixation is first hidden, above -- kept in sync
            // with PatientFlowController's own state from here on, not by polling.
            _patientFlow.StateChanged += state => _environment.Fixation.gameObject.SetActive(state == PatientFlowController.State.Countdown);

            // The live session (user-reported fix, 2026-12-17): targets are placed by visual
            // angle across the whole screen, so the patient-facing flow -- from here, right
            // through to Completed/Aborted below -- must run full screen, not in whatever
            // small/resizable window the clinician shell was just using.
            WindowMode.SetFullScreen();
        }

        private void OnFirstGameplayShouldStart()
        {
            // PatientFlowController's own Countdown screen raises GameplayShouldStart every
            // time it finishes, including the post-clinician-pause resume countdown
            // (ResumeFromPaused() re-shows the same Countdown state) -- unsubscribe after
            // the first real start so a resume never reconstructs a second SessionEngine and
            // silently discards the session already in progress.
            _patientFlow.GameplayShouldStart -= OnFirstGameplayShouldStart;
            StartGameplay();
        }

        private void StartGameplay()
        {
            _engine = new SessionEngine(_pendingEngineConfig);
            _engine.Completed += OnEngineCompleted;
            _engine.ClinicianPauseRequested += () =>
            {
                _patientFlow.ShowPaused();
                ClinicianPauseRequested?.Invoke();
            };
            // HUMAN_CHECKS 2026-12-22: "every confirmation and control trial was missed"
            // after a normal main-phase detection rate. SPEC 18.2 step 5 requires a short
            // neutral message between the main phase and the confirmation phase, but nothing
            // ever called PatientFlowController's already-built ShowConfirmationPhaseStart()/
            // HideConfirmationPhaseStart() hooks -- confirmation/control trials started with
            // no warning at all, immediately after what looked like Mission Complete, the
            // likely real reason the patient stopped responding. Wiring these two events (new
            // on SessionEngine) is the fix; see SessionEngine.cs's own doc comments on them.
            _engine.ConfirmationPhaseStarting += _patientFlow.ShowConfirmationPhaseStart;
            // HideConfirmationPhaseStart() only hides the screen (it never goes through
            // ShowOnly, so it never re-fires StateChanged) -- the Fixation crosshair is
            // re-shown explicitly here, the same way it was hidden explicitly above, instead
            // of relying on a StateChanged(Countdown) that would not actually fire again.
            _engine.ConfirmationPhaseEnded += () =>
            {
                _patientFlow.HideConfirmationPhaseStart();
                _environment.Fixation.gameObject.SetActive(true);
            };
        }

        private void OnEngineCompleted(SessionEngine.Outcome outcome)
        {
            _pendingOutcome = outcome;
            // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): "the 0 never changes, and
            // Mission Complete says 'You flew past 0 asteroids' although targets appeared
            // and I responded" -- this used to pass a hardcoded 0 unconditionally. Scenery
            // Director (Step 11) has been writing a real GameplayEvent row
            // (event_type = "scenery_asteroid", outcome = "passed") for every completed
            // scenery pass since it was built; this was simply never read back. Mission
            // progression (Step 16) is still not built, so the two unlock names stay
            // honestly null rather than invented, same as before.
            int asteroidsFlownPast = CountCompletedSceneryPasses();
            _patientFlow.ShowMissionComplete(asteroidsFlownPast, newGalaxyUnlockedName: null, newShipUnlockedName: null);
            _pendingReturnAtMs = NowUtcMs() + PostSessionPatientScreenDwellMs;
        }

        private int CountCompletedSceneryPasses()
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM GameplayEvent WHERE session_id = $session_id AND event_type = $event_type;";
            cmd.Parameters.AddWithValue("$session_id", _sessionId);
            cmd.Parameters.AddWithValue("$event_type", "scenery_asteroid"); // allow-literal: SPEC schema_enums.json fixed value, matches SceneryDirector.CompletePass's own insert
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private void Update()
        {
            _engine?.Tick();
            if (_pendingReturnAtMs >= 0 && NowUtcMs() >= _pendingReturnAtMs)
            {
                _pendingReturnAtMs = -1;
                // Back to windowed right as control returns to the clinician shell, which
                // itself always runs windowed (WindowModeSetup.cs) -- the dwell above already
                // let the patient see Mission Complete/Ended Early full screen first.
                WindowMode.SetWindowed();
                if (_pendingIsAbort)
                {
                    _pendingIsAbort = false;
                    Aborted?.Invoke();
                }
                else
                {
                    Completed?.Invoke(_pendingOutcome);
                }
            }
        }

        private void OnApplicationFocus(bool hasFocus) => _engine?.HandleApplicationFocus(hasFocus);

        public void ResumeAfterClinicianAuthenticated()
        {
            _engine?.ResumeAfterClinicianAuthenticated();
            _patientFlow?.ResumeFromPaused();
        }

        public void Abort()
        {
            _engine?.Abort();
            _patientFlow?.ShowMissionEndedEarly();
            _pendingIsAbort = true;
            _pendingReturnAtMs = NowUtcMs() + PostSessionPatientScreenDwellMs;
        }

        private void OnDestroy()
        {
            _engine?.Dispose();
            if (_environment != null) Destroy(_environment.gameObject);
        }
    }
}
