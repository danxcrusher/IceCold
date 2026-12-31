using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the two ice crates of the map. Their shape and picture come from Tools/crate, which reads the detailed
    /// model. Both share one picture and one material, so a map full of crates stays cheap to draw.
    /// </summary>
    static class CrateBuilder
    {
        const string Folder = "Assets/SnowRoyale/Props/Crate/", Prefabs = "Assets/SnowRoyale/Prefabs/";
        static readonly string[] Names = { "Crate", "Crate2" };
        /// <summary>From the foot of one crate to the foot of the next one on top of it, for a crate of size 1.</summary>
        public const float Height = 1.56f;

        [Serializable]
        sealed class Shapes
        {
            public Shape[] kinds;
        }

        [Serializable]
        sealed class Shape
        {
            public float[] pos, nor, uv;
            public int[] tri;
        }

        /// <summary>Two crates with different yetis: each has one on the front and one on the back.</summary>
        public static GameObject[] Crates => Array.ConvertAll(Names, name => AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}.prefab"));

        /// <summary>
        /// The camera always looks north. A crate that would show it a side with mountains gets a quarter turn, so one of
        /// its two yetis is in view. It is square, so it still blocks the same spot.
        /// </summary>
        public static Quaternion ShowYeti(Quaternion turn)
        {
            Vector3 front = turn * Vector3.forward;
            return Mathf.Abs(front.z) >= Mathf.Abs(front.x) ? turn : turn * Quaternion.Euler(0f, 90f, 0f);
        }

        [MenuItem("SnowRoyale/Build Crates")]
        public static void Build()
        {
            Material material = Paint();
            var shapes = JsonUtility.FromJson<Shapes>(AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "Crate.json").text);
            for (int i = 0; i < Names.Length; i++) MakePrefab(Names[i], MakeMesh(Names[i], shapes.kinds[i]), material);
            AssetDatabase.SaveAssets();
            ShardBuilder.Build();
            SwapAll();
        }

        static Material Paint()
        {
            const string picture = Folder + "Crate.png", path = Folder + "Crate.mat";
            var importer = (TextureImporter)AssetImporter.GetAtPath(picture);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 2;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            // A soft shine, like painted ice.
            material.SetFloat("_SpecularHighlights", 1f);
            material.SetColor("_SpecColor", new Color(0.16f, 0.18f, 0.2f));
            material.SetFloat("_Smoothness", 0.45f);
            material.EnableKeyword("_SPECULAR_COLOR");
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

        static void MakePrefab(string name, Mesh mesh, Material material)
        {
            string path = $"{Prefabs}{name}.prefab";
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.On;
            look.lightProbeUsage = LightProbeUsage.Off;
            look.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // As high as the crate itself, because crates stand on top of each other.
            var body = go.AddComponent<BoxCollider>();
            body.size = new Vector3(1.5f, Height, 1.5f);
            body.center = new Vector3(0f, Height * 0.5f, 0f);
            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            MapScenery.MakeCover(path, Folder.TrimEnd('/'));
        }

        /// <summary>Puts a new crate in the place of every crate on the open map. Nothing else moves.</summary>
        static void SwapAll()
        {
            Transform group = GameObject.Find("Crates")?.transform;
            if (group == null) return;
            GameObject[] crates = Crates;
            for (int i = 0; i < group.childCount; i++)
            {
                Transform old = group.GetChild(i);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(crates[i % crates.Length], group);
                made.transform.SetLocalPositionAndRotation(old.localPosition, ShowYeti(old.localRotation));
                made.transform.localScale = old.localScale;
                made.transform.SetSiblingIndex(i);
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(group.gameObject.scene);
            Debug.Log($"SnowRoyale: {group.childCount} crates swapped.");
        }
    }
}
