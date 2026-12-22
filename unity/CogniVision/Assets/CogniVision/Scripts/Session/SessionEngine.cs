using System;
using System.Collections.Generic;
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
using CogniVision.Core.Timing;
using CogniVision.Data.Repositories;
using CogniVision.Input;
using CogniVision.Scene;

namespace CogniVision.Session
{
    /// <summary>SPEC.md Steps 4/7/8/10/14 and section 7.5: the real trial engine/session
    /// lifecycle, shared by `LiveSessionController` (test-only dev scene, `#if
    /// UNITY_INCLUDE_TESTS`) and `ProductionSessionController` (the real, shipped session
    /// driver). Not a MonoBehaviour -- its owner's own Update()/OnApplicationFocus()/OnDestroy()
    /// call `Tick()`/`HandleApplicationFocus()`/`Dispose()` -- so the exact same trial-by-
    /// trial mechanics (onset/offset timing, classification, confirmation-phase scheduling,
    /// training-mode generation, clinician pause, quality calculation, final report
    /// build-and-store) can never drift between the test-only path and the real one, per the
    /// user's explicit instruction: "share the session logic... do not copy and paste it."
    ///
    /// Deliberately NOT this class's job: loading config/approved-config, opening the
    /// database connection, choosing the patient/eye/mode, building the scene/environment, or
    /// deciding what UI to show when the session completes -- all genuinely differ between a
    /// disposable test DB/patient and a real logged-in clinician's real data, and stay in
    /// each caller. `Config` below is the one seam between them: every value this engine
    /// needs, already resolved by the caller.</summary>
    public sealed class SessionEngine : IDisposable
    {
        public enum Phase { Trial, InterTrial, Paused, Complete, ConfirmationTransition }

        public sealed class Config
        {
            public SqliteConnection Connection;
            public string SessionId;
            public string PatientId;
            public string Eye;
            public string Platform;
            public bool IsTraining;

            /// <summary>Assessment: the full pre-built main-phase stimulus list (region order
            /// already allocated/shuffled). Training: an empty list with capacity reserved --
            /// SessionEngine draws training trials lazily, one at a time (see StartTrial).</summary>
            public List<TrialStimulus> InitialStimuli;
            public int MainPhaseTrialCount;
            public List<string> CanonicalRegions;

            public ResponseWindowMode ResponseWindowMode;
            public long ResponseGraceMs;
            public long TimeoutMs;
            public long DebounceMs;
            public long LongHoldMs;
            public decimal MaxInvalidRatio;
            public int MaxFocusLosses;
            public int MaxStrayPresses;
            public int MaxLongHolds;
            public long ResumeCountdownMs;
            public double EccentricityRangeMaxDeg;
            public double RenderDistanceM;

            // Confirmation phase (assessment only, SPEC 18.2). _stream1 must be the SAME
            // IRandom instance the caller used to build InitialStimuli, never freshly seeded.
            public IRandom Stream1;
            public double[] EccentricityRangeDeg;
            public double[] SizeRangeDeg;
            public double[] BrightnessRange;
            public int[] ExposureMsRange;
            public int[] InterTrialIntervalMsRange;
            public double AngularJitterDeg;
            public int MaxConsecutiveSameRegion;
            public int ConfirmationTriggerMinNotDetected;
            public int ConfirmationTrialsPerRegion;
            public int ConfirmationControlTrialsTotal;
            public int ConfirmationMaxExtraTrials;
            public long ConfirmationTransitionDisplayMs;

            // Training (SPEC 19, training only)
            public TrainingConfig TrainingConfig;
            public Dictionary<string, double> TrainingWeights;
            public TrainingLevelSessionBuffer TrainingBuffer;
            public IRandom TrainingStream;

            // Final analysis/report (assessment uses analyze.py; training builds its own --
            // see CompleteSession)
            public string PythonExe;
            public string AnalyzeScript;
            public int AnalysisTimeoutSeconds;
            public string DbPath;
            public char[] KeyHexChars;

            public Camera Camera;
            public TargetAsteroidPlaceholder TargetPlaceholder;
            public string ResponseKeyBindingPath;
            public string ClinicianPauseKeyBindingPath;
            public Func<bool> IsApplicationFocusedOverride;

