using System;
using System.Collections.Generic;
using UnityEngine;
using CogniVision.Core.Geometry;
using CogniVision.Core.Random;
using CogniVision.Data.Repositories;
using CogniVision.Scene;
using Microsoft.Data.Sqlite;

namespace CogniVision.Session
{
    /// <summary>SPEC.md section 5.3, section 6.1 streams 2/3: procedural background scenery
    /// asteroids drifting past during inter-trial gaps only -- decoration, never a stimulus
    /// (section 5.3 rule 4: "visually distinct from targets"; never scored, never affects the
    /// stimulus sequence since it never reads stream 1). Owner calls
    /// `OnInterTrialStarted`/`Tick`/`OnTrialStarted`/`Dispose` from the same place
    /// `SessionEngine` already drives its own phase machine -- this class never drives
    /// Update() itself.</summary>
    public sealed class SceneryDirector : IDisposable
    {
        public sealed class Config
        {
            public bool Enabled;
            public int MaxConcurrent;
            public long MinGapBetweenMs;
            public long PassDurationMs;
            public long ClearBeforeOnsetMs;
            public double SizeScaleRangeMin;
            public double SizeScaleRangeMax;
            public IReadOnlyList<string> Categories; // this galaxy's GalaxyEntry.SceneryAsteroidCategories
            public double RenderDistanceM;
            public Transform Parent; // SPEC 5.2 convention: same camera-relative parent TargetAsteroidPlaceholder uses
            public double MaxBrightness; // scene_limits.scenery_asteroids.max_brightness (SPEC 5.3/11.8: "brightness after galaxy lighting must stay <= this")

            /// <summary>SPEC 11.8: "Assessment field = the annulus from central_exclusion_deg
            /// to eccentricity_range_deg[1] + size_range_deg[1]/2 around fixation." SPEC 2.3
            /// lists scenery asteroids among the content that is explicitly "outside the
            /// assessment field" -- so scenery must be placed at or beyond this edge, never
            /// inside it (never overlapping where a target could appear).</summary>
            public double AssessmentFieldOuterEdgeDeg;
        }

        private sealed class Pooled
        {
            public GameObject GameObject;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Material Material;
        }

        private sealed class ActivePass
        {
            public Pooled Slot;
            public long StartMs;
            public long EndMs;
            public string Category;
            public Vec3 StartPosition;
            public Vec3 EndPosition;
            public float RotationSpeedDegPerSec;
            public Vector3 RotationAxis;
        }

        private const int TargetRenderQueue = 3000; // allow-literal: Unity's built-in "Overlay" queue, matches TargetAsteroidPlaceholder's own convention, not a SPEC-tunable value
        private const double BaselineSizeDeg = 0.5; // allow-literal: scenery is decorative and never measured (SPEC 5.3); this is only a baseline for size_scale_range to scale, not a stimulus value

        private readonly Config _cfg;
        private readonly IRandom _timingStream; // stream 2
        private readonly IRandom _appearanceStream; // stream 3
        private readonly SqliteConnection _conn;
        private readonly string _sessionId;
        private readonly string _gameplaySessionId;

        private readonly Queue<Pooled> _pool = new Queue<Pooled>();
        private readonly List<ActivePass> _active = new List<ActivePass>();
        private long _lastPassStartMs = long.MinValue;

        /// <summary>Test-only observability (SPEC 11.8: scenery must stay outside the
        /// assessment field) -- the start/end eccentricity of whichever pass most recently
        /// started, so a test can confirm every draw across many passes stays >=
        /// AssessmentFieldOuterEdgeDeg.</summary>
        public double? DebugLastPassStartEccentricityDeg { get; private set; }
        public double? DebugLastPassEndEccentricityDeg { get; private set; }

        public SceneryDirector(Config cfg, IRandom timingStream, IRandom appearanceStream, SqliteConnection conn, string sessionId, string gameplaySessionId)
        {
            _cfg = cfg;
            _timingStream = timingStream;
            _appearanceStream = appearanceStream;
            _conn = conn;
            _sessionId = sessionId;
            _gameplaySessionId = gameplaySessionId;

            // SPEC 5.3 "Performance": object pooling for all scenery objects, pools fully
            // loaded before Countdown -- the constructor runs before the first trial starts
            // (SessionEngine builds this in its own constructor, same place it builds the
            // target placeholder), so no instantiate/destroy happens during an active trial.
            int poolSize = Math.Max(cfg.MaxConcurrent, 1) + 1;
            for (int i = 0; i < poolSize; i++)
            {
                _pool.Enqueue(BuildPooledObject());
            }
        }

