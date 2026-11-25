using System.Collections.Generic;
using UnityEngine;

namespace CogniVision.Scene
{
    /// <summary>Procedurally generated meshes for the fixation target (SPEC.md section 14.1:
    /// "glowing core + thin crosshair + ring"). Self-made/procedural, not an imported asset,
    /// so no license entry is needed (section 14.1's licensing rule covers sourced assets).</summary>
    public static class ProceduralMeshes
    {
        public static Mesh BuildDisc(float radius, int segments)
        {
            return BuildRing(0f, radius, segments);
        }

        public static Mesh BuildRing(float innerRadius, float outerRadius, int segments)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments * 2f * Mathf.PI;
                float cos = Mathf.Cos(t);
                float sin = Mathf.Sin(t);
                vertices.Add(new Vector3(cos * innerRadius, sin * innerRadius, 0f));
                vertices.Add(new Vector3(cos * outerRadius, sin * outerRadius, 0f));
            }

            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                int b = i * 2 + 1;
                int c = i * 2 + 2;
                int d = i * 2 + 3; // allow-literal: ring-strip vertex index offset, not a tunable value
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }

            var mesh = new Mesh { name = innerRadius <= 0f ? "FixationCore" : "FixationRing" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A thin "+" crosshair built from two perpendicular rectangles.</summary>
        public static Mesh BuildCross(float armLength, float armThickness)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            AddQuad(vertices, triangles, new Vector2(armLength, armThickness)); // horizontal bar
            AddQuad(vertices, triangles, new Vector2(armThickness, armLength)); // vertical bar

            var mesh = new Mesh { name = "FixationCross" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector2 size)
        {
            int baseIndex = vertices.Count;
            float hx = size.x / 2f;
            float hy = size.y / 2f;
            vertices.Add(new Vector3(-hx, -hy, 0f));
            vertices.Add(new Vector3(hx, -hy, 0f));
            vertices.Add(new Vector3(-hx, hy, 0f));
            vertices.Add(new Vector3(hx, hy, 0f));

            triangles.Add(baseIndex + 0); triangles.Add(baseIndex + 2); triangles.Add(baseIndex + 1);
            triangles.Add(baseIndex + 2); triangles.Add(baseIndex + 3); triangles.Add(baseIndex + 1); // allow-literal: quad vertex index offsets, not a tunable value
        }
    }
}
