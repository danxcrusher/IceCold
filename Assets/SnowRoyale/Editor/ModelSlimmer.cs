using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes a light copy of a very detailed model, such as one from Rodin. The shape gets far fewer triangles,
    /// and the colours are painted again onto a small new picture, so it still looks the same from the game's camera.
    /// </summary>
    static class ModelSlimmer
    {
        /// <param name="place">Moves and scales the model's points, for example so a gun is held at zero.</param>
        /// <returns>The light mesh, not saved yet. The picture is saved next to picturePath.</returns>
        public static Mesh Slim(GameObject model, Texture2D look, Matrix4x4 place, int maxTriangles, int pictureSize, string picturePath)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var welded = new List<Vector3>();
            var indices = new List<int>();
            var known = new Dictionary<Vector3Int, int>();
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh from = part.sharedMesh;
                Matrix4x4 move = part.transform.localToWorldMatrix;
                Vector3[] v = from.vertices, n = from.normals;
                Vector2[] uv = from.uv;
                var to = new int[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = move.MultiplyPoint3x4(v[i]);
                    points.Add(p);
                    normals.Add(move.MultiplyVector(n[i]).normalized);
                    uvs.Add(uv[i]);
                    // Points in the same place become one, or the shape could not be simplified across paint seams.
                    Vector3Int key = Vector3Int.RoundToInt(p * 5000f);
                    if (!known.TryGetValue(key, out to[i]))
                    {
                        known[key] = to[i] = welded.Count;
                        welded.Add(p);
                    }
                }
                int[] t = from.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = to[t[i]], b = to[t[i + 1]], c = to[t[i + 2]];
                    if (a != b && b != c && c != a) indices.AddRange(new[] { a, b, c });
                }
            }

            int[] light = Simplify(welded, indices, maxTriangles);
            Mesh mesh = Unwrap(welded, light, pictureSize, out Vector2Int[] corners, out int cell);
            Color32[] picture = Repaint(mesh, corners, cell, pictureSize, points, normals, uvs, look);

            var texture = new Texture2D(pictureSize, pictureSize, TextureFormat.RGB24, false);
            texture.SetPixels32(picture);
            File.WriteAllBytes(picturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(picturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(picturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = pictureSize;
            importer.SaveAndReimport();

            // Placed last, so stretching the model does not disturb the painting.
            mesh.vertices = System.Array.ConvertAll(mesh.vertices, place.MultiplyPoint3x4);
            Matrix4x4 turn = place.inverse.transpose;
            mesh.normals = System.Array.ConvertAll(mesh.normals, n => turn.MultiplyVector(n).normalized);
            mesh.RecalculateBounds();
            return mesh;
        }

        static int[] Simplify(List<Vector3> points, List<int> indices, int maxTriangles)
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            MeshLodUtility.GenerateMeshLods(mesh, 12);
            MeshLodRange[] levels = mesh.GetLods(0);
            MeshLodRange pick = levels[levels.Length - 1];
            foreach (MeshLodRange level in levels)
                if (level.indexCount / 3 <= maxTriangles) { pick = level; break; }
            using Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(mesh);
            int[] all = data[0].indexFormat == IndexFormat.UInt32
                ? data[0].GetIndexData<int>().ToArray()
                : data[0].GetIndexData<ushort>().ToArray().Select(i => (int)i).ToArray();
            int[] result = all.Skip((int)pick.indexStart).Take((int)pick.indexCount).ToArray();
            Object.DestroyImmediate(mesh);
            return result;
        }

        /// <summary>Gives every triangle its own little place in the picture, two to a square.</summary>
        static Mesh Unwrap(List<Vector3> points, int[] triangles, int size, out Vector2Int[] corners, out int cell)
        {
            int count = triangles.Length / 3;
            int across = Mathf.CeilToInt(Mathf.Sqrt((count + 1) / 2));
            while (across * across * 2 < count) across++;
            cell = size / across;

            // Soft edges where the surface bends gently, hard edges where it folds.
            var faces = new Vector3[count];
            var around = new Dictionary<int, List<int>>();
            for (int t = 0; t < count; t++)
            {
                Vector3 a = points[triangles[t * 3]], b = points[triangles[t * 3 + 1]], c = points[triangles[t * 3 + 2]];
                faces[t] = Vector3.Cross(b - a, c - a);
                for (int k = 0; k < 3; k++)
                {
                    if (!around.TryGetValue(triangles[t * 3 + k], out List<int> list)) around[triangles[t * 3 + k]] = list = new List<int>();
                    list.Add(t);
                }
            }

            var vertices = new Vector3[count * 3];
            var normals = new Vector3[count * 3];
            var uv = new Vector2[count * 3];
            corners = new Vector2Int[count * 3];
            for (int t = 0; t < count; t++)
            {
                int x = t / 2 % across * cell, y = t / 2 / across * cell, far = cell - 2;
                // One pixel of margin, and three between the two triangles that share a square.
                Vector2Int[] at = t % 2 == 0
                    ? new[] { new Vector2Int(x + 1, y + 1), new Vector2Int(x + far - 2, y + 1), new Vector2Int(x + 1, y + far - 2) }
                    : new[] { new Vector2Int(x + far, y + far), new Vector2Int(x + 3, y + far), new Vector2Int(x + far, y + 3) };
                for (int k = 0; k < 3; k++)
                {
                    int i = t * 3 + k;
                    vertices[i] = points[triangles[i]];
                    corners[i] = at[k];
                    uv[i] = new Vector2((at[k].x + 0.5f) / size, (at[k].y + 0.5f) / size);
                    Vector3 sum = Vector3.zero;
                    foreach (int other in around[triangles[i]])
                        if (Vector3.Dot(faces[other].normalized, faces[t].normalized) > 0.7f) sum += faces[other];
                    normals[i] = sum.normalized;
                }
            }
            var mesh = new Mesh { vertices = vertices, normals = normals, uv = uv };
            mesh.triangles = Enumerable.Range(0, count * 3).ToArray();
            return mesh;
        }

        /// <summary>Colours each pixel from the nearest point of the detailed model that faces the same way.</summary>
        static Color32[] Repaint(Mesh mesh, Vector2Int[] corners, int cell, int size, List<Vector3> points, List<Vector3> normals,
            List<Vector2> uvs, Texture2D look)
        {
            Color32[] source = ReadPixels(look, out int w, out int h);
            const float step = 0.012f;
            var grid = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Square(Vector3 p) => Vector3Int.FloorToInt(p / step);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3Int s = Square(points[i]);
                if (!grid.TryGetValue(s, out List<int> list)) grid[s] = list = new List<int>();
                list.Add(i);
            }

            Color32 Nearest(Vector3 p, Vector3 facing)
            {
                Vector3Int s = Square(p);
                int best = -1;
                for (int reach = 1; reach <= 8 && best < 0; reach *= 2)
                {
                    float close = float.MaxValue;
                    for (int z = -reach; z <= reach; z++)
                        for (int y = -reach; y <= reach; y++)
                            for (int x = -reach; x <= reach; x++)
                            {
                                if (!grid.TryGetValue(s + new Vector3Int(x, y, z), out List<int> list)) continue;
                                foreach (int i in list)
                                {
                                    float d = (points[i] - p).sqrMagnitude * (Vector3.Dot(normals[i], facing) > 0.3f ? 1f : 6f);
                                    if (d < close) { close = d; best = i; }
                                }
                            }
                }
                if (best < 0) return new Color32(128, 128, 128, 255);
                int px = Mathf.Clamp((int)(uvs[best].x * w), 0, w - 1), py = Mathf.Clamp((int)(uvs[best].y * h), 0, h - 1);
                return source[py * w + px];
            }

            Vector3[] v = mesh.vertices;
            var picture = new Color32[size * size];
            for (int t = 0; t < corners.Length; t += 3)
            {
                Vector2 a = corners[t], b = corners[t + 1], c = corners[t + 2];
                Vector3 facing = Vector3.Cross(v[t + 1] - v[t], v[t + 2] - v[t]).normalized;
                int x0 = (int)Mathf.Min(a.x, b.x) - 1, y0 = (int)Mathf.Min(a.y, c.y) - 1;
                float wide = b.x - a.x, tall = c.y - a.y;
                for (int y = Mathf.Max(0, y0); y <= y0 + Mathf.Abs(tall) + 2 && y < size; y++)
                    for (int x = Mathf.Max(0, x0); x <= x0 + Mathf.Abs(wide) + 2 && x < size; x++)
                    {
                        float f = (x - a.x) / wide, g = (y - a.y) / tall;
                        // A little past the edge, so neighbouring colours never leak in.
                        if (f + g > 1f + 2.1f / Mathf.Abs(wide)) continue;
                        f = Mathf.Clamp01(f);
                        g = Mathf.Clamp(g, 0f, 1f - f);
                        picture[y * size + x] = Nearest(v[t] + (v[t + 1] - v[t]) * f + (v[t + 2] - v[t]) * g, facing);
                    }
            }
            return picture;
        }

        /// <summary>Reads a picture even when Unity has compressed it. Made smaller first, which also smooths it.</summary>
        static Color32[] ReadPixels(Texture2D from, out int w, out int h)
        {
            w = h = 1024;
            RenderTexture target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(from, target);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Color32[] pixels = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return pixels;
        }
    }
}