        private Pooled BuildPooledObject()
        {
            var go = new GameObject("SceneryAsteroid");
            go.transform.SetParent(_cfg.Parent, worldPositionStays: false);
            go.layer = SceneLayers.FixationLayer; // same overlay-camera layer convention as TargetAsteroidPlaceholder/FixationTarget
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            var shader = Shader.Find("CogniVision/FixedUnlit");
            var material = new Material(shader) { renderQueue = TargetRenderQueue };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return new Pooled { GameObject = go, Filter = filter, Renderer = renderer, Material = material };
        }

        /// <summary>Called once, right as SessionEngine enters InterTrial (SPEC 5.3 rule 1:
        /// scenery may appear only during INTER_TRIAL_DELAY). `nextOnsetMs` is the already-
        /// known timestamp of the next trial's onset (SPEC 6.4: the whole stimulus sequence,
        /// including every ITI, is pre-generated at session start).</summary>
        public void OnInterTrialStarted(long nowMs, long nextOnsetMs) => TryStartPass(nowMs, nextOnsetMs);

        /// <summary>Called every frame while SessionEngine is in InterTrial. Advances any
        /// active pass and, once one finishes, may start another if there is still room in
        /// this inter-trial gap (SPEC 5.3 rule 3: min_gap_between_ms/max_concurrent).</summary>
        public void Tick(long nowMs, long nextOnsetMs)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var pass = _active[i];
                if (nowMs >= pass.EndMs)
                {
                    CompletePass(pass);
                    _active.RemoveAt(i);
                    continue;
                }
                AdvancePass(pass, nowMs);
            }
            TryStartPass(nowMs, nextOnsetMs);
        }

        /// <summary>SPEC 5.3 rule 1: scenery must never be visible during an active trial.
        /// Called defensively whenever SessionEngine starts a new trial -- by construction
        /// (TryStartPass's own "ends before next onset" check) no pass should still be active
        /// at this point, but this guarantees the invariant regardless.</summary>
        public void OnTrialStarted()
        {
            foreach (var pass in _active)
            {
                pass.Slot.GameObject.SetActive(false);
                _pool.Enqueue(pass.Slot);
                // Aborted mid-flight, never actually completed a full pass -- SPEC 5.3 rule 6
                // only requires logging a GameplayEvent for a *completed* pass ("passed"), so
                // this one is silently discarded, not logged.
            }
            _active.Clear();
        }

        private void TryStartPass(long nowMs, long nextOnsetMs)
        {
            if (!_cfg.Enabled || _cfg.Categories.Count == 0) return;
            if (_active.Count >= _cfg.MaxConcurrent) return;
            if (_lastPassStartMs != long.MinValue && nowMs - _lastPassStartMs < _cfg.MinGapBetweenMs) return;

            long endMs = nowMs + _cfg.PassDurationMs;
            if (endMs + _cfg.ClearBeforeOnsetMs > nextOnsetMs) return; // SPEC 5.3 rule 2: would not clear in time, skip
            if (_pool.Count == 0) return; // pool exhausted (should not happen at MaxConcurrent+1 sizing); skip rather than over-instantiate mid-session

            var slot = _pool.Dequeue();
            string category = _cfg.Categories[_timingStream.UniformInt(0, _cfg.Categories.Count - 1)];
            int modelIndex = _appearanceStream.UniformInt(0, SceneryAsteroidMeshLibrary.ModelsPerCategory - 1);
            double scaleFactor = _appearanceStream.UniformFloat((float)_cfg.SizeScaleRangeMin, (float)_cfg.SizeScaleRangeMax);

            double startAngle = _timingStream.UniformFloat(0f, 360f);
            double direction = _timingStream.UniformInt(0, 1) == 0 ? -1.0 : 1.0;
            double angularDistance = _timingStream.UniformFloat(30f, 120f); // allow-literal: decorative lateral-drift extent, not a SPEC value
            double endAngle = startAngle + direction * angularDistance;
            // SPEC 11.8/2.3: scenery is explicitly "outside the assessment field" content --
            // placed at or beyond the assessment field's own outer edge, never inside it.
            // The upper bound (a further 15% PROVISIONAL margin, see DECISIONS.md) keeps
            // scenery from drifting so far out it leaves the cockpit's visible clear window
            // entirely and is never actually seen.
            double eccentricityMax = _cfg.AssessmentFieldOuterEdgeDeg * 1.15; // allow-literal: PROVISIONAL far-periphery margin, see DECISIONS.md -- SPEC names no exact value
            double startEccentricity = _timingStream.UniformFloat((float)_cfg.AssessmentFieldOuterEdgeDeg, (float)eccentricityMax);
            double endEccentricity = _timingStream.UniformFloat((float)_cfg.AssessmentFieldOuterEdgeDeg, (float)eccentricityMax);

            var startPos = VisualAngle.TargetPosition(startEccentricity, startAngle, _cfg.RenderDistanceM);
            var endPos = VisualAngle.TargetPosition(endEccentricity, endAngle, _cfg.RenderDistanceM);
            double diameterM = VisualAngle.BoundingDiameterM(BaselineSizeDeg, _cfg.RenderDistanceM) * scaleFactor;

            DebugLastPassStartEccentricityDeg = startEccentricity;
            DebugLastPassEndEccentricityDeg = endEccentricity;

            slot.Filter.sharedMesh = SceneryAsteroidMeshLibrary.GetMesh(category, modelIndex);
            // SPEC 5.3/11.8: "Brightness after galaxy lighting must stay <= scenery_asteroids.
            // max_brightness" -- same uniform-color-multiplier convention TargetAsteroidPlaceholder
            // uses for its own brightness parameter (SPEC 5.2), applied here with the config's
            // fixed max rather than a per-trial value since scenery brightness is not a measured
            // stimulus parameter.
            slot.Material.SetColor("_Color", SceneryAsteroidMeshLibrary.GetCategoryColor(category) * (float)_cfg.MaxBrightness);
            slot.GameObject.transform.localPosition = new Vector3((float)startPos.X, (float)startPos.Y, (float)startPos.Z);
            slot.GameObject.transform.localScale = Vector3.one * (float)diameterM;
            slot.GameObject.SetActive(true);

            float rotationSpeed = _appearanceStream.UniformFloat(20f, 90f); // allow-literal: decorative tumble rate, not a SPEC value
            var rotationAxis = new Vector3(
                _appearanceStream.UniformFloat(-1f, 1f), _appearanceStream.UniformFloat(-1f, 1f), _appearanceStream.UniformFloat(-1f, 1f)
            ).normalized;

            _active.Add(new ActivePass
            {
                Slot = slot,
                StartMs = nowMs,
                EndMs = endMs,
                Category = category,
                StartPosition = startPos,
                EndPosition = endPos,
                RotationSpeedDegPerSec = rotationSpeed,
                RotationAxis = rotationAxis,
            });
            _lastPassStartMs = nowMs;
        }

        private void AdvancePass(ActivePass pass, long nowMs)
        {
            float t = (float)(nowMs - pass.StartMs) / Math.Max(1, pass.EndMs - pass.StartMs);
            double x = pass.StartPosition.X + (pass.EndPosition.X - pass.StartPosition.X) * t;
            double y = pass.StartPosition.Y + (pass.EndPosition.Y - pass.StartPosition.Y) * t;
            double z = pass.StartPosition.Z + (pass.EndPosition.Z - pass.StartPosition.Z) * t;
            pass.Slot.GameObject.transform.localPosition = new Vector3((float)x, (float)y, (float)z);
            pass.Slot.GameObject.transform.Rotate(pass.RotationAxis, pass.RotationSpeedDegPerSec * Time.deltaTime, Space.Self);
        }

        private void CompletePass(ActivePass pass)
        {
            pass.Slot.GameObject.SetActive(false);
            _pool.Enqueue(pass.Slot);

            // SPEC 5.3 rule 6: "Each completed pass writes one GameplayEvent (scenery_asteroid,
            // passed, with event_ref = category)."
            GameplayEventRepository.Insert(_conn, new GameplayEventRecord
            {
                GameplaySessionId = _gameplaySessionId,
                SessionId = _sessionId,
                EventType = "scenery_asteroid", // allow-literal: SPEC schema_enums.json fixed value
                EventRef = pass.Category,
                Direction = null,
                Outcome = "passed", // allow-literal: SPEC schema_enums.json fixed value
                Phase = "inter_trial", // allow-literal: SPEC schema_enums.json fixed value, scenery only ever runs in this phase
                EventTimestamp = pass.EndMs,
                PrecedingTrialId = null,
            });
        }

        public void Dispose()
        {
            OnTrialStarted(); // same "discard anything in flight" cleanup, reused rather than duplicated
            while (_pool.Count > 0)
            {
                var slot = _pool.Dequeue();
                UnityEngine.Object.DestroyImmediate(slot.GameObject);
            }
        }
    }
}