            // Scenery Director (SPEC 5.3, Step 11). GalaxyId/RandomSeed derive scene_seed
            // (SPEC 3.4); the rest come straight from scene_limits.scenery_asteroids and this
            // galaxy's own catalog entry. SceneryCategories empty (or SceneryEnabled false)
            // means no scenery runs at all -- never an error, just nothing decorative to show.
            public string GalaxyId;
            public uint RandomSeed;
            public string MissionId;
            public string RocketSkinId;
            public string CatalogVersion;
            public string AssetLibraryVersion;
            public string ProcgenAlgorithmVersion;
            public bool SceneryEnabled;
            public int SceneryMaxConcurrent;
            public long SceneryMinGapBetweenMs;
            public long SceneryPassDurationMs;
            public long SceneryClearBeforeOnsetMs;
            public double SceneryMinSizeScale;
            public double SceneryMaxSizeScale;
            public double SceneryMaxBrightness;
            public IReadOnlyList<string> SceneryCategories;
        }

        public sealed class Outcome
        {
            public bool IsTraining;
            public AnalysisOutcome AssessmentOutcome; // meaningful only when !IsTraining
            public string ErrorMessage;
            public string SessionId;
        }

        private readonly Config _cfg;
        private readonly IClock _clock;
        private readonly SessionTimeline _timeline;
        private readonly KeyboardResponseInput _input;
        private readonly KeyboardClinicianControls _clinicianControls;
        private readonly KeyEventFilter _keyFilter;
        private readonly HoldTracker _holdTracker;
        private readonly SceneryDirector _scenery;
        private readonly string _gameplaySessionId;

        private List<TrialStimulus> _stimuli;
        private Phase _phase;
        private int _trialIndex;
        private long _onsetMs;
        private long? _firstEligiblePressMsThisTrial;
        private long _interTrialReadyAtMs;
        private double? _pauseStartedMono;
        private bool _wasKeyHeldLastFrame;
        private bool _clinicianPauseAwaitingResume;

        private readonly Dictionary<string, int> _mainPhaseNotDetectedByRegion = new Dictionary<string, int>();
        private Dictionary<string, string> _extraPhaseByRegion;
        private bool _confirmationPhaseChecked;
        private long _confirmationTransitionReadyAtMs;

        private int _focusLossCount;
        private int _strayPressCount;
        private int _longHoldCount;
        private int _invalidTrialCount;

        public event Action<Outcome> Completed;

        /// <summary>SPEC 7.5: "Esc is allowed at any time... It opens the password overlay
        /// and pauses the session immediately." The owner shows the password overlay and
        /// calls ResumeAfterClinicianAuthenticated() or Abort() once the clinician enters
        /// the password -- this engine never checks a password itself (that is
        /// Authorization's job, already built, Step 5).</summary>
        public event Action ClinicianPauseRequested;

        /// <summary>SPEC 18.2 step 5 / SPEC 13.2 "Confirmation phase start": fired once,
        /// right after confirmation/control trials are actually added, before the first one
        /// starts -- the owner shows PatientFlowController.ShowConfirmationPhaseStart() here.
        /// HUMAN_CHECKS 2026-12-22: this screen (and HideConfirmationPhaseStart below) already
        /// existed on PatientFlowController but were never wired to anything, so the required
        /// transition message never appeared and confirmation/control trials started with no
        /// warning at all, immediately after what looked like the end of the session -- the
        /// likely real explanation for "every confirmation and control trial missed" despite a
        /// normal main-phase detection rate.</summary>
        public event Action ConfirmationPhaseStarting;

        /// <summary>Fired the moment the first confirmation trial actually starts (after the
        /// transition display dwell) -- the owner calls
        /// PatientFlowController.HideConfirmationPhaseStart() here, the same way Countdown
        /// hides itself when ordinary gameplay begins.</summary>
        public event Action ConfirmationPhaseEnded;

        public bool IsComplete => _phase == Phase.Complete;
        public bool IsPaused => _phase == Phase.Paused;
        public bool IsInTrial => _phase == Phase.Trial;
        public int FocusLossCount => _focusLossCount;
        public int StrayPressCount => _strayPressCount;
        public int LongHoldCount => _longHoldCount;
        public int InvalidTrialCount => _invalidTrialCount;
        public int TrialIndex => _trialIndex;
        public bool ConfirmationPhaseAdded { get; private set; }

