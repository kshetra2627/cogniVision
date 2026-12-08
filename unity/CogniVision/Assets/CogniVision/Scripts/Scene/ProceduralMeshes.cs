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

        /// <summary>SPEC.md section 14.1 (Step 9 visual-quality pass): the cockpit visor
        /// frame, "rounded corners with depth (subtle bevel and edge highlight)". A flat
        /// annulus between an outer and an inner rounded-rectangle outline, both centred at
        /// the origin in the XY plane (z=0; the caller positions/offsets the whole mesh).
        /// cornerRadius is clamped per boundary so it can never exceed that boundary's own
        /// half-width/half-height (which would fold the rounding in on itself).</summary>
        public static Mesh BuildRoundedRectRing(float outerHalfWidth, float outerHalfHeight, float innerHalfWidth, float innerHalfHeight, float cornerRadius, int segmentsPerCorner)
        {
            var outer = RoundedRectPoints(outerHalfWidth, outerHalfHeight, cornerRadius, segmentsPerCorner);
            var inner = RoundedRectPoints(innerHalfWidth, innerHalfHeight, cornerRadius, segmentsPerCorner);

            var vertices = new List<Vector3>(outer.Count * 2);
            for (int i = 0; i < outer.Count; i++)
            {
                vertices.Add(new Vector3(inner[i].x, inner[i].y, 0f));
                vertices.Add(new Vector3(outer[i].x, outer[i].y, 0f));
            }

            var triangles = new List<int>(outer.Count * 6); // allow-literal: 2 triangles x 3 indices per ring segment, a mesh-topology constant, not a tunable value
            for (int i = 0; i < outer.Count; i++)
            {
                int a = i * 2;
                int b = i * 2 + 1;
                int next = (i + 1) % outer.Count;
                int c = next * 2;
                int d = next * 2 + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }

            var mesh = new Mesh { name = "RoundedRectRing" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A closed rounded-rectangle outline centred at the origin, going
        /// counter-clockwise starting at the midpoint of the right edge.</summary>
        private static List<Vector2> RoundedRectPoints(float halfWidth, float halfHeight, float cornerRadius, int segmentsPerCorner)
        {
            float r = Mathf.Min(cornerRadius, Mathf.Min(halfWidth, halfHeight));
            var points = new List<Vector2>();

            // Corner centres, one per corner, in counter-clockwise order starting bottom-right.
            Vector2[] centres =
            {
                new Vector2(halfWidth - r, -(halfHeight - r)),  // bottom-right
                new Vector2(halfWidth - r, halfHeight - r),     // top-right
                new Vector2(-(halfWidth - r), halfHeight - r),  // top-left
                new Vector2(-(halfWidth - r), -(halfHeight - r)), // bottom-left
            };
            // Starting angle (radians, standard math convention) of each corner's arc.
            float[] startAngles = { -Mathf.PI / 2f, 0f, Mathf.PI / 2f, Mathf.PI };

            for (int corner = 0; corner < 4; corner++) // allow-literal: a rectangle has exactly 4 corners, a geometric fact, not a tunable value
            {
                for (int s = 0; s <= segmentsPerCorner; s++)
                {
                    float t = (float)s / segmentsPerCorner;
                    float angle = startAngles[corner] + t * (Mathf.PI / 2f);
                    points.Add(centres[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
                }
            }
            return points;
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
