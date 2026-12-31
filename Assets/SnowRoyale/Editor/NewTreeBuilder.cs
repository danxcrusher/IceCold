using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the tall pine and the three twisty trees on snowy rocks. Their shapes and their one shared picture come from
    /// Tools/trees, which reads the detailed models. MapScenery puts them on the map.
    /// </summary>
    static class NewTreeBuilder
    {
        const string Folder = "Assets/SnowRoyale/Props/Trees/", Prefabs = "Assets/SnowRoyale/Prefabs/";
        static readonly string[] Names = { "TallPine", "TwistyTree1", "TwistyTree2", "TwistyTree3" };

        [Serializable]
        sealed class Shapes
        {
            public Shape[] trees;
        }

        [Serializable]
        sealed class Shape
        {
            public float[] pos, nor, uv;
            public int[] tri;
        }

        public static GameObject Pine => Load(Names[0]);
        public static GameObject[] Twisty => new[] { Load(Names[1]), Load(Names[2]), Load(Names[3]) };

        static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}.prefab");

        [MenuItem("SnowRoyale/Build New Trees")]
        public static void Build()
        {
            Material material = Paint();
            var shapes = JsonUtility.FromJson<Shapes>(AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "Trees.json").text);
            for (int i = 0; i < Names.Length; i++) MakePrefab(Names[i], MakeMesh(Names[i], shapes.trees[i]), material, i > 0);
            // A white tree over a white yeti hides it even when see-through, so these turn into green glass too.
            var ghost = AssetDatabase.LoadAssetAtPath<Material>(Folder + "TreesGhost.mat");
            ghost.SetColor("_BaseColor", new Color(0.35f, 0.55f, 0.47f));
            EditorUtility.SetDirty(ghost);
            AssetDatabase.SaveAssets();
        }

        static Material Paint()
        {
            const string picture = Folder + "Trees.png", path = Folder + "Trees.mat";
            var importer = (TextureImporter)AssetImporter.GetAtPath(picture);
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            // Phones get the smaller picture: it is quicker to load, and their screens cannot show more.
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh MakeMesh(string name, Shape shape)
        {
            string path = $"{Folder}{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            else mesh.Clear();
            mesh.name = name;
            int count = shape.pos.Length / 3;
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var picture = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = new Vector3(shape.pos[i * 3], shape.pos[i * 3 + 1], shape.pos[i * 3 + 2]);
                normals[i] = new Vector3(shape.nor[i * 3], shape.nor[i * 3 + 1], shape.nor[i * 3 + 2]);
                picture[i] = new Vector2(shape.uv[i * 2], shape.uv[i * 2 + 1]);
            }
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = picture;
            mesh.triangles = shape.tri;
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void MakePrefab(string name, Mesh mesh, Material material, bool rocks)
        {
            string path = $"{Prefabs}{name}.prefab";
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.On;
            look.lightProbeUsage = LightProbeUsage.Off;
            look.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var trunk = go.AddComponent<CapsuleCollider>();
            trunk.radius = rocks ? 0.45f : 0.4f;
            trunk.height = 4f;
            trunk.center = new Vector3(0f, 1.6f, 0f);
            if (rocks)
            {
                // Nobody walks through the rocks, but bullets fly over them: they are lower than a gun.
                var low = go.AddComponent<BoxCollider>();
                low.size = new Vector3(1.9f, 1.4f, 1.9f);
                low.center = new Vector3(0f, 0.25f, 0f);
            }
            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            MapScenery.MakeCover(path, Folder.TrimEnd('/'));
            ShardBuilder.Tree(path);
            if (!rocks) return;
            // Only the crown can hide a fighter. The flat snow around the rocks cannot.
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            var cover = new SerializedObject(root.GetComponent<Cover>());
            cover.FindProperty("bottomRadius").floatValue = 1f;
            cover.FindProperty("topRadius").floatValue = 2f;
            cover.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Crown(path);
        }

        /// <summary>Works out again which shape the curved trees hide things with.</summary>
        public static void Crowns()
        {
            foreach (string name in Names)
                if (name.StartsWith("Twisty")) Crown($"{Prefabs}{name}.prefab");
        }

        static void Crown(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            var cover = new SerializedObject(root.GetComponent<Cover>());
            Vector4[] balls = Balls(root.GetComponent<MeshFilter>().sharedMesh);
            SerializedProperty list = cover.FindProperty("balls");
            list.arraySize = balls.Length;
            for (int i = 0; i < balls.Length; i++) list.GetArrayElementAtIndex(i).vector4Value = balls[i];
            cover.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Fills a crooked tree with a few balls, so the game knows what its branches hide.</summary>
        static Vector4[] Balls(Mesh mesh)
        {
            const int count = 14, rounds = 12;
            Vector3[] corners = mesh.vertices;
            int[] faces = mesh.triangles;
            var points = new List<Vector3>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = corners[faces[i]], b = corners[faces[i + 1]], c = corners[faces[i + 2]];
                // Big faces get more points. The flat snow and the rocks on the ground hide nobody.
                int side = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Vector3.Cross(b - a, c - a).magnitude) / 0.12f), 1, 12);
                for (int u = 0; u <= side; u++)
                    for (int v = 0; v <= side - u; v++)
                    {
                        Vector3 p = a + (b - a) * u / side + (c - a) * v / side;
                        if (p.y > 0.7f) points.Add(p);
                    }
            }
            // Start with points far apart, then move every ball to the middle of the points that are closest to it.
            var middles = new List<Vector3> { points[0] };
            while (middles.Count < count) middles.Add(points.OrderByDescending(p => middles.Min(m => (m - p).sqrMagnitude)).First());
            ILookup<int, Vector3> groups = null;
            for (int round = 0; round < rounds; round++)
            {
                groups = points.ToLookup(p => Enumerable.Range(0, count).OrderBy(i => (middles[i] - p).sqrMagnitude).First());
                if (round == rounds - 1) break;
                for (int i = 0; i < count; i++) if (groups[i].Any()) middles[i] = groups[i].Aggregate(Vector3.zero, (sum, p) => sum + p) / groups[i].Count();
            }
            return Enumerable.Range(0, count).Where(i => groups[i].Any()).Select(i =>
            {
                float[] far = groups[i].Select(p => (p - middles[i]).magnitude).OrderBy(d => d).ToArray();
                return new Vector4(middles[i].x, middles[i].y, middles[i].z, far[(int)((far.Length - 1) * 0.93f)]);
            }).ToArray();
        }
    }
}