        public SessionEngine(Config cfg)
        {
            _cfg = cfg;
            _stimuli = cfg.InitialStimuli;

            _clock = new RealtimeClock();
            _timeline = new SessionTimeline(_clock.MonotonicSeconds, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            _input = new KeyboardResponseInput(cfg.ResponseKeyBindingPath, cfg.IsApplicationFocusedOverride);
            _input.ResponseReceived += OnResponseReceived;
            _clinicianControls = new KeyboardClinicianControls(cfg.ClinicianPauseKeyBindingPath);
            _clinicianControls.PauseRequested += _ => OnClinicianPauseRequested();
            _keyFilter = new KeyEventFilter(cfg.DebounceMs);
            _holdTracker = new HoldTracker(cfg.LongHoldMs);

            // SPEC 3.4 scene_seed + Step 11 Scenery Director. One real GameplaySession row
            // per assessment session (see GameplaySessionRepository's own doc comment for why
            // this is scoped narrowly to what GameplayEvent's foreign key needs, not Step 16's
            // mission/unlock logic).
            long sceneSeed = SceneSeed.Derive(cfg.RandomSeed, cfg.GalaxyId);
            _gameplaySessionId = Guid.NewGuid().ToString();
            GameplaySessionRepository.Create(
                cfg.Connection, _gameplaySessionId, cfg.PatientId, cfg.SessionId, cfg.GalaxyId, cfg.MissionId,
                cfg.RocketSkinId, cfg.CatalogVersion, cfg.AssetLibraryVersion, cfg.ProcgenAlgorithmVersion,
                sceneSeed, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            var sceneryTimingStream = new Pcg32((ulong)sceneSeed, 2); // allow-literal: SPEC 6.1 fixed stream id, "Scenery timing & motion"
            var sceneryAppearanceStream = new Pcg32((ulong)sceneSeed, 3); // allow-literal: SPEC 6.1 fixed stream id, "Scenery appearance"
            _scenery = new SceneryDirector(new SceneryDirector.Config
            {
                Enabled = cfg.SceneryEnabled,
                MaxConcurrent = cfg.SceneryMaxConcurrent,
                MinGapBetweenMs = cfg.SceneryMinGapBetweenMs,
                PassDurationMs = cfg.SceneryPassDurationMs,
                ClearBeforeOnsetMs = cfg.SceneryClearBeforeOnsetMs,
                SizeScaleRangeMin = cfg.SceneryMinSizeScale,
                SizeScaleRangeMax = cfg.SceneryMaxSizeScale,
                Categories = cfg.SceneryCategories ?? Array.Empty<string>(),
                RenderDistanceM = cfg.RenderDistanceM,
                Parent = cfg.Camera.transform,
                MaxBrightness = cfg.SceneryMaxBrightness,
                AssessmentFieldOuterEdgeDeg = cfg.EccentricityRangeMaxDeg + cfg.SizeRangeDeg[1] / 2.0, // allow-literal: SPEC 11.8 exact formula "eccentricity_range_deg[1] + size_range_deg[1]/2"
            }, sceneryTimingStream, sceneryAppearanceStream, cfg.Connection, cfg.SessionId, _gameplaySessionId);

            _trialIndex = 0;
            StartTrial();
        }

        private long NowMs() => _timeline.ToSessionMs(_clock.MonotonicSeconds);

        private void StartTrial()
        {
            if (_cfg.IsTraining && _trialIndex >= _stimuli.Count)
            {
                // Drawn lazily, one trial at a time, right before it starts -- never
                // pre-generated for the whole session -- because each draw must see the
                // CURRENT per-region level, which only this trial's own prior outcomes can
                // have changed (SPEC 19.2: level changes apply "per region, per eye", trial
                // by trial, not frozen at session start).
                var drawn = TrainingTrialGenerator.Generate(
                    1, _cfg.TrainingBuffer.CurrentLevel, _cfg.TrainingWeights, _cfg.TrainingConfig, _cfg.TrainingStream,
                    _cfg.EccentricityRangeDeg, _cfg.AngularJitterDeg, _cfg.InterTrialIntervalMsRange, DrawTrainingAsteroidId)[0];
                _stimuli.Add(drawn.Stimulus);
            }

            _scenery.OnTrialStarted(); // SPEC 5.3 rule 1: scenery must never be visible once a trial starts

            var stim = _stimuli[_trialIndex];
            _onsetMs = NowMs();
            _firstEligiblePressMsThisTrial = null;
            int asteroidIndex = TargetAsteroidMeshLibrary.ParseIndexFromAsteroidId(stim.AsteroidId);
            _cfg.TargetPlaceholder.Place(asteroidIndex, stim.AngleDeg, stim.EccentricityDeg, stim.SizeDeg, stim.Brightness, _cfg.RenderDistanceM);
            _cfg.TargetPlaceholder.gameObject.SetActive(true);
            _phase = Phase.Trial;
            _keyFilter.SetPhase();
        }

        /// <summary>Call every frame from the owner's own Update().</summary>
        public void Tick()
        {
            PollHoldKey();

            long now = NowMs();
            switch (_phase)
            {
                case Phase.Trial:
                    var stim = _stimuli[_trialIndex];
                    if (_cfg.TargetPlaceholder.gameObject.activeSelf && now >= _onsetMs + stim.ExposureMs)
                    {
                        _cfg.TargetPlaceholder.gameObject.SetActive(false); // stimulus offset
                    }
                    if (now >= _onsetMs + _cfg.TimeoutMs)
                    {
                        CloseTrialAndAdvance(stim);
                    }
                    break;

                case Phase.InterTrial:
                    _scenery.Tick(now, _interTrialReadyAtMs);
                    if (now >= _interTrialReadyAtMs)
                    {
                        AdvanceToNextTrialOrComplete();
                    }
                    break;

                case Phase.Paused:
                    break; // resumes via HandleApplicationFocus(true) or ResumeAfterClinicianAuthenticated()

                case Phase.Complete:
                    break;

                case Phase.ConfirmationTransition:
                    if (now >= _confirmationTransitionReadyAtMs)
                    {
                        ConfirmationPhaseEnded?.Invoke();
                        StartTrial();
                    }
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
            if (phase == "inter_trial" || phase == "pre_first_trial" || phase == "paused")
            {
                _strayPressCount++; // section 10: counted in these phases; section 7.5: "Key-downs while paused are logged as stray_press"
            }
            LogSessionEvent("stray_press", phase, tMs);
        }

        private void LogSessionEvent(string eventType, string phase, long? atMs = null)
        {
            SessionEventRepository.InsertIdempotent(_cfg.Connection, new SessionEventRecord
            {
                EventUuid = Guid.NewGuid().ToString(),
                SessionId = _cfg.SessionId,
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

            var responseValidity = TrialClassifier.Classify(_cfg.ResponseWindowMode, onset, offset, _cfg.ResponseGraceMs, _cfg.TimeoutMs, press);
            bool detected = TrialClassifier.IsDetected(TrialValidity.Valid, responseValidity);
            int? reactionTimeMs = detected ? (int?)(press.Value - onset) : null;

            WriteTrial(stim, onset, offset, "valid", null, responseValidity, detected, reactionTimeMs, press);

            _trialIndex++;
            _phase = Phase.InterTrial;
            _keyFilter.SetPhase();
            _interTrialReadyAtMs = NowMs() + stim.InterTrialIntervalMs;
            _scenery.OnInterTrialStarted(NowMs(), _interTrialReadyAtMs); // SPEC 5.3 rule 1: only now may scenery appear
        }

        /// <summary>SPEC 18.2: a trial's phase is "main" while _trialIndex is below the
        /// fixed main-phase count, and "confirmation"/"control" (per the region's role in
        /// the extra-trial plan) past that point.</summary>
        private string PhaseForCurrentTrial(string region)
        {
            if (_trialIndex < _cfg.MainPhaseTrialCount) return "main";
            return _extraPhaseByRegion != null && _extraPhaseByRegion.TryGetValue(region, out var p) ? p : "main";
        }

        private void WriteTrial(
            TrialStimulus stim, long onset, long offset, string trialValidity, string invalidReason,
            ResponseValidity responseValidity, bool detected, int? reactionTimeMs, long? responseTime)
        {
            double xPos = stim.EccentricityDeg * Math.Cos(stim.AngleDeg * UnitConstants.DegToRad) / _cfg.EccentricityRangeMaxDeg;
            double yPos = stim.EccentricityDeg * Math.Sin(stim.AngleDeg * UnitConstants.DegToRad) / _cfg.EccentricityRangeMaxDeg;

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
                SessionId = _cfg.SessionId,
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
                TimeoutMs = _cfg.TimeoutMs,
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
            TrialRepository.InsertIdempotent(_cfg.Connection, record);
            if (trialValidity == "invalid") _invalidTrialCount++;

            if (_cfg.IsTraining)
            {
                var outcome = trialValidity == "invalid" ? TrainingTrialOutcome.Invalid
                    : detected ? TrainingTrialOutcome.ValidDetected
                    : responseValidity == ResponseValidity.Late ? TrainingTrialOutcome.ValidLate
                    : TrainingTrialOutcome.ValidMissed;
                _cfg.TrainingBuffer.RecordTrial(stim.Region, outcome);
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
            if (_cfg.IsTraining)
            {
                // SPEC 19.3: training is excluded from confirmation calculation entirely --
                // never even checked, let alone scheduled.
                if (_trialIndex >= _cfg.MainPhaseTrialCount) CompleteSession();
                else StartTrial();
                return;
            }

            if (_trialIndex >= _stimuli.Count && !_confirmationPhaseChecked)
            {
                _confirmationPhaseChecked = true;
                TryAddConfirmationPhase();
                if (ConfirmationPhaseAdded)
                {
                    // SPEC 18.2 step 5: show the transition message BEFORE the first
                    // confirmation/control trial starts, not concurrently with it -- the
                    // owner's ConfirmationPhaseStarting handler shows the screen; Tick()'s
                    // ConfirmationTransition case starts the actual trial once the dwell
                    // elapses, exactly as StartTrial() already does for every other trial.
                    _confirmationTransitionReadyAtMs = NowMs() + _cfg.ConfirmationTransitionDisplayMs;
                    _phase = Phase.ConfirmationTransition;
                    ConfirmationPhaseStarting?.Invoke();
                    return;
                }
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
                _mainPhaseNotDetectedByRegion, _cfg.CanonicalRegions, _cfg.ConfirmationTriggerMinNotDetected,
                _cfg.ConfirmationTrialsPerRegion, _cfg.ConfirmationControlTrialsTotal, _cfg.ConfirmationMaxExtraTrials,
                _cfg.MaxConsecutiveSameRegion, maxReshuffleAttempts: 100, _cfg.Stream1); // allow-literal: retry-attempt cap, an engineering limit, not a SPEC-tunable value

            if (plan.OrderedRegions.Count == 0) return;

            var extraStimuli = StimulusSequenceGenerator.Generate(
                plan.OrderedRegions, _cfg.Stream1, _cfg.EccentricityRangeDeg, _cfg.SizeRangeDeg, _cfg.BrightnessRange,
                _cfg.ExposureMsRange, _cfg.InterTrialIntervalMsRange, _cfg.AngularJitterDeg);

            _extraPhaseByRegion = plan.PhaseByRegion;
            _stimuli.AddRange(extraStimuli);
            ConfirmationPhaseAdded = true;

            // SPEC 18.2 step 6: planned_trial_count is finalized once, right after flagging
            // decides whether (and how many) extra trials were added.
            SessionRepository.FinalizePlannedTrialCount(_cfg.Connection, _cfg.SessionId, _stimuli.Count);
        }

        /// <summary>SPEC 7.5: window focus lost pauses the session; an in-flight trial is
        /// invalidated (focus_lost); on regain, a resume_countdown_seconds wait then the
        /// next planned trial (not repeated). Call from the owner's own
        /// OnApplicationFocus(bool).</summary>
        public void HandleApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                PauseTrialInProgress("focus_lost");
                _focusLossCount++;
                LogSessionEvent("focus_lost", PhaseString());
                _phase = Phase.Paused;
                _keyFilter.SetPhase();
                _pauseStartedMono = _clock.MonotonicSeconds;
            }
            else if (_pauseStartedMono.HasValue && !_clinicianPauseAwaitingResume)
            {
                ResumeFromPause("focus_regained"); // allow-literal: fixed schema_enums.json session_event_type value, not a tunable value
            }
        }

        /// <summary>SPEC 7.5: "Esc is allowed at any time during the patient flow. It opens
        /// the password overlay and pauses the session immediately." This engine pauses
        /// immediately; the owner is responsible for showing the password overlay (and must
        /// call ResumeAfterClinicianAuthenticated() or Abort() once the clinician responds --
        /// this class never checks a password itself).</summary>
        private void OnClinicianPauseRequested()
        {
            if (_phase == Phase.Complete || _clinicianPauseAwaitingResume) return;

            PauseTrialInProgress("clinician_pause");
            _clinicianPauseAwaitingResume = true;
            LogSessionEvent("clinician_pause", PhaseString()); // logged against the phase the pause interrupted, same convention as focus_lost
            _phase = Phase.Paused;
            _keyFilter.SetPhase();
            _pauseStartedMono = _clock.MonotonicSeconds;
            ClinicianPauseRequested?.Invoke();
        }

        /// <summary>Called by the owner once the clinician has re-entered their password
        /// (SPEC 13.1/17.5). No-op if no clinician pause is pending.</summary>
        public void ResumeAfterClinicianAuthenticated()
        {
            if (!_clinicianPauseAwaitingResume) return;
            _clinicianPauseAwaitingResume = false;
            ResumeFromPause("resume"); // allow-literal: fixed schema_enums.json session_event_type value, not a tunable value
        }

        /// <summary>SPEC 13.1/17.5: Abort, after clinician-password re-entry, ends the
        /// session early (early_exit = 1, SPEC 2.5 rule 4: "incomplete", unlocks nothing).</summary>
        public void Abort()
        {
            _clinicianPauseAwaitingResume = false;
            _phase = Phase.Complete;
            SessionRepository.Complete(_cfg.Connection, _cfg.SessionId, NowMs(), qualityFlag: null, earlyExit: true);
            GameplaySessionRepository.Complete(_cfg.Connection, _gameplaySessionId, NowMs(), earlyExit: true);
        }

        private void PauseTrialInProgress(string invalidReason)
        {
            if (_phase != Phase.Trial) return; // SPEC 7.5 "Pause outside a trial: no trial is affected."
            var stim = _stimuli[_trialIndex];
            long onset = _onsetMs;
            long offset = onset + stim.ExposureMs;
            var observedValidity = _firstEligiblePressMsThisTrial.HasValue ? ResponseValidity.Valid : ResponseValidity.None;
            WriteTrial(stim, onset, offset, "invalid", invalidReason, observedValidity, false, null, _firstEligiblePressMsThisTrial);
            _cfg.TargetPlaceholder.gameObject.SetActive(false);
            _trialIndex++;
        }

        private void ResumeFromPause(string resumeEventType)
        {
            double pausedSeconds = _clock.MonotonicSeconds - _pauseStartedMono.Value;
            _holdTracker.AddPausedDuration((long)(pausedSeconds * UnitConstants.MillisecondsPerSecond));
            _pauseStartedMono = null;
            LogSessionEvent(resumeEventType, "paused");
            _interTrialReadyAtMs = NowMs() + _cfg.ResumeCountdownMs;
            _phase = Phase.InterTrial; // reuses the InterTrial wait-then-advance path
            _keyFilter.SetPhase();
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
            string qualityFlag = QualityFlagCalculator.ComputeQualityFlag(qualityInputs, _cfg.MaxInvalidRatio, _cfg.MaxFocusLosses, _cfg.MaxStrayPresses, _cfg.MaxLongHolds);

            SessionRepository.Complete(_cfg.Connection, _cfg.SessionId, NowMs(), qualityFlag, earlyExit: false);
            GameplaySessionRepository.Complete(_cfg.Connection, _gameplaySessionId, NowMs(), earlyExit: false);

            if (_cfg.IsTraining)
            {
                // SPEC 19.3 / DECISIONS.md "training reports bypass analyze.py entirely":
                // Unity builds and stores this report itself, never shells out to Python.
                TrainingSessionReportService.BuildAndStore(
                    _cfg.Connection, _cfg.SessionId, _cfg.PatientId, _cfg.Eye, _cfg.Platform,
                    _cfg.TrainingBuffer, qualityFlag, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                Completed?.Invoke(new Outcome { IsTraining = true, SessionId = _cfg.SessionId });
                return;
            }

            var result = SessionAnalysisService.RunAndStore(
                _cfg.Connection, _cfg.PythonExe, _cfg.AnalyzeScript, _cfg.SessionId, _cfg.DbPath, _cfg.KeyHexChars,
                timeoutSeconds: _cfg.AnalysisTimeoutSeconds, nowUtcMs: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            Completed?.Invoke(new Outcome { IsTraining = false, AssessmentOutcome = result.Outcome, ErrorMessage = result.ErrorMessage, SessionId = _cfg.SessionId });
        }

        public void Dispose()
        {
            _input?.Dispose();
            _clinicianControls?.Dispose();
            _scenery?.Dispose();
        }
    }
}
