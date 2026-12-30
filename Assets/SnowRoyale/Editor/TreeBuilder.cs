using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the light snowy tree and bush of the map from a detailed model of a million triangles. The light tree is
    /// a stack of drooping skirts with the outline of the real branches. Rays find the colour of the snow on the model.
    /// Where the snow has gaps, and at the tips of the branches, the green of the Snowy Alpine pines shows.
    /// </summary>
    static class TreeBuilder
    {
        const string Source = "Assets/SnowRoyale/Map/Source/", Made = "Assets/SnowRoyale/Map/Made/";
        const float Tall = 4.4f, Reach = 0.5f;
        const int Wide = 512, Row = 64;

        /// <summary>How much greener than on the old pines, whose green is almost grey.</summary>
        const float Greener = 2.6f;

        /// <summary>Where each skirt ends, from the snow on the ground to the top, as a part of the height.</summary>
        static readonly float[] Edges = { 0f, 0.13f, 0.26f, 0.39f, 0.52f, 0.65f, 0.77f, 0.89f, 1f };
        static readonly int[] Sides = { 18, 18, 16, 16, 14, 12, 10, 8 };

        sealed class Skirt
        {
            /// <summary>Rings from the top (hidden under the next skirt) down to the tips.</summary>
            public Vector3[][] Rings;
        }

        public static Mesh Tree => AssetDatabase.LoadAssetAtPath<Mesh>(Made + "SnowTree.asset");
        public static Mesh Bush => AssetDatabase.LoadAssetAtPath<Mesh>(Made + "SnowBush.asset");
        public static Material Material => AssetDatabase.LoadAssetAtPath<Material>(Made + "SnowTree.mat");

        [MenuItem("SnowRoyale/Build Snow Tree")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source + "SnowTree/SnowTree.obj");
            Mesh detailed = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            Bounds size = detailed.bounds;
            float scale = Tall / size.size.y;

            UnityEngine.SceneManagement.Scene studio = EditorSceneManager.NewPreviewScene();
            try
            {
                var body = new GameObject("Tree");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(body, studio);
                body.transform.localScale = Vector3.one * scale;
                body.transform.position = new Vector3(-size.center.x, -size.min.y, -size.center.z) * scale;
                body.AddComponent<MeshCollider>().sharedMesh = detailed;
                Physics.SyncTransforms();
                PhysicsScene rays = studio.GetPhysicsScene();

                Skirt[] skirts = Enumerable.Range(0, Sides.Length).Select(i => Shape(rays, i)).ToArray();
                Paint(rays, skirts);
                Save("SnowTree", skirts, Vector3.one);
                // The bush is the snowy foot of the tree, closed at the top.
                Skirt[] low = skirts.Take(3).ToArray();
                float top = low[2].Rings[0].Average(p => p.y) + 0.15f;
                Vector3[][] last = low[2].Rings;
                low[2] = new Skirt { Rings = new[] { last[0].Select(_ => Vector3.up * top).ToArray(), last[1], last[2] } };
                Save("SnowBush", low, new Vector3(0.62f, 0.62f, 0.62f));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(studio);
            }

            Material paint = Material;
            if (paint == null)
            {
                paint = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                AssetDatabase.CreateAsset(paint, Made + "SnowTree.mat");
            }
            paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Made + "SnowTree.png"));
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssets();
        }

        static Vector3 Out(float turn) => new Vector3(Mathf.Cos(turn * Mathf.PI * 2f), 0f, Mathf.Sin(turn * Mathf.PI * 2f));

        /// <summary>Follows the real branches: rays from outside find how far they reach on every side.</summary>
        static Skirt Shape(PhysicsScene rays, int index)
        {
            float low = Edges[index] * Tall, high = Edges[index + 1] * Tall, tall = high - low;
            int sides = Sides[index];
            bool last = index == Sides.Length - 1;
            var rings = new[] { new Vector3[sides], new Vector3[sides], new Vector3[sides] };
            var random = new System.Random(index * 7 + 3);
            for (int i = 0; i < sides; i++)
            {
                float far = 0.05f;
                for (int a = -2; a <= 2; a++)
                    for (int h = 0; h < 8; h++)
                    {
                        Vector3 side = Out((i + a * 0.2f) / sides);
                        if (rays.Raycast(side * 3f + Vector3.up * (low + tall * (h + 0.5f) / 8f), -side, out RaycastHit hit, 3f))
                            far = Mathf.Max(far, 3f - hit.distance);
                    }
                // Every second point sits back a little and higher, so the edge looks like separate branches.
                bool gap = i % 2 == 1;
                float drop = index == 0 ? -0.15f : low - tall * (gap ? 0.02f : 0.22f) - (float)random.NextDouble() * tall * 0.12f;
                Vector3 way = Out((i + ((float)random.NextDouble() - 0.5f) * 0.3f) / sides);
                rings[2][i] = way * (far * (gap ? 0.8f : 1f)) + Vector3.up * drop;
                rings[1][i] = way * (far * (gap ? 0.62f : 0.7f)) + Vector3.up * (low + tall * (gap ? 0.38f : 0.5f));
                rings[0][i] = last ? Vector3.up * Tall : way * (far * 0.25f) + Vector3.up * (high + tall * 0.15f);
            }
            return new Skirt { Rings = rings };
        }

        /// <summary>One strip of the picture for each skirt: around the tree from left to right, tips at the bottom.</summary>
        static void Paint(PhysicsScene rays, Skirt[] skirts)
        {
            Texture2D look = Load("SnowTree/SnowTree");
            Color[] greens = PineGreens();
            var pixels = new Color[Wide * Row * skirts.Length];
            for (int s = 0; s < skirts.Length; s++)
            {
                Vector3[][] rings = skirts[s].Rings;
                int sides = rings[0].Length;
                for (int y = 0; y < Row; y++)
                    for (int x = 0; x < Wide; x++)
                    {
                        float turn = (float)x / Wide * sides, down = 1f - Mathf.Clamp01((y - 2f) / (Row - 5f));
                        int i = (int)turn % sides, next = (i + 1) % sides, ring = down < 0.5f ? 0 : 1;
                        float along = turn - (int)turn, inside = down * 2f - ring;
                        Vector3 a = Vector3.Lerp(rings[ring][i], rings[ring][next], along), b = Vector3.Lerp(rings[ring + 1][i], rings[ring + 1][next], along);
                        Vector3 at = Vector3.Lerp(a, b, inside);
                        Vector3 facing = (new Vector3(at.x, 0f, at.z).normalized + Vector3.up).normalized;

                        Color snow = Color.white;
                        float bright = 0f, deep = Reach;
                        if (rays.Raycast(at + facing * Reach, -facing, out RaycastHit hit, Reach * 2f))
                        {
                            snow = look.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y);
                            bright = snow.grayscale;
                            deep = hit.distance - Reach;
                        }
                        // Little needles: thin stripes that run down the branch, longer in some places than in others.
                        float needles = Mathf.PerlinNoise(x * 0.31f + s * 17f, y * 0.07f + s * 5f);
                        float green = 1f - Mathf.SmoothStep(0f, 1f, (bright - 0.25f) / 0.35f);
                        green = Mathf.Max(green, Mathf.SmoothStep(0f, 1f, (deep - 0.12f) / 0.25f));
                        // The snow has slid off the tips, and it never reached the part under the next skirt.
                        green = Mathf.Max(green, Mathf.SmoothStep(0f, 1f, (down - 0.74f - needles * 0.3f) / 0.08f));
                        green = Mathf.Max(green, Mathf.SmoothStep(0f, 1f, (0.42f - down - needles * 0.3f) / 0.12f));
                        float light = 0.25f + 0.55f * Mathf.PerlinNoise(x * 0.55f + 40f, y * 0.25f + s * 9f) + bright * 0.3f;
                        Color needle = greens[Mathf.Clamp((int)(light * greens.Length), 0, greens.Length - 1)];
                        snow = Color.Lerp(new Color(0.72f, 0.8f, 0.9f), new Color(0.97f, 0.98f, 1f), Mathf.InverseLerp(0.35f, 0.85f, bright));
                        pixels[(s * Row + y) * Wide + x] = Color.Lerp(snow, needle, green);
                    }
            }
            Object.DestroyImmediate(look);
            var picture = new Texture2D(Wide, Row * skirts.Length, TextureFormat.RGB24, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(Made + "SnowTree.png", picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Made + "SnowTree.png");
            var importer = (TextureImporter)AssetImporter.GetAtPath(Made + "SnowTree.png");
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.maxTextureSize = Wide;
            importer.SaveAndReimport();
        }

        static void Save(string name, Skirt[] skirts, Vector3 stretch)
        {
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var seams = new List<(int, int)>();
            for (int s = 0; s < skirts.Length; s++)
            {
                Vector3[][] rings = skirts[s].Rings;
                int sides = rings[0].Length, first = points.Count, across = sides + 1;
                for (int r = 0; r < rings.Length; r++)
                {
                    float v = Mathf.Lerp(Row - 3f, 2f, r * 0.5f) + 0.5f;
                    for (int i = 0; i <= sides; i++)
                    {
                        points.Add(Vector3.Scale(rings[r][i % sides], stretch));
                        uvs.Add(new Vector2((float)i / sides, (s * Row + v) / (Row * Sides.Length)));
                    }
                    seams.Add((first + r * across, first + r * across + sides));
                }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int i = 0; i < sides; i++)
                    {
                        int a = first + r * across + i, b = a + 1, c = a + across, d = c + 1;
                        // The first ring of the top skirt is one point.
                        if (rings[r][i] != rings[r][(i + 1) % sides]) triangles.AddRange(new[] { a, b, d });
                        triangles.AddRange(new[] { a, d, c });
                    }
            }

            string path = $"{Made}{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            foreach ((int a, int b) in seams) normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
        }

        static Texture2D Load(string name)
        {
            var picture = new Texture2D(2, 2);
            picture.LoadImage(File.ReadAllBytes($"{Source}{name}.png"));
            return picture;
        }

        /// <summary>The colours of the old pines, from dark to light.</summary>
        static Color[] PineGreens()
        {
            var all = new List<Color>();
            foreach (string name in new[] { "SnowyPineA", "SnowyPineB", "SnowyPineC" })
            {
                Texture2D picture = Load("SnowyAlpine/Textures/" + name);
                all.AddRange(picture.GetPixels().Where(c => c.a > 0.8f && c.g >= c.r && c.g >= c.b));
                Object.DestroyImmediate(picture);
            }
            all.Sort((a, b) => a.grayscale.CompareTo(b.grayscale));
            var greens = new Color[24];
            for (int i = 0; i < greens.Length; i++)
            {
                List<Color> some = all.GetRange(all.Count * i / greens.Length, all.Count / greens.Length);
                var c = new Color(some.Average(s => s.r), some.Average(s => s.g), some.Average(s => s.b));
                greens[i] = Color.LerpUnclamped(Color.white * c.grayscale, c, Greener);
                // Their green leans to brown, which looks like dead needles next to so much white.
                greens[i].r *= 0.78f;
                greens[i].a = 1f;
            }
            return greens;
        }
    }
}
