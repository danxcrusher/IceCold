using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>Makes the ice that the guns shoot: long shards for bullets, spiky balls for grenades, and the splinters.</summary>
    static class IceShotBuilder
    {
        const string Folder = "Assets/SnowRoyale/Light/", Prefabs = "Assets/SnowRoyale/Prefabs/";

        [MenuItem("SnowRoyale/Build Ice Shots")]
        public static void Build()
        {
            Material ice = Ice("IceShot", new Color(0f, 0.07f, 0.6f), new Color(0.03f, 0.5f, 1.8f));
            Mesh shard = Keep("IceBullet", Shard()), ball = Keep("IceBall", Ball()), splinter = Keep("IceSplinter", Splinter());

            Edit(Prefabs + "Bullet.prefab", "Bullet", shard, ice, null);
            Edit(Prefabs + "Grenade.prefab", "Grenade", ball, ice, trail =>
            {
                trail.startColor = new Color(0.35f, 0.75f, 1f);
                trail.endColor = new Color(0.7f, 0.9f, 1f);
            });

            var match = Object.FindAnyObjectByType<MatchManager>();
            if (match == null) return;
            var spray = match.GetComponentInChildren<IceSpray>();
            if (spray == null)
            {
                spray = new GameObject("Ice Spray").AddComponent<IceSpray>();
                spray.transform.SetParent(match.transform, false);
            }
            Set(spray, ("splinter", splinter), ("ice", ice), ("frost", AssetDatabase.LoadAssetAtPath<Material>(Folder + "Glow.mat")));
            Set(match.GetComponentInChildren<GrenadeSystem>(), ("shard", splinter), ("ice", ice));
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
        }

        static void Set(Object target, params (string name, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach ((string name, Object value) in fields) so.FindProperty(name).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Edit(string path, string part, Mesh mesh, Material material, System.Action<TrailRenderer> trail)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            MeshRenderer look = root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == part);
            look.sharedMaterial = material;
            look.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (trail != null) trail(root.GetComponentInChildren<TrailRenderer>(true));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static Material Ice(string name, Color deep, Color bright)
        {
            string path = $"{Folder}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("SnowRoyale/Ice Shard"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_Deep", deep);
            material.SetColor("_Bright", bright);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh Keep(string name, List<Vector3> corners)
        {
            string path = $"{Folder}{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(corners);
            // White, or shaders that multiply with the colour of the corners would show black.
            mesh.SetColors(Enumerable.Repeat(new Color32(255, 255, 255, 255), corners.Count).ToList());
            mesh.SetTriangles(Enumerable.Range(0, corners.Count).ToList(), 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>A crystal with a point at both ends. Every side is flat.</summary>
        static void Crystal(List<Vector3> corners, Vector3 back, Vector3 front, float widest, float radius, int sides, float twist)
        {
            Vector3 way = front - back;
            Quaternion turn = Quaternion.LookRotation(way);
            Vector3 middle = back + way * widest;
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = middle + turn * Around(i, sides, radius, twist), b = middle + turn * Around(i + 1, sides, radius, twist);
                corners.AddRange(new[] { front, a, b, back, b, a });
            }
        }

        /// <summary>Not perfectly round, like real ice.</summary>
        static Vector3 Around(int i, int sides, float radius, float twist)
        {
            float a = Mathf.PI * 2f * (i % sides) / sides + twist;
            return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius * (i % sides % 2 == 0 ? 1f : 0.78f));
        }

        static List<Vector3> Shard()
        {
            var corners = new List<Vector3>();
            Crystal(corners, new Vector3(0f, 0f, -0.75f), new Vector3(0f, 0f, 0.42f), 0.72f, 0.12f, 6, 0.3f);
            Crystal(corners, new Vector3(0.13f, 0.04f, -0.5f), new Vector3(0.05f, 0.02f, 0.16f), 0.65f, 0.05f, 4, 0f);
            Crystal(corners, new Vector3(-0.12f, 0.06f, -0.62f), new Vector3(-0.05f, 0.02f, 0.02f), 0.6f, 0.045f, 4, 0.6f);
            Crystal(corners, new Vector3(0f, -0.1f, -0.42f), new Vector3(0f, -0.04f, 0.12f), 0.6f, 0.04f, 4, 1f);
            for (int i = 0; i < corners.Count; i++) corners[i] *= 1.45f;
            return corners;
        }

        static List<Vector3> Ball()
        {
            var corners = new List<Vector3>();
            const int spikes = 16;
            for (int i = 0; i < spikes; i++)
            {
                // Evenly spread over a ball.
                float y = 1f - 2f * (i + 0.5f) / spikes, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                var way = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Crystal(corners, way * -0.05f, way * (i % 3 == 0 ? 0.38f : 0.29f), 0.55f, 0.11f, 5, i);
            }
            return corners;
        }

        static List<Vector3> Splinter()
        {
            var corners = new List<Vector3>();
            Crystal(corners, new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.5f), 0.6f, 0.24f, 4, 0.4f);
            return corners;
        }
    }
}
