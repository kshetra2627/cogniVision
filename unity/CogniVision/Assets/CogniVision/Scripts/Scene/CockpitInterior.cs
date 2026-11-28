using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 14.1: "first-person spacecraft cockpit as 3D geometry:
    /// window frame, side struts, low dashboard with softly glowing (non-flashing, static)
    /// panels. Layout cockpit_01_laptop (thin rim around the screen edges). Each layout
    /// declares its clear window (section 11.6)." Original, procedurally-built geometry (box
    /// struts), not an imported asset -- recorded in docs/asset_licenses.md as such.
    ///
    /// The frame's inner edge is built directly from the display profile's
    /// `cockpit_window.{left,right,up,down}_deg` half-angles (the same values section 11.6's
    /// numeric check and the PlayMode raycast test both use), so the rendered/collider
    /// geometry and the declared clear window can never silently drift apart.</summary>
    public sealed class CockpitInterior : MonoBehaviour
    {
        // How far in front of the camera the frame geometry sits. Must be well inside
        // render_distance_m (targets/destination body sit there) so there is real depth
        // between the frame and anything behind it; not a SPEC-measured value, so not a
        // config field -- purely how far away the physical strut geometry is modeled.
        private const float FrameDistanceM = 1.5f; // allow-literal: cockpit geometry placement distance, an engineering choice, not a SPEC value
        private const float StrutThicknessM = 0.12f; // allow-literal: strut visual/collider thickness, not a SPEC value
        private const float OuterMarginFactor = 1.15f; // allow-literal: how far struts extend past the clear window into the periphery, not a SPEC value
        private const float DashboardHeightM = 0.35f; // allow-literal: dashboard panel height below the clear window, not a SPEC value
        private const float DashboardGlowInsetM = 0.05f; // allow-literal: glow strip inset from the dashboard's own edges, not a SPEC value

        public void Build(DisplayProfile profile, Color frameColor, Color dashboardGlowColor)
        {
            foreach (Transform child in transform)
            {
                DestroyImmediate(child.gameObject);
            }

            var frameMaterial = new Material(Shader.Find("CogniVision/SolidUnlit"));
            frameMaterial.SetColor("_Color", frameColor);

            float d = FrameDistanceM;
            float leftX = -d * Mathf.Tan((float)profile.CockpitWindowLeftDeg * Mathf.Deg2Rad);
            float rightX = d * Mathf.Tan((float)profile.CockpitWindowRightDeg * Mathf.Deg2Rad);
            float topY = d * Mathf.Tan((float)profile.CockpitWindowUpDeg * Mathf.Deg2Rad);
            float bottomY = -d * Mathf.Tan((float)profile.CockpitWindowDownDeg * Mathf.Deg2Rad);

            float outerX = Mathf.Max(Mathf.Abs(leftX), Mathf.Abs(rightX)) * OuterMarginFactor;
            float outerY = Mathf.Max(Mathf.Abs(topY), Mathf.Abs(bottomY)) * OuterMarginFactor;

            // Top strut: spans the full outer width, sits above the clear window's top edge.
            AddStrut("StrutTop", frameMaterial,
                center: new Vector3(0f, topY + StrutThicknessM / 2f, d),
                size: new Vector3(outerX * 2f, StrutThicknessM, StrutThicknessM));
            // Bottom strut (also reads as the top of the dashboard rim).
            AddStrut("StrutBottom", frameMaterial,
                center: new Vector3(0f, bottomY - StrutThicknessM / 2f, d),
                size: new Vector3(outerX * 2f, StrutThicknessM, StrutThicknessM));
            // Left / right side struts: span the full outer height.
            AddStrut("StrutLeft", frameMaterial,
                center: new Vector3(leftX - StrutThicknessM / 2f, 0f, d),
                size: new Vector3(StrutThicknessM, outerY * 2f, StrutThicknessM));
            AddStrut("StrutRight", frameMaterial,
                center: new Vector3(rightX + StrutThicknessM / 2f, 0f, d),
                size: new Vector3(StrutThicknessM, outerY * 2f, StrutThicknessM));

            // Low dashboard below the clear window, with a static glow strip (SPEC 14.1:
            // "softly glowing (non-flashing, static) panels" -- a flat, constant-color strip
            // satisfies "static"/"non-flashing" by construction, since nothing animates it).
            float dashboardCenterY = bottomY - DashboardHeightM / 2f;
            AddStrut("Dashboard", frameMaterial,
                center: new Vector3(0f, dashboardCenterY, d),
                size: new Vector3(outerX * 2f, DashboardHeightM, StrutThicknessM));

            var glowMaterial = new Material(Shader.Find("CogniVision/SolidUnlit"));
            glowMaterial.SetColor("_Color", dashboardGlowColor);
            AddGlowStrip("DashboardGlow", glowMaterial,
                center: new Vector3(0f, bottomY - DashboardGlowInsetM, d + StrutThicknessM / 2f + 0.001f),
                size: new Vector3(outerX * 2f - DashboardGlowInsetM * 2f, DashboardGlowInsetM, 0.01f));
        }

        private void AddStrut(string name, Material material, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // A real BoxCollider (not the primitive's auto-added one, which inherits the
            // *unscaled* 1x1x1 cube and would need its own size math) so SPEC 11.6's PlayMode
            // raycast test can hit real cockpit geometry at the exact rendered extents.
            var collider = go.AddComponent<BoxCollider>();
            collider.size = Vector3.one;
        }

        private void AddGlowStrip(string name, Material material, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            DestroyImmediate(go.GetComponent<Collider>()); // decorative only, not part of the collision frame
            go.transform.SetParent(transform, worldPositionStays: false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
