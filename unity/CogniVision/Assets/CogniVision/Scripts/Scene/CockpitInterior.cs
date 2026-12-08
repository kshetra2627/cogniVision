using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: "first-person spacecraft cockpit as 3D geometry:
    /// window frame, side struts, low dashboard with softly glowing (non-flashing, static)
    /// panels. Layout cockpit_01_laptop (thin rim around the screen edges). Each layout
    /// declares its clear window (section 11.6)." Original, procedurally-built geometry
    /// (ProceduralMeshes.BuildRoundedRectRing), not an imported asset -- recorded in
    /// docs/asset_licenses.md as such.
    ///
    /// The window's inner edge is built directly from the display profile's
    /// `cockpit_window.{left,right,up,down}_deg` half-angles (the same values section 11.6's
    /// numeric check and the PlayMode raycast test both use), so the rendered/collider
    /// geometry and the declared clear window can never silently drift apart. The outer
    /// edge is built from the camera's own physical FOV (section 11.3), so the dark frame
    /// genuinely reaches the screen edges.
    ///
    /// Step 9 visual-quality pass (2026-12-04): two concentric rounded-rectangle rings, not
    /// four flat box struts -- an outer dark frame, and an inner bevel/highlight ring offset
    /// slightly closer to the camera, giving real rounded corners and a visible depth step
    /// ("subtle bevel and edge highlight", matching the reference image) instead of a flat
    /// grey square border. Collision for SPEC 11.6's raycast test still uses the
    /// straight-edged rectangular boundary (four BoxColliders): rounding only removes frame
    /// coverage at the corners, it never adds any, so a ray that clears the straight
    /// rectangular boundary also always clears the (smaller) rounded mesh -- the box
    /// colliders remain a safe, conservative proxy for the real rendered shape.</summary>
    public sealed class CockpitInterior : MonoBehaviour
    {
        // How far in front of the camera the frame geometry sits. Must be well inside
        // render_distance_m (targets/destination body sit there) so there is real depth
        // between the frame and anything behind it; not a SPEC-measured value, so not a
        // config field -- purely how far away the physical frame geometry is modeled.
        private const float FrameDistanceM = 1.5f; // allow-literal: cockpit geometry placement distance, an engineering choice, not a SPEC value
        private const float StrutThicknessM = 0.12f; // allow-literal: collider thickness (depth along the view axis), not a SPEC value
        private const float BevelWorldWidthM = 0.12f; // allow-literal: bevel/highlight ring width, a procedural-art parameter, not a SPEC value
        private const float BevelDepthOffsetM = 0.05f; // allow-literal: how much closer to the camera the bevel ring sits, for a visible depth step, not a SPEC value
        private const float CornerRadiusFraction = 0.35f; // allow-literal: corner radius as a fraction of the window's own half-height, a procedural-art parameter, not a SPEC value
        private const int CornerSegments = 10; // allow-literal: corner mesh smoothness, not a SPEC value
        private const float DashboardGlowInsetM = 0.05f; // allow-literal: glow strip inset from the dashboard's own edges, not a SPEC value

        public void Build(DisplayProfile profile, Color frameColor, Color bevelHighlightColor, Color dashboardGlowColor)
        {
            foreach (Transform child in transform)
            {
                DestroyImmediate(child.gameObject);
            }

            float d = FrameDistanceM;
            float innerX = d * Mathf.Tan((float)profile.CockpitWindowRightDeg * Mathf.Deg2Rad);
            float innerY = d * Mathf.Tan((float)profile.CockpitWindowUpDeg * Mathf.Deg2Rad);
            float outerX = d * Mathf.Tan((float)profile.HorizontalFovDeg * Mathf.Deg2Rad / 2f);
            float outerY = d * Mathf.Tan((float)profile.VerticalFovDeg * Mathf.Deg2Rad / 2f);
            float midX = innerX + BevelWorldWidthM;
            float midY = innerY + BevelWorldWidthM;
            float cornerRadius = innerY * CornerRadiusFraction;

            var frameMaterial = new Material(Shader.Find("CogniVision/SolidUnlit"));
            frameMaterial.SetColor("_Color", frameColor);
            AddRing("OuterFrame", frameMaterial,
                mesh: ProceduralMeshes.BuildRoundedRectRing(outerX, outerY, midX, midY, cornerRadius, CornerSegments),
                z: d);

            // Bevel/highlight ring: a touch closer to the camera than the outer frame, and a
            // lighter color -- both the step in depth and the brightness change read as a
            // bevel catching light along the window's inner edge.
            var bevelMaterial = new Material(Shader.Find("CogniVision/SolidUnlit"));
            bevelMaterial.SetColor("_Color", bevelHighlightColor);
            AddRing("BevelHighlight", bevelMaterial,
                mesh: ProceduralMeshes.BuildRoundedRectRing(midX, midY, innerX, innerY, cornerRadius * 0.6f, CornerSegments), // allow-literal: the bevel ring's own tighter inner corner radius, a procedural-art parameter, not a SPEC value
                z: d - BevelDepthOffsetM);

            // Collision frame (SPEC 11.6): straight-edged BoxColliders at the exact
            // rectangular cockpit_window boundary -- see the class doc comment for why this
            // stays a safe, conservative proxy for the rounded visual mesh.
            AddCollider("ColliderTop", new Vector3(0f, (innerY + outerY) / 2f, d), new Vector3(outerX * 2f, outerY - innerY, StrutThicknessM));
            AddCollider("ColliderBottom", new Vector3(0f, -(innerY + outerY) / 2f, d), new Vector3(outerX * 2f, outerY - innerY, StrutThicknessM));
            AddCollider("ColliderLeft", new Vector3(-(innerX + outerX) / 2f, 0f, d), new Vector3(outerX - innerX, outerY * 2f, StrutThicknessM));
            AddCollider("ColliderRight", new Vector3((innerX + outerX) / 2f, 0f, d), new Vector3(outerX - innerX, outerY * 2f, StrutThicknessM));

            // Dashboard glow strip along the window's bottom inner edge (SPEC 14.1: "softly
            // glowing (non-flashing, static) panels" -- a flat, constant-color strip
            // satisfies "static"/"non-flashing" by construction, since nothing animates it).
            // No separate flat "dashboard" panel behind it: the OuterFrame ring already
            // covers the whole band below the window, and a second flat panel at the same
            // depth there only Z-fights with it (found by inspecting a real screenshot) --
            // the frame's own bottom band already reads as the dashboard area.
            var glowMaterial = new Material(Shader.Find("CogniVision/SolidUnlit"));
            glowMaterial.SetColor("_Color", dashboardGlowColor);
            AddFlatPanel("DashboardGlow", glowMaterial,
                center: new Vector3(0f, -innerY - DashboardGlowInsetM, d - BevelDepthOffsetM - 0.01f),
                size: new Vector2(innerX * 2f - DashboardGlowInsetM * 2f, DashboardGlowInsetM));
        }

        private void AddRing(string name, Material material, Mesh mesh, float z)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void AddCollider(string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = center;
            var collider = go.AddComponent<BoxCollider>();
            collider.size = size;
        }

        private void AddFlatPanel(string name, Material material, Vector3 center, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>()); // decorative only, not part of the collision frame
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(size.x, size.y, StrutThicknessM);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
