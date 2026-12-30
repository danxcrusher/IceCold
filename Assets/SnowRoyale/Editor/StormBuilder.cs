using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace SnowRoyale.EditorTools
{
    /// <summary>Makes the snowstorm outside the safe circle and hangs it on the Storm in the open scene.</summary>
    public static class StormBuilder
    {
        const string Folder = "Assets/SnowRoyale/Storm/";
        const int FarFlakes = 2800, CloseFlakes = 240, Clouds = 620, Lumps = 160, NoiseSize = 128;

        [MenuItem("SnowRoyale/Build Snowstorm")]
        public static void Build()
        {
            Texture2D noise = Noise();
            Material flakes = Paint("Flakes", null), fog = Paint("Fog", noise), wall = Paint("Wall", noise), avalanche = Paint("Avalanche", noise);

            var storm = Object.FindAnyObjectByType<Storm>();
            Transform old = storm.transform.Find("Weather");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            storm.transform.Find("Wall").GetComponent<MeshRenderer>().sharedMaterial = wall;

            var root = new GameObject("Weather");
            root.transform.SetParent(storm.transform, false);
            var so = new SerializedObject(root.AddComponent<StormWeather>());
            so.FindProperty("match").objectReferenceValue = Object.FindAnyObjectByType<MatchManager>();
            so.FindProperty("fog").objectReferenceValue = Show("Fog", root.transform, FogMesh(), fog);
            so.FindProperty("flakes").objectReferenceValue = Show("Flakes", root.transform, FlakeMesh(), flakes);
            so.FindProperty("avalanche").objectReferenceValue = Show("Avalanche", root.transform, AvalancheMesh(), avalanche);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(storm.gameObject.scene);
            EditorSceneManager.SaveScene(storm.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static Renderer Show(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            look.enabled = false;
            return look;
        }

        static Material Paint(string name, Texture2D noise)
        {
            string path = $"{Folder}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>($"{Folder}{name}.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            if (noise != null) material.SetTexture("_Noise", noise);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh Keep(Mesh mesh)
        {
            // The shaders move the points, so Unity must never think the mesh is out of sight.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            string path = $"{Folder}{mesh.name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh FogMesh() => Keep(new Mesh
        {
            name = "FogSheet",
            vertices = new[] { new Vector3(-75f, 0f, -45f), new Vector3(75f, 0f, -45f), new Vector3(-75f, 0f, 60f), new Vector3(75f, 0f, 60f) },
            triangles = new[] { 0, 2, 1, 1, 2, 3 },
        });

        /// <summary>Clouds first, those at the back before those in front, and the lumps over everything.</summary>
        static Mesh AvalancheMesh()
        {
            const int count = Clouds + Lumps;
            var random = new Random(21);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var places = new Vector3[count * 4];
            var about = new Vector4[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                bool lump = i >= Clouds;
                var place = new Vector3(Next(0f, 1f), Next(0f, 1f), lump ? Next(0f, 1f) : 1f - (float)i / Clouds);
                float size = lump ? Next(0.07f, 0.24f) : Next(1.5f, 2.6f);
                for (int k = 0; k < 4; k++)
                {
                    places[i * 4 + k] = place;
                    about[i * 4 + k] = new Vector4((k & 1) * 2 - 1, (k >> 1) * 2 - 1, size, lump ? 1f : 0f);
                }
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "AvalancheClouds" };
            mesh.SetVertices(places);
            mesh.SetUVs(0, about);
            mesh.SetTriangles(triangles, 0);
            return Keep(mesh);
        }

        static Mesh FlakeMesh()
        {
            const int count = FarFlakes + CloseFlakes;
            var random = new Random(12);
            float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var places = new Vector3[count * 4];
            var about = new Vector4[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                bool close = i >= FarFlakes;
                var place = new Vector3(Next(0f, 1f), Next(0f, 1f), Next(0f, 1f));
                float size = close ? Next(0.05f, 0.13f) : Next(0.028f, 0.08f);
                for (int k = 0; k < 4; k++)
                {
                    places[i * 4 + k] = place;
                    about[i * 4 + k] = new Vector4((k & 1) * 2 - 1, (k >> 1) * 2 - 1, size, close ? 1f : 0f);
                }
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "FlakeCloud" };
            mesh.SetVertices(places);
            mesh.SetUVs(0, about);
            mesh.SetTriangles(triangles, 0);
            return Keep(mesh);
        }

        /// <summary>Soft clouds in four sizes that repeat without a seam.</summary>
        static Texture2D Noise()
        {
            var sum = new float[NoiseSize * NoiseSize];
            var random = new Random(5);
            for (int cells = 4, layer = 0; layer < 4; layer++, cells *= 2)
            {
                var grid = new float[cells * cells];
                for (int i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
                float At(int x, int y) => grid[y % cells * cells + x % cells];
                for (int y = 0; y < NoiseSize; y++)
                    for (int x = 0; x < NoiseSize; x++)
                    {
                        float u = (float)x / NoiseSize * cells, v = (float)y / NoiseSize * cells;
                        int ix = (int)u, iy = (int)v;
                        float fx = Mathf.SmoothStep(0f, 1f, u - ix), fy = Mathf.SmoothStep(0f, 1f, v - iy);
                        sum[y * NoiseSize + x] += Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), fx),
                            Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx), fy) / (1 << layer);
                    }
            }
            float low = Mathf.Min(sum), high = Mathf.Max(sum);
            var picture = new Texture2D(NoiseSize, NoiseSize, TextureFormat.RGB24, false);
            for (int i = 0; i < sum.Length; i++)
            {
                float g = Mathf.InverseLerp(low, high, sum[i]);
                picture.SetPixel(i % NoiseSize, i / NoiseSize, new Color(g, g, g));
            }
            string path = Folder + "Drifts.png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
