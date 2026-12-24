using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>Builds flat-shaded meshes whose UVs point at one cell of the shared palette texture.</summary>
    sealed class LowPolyMesh
    {
        public const int PaletteSize = 16;

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<List<int>> submeshes = new List<List<int>> { new List<int>() };

        List<int> Triangles => submeshes[submeshes.Count - 1];

        public LowPolyMesh NextSubmesh()
        {
            submeshes.Add(new List<int>());
            return this;
        }

        /// <summary>Corners go clockwise when seen from the front.</summary>
        public LowPolyMesh Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color)
        {
            int start = vertices.Count;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Add(a, normal, color);
            Add(b, normal, color);
            Add(c, normal, color);
            Add(d, normal, color);
            Triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            return this;
        }

        public LowPolyMesh Triangle(Vector3 a, Vector3 b, Vector3 c, int color)
        {
            int start = vertices.Count;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Add(a, normal, color);
            Add(b, normal, color);
            Add(c, normal, color);
            Triangles.AddRange(new[] { start, start + 1, start + 2 });
            return this;
        }

        public LowPolyMesh Box(Vector3 center, Vector3 size, int color, float yaw = 0f)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 x = turn * Vector3.right * (size.x * 0.5f);
            Vector3 y = Vector3.up * (size.y * 0.5f);
            Vector3 z = turn * Vector3.forward * (size.z * 0.5f);
            Face(center + y, x, z, color);
            Face(center - y, z, x, color);
            Face(center + x, z, y, color);
            Face(center - x, y, z, color);
            Face(center + z, y, x, color);
            Face(center - z, x, y, color);
            return this;
        }

        /// <summary>A cylinder, or a cone when the top radius is zero.</summary>
        public LowPolyMesh Cylinder(Vector3 bottom, float bottomRadius, float topRadius, float height, int sides, int color)
        {
            Vector3 top = bottom + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                Vector3 d0 = Around(i, sides), d1 = Around(i + 1, sides);
                Vector3 b0 = bottom + d0 * bottomRadius, b1 = bottom + d1 * bottomRadius;
                if (topRadius < 0.001f)
                {
                    Triangle(b0, top, b1, color);
                    continue;
                }
                Vector3 t0 = top + d0 * topRadius, t1 = top + d1 * topRadius;
                Quad(b0, t0, t1, b1, color);
                Triangle(top, t1, t0, color);
            }
            return this;
        }

        public LowPolyMesh Disc(Vector3 center, float radius, int sides, int color)
        {
            for (int i = 0; i < sides; i++)
                Triangle(center, center + Around(i + 1, sides) * radius, center + Around(i, sides) * radius, color);
            return this;
        }

        public void WriteTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
        }

        /// <summary>One side of a box: u is its right and v its up, with v cross u facing outward.</summary>
        void Face(Vector3 center, Vector3 u, Vector3 v, int color) =>
            Quad(center - u - v, center - u + v, center + u + v, center + u - v, color);

        void Add(Vector3 position, Vector3 normal, int color)
        {
            vertices.Add(position);
            normals.Add(normal);
            uvs.Add(new Vector2((color + 0.5f) / PaletteSize, 0.5f));
        }

        static Vector3 Around(int i, int sides)
        {
            float a = i * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
    }
}
