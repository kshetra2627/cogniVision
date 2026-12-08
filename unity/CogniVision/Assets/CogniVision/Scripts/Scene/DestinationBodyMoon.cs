using UnityEngine;
using CogniVision.Core.Geometry;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 2.5/14.1 (Lunar Frontier's destination body, "the Moon
    /// ahead") and section 11.5 (destination body check: diameter/2 + clearance &lt;=
    /// central_exclusion_deg, diameter &lt;= max_diameter_deg, measured peak luminance &lt;=
    /// max_brightness). Centered dead ahead (eccentricity 0), so it is inside the central
    /// exclusion zone by construction once its angular diameter satisfies the check above --
    /// this component does not itself decide "is it inside the exclusion zone", it only
    /// builds the body at the size the caller (which does the section 11.5 arithmetic)
    /// gives it. SPEC 14.1 / Step 9 visual-quality pass: a real lunar-surface detail
    /// texture (maria + craters, ProceduralTextures.BuildLunarSurfaceTexture), baked into
    /// the texture's own pixels rather than computed from any real-time light -- this
    /// still satisfies "unaffected by scene lights" (section 11.8) the same way the target
    /// asteroids' crater texture does (see CvSolidUnlit.shader's doc comment); original,
    /// procedurally generated, recorded in docs/asset_licenses.md. The texture's peak pixel
    /// value is capped at 1.0 (never brighter than the flat base color), so SPEC 11.5's
    /// "measured peak luminance &lt;= max_brightness" can only get dimmer than the
    /// already-validated flat-color case, never brighter.</summary>
    public sealed class DestinationBodyMoon : MonoBehaviour
    {
        // Fixed: one Moon per scene, one lunar texture is enough; a seed, not a SPEC value.
        private const int LunarTextureSeed = 7001; // allow-literal: fixed lunar-surface texture seed, not a SPEC-tunable value

        private MeshRenderer _renderer;
        private Material _material;

        /// <summary>diameterDeg/brightness come from the caller, already checked against
        /// SPEC 11.5's limits (scene_limits.destination_body in the assessment config).</summary>
        public void Build(double diameterDeg, double brightness, double renderDistanceM, Color baseColor)
        {
            if (_renderer == null)
            {
                var filter = gameObject.AddComponent<MeshFilter>();
                filter.sharedMesh = BuildUnitSphere();
                _renderer = gameObject.AddComponent<MeshRenderer>();
                var shader = Shader.Find("CogniVision/SolidUnlit");
                _material = new Material(shader);
                _material.SetTexture("_MainTex", ProceduralTextures.BuildLunarSurfaceTexture(LunarTextureSeed));
                _renderer.sharedMaterial = _material;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
            }

            var position = VisualAngle.TargetPosition(eccentricityDeg: 0.0, angleDeg: 0.0, renderDistanceM);
            transform.localPosition = new Vector3((float)position.X, (float)position.Y, (float)position.Z);

            double diameterM = VisualAngle.BoundingDiameterM(diameterDeg, renderDistanceM);
            transform.localScale = Vector3.one * (float)diameterM;

            _material.SetColor("_Color", baseColor * (float)brightness);
        }

        private static Mesh BuildUnitSphere()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
            return mesh;
        }
    }
}
