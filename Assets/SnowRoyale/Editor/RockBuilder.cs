using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the boulder: a ball that is cut flat on many sides, like real broken rock, with cracks, bumps and snow
    /// on everything that points up. It is as big as the simple rock it replaces, so hiding and shooting stay the same.
    /// </summary>
    static class RockBuilder
    {
        const string Folder = "Assets/SnowRoyale/Props/Rock/", Prefab = "Assets/SnowRoyale/Prefabs/Rock.prefab";
        const int Around = 32, Up = 18, Wide = 1024, Tall = 512;
        const float Radius = 1.22f, Height = 1.62f;

        static Vector4[] cuts;

        [MenuItem("SnowRoyale/Build Rocks")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/SnowRoyale/Props/Rock")) AssetDatabase.CreateFolder("Assets/SnowRoyale/Props", "Rock");
            var random = new System.Random(12);
            cuts = new Vector4[13];
            for (int i = 0; i < cuts.Length; i++)
            {
                float y = Mathf.Lerp(-0.35f, 0.95f, (i + 0.5f) / cuts.Length), r = Mathf.Sqrt(1f - y * y), a = i * 2.4f + (float)random.NextDouble() * 0.7f;
                cuts[i] = new Vector4(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r, 0.66f + 0.3f * (float)random.NextDouble());
            }
            Mesh mesh = Shape();
            Material material = Paint();

            GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterials = new[] { material };
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            PrefabUtility.UnloadPrefabContents(root);
            MapScenery.MakeCover(Prefab, Folder.TrimEnd('/'));
            AssetDatabase.SaveAssets();
        }

        static Vector3 Way(float u, float v)
        {
            float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI;
            return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
        }

        /// <summary>Clouds of numbers from 0 to 1 that fill space, coarse and fine ones together.</summary>
        static float Noise(Vector3 p) => Lumps(p) * 0.55f + Lumps(p * 2.03f + Vector3.one * 3.7f) * 0.3f + Lumps(p * 4.1f + Vector3.one * 9.1f) * 0.15f;

        static float Lumps(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float Soft(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
            float fx = Soft(p.x - x), fy = Soft(p.y - y), fz = Soft(p.z - z);
            float At(int i, int j, int k)
            {
                uint h = unchecked((uint)((x + i) * 374761393 + (y + j) * 668265263 + (z + k) * 2147483647));
                h = unchecked((h ^ (h >> 13)) * 1274126177u);
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
            float Row(int j, int k) => Mathf.Lerp(At(0, j, k), At(1, j, k), fx);
            return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), fy), Mathf.Lerp(Row(0, 1), Row(1, 1), fy), fz);
        }

        /// <summary>1 in a crack. There are only a few, and each fades out somewhere.</summary>
        static float Crack(Vector3 way, float thin) =>
            Mathf.Clamp01(1f - Mathf.Abs(Noise(way * 1.7f + Vector3.one * 7f) - 0.5f) * thin) * Mathf.Clamp01((Lumps(way * 2.6f + Vector3.one * 20f) - 0.45f) * 5f);

        /// <summary>A point on the rock. With fine, also the small bumps that only the picture shows.</summary>
        static Vector3 Point(float u, float v, bool fine)
        {
            Vector3 way = Way(u, v);
            // The nearest of all cuts decides. Blending them a little makes worn edges instead of sharp ones.
            float sum = 0f;
            foreach (Vector4 cut in cuts)
            {
                float towards = Vector3.Dot(way, cut);
                if (towards > 0.05f) sum += Mathf.Pow(towards / cut.w, 46f);
            }
            float reach = Mathf.Min(1.05f, Mathf.Pow(Mathf.Max(sum, 1e-6f), -1f / 46f));
            reach *= 0.94f + 0.12f * Noise(way * 2.3f);
            if (fine)
            {
                reach += (Noise(way * 7f) - 0.5f) * 0.05f + (Noise(way * 21f) - 0.5f) * 0.016f;
                reach -= 0.03f * Crack(way, 45f);
            }
            Vector3 p = way * reach;
            return new Vector3(p.x * Radius, (p.y * 0.62f + 0.38f) * Height, p.z * Radius * 0.94f);
        }

        static Vector3 Normal(float u, float v, bool fine)
        {
            float d = fine ? 0.0016f : 0.012f;
            Vector3 a = Point(u + d, v, fine) - Point(u - d, v, fine), b = Point(u, Mathf.Min(1f, v + d), fine) - Point(u, Mathf.Max(0f, v - d), fine);
            Vector3 n = Vector3.Cross(b, a).normalized;
            return n == Vector3.zero || float.IsNaN(n.x) ? Way(u, v) : n;
        }

        static Mesh Shape()
        {
            var points = new Vector3[(Around + 1) * (Up + 1)];
            var normals = new Vector3[points.Length];
            var picture = new Vector2[points.Length];
            for (int y = 0; y <= Up; y++)
                for (int x = 0; x <= Around; x++)
                {
                    float u = (float)x / Around, v = Mathf.Lerp(0.16f, 1f, (float)y / Up);
                    int i = y * (Around + 1) + x;
                    points[i] = Point(u, v, false);
                    normals[i] = y == Up ? Vector3.up : Normal(u, v, false);
                    picture[i] = new Vector2(u, v);
                }
            var triangles = new int[Around * Up * 6];
            int t = 0;
            for (int y = 0; y < Up; y++)
                for (int x = 0; x < Around; x++)
                {
                    int a = y * (Around + 1) + x, b = a + Around + 1;
                    foreach (int k in new[] { a, b, b + 1, a, b + 1, a + 1 }) triangles[t++] = k;
                }
            var mesh = new Mesh { name = "Boulder", vertices = points, normals = normals, uv = picture, triangles = triangles };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            string path = Folder + "Boulder.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        static Material Paint()
        {
            var colours = new Color32[Wide * Tall];
            var bumps = new Color32[Wide * Tall];
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++)
                {
                    float u = (x + 0.5f) / Wide, v = (y + 0.5f) / Tall;
                    Vector3 way = Way(u, v), rough = Normal(u, v, false), real = Normal(u, v, true);
                    float patch = Noise(way * 3f), grain = Noise(way * 38f), fine = Noise(way * 15f);
                    float crack = Crack(way, 38f);
                    Color rock = Color.Lerp(new Color(0.3f, 0.35f, 0.44f), new Color(0.52f, 0.56f, 0.63f), Mathf.Clamp01((patch - 0.35f) * 3f));
                    rock *= 0.78f + 0.3f * grain + 0.22f * fine;
                    rock *= 1f - 0.45f * crack;
                    // Snow lies on what points up, blown into a ragged edge, and a little of it in the cracks.
                    float snow = Mathf.SmoothStep(0f, 1f, (real.y * 0.3f + rough.y * 0.7f + (fine - 0.5f) * 0.5f + (patch - 0.5f) * 0.35f - 0.52f) / 0.14f);
                    snow = Mathf.Max(snow, crack * Mathf.Clamp01(rough.y * 1.4f - 0.1f) * 0.7f);
                    Color white = Color.Lerp(new Color(0.8f, 0.86f, 0.95f), new Color(0.93f, 0.96f, 1f), fine);
                    colours[y * Wide + x] = Color.Lerp(rock, white, snow);

                    float a = u * Mathf.PI * 2f;
                    Vector3 along = Vector3.ProjectOnPlane(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), rough).normalized, across = Vector3.Cross(rough, along);
                    if (Vector3.Dot(across, Vector3.up) < 0f) across = -across;
                    // Snow fills the small holes, so it is smoother than rock.
                    Vector3 seen = Vector3.Slerp(real, rough, snow * 0.85f);
                    var tilt = new Vector3(Vector3.Dot(seen, along), Vector3.Dot(seen, across), Mathf.Max(0.25f, Vector3.Dot(seen, rough))).normalized;
                    bumps[y * Wide + x] = new Color(tilt.x * 0.5f + 0.5f, tilt.y * 0.5f + 0.5f, tilt.z * 0.5f + 0.5f, 1f);
                }
            ReloadBuilder.Write(colours, Folder + "Boulder.png", false, Wide);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "Boulder.png");
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            ReloadBuilder.Write(bumps, Folder + "BoulderBumps.png", true, Wide);

            string path = Folder + "Boulder.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Boulder.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "BoulderBumps.png"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", 0.12f);
            // Rough stone mirrors nothing.
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
