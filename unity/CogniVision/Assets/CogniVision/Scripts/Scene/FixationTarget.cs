using UnityEngine;
using CogniVision.Core.Geometry;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: "Fixation target: glowing core + thin crosshair +
    /// ring; one reusable component, always drawn on top of the destination body." One
    /// `FixationTarget` component, built procedurally (no imported art, so no license entry
    /// needed). Always-on-top is enforced by placing every part on `SceneLayers.
    /// FixationLayer`, rendered by a dedicated overlay camera that clears depth and draws
    /// after the main camera (see `FixationOverlayCameraSetup`) -- a single camera's
    /// render-queue/ZTest alone was tried and found unreliable under URP's opaque/
    /// transparent pass bucketing (see DECISIONS.md). This stays correct once a destination
    /// body and cockpit exist (later steps) without this component changing.
    ///
    /// SPEC does not specify the fixation marker's own angular size (unlike targets, whose
    /// size_range_deg is config-driven); the sizes come from design_tokens.json's new
    /// "fixation" block (section 0.3: no hard-coded design values), expressed in degrees
    /// like everything else placed in the scene, so they stay proportionate if
    /// render_distance_m ever changes. See DECISIONS.md.</summary>
    public sealed class FixationTarget : MonoBehaviour
    {
        private const int FixationRenderQueue = 3001; // allow-literal: Unity's built-in "Overlay" queue (3000) + 1, not a SPEC-tunable value
        private const int SegmentCount = 32; // allow-literal: mesh tessellation smoothness, not a SPEC value

        public readonly struct Tokens
        {
            public readonly double CoreDiameterDeg;
            public readonly double CrossArmLengthDeg;
            public readonly double CrossThicknessDeg;
            public readonly double RingInnerDiameterDeg;
            public readonly double RingOuterDiameterDeg;
            public readonly Color Color;

            public Tokens(double coreDiameterDeg, double crossArmLengthDeg, double crossThicknessDeg,
                double ringInnerDiameterDeg, double ringOuterDiameterDeg, Color color)
            {
                CoreDiameterDeg = coreDiameterDeg;
                CrossArmLengthDeg = crossArmLengthDeg;
                CrossThicknessDeg = crossThicknessDeg;
                RingInnerDiameterDeg = ringInnerDiameterDeg;
                RingOuterDiameterDeg = ringOuterDiameterDeg;
                Color = color;
            }
        }

        public void Build(Tokens tokens, double renderDistanceM)
        {
            foreach (Transform child in transform)
            {
                Destroy(child.gameObject);
            }

            var shader = Shader.Find("CogniVision/FixedUnlit");
            var material = new Material(shader) { renderQueue = FixationRenderQueue };
            material.SetColor("_Color", tokens.Color);

            float coreRadius = WorldRadius(tokens.CoreDiameterDeg, renderDistanceM);
            float crossArmLength = WorldRadius(tokens.CrossArmLengthDeg, renderDistanceM) * 2f;
            float crossThickness = WorldRadius(tokens.CrossThicknessDeg, renderDistanceM) * 2f;
            float ringInnerRadius = WorldRadius(tokens.RingInnerDiameterDeg, renderDistanceM);
            float ringOuterRadius = WorldRadius(tokens.RingOuterDiameterDeg, renderDistanceM);

            AddPart("Core", ProceduralMeshes.BuildDisc(coreRadius, SegmentCount), material);
            AddPart("Cross", ProceduralMeshes.BuildCross(crossArmLength, crossThickness), material);
            AddPart("Ring", ProceduralMeshes.BuildRing(ringInnerRadius, ringOuterRadius, SegmentCount), material);
        }

        private static float WorldRadius(double diameterDeg, double renderDistanceM)
        {
            return (float)(VisualAngle.BoundingDiameterM(diameterDeg, renderDistanceM) / 2.0);
        }

        private void AddPart(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.layer = SceneLayers.FixationLayer;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
