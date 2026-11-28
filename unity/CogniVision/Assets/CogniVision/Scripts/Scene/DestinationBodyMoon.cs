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
    /// gives it. A plain procedurally-built sphere (original, no imported texture) -- no
    /// crater surface detail, since the fixed unlit shader this project uses for every
    /// scene body (section 11.8) ignores normals/lighting entirely, so a lit crater texture
    /// would not actually be visible; recorded in docs/asset_licenses.md.</summary>
    public sealed class DestinationBodyMoon : MonoBehaviour
    {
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
