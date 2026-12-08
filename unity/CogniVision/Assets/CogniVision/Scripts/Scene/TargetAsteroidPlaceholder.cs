using UnityEngine;
using CogniVision.Core.Geometry;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 5.1 (G1-G7 placement), section 5.2 (brightness controls
    /// luminance via a uniform multiplier, fixed unlit shader unaffected by scene
    /// lighting/fog/post-processing) and section 14.1 (the six real target-asteroid shapes,
    /// Step 9: `TargetAsteroidMeshLibrary`). Despite the class name (kept from Step 7/8 to
    /// avoid an unrelated rename), this now renders the real six-shape asset set, not a
    /// placeholder sphere -- see DECISIONS.md.
    ///
    /// Section 5.2: "rendered in front of the cockpit window and behind nothing (never
    /// occluded)". Step 9 adds real opaque cockpit geometry to the base camera for the first
    /// time, so this now renders on `SceneLayers.FixationLayer` through the same overlay
    /// camera as `FixationTarget` (see FixationOverlayCameraSetup) rather than relying on
    /// `CvFixedUnlit`'s own ZTest-Always/Queue-Overlay trick alone -- this project's own
    /// history (DECISIONS.md) found that trick unreliable under URP's Render Graph once real
    /// competing opaque geometry exists in the same camera pass.</summary>
    public sealed class TargetAsteroidPlaceholder : MonoBehaviour
    {
        private const int TargetRenderQueue = 3000; // allow-literal: Unity's built-in "Overlay" queue, not a SPEC-tunable value

        // SPEC 14.1: "warm grey-brown tones". A single flat color shared by every one of the
        // six shapes -- see TargetAsteroidMeshLibrary's doc comment for why this already
        // satisfies the normalized-albedo/contrast requirement under a flat unlit shader.
        // Public (not private): SPEC 11.8's target-consistency test lives in a separate
        // Unity test assembly (CogniVision.Tests.PlayMode) and needs this exact color to
        // compute the expected brightness * normalized_albedo_Y value -- exposing it avoids
        // a second, driftable copy of this literal in test code. (A C# "internal" field
        // would not be visible across that assembly boundary without an InternalsVisibleTo
        // this project does not otherwise use.)
        public static readonly Color BaseColor = new Color(0.55f, 0.47f, 0.38f, 1f); // allow-literal: SPEC 14.1 "warm grey-brown", a fixed art color, not a tunable value

        private MeshRenderer _renderer;
        private MeshFilter _filter;
        private Material _material;
        private int _currentAsteroidIndex = -1;

        /// <summary>asteroidIndex: 0-based (asteroid_01 = 0 .. asteroid_06 = 5), SPEC 14.1's
        /// six-shape set.</summary>
        public void Place(int asteroidIndex, double angleDeg, double eccentricityDeg, double sizeDeg, double brightness, double renderDistanceM)
        {
            EnsureMeshAndMaterial(asteroidIndex);

            var position = VisualAngle.TargetPosition(eccentricityDeg, angleDeg, renderDistanceM);
            transform.localPosition = new Vector3((float)position.X, (float)position.Y, (float)position.Z);

            double diameterM = VisualAngle.BoundingDiameterM(sizeDeg, renderDistanceM);
            transform.localScale = Vector3.one * (float)diameterM;

            _material.SetColor("_Color", BaseColor * (float)brightness);
        }

        private void EnsureMeshAndMaterial(int asteroidIndex)
        {
            gameObject.layer = SceneLayers.FixationLayer;

            if (_filter == null) _filter = gameObject.GetComponent<MeshFilter>();
            if (_filter == null) _filter = gameObject.AddComponent<MeshFilter>();

            if (_renderer == null)
            {
                _renderer = gameObject.GetComponent<MeshRenderer>();
                if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();

                var shader = Shader.Find("CogniVision/FixedUnlit");
                _material = new Material(shader) { renderQueue = TargetRenderQueue };
                _renderer.sharedMaterial = _material;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
            }

            if (_currentAsteroidIndex != asteroidIndex)
            {
                _filter.sharedMesh = TargetAsteroidMeshLibrary.GetMesh(asteroidIndex);
                _material.SetTexture("_MainTex", TargetAsteroidMeshLibrary.GetCraterTexture(asteroidIndex));
                _currentAsteroidIndex = asteroidIndex;
            }
        }
    }
}
