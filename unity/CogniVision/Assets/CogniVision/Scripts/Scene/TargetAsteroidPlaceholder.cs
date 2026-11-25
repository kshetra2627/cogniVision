using UnityEngine;
using CogniVision.Core.Geometry;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 5.1 (G1-G7 placement) and section 5.2 (brightness controls
    /// luminance via a uniform multiplier, fixed unlit shader unaffected by scene
    /// lighting/fog/post-processing). This is a geometry/rendering PROXY, not the final
    /// asset: SPEC.md section 22 assigns the real "6 realistic rocky asteroids" asset
    /// pipeline (normalized-luminance textures, licensed or procedural) to Step 9/10's
    /// content work, not Step 7's "scene proof". A primitive sphere with a flat placeholder
    /// color lets this step prove the placement/FOV/luminance math without waiting on art.
    /// See DECISIONS.md.</summary>
    public sealed class TargetAsteroidPlaceholder : MonoBehaviour
    {
        private const int TargetRenderQueue = 3000; // allow-literal: Unity's built-in "Overlay" queue, not a SPEC-tunable value

        // PLACEHOLDER base color only: a warm grey-brown in the family SPEC 14.1 describes
        // for the real target asteroids. Replaced by licensed/procedural textures in a
        // later step; not a measured or config-driven value, so not a no-hardcoding
        // violation in the SPEC 0.3 sense (no tunable number here, just a stand-in color).
        private static readonly Color PlaceholderBaseColor = new Color(0.55f, 0.47f, 0.38f, 1f); // allow-literal: placeholder art color, replaced by real asset textures in a later step

        private MeshRenderer _renderer;
        private Material _material;

        public void Place(double angleDeg, double eccentricityDeg, double sizeDeg, double brightness, double renderDistanceM)
        {
            EnsureMeshAndMaterial();

            var position = VisualAngle.TargetPosition(eccentricityDeg, angleDeg, renderDistanceM);
            transform.localPosition = new Vector3((float)position.X, (float)position.Y, (float)position.Z);

            double diameterM = VisualAngle.BoundingDiameterM(sizeDeg, renderDistanceM);
            transform.localScale = Vector3.one * (float)diameterM;

            _material.SetColor("_Color", PlaceholderBaseColor * (float)brightness);
        }

        private void EnsureMeshAndMaterial()
        {
            if (_renderer != null) return;

            var filter = gameObject.GetComponent<MeshFilter>();
            if (filter == null) filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = BuildUnitSphere();

            _renderer = gameObject.GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = gameObject.AddComponent<MeshRenderer>();

            var shader = Shader.Find("CogniVision/FixedUnlit");
            _material = new Material(shader) { renderQueue = TargetRenderQueue };
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
        }

        private static Mesh BuildUnitSphere()
        {
            // A temporary primitive's mesh, scaled by transform.localScale to the SPEC 5.1
            // G5 bounding diameter -- Unity's built-in sphere primitive already has a 1-unit
            // diameter bounding sphere, matching BoundingDiameterM directly.
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.Destroy(temp);
            return mesh;
        }
    }
}
