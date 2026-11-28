using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 5.3: "Forward motion: the starfield streams gently outward
    /// from the center to suggest flight. Speed and streak brightness come from
    /// scene_limits and are constant for the whole session (no acceleration bursts). Streaks
    /// never exceed star_streak_max_brightness, which must be below the dimmest target."
    /// Original, procedurally-built geometry (small flat-colored cubes scattered on a far
    /// shell, no imported texture or particle asset) -- recorded in docs/asset_licenses.md.
    ///
    /// The camera itself never moves (section 2.1: "fixed camera"); each star instead
    /// travels outward along its own fixed radial direction from the origin and respawns at
    /// a small radius once it passes the far shell, which reads as forward flight from a
    /// stationary viewpoint without ever moving the camera.</summary>
    public sealed class StarfieldController : MonoBehaviour
    {
        private const int StarCount = 140; // allow-literal: visual density, not a SPEC-tunable value
        private const float InnerRadiusM = 2.0f; // allow-literal: respawn radius, an engineering choice, not a SPEC value
        private const float StarSizeM = 0.03f; // allow-literal: individual star visual size, not a SPEC value
        private const int FixedLayoutSeed = 9001; // allow-literal: fixed seed for a static, reproducible star layout, not a SPEC value

        private Vector3[] _directions;
        private float[] _radii;
        private Transform[] _starTransforms;
        private float _outerRadiusM;
        private float _speedMPerSecond;

        public void Build(float outerRadiusM, float speedMPerSecond, float maxBrightness, Color baseColor)
        {
            foreach (Transform child in transform)
            {
                DestroyImmediate(child.gameObject);
            }

            _outerRadiusM = outerRadiusM;
            _speedMPerSecond = speedMPerSecond;

            var material = new Material(Shader.Find("CogniVision/SolidUnlit"));
            material.SetColor("_Color", baseColor * maxBrightness);

            var rng = new System.Random(FixedLayoutSeed);
            _directions = new Vector3[StarCount];
            _radii = new float[StarCount];
            _starTransforms = new Transform[StarCount];

            for (int i = 0; i < StarCount; i++)
            {
                _directions[i] = RandomUnitVector(rng);
                _radii[i] = InnerRadiusM + (float)rng.NextDouble() * (_outerRadiusM - InnerRadiusM);

                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"Star_{i:000}";
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(transform, worldPositionStays: false);
                go.transform.localScale = Vector3.one * StarSizeM;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _starTransforms[i] = go.transform;
                go.transform.localPosition = _directions[i] * _radii[i];
            }
        }

        private void Update()
        {
            if (_starTransforms == null) return;

            float step = _speedMPerSecond * Time.deltaTime;
            for (int i = 0; i < _starTransforms.Length; i++)
            {
                _radii[i] += step;
                if (_radii[i] > _outerRadiusM)
                {
                    _radii[i] -= (_outerRadiusM - InnerRadiusM);
                }
                _starTransforms[i].localPosition = _directions[i] * _radii[i];
            }
        }

        private static Vector3 RandomUnitVector(System.Random rng)
        {
            // Uniform point on the unit sphere (not uniform-in-angles, which would cluster at
            // the poles): standard rejection-free method via two uniform randoms.
            double u = rng.NextDouble();
            double v = rng.NextDouble();
            double theta = 2.0 * Mathf.PI * u;
            double phi = System.Math.Acos(2.0 * v - 1.0);
            float x = (float)(System.Math.Sin(phi) * System.Math.Cos(theta));
            float y = (float)(System.Math.Sin(phi) * System.Math.Sin(theta));
            float z = (float)System.Math.Cos(phi);
            return new Vector3(x, y, z);
        }
    }
}
