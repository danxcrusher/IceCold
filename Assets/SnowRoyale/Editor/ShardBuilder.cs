using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Works out beforehand how an ice crate breaks: points are strewn inside it, and everything that is closest to one
    /// point is one piece. So all pieces fit together exactly. The outsides keep the picture of the crate.
    /// </summary>
    static class ShardBuilder
    {
        const string Folder = "Assets/SnowRoyale/Props/Crate/";
        const int Pieces = 14;

        [MenuItem("SnowRoyale/Build Crate Pieces")]
        public static void Build()
        {
            Vector2 inside = PlainIce();
            foreach (string name in new[] { "Crate", "Crate2" })
            {
                var whole = AssetDatabase.LoadAssetAtPath<Mesh>($"{Folder}{name}.asset");
                Mesh[] made = Break(whole, name == "Crate" ? 7 : 8, inside, out Vector3[] spots);
                string path = $"{Folder}{name}Pieces.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(made[0], path);
                for (int i = 1; i < made.Length; i++) AssetDatabase.AddObjectToAsset(made[i], path);

                string prefab = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(prefab);
                if (!root.TryGetComponent(out Breakable crate)) crate = root.AddComponent<Breakable>();
                crate.health = 110f;
                crate.pieces = made;
                crate.spots = spots;
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            PlaceInScene();
        }

        /// <summary>
        /// Lets a tree break. Its pieces are bunches of branches: every triangle goes to the closest of a few spots that
        /// lie far apart.
        /// </summary>
        public static void Tree(string prefab)
        {
            const int bunches = 9;
            GameObject root = PrefabUtility.LoadPrefabContents(prefab);
            var whole = root.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] v = whole.vertices, n = whole.normals;
            Vector2[] uv = whole.uv;
            int[] t = whole.triangles;
            Vector3 Middle(int i) => (v[t[i * 3]] + v[t[i * 3 + 1]] + v[t[i * 3 + 2]]) / 3f;
            Vector3[] middles = Enumerable.Range(0, t.Length / 3).Select(Middle).ToArray();
            var spots = new List<Vector3> { middles.OrderBy(m => m.y).First() };
            while (spots.Count < bunches) spots.Add(middles.OrderByDescending(m => spots.Min(s => (s - m).sqrMagnitude)).First());

            string path = $"Assets/SnowRoyale/Props/Trees/{root.name}Pieces.asset";
            AssetDatabase.DeleteAsset(path);
            var made = new List<Mesh>();
            var places = new List<Vector3>();
            foreach (var bunch in Enumerable.Range(0, middles.Length).GroupBy(i => Enumerable.Range(0, bunches).OrderBy(k => (spots[k] - middles[i]).sqrMagnitude).First()).OrderBy(g => g.Key))
            {
                int[] corners = bunch.SelectMany(i => new[] { t[i * 3], t[i * 3 + 1], t[i * 3 + 2] }).ToArray(), used = corners.Distinct().ToArray();
                Vector3 middle = used.Aggregate(Vector3.zero, (sum, i) => sum + v[i]) / used.Length;
                var number = used.Select((i, k) => (i, k)).ToDictionary(p => p.i, p => p.k);
                var mesh = new Mesh { name = $"{root.name} Piece {made.Count + 1}" };
                mesh.SetVertices(used.Select(i => v[i] - middle).ToList());
                mesh.SetNormals(used.Select(i => n[i]).ToList());
                mesh.SetUVs(0, used.Select(i => uv[i]).ToList());
                mesh.SetTriangles(corners.Select(i => number[i]).ToList(), 0);
                mesh.RecalculateBounds();
                if (made.Count == 0) AssetDatabase.CreateAsset(mesh, path);
                else AssetDatabase.AddObjectToAsset(mesh, path);
                made.Add(mesh);
                places.Add(middle);
            }
            if (!root.TryGetComponent(out Breakable tree)) tree = root.AddComponent<Breakable>();
            tree.tree = true;
            tree.health = 220f;
            tree.pieces = made.ToArray();
            tree.spots = places.ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Gives the open match what it needs for things that break and fall.</summary>
        public static void PlaceInScene()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            var ground = Object.FindAnyObjectByType<GroundMap>();
            if (match == null || ground == null) return;
            var loose = match.GetComponentInChildren<LooseThings>();
            if (loose == null)
            {
                loose = new GameObject("Loose Things").AddComponent<LooseThings>();
                loose.transform.SetParent(match.transform, false);
            }
            var breakables = match.GetComponentInChildren<Breakables>();
            if (breakables == null)
            {
                breakables = new GameObject("Breakables").AddComponent<Breakables>();
                breakables.transform.SetParent(match.transform, false);
            }
            var so = new SerializedObject(breakables);
            so.FindProperty("shadows").objectReferenceValue = ground.transform.Find("Shadows").GetComponent<SceneryShadows>();
            so.ApplyModifiedPropertiesWithoutUndo();
            so = new SerializedObject(match);
            so.FindProperty("breakables").objectReferenceValue = breakables;
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
        }

        /// <summary>A spot in the crate's picture that is plain light ice, for the broken sides.</summary>
        static Vector2 PlainIce()
        {
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Crate.png");
            RenderTexture small = RenderTexture.GetTemporary(96, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            Graphics.Blit(picture, small);
            RenderTexture.active = small;
            var copy = new Texture2D(96, 64, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, 96, 64), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            var wanted = new Vector3(0.45f, 0.78f, 0.97f);
            float best = float.MaxValue;
            Vector2 at = default;
            for (int y = 1; y < 63; y++)
                for (int x = 1; x < 95; x++)
                {
                    float bad = 0f;
                    for (int k = 0; k < 9; k++)
                    {
                        Color c = copy.GetPixel(x + k % 3 - 1, y + k / 3 - 1);
                        bad += (new Vector3(c.r, c.g, c.b) - wanted).sqrMagnitude;
                    }
                    if (bad >= best) continue;
                    best = bad;
                    at = new Vector2((x + 0.5f) / 96f, (y + 0.5f) / 64f);
                }
            Object.DestroyImmediate(copy);
            return at;
        }

        sealed class Face
        {
            public List<Vector3> corners;
            public Vector3 normal;
            public int side;
        }

        static Mesh[] Break(Mesh whole, int seed, Vector2 inside, out Vector3[] spots)
        {
            var random = new System.Random(seed);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            Bounds box = whole.bounds;
            box.min = new Vector3(box.min.x, 0.02f, box.min.z);
            Vector3[] sides = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            System.Func<Vector3, Vector2>[] painters = sides.Select(s => Painter(whole, s, inside)).ToArray();

            // Two loose floors of points, so the pieces have about the same size.
            var points = new List<Vector3>();
            for (int i = 0; i < Pieces; i++)
            {
                float turn = i * 2.4f, wide = Mathf.Sqrt((i + 0.5f) / Pieces) * 0.95f;
                points.Add(box.center + new Vector3(Mathf.Cos(turn) * wide * box.extents.x + Next(-0.12f, 0.12f), (i % 2 == 0 ? 1f : -1f) * box.extents.y * Next(0.25f, 0.65f), Mathf.Sin(turn) * wide * box.extents.z + Next(-0.12f, 0.12f)));
            }

            var made = new List<Mesh>();
            var middles = new List<Vector3>();
            foreach (Vector3 own in points)
            {
                List<Face> faces = Box(box, sides);
                foreach (Vector3 other in points)
                    if (other != own) Clip(faces, (own + other) * 0.5f, (other - own).normalized);
                faces.RemoveAll(f => f.corners.Count < 3);
                if (faces.Count < 4) continue;
                Vector3 middle = Vector3.zero;
                int count = 0;
                foreach (Face f in faces) foreach (Vector3 p in f.corners) { middle += p; count++; }
                middle /= count;

                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var uv = new List<Vector2>();
                var t = new List<int>();
                foreach (Face f in faces)
                {
                    int first = v.Count;
                    foreach (Vector3 p in f.corners)
                    {
                        v.Add(p - middle);
                        n.Add(f.normal);
                        uv.Add(f.side >= 0 ? painters[f.side](p) : inside);
                    }
                    for (int i = 1; i + 1 < f.corners.Count; i++)
                    {
                        bool right = Vector3.Dot(Vector3.Cross(f.corners[i] - f.corners[0], f.corners[i + 1] - f.corners[0]), f.normal) > 0f;
                        t.AddRange(right ? new[] { first, first + i, first + i + 1 } : new[] { first, first + i + 1, first + i });
                    }
                }
                var mesh = new Mesh { name = $"{whole.name} Piece {made.Count + 1}" };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                made.Add(mesh);
                middles.Add(middle);
            }
            spots = middles.ToArray();
            return made.ToArray();
        }

        static List<Face> Box(Bounds box, Vector3[] sides)
        {
            var faces = new List<Face>();
            for (int s = 0; s < 6; s++)
            {
                Vector3 up = Mathf.Abs(sides[s].y) > 0.5f ? Vector3.forward : Vector3.up, along = Vector3.Cross(sides[s], up);
                Vector3 Corner(float a, float b) => box.center + Vector3.Scale(sides[s] + along * a + up * b, box.extents);
                faces.Add(new Face { side = s, normal = sides[s], corners = new List<Vector3> { Corner(-1, -1), Corner(-1, 1), Corner(1, 1), Corner(1, -1) } });
            }
            return faces;
        }

        /// <summary>Cuts away everything in front of a plane and closes the hole.</summary>
        static void Clip(List<Face> faces, Vector3 at, Vector3 way)
        {
            var rim = new List<Vector3>();
            foreach (Face f in faces)
            {
                var kept = new List<Vector3>();
                for (int i = 0; i < f.corners.Count; i++)
                {
                    Vector3 a = f.corners[i], b = f.corners[(i + 1) % f.corners.Count];
                    float da = Vector3.Dot(a - at, way), db = Vector3.Dot(b - at, way);
                    if (da <= 0f) kept.Add(a);
                    if (da < 0f != db < 0f && da != db)
                    {
                        Vector3 cut = Vector3.Lerp(a, b, da / (da - db));
                        kept.Add(cut);
                        rim.Add(cut);
                    }
                }
                f.corners = kept;
            }
            if (rim.Count < 3) return;
            Vector3 middle = rim.Aggregate(Vector3.zero, (sum, p) => sum + p) / rim.Count;
            Vector3 right = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized, top = Vector3.Cross(way, right);
            List<Vector3> round = rim.OrderBy(p => Mathf.Atan2(Vector3.Dot(p - middle, top), Vector3.Dot(p - middle, right))).ToList();
            for (int i = round.Count - 1; i > 0; i--) if ((round[i] - round[i - 1]).sqrMagnitude < 1e-7f) round.RemoveAt(i);
            if (round.Count >= 3) faces.Add(new Face { side = -1, normal = way, corners = round });
        }

        /// <summary>Finds out how the picture lies on one side of the crate, from its biggest triangle there.</summary>
        static System.Func<Vector3, Vector2> Painter(Mesh whole, Vector3 side, Vector2 plain)
        {
            Vector3[] v = whole.vertices;
            Vector2[] uv = whole.uv;
            int[] t = whole.triangles;
            int best = -1;
            float size = 0f;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face.normalized, side) < 0.98f || face.magnitude <= size) continue;
                size = face.magnitude;
                best = i;
            }
            if (best < 0) return _ => plain;
            Vector3 a = v[t[best]], e = v[t[best + 1]] - a, f = v[t[best + 2]] - a;
            Vector2 ua = uv[t[best]], ue = uv[t[best + 1]] - ua, uf = uv[t[best + 2]] - ua;
            float ee = Vector3.Dot(e, e), ef = Vector3.Dot(e, f), ff = Vector3.Dot(f, f), d = ee * ff - ef * ef;
            return p =>
            {
                Vector3 q = p - a;
                float qe = Vector3.Dot(q, e), qf = Vector3.Dot(q, f);
                float x = (ff * qe - ef * qf) / d, y = (ee * qf - ef * qe) / d;
                return ua + ue * x + uf * y;
            };
        }
    }
}
