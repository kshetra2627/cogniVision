using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: "galaxy-specific nebulae/planets/debris placed in the
    /// far periphery so section 11.8 passes." Original, procedurally-built geometry/textures
    /// (a soft radial-gradient nebula wash plus one or two small distant "planet" spheres),
    /// recorded in docs/asset_licenses.md.
    ///
    /// Placed strictly between the assessment field's outer edge
    /// (eccentricity_range_deg[1] + size_range_deg[1]/2) and the cockpit window's own edge --
    /// outside that inner boundary and this would contaminate SPEC 11.8's luminance
    /// measurement; outside the outer boundary (the window edge) and the opaque cockpit
    /// frame would hide it entirely (it sits closer to the camera and fully opaque). SPEC
    /// 11.8 does not measure this band at all, so these elements do not need to respect
    /// `scene_limits`' brightness caps the way the starfield/destination body do -- they are
    /// still kept dim and muted to match "calm cinematic space" (section 14.2) and Lunar
    /// Frontier's own "low richness" / "sparse stars" character (section 2.5).</summary>
    public sealed class BackgroundDressing : MonoBehaviour
    {
        private const float NebulaBrightness = 0.16f; // allow-literal: nebula wash brightness, a procedural-art parameter, not a SPEC value
        private const float PlanetBrightness = 0.24f; // allow-literal: distant-planet brightness, a procedural-art parameter, not a SPEC value

        public void Build(double assessmentFieldOuterEdgeDeg, double windowRightDeg, double windowUpDeg, double renderDistanceM, Color accentColor)
        {
            foreach (Transform child in transform)
            {
                DestroyImmediate(child.gameObject);
            }

            // The visible band is strictly between the assessment field's outer edge and the
            // window edge, on both axes; place elements within that band's midpoint so they
            // are never clipped by either boundary.
            double bandMidRightDeg = (assessmentFieldOuterEdgeDeg + windowRightDeg) / 2.0;
            double bandMidUpDeg = (assessmentFieldOuterEdgeDeg + windowUpDeg) / 2.0;

            // HUMAN_CHECKS 2026-12-21/22 ("richer space scene with coloured planets, nebula
            // and glow (currently... planets grey dots)"): `scenery_complexity: "low"`
            // (SPEC 2.5/22) governs how MANY background objects/events a galaxy gets and how
            // often, never their color or saturation -- this stays exactly as sparse as
            // before (one nebula wash, two planets), each just actually reads as colored now
            // instead of a near-neutral grey. Both colors deliberately avoid purple (CLAUDE.md
            // "no purple gradients").
            BuildNebulaWash(bandMidRightDeg, bandMidUpDeg, renderDistanceM, accentColor);
            // Near-cardinal directions (close to U/B, section 5.1's region centres), not the
            // exact diagonals: the window's rounded corners cut the clear area back harder
            // right at the diagonals than the straight-edge band math below accounts for, so
            // a planet placed exactly on a diagonal can land in the rounded-off corner
            // instead of the clear glass (found by inspecting a real screenshot). Cardinal
            // directions stay on the straight edge, where the band math is exact.
            double safeUpDeg = assessmentFieldOuterEdgeDeg + (bandMidUpDeg - assessmentFieldOuterEdgeDeg) * 0.6; // allow-literal: extra safety margin within the band, a procedural-art placement choice, not a SPEC value
            BuildPlanet("DistantPlanetTop", angleDeg: CogniVision.Core.Constants.UnitConstants.RegionCenterU - 15.0, eccDeg: safeUpDeg, diameterDeg: 1.2, renderDistanceM, new Color(0.30f, 0.52f, 0.78f, 1f)); // allow-literal: distant-planet placement/size/tint (a blue ice-giant hue), procedural-art parameters, not SPEC values
            BuildPlanet("DistantPlanetBottom", angleDeg: CogniVision.Core.Constants.UnitConstants.RegionCenterB + 20.0, eccDeg: safeUpDeg, diameterDeg: 0.8, renderDistanceM, new Color(0.80f, 0.46f, 0.20f, 1f)); // allow-literal: distant-planet placement/size/tint (a warm rust-orange hue), procedural-art parameters, not SPEC values
        }

        private void BuildNebulaWash(double rightDeg, double upDeg, double renderDistanceM, Color accentColor)
        {
            // One soft gradient quad per corner-ish region, facing the camera, well outside
            // the assessment field. Lunar Frontier is "low richness, sparse" (section 2.5),
            // so this is a single subtle wash, not an elaborate nebula -- but it is now two
            // overlapping color layers (blue + teal) instead of one flat accent-blue tint,
            // so it actually reads as a nebula's color variation rather than a single-color
            // haze, same sparse OBJECT COUNT as before.
            double diameterM = CogniVision.Core.Geometry.VisualAngle.BoundingDiameterM(rightDeg * 2.0, renderDistanceM);
            // Placed toward the top of the visible band (region "U", 90 degrees in the
            // section 5.1 convention), half-way up it, so the wash reads as peeking in above
            // the fixation rather than sitting exactly on the assessment-field boundary.
            var position = CogniVision.Core.Geometry.VisualAngle.TargetPosition(upDeg * 0.5, CogniVision.Core.Constants.UnitConstants.RegionCenterU, renderDistanceM);

            BuildNebulaLayer("NebulaWash", position, diameterM, accentColor, hardnessExponent: 1.5f, scaleMultiplier: 1f);
            var tealOffset = CogniVision.Core.Geometry.VisualAngle.TargetPosition(upDeg * 0.42, CogniVision.Core.Constants.UnitConstants.RegionCenterU + 20.0, renderDistanceM); // allow-literal: second nebula layer offset angle, a procedural-art placement choice, not a SPEC value
            BuildNebulaLayer("NebulaWashTeal", tealOffset, diameterM, new Color(0.15f, 0.62f, 0.58f, 1f), hardnessExponent: 2f, scaleMultiplier: 0.75f); // allow-literal: second nebula layer tint/softness/scale, procedural-art parameters, not SPEC values
        }

        private void BuildNebulaLayer(string name, CogniVision.Core.Geometry.Vec3 position, double diameterM, Color tint, float hardnessExponent, float scaleMultiplier)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = new Vector3((float)position.X, (float)position.Y, (float)position.Z);
            go.transform.localScale = Vector3.one * (float)diameterM * scaleMultiplier;
            go.transform.LookAt(transform.position - transform.forward, transform.up);

            var material = new Material(Shader.Find("CogniVision/SolidUnlit"));
            material.SetColor("_Color", tint * NebulaBrightness);
            material.SetTexture("_MainTex", ProceduralTextures.BuildRadialGradientTexture(hardnessExponent)); // allow-literal: nebula wash softness, a procedural-art parameter, not a SPEC value
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildPlanet(string name, double angleDeg, double eccDeg, double diameterDeg, double renderDistanceM, Color baseColor)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, worldPositionStays: false);

            var position = CogniVision.Core.Geometry.VisualAngle.TargetPosition(eccDeg, angleDeg, renderDistanceM);
            go.transform.localPosition = new Vector3((float)position.X, (float)position.Y, (float)position.Z);
            double diameterM = CogniVision.Core.Geometry.VisualAngle.BoundingDiameterM(diameterDeg, renderDistanceM);
            go.transform.localScale = Vector3.one * (float)diameterM;

            var material = new Material(Shader.Find("CogniVision/SolidUnlit"));
            material.SetColor("_Color", baseColor * PlanetBrightness);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
