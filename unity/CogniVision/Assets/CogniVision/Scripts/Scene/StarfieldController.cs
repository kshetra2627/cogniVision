using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 5.3: "Forward motion: the starfield streams gently outward
    /// from the center to suggest flight. Speed and streak brightness come from
    /// scene_limits and are constant for the whole session (no acceleration bursts). Streaks
    /// never exceed star_streak_max_brightness, which must be below the dimmest target."
    /// Original, procedurally-built geometry (small sphere "stars" scattered on a seeded,
    /// deterministic layout, no imported texture or particle asset) -- recorded in
    /// docs/asset_licenses.md.
    ///
    /// The camera itself never moves (section 2.1: "fixed camera"); each star instead
    /// travels outward along its own fixed radial direction from the origin and respawns at
    /// a small radius once it passes the far shell, which reads as forward flight from a
    /// stationary viewpoint without ever moving the camera.
    ///
    /// Step 9 visual-quality pass (2026-12-04): stars are small spheres, not cubes (a cube
    /// viewed near face-on is a literal flat square, which read as a wrong/confusing shape
    /// on screen); each star has its own randomized size and brightness (within the
    /// star_streak_max_brightness cap); directions are biased toward the edge of the visible
    /// cone, not uniform, so the field reads denser toward the periphery; and every star's
    /// rendered size is floored to a minimum angular diameter so it never shrinks below a
    /// few pixels even at a small Game-view resolution.</summary>
    public sealed class StarfieldController : MonoBehaviour
    {
        private const int StarCount = 420; // allow-literal: visual density, not a SPEC-tunable value
        private const float InnerRadiusM = 2.0f; // allow-literal: respawn radius, an engineering choice, not a SPEC value
        private const float MinStarSizeDeg = 0.15f; // allow-literal: minimum angular star size, chosen so it stays >= ~3px at 1366x768; not a SPEC value
        private const float MaxStarSizeDeg = 0.45f; // allow-literal: maximum angular star size for size variety, not a SPEC value
        private const float MinBrightnessFraction = 0.35f; // allow-literal: dimmest star as a fraction of the configured cap, not a SPEC value
        private const int FixedLayoutSeed = 9001; // allow-literal: fixed seed for a static, reproducible star layout, not a SPEC value
        private const float VisibleConeDeg = 30f; // allow-literal: the eccentricity-from-forward range this project's edge-density bias applies within (generously beyond the actual camera FOV), not a SPEC value
        private const float EdgeBiasExponent = 0.45f; // allow-literal: how strongly directions skew toward the rim of VisibleConeDeg, a procedural-art parameter, not a SPEC value

        private Vector3[] _directions;
        private float[] _radii;
        private float[] _sizeDeg;
        private Transform[] _starTransforms;
        private MeshRenderer[] _starRenderers;
        private MaterialPropertyBlock _propertyBlock;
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
            _propertyBlock = new MaterialPropertyBlock();

            var sharedMesh = BuildUnitSphere();
            var material = new Material(Shader.Find("CogniVision/SolidUnlit"));

            var rng = new System.Random(FixedLayoutSeed);
            _directions = new Vector3[StarCount];
            _radii = new float[StarCount];
            _sizeDeg = new float[StarCount];
            _starTransforms = new Transform[StarCount];
            _starRenderers = new MeshRenderer[StarCount];

            for (int i = 0; i < StarCount; i++)
            {
                _directions[i] = EdgeBiasedDirection(rng);
                _radii[i] = InnerRadiusM + (float)rng.NextDouble() * (_outerRadiusM - InnerRadiusM);
                _sizeDeg[i] = MinStarSizeDeg + (float)rng.NextDouble() * (MaxStarSizeDeg - MinStarSizeDeg);
                float brightnessFraction = MinBrightnessFraction + (float)rng.NextDouble() * (1f - MinBrightnessFraction);

                var go = new GameObject($"Star_{i:000}");
                go.transform.SetParent(transform, worldPositionStays: false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = sharedMesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                _propertyBlock.SetColor("_Color", baseColor * (maxBrightness * brightnessFraction));
                renderer.SetPropertyBlock(_propertyBlock);

                _starTransforms[i] = go.transform;
                _starRenderers[i] = renderer;
                PlaceStar(i);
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
                PlaceStar(i);
            }
        }

        private void PlaceStar(int i)
        {
            _starTransforms[i].localPosition = _directions[i] * _radii[i];

            // Minimum angular size, not minimum world size: a star's own angular size
            // shrinks as it recedes (2 * D * tan(sizeDeg/2) world diameter at distance D) --
            // flooring the WORLD size at the size the minimum angle requires at this exact
            // distance keeps the on-screen size from ever dropping below that floor, while
            // still letting closer stars look bigger than farther ones.
            float naturalWorldSize = 2f * _radii[i] * Mathf.Tan(_sizeDeg[i] * Mathf.Deg2Rad / 2f);
            float minWorldSizeAtThisDistance = 2f * _radii[i] * Mathf.Tan(MinStarSizeDeg * Mathf.Deg2Rad / 2f);
            float worldSize = Mathf.Max(naturalWorldSize, minWorldSizeAtThisDistance);
            _starTransforms[i].localScale = Vector3.one * worldSize;
        }

        /// <summary>Biases directions within `VisibleConeDeg` of the forward axis (+z, same
        /// convention as VisualAngle) toward the rim of that cone, so the field reads denser
        /// toward the edge of the visible frame; directions outside that cone (most of the
        /// full sphere, never on screen at this camera's narrow FOV) stay uniform since it
        /// makes no visible difference either way.</summary>
        private static Vector3 EdgeBiasedDirection(System.Random rng)
        {
            double u = rng.NextDouble();
            double v = rng.NextDouble();
            double eccRad = System.Math.Acos(1.0 - 2.0 * u); // uniform-on-sphere polar angle from +z, in [0, pi]
            double eccDeg = eccRad * Mathf.Rad2Deg;

            if (eccDeg <= VisibleConeDeg)
            {
                double t = eccDeg / VisibleConeDeg;
                double tBiased = System.Math.Pow(t, EdgeBiasExponent);
                eccRad = tBiased * VisibleConeDeg * Mathf.Deg2Rad;
            }

            double azimuth = 2.0 * Mathf.PI * v;
            double sinEcc = System.Math.Sin(eccRad);
            float x = (float)(sinEcc * System.Math.Cos(azimuth));
            float y = (float)(sinEcc * System.Math.Sin(azimuth));
            float z = (float)System.Math.Cos(eccRad);
            return new Vector3(x, y, z);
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
