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
using CogniVision.Data.ConfigIntegrity;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using CogniVision.Scene.Galaxy;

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
    /// and the real Lunar Frontier environment instead of a plain camera.</summary>
    public sealed class ProductionSessionController : MonoBehaviour
    {
        private SessionEngine _engine;
        private LunarFrontierEnvironmentBuilder _environment;

        public event Action<SessionEngine.Outcome> Completed;

        public void Build(
            SqliteConnection connection, string dataDir, string streamingAssetsDir,
            string patientId, string eye, string mode, string actorUsername,
            byte[] mk, string dbPath)
        {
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
            SessionRepository.Create(
                connection, sessionId, patientId, mode, eye, "laptop_display", true,
                nowUtcMs, configSnapshot, "laptop_display_default", actorUsername, mainPhaseTrialCount);

            var environmentObject = new GameObject("ProductionEnvironment");
            environmentObject.transform.SetParent(transform, false);
            _environment = environmentObject.AddComponent<LunarFrontierEnvironmentBuilder>();
            _environment.Build(config, profileJson, tokensJson, catalog.Galaxies[0]);
            _environment.Target.gameObject.SetActive(false);

            string responseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["response_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value
            string clinicianPauseKeyBindingPath = "<Keyboard>/" + config.AsObject()["input"].AsObject()["clinician_pause_key"].AsString().ToLowerInvariant(); // allow-literal: Input System binding path syntax, not a tunable value

            string pythonExe = config.AsObject()["analysis"].AsObject()["python_path"].AsString();
            string analyzeScript = config.AsObject()["analysis"].AsObject()["script_path"].AsString();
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
                IsApplicationFocusedOverride = null, // production: always the real Application.isFocused
            };

            _engine = new SessionEngine(engineConfig);
            _engine.Completed += outcome => Completed?.Invoke(outcome);
        }

        private void Update() => _engine?.Tick();

        private void OnApplicationFocus(bool hasFocus) => _engine?.HandleApplicationFocus(hasFocus);

        public void ResumeAfterClinicianAuthenticated() => _engine?.ResumeAfterClinicianAuthenticated();
        public void Abort() => _engine?.Abort();

        private void OnDestroy()
        {
            _engine?.Dispose();
            if (_environment != null) Destroy(_environment.gameObject);
        }
    }
}
