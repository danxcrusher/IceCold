using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SnowRoyale.EditorTools
{
    /// <summary>Scatters trees, rocks and crates over the big map. The same number always gives the same map.</summary>
    sealed class MapScenery
    {
        const string Prefabs = "Assets/SnowRoyale/Prefabs/";

        readonly Func<float, float, float> height, slope, ice, rock;
        readonly float half;
        readonly Vector2 valley;
        readonly string made;
        readonly System.Random random = new System.Random(2026);
        /// <summary>Taken spots, sorted into squares of 8 metres so looking for a free one is quick.</summary>
        readonly Dictionary<Vector2Int, List<Vector3>> taken = new();

        public MapScenery(Func<float, float, float> height, Func<float, float, float> slope, Func<float, float, float> ice,
            Func<float, float, float> rock, float half, Vector2 valley, string made)
        {
            this.height = height;
            this.slope = slope;
            this.ice = ice;
            this.rock = rock;
            this.half = half;
            this.valley = valley;
            this.made = made;
        }

        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);

        public void Place(Transform scenery, Transform shade)
        {
            Transform Group(string name)
            {
                Transform t = new GameObject(name).transform;
                t.SetParent(scenery, false);
                return t;
            }

            // Forests grow in patches, with open snow between them for fighting.
            float Forest(Vector2 p) => Mathf.PerlinNoise(p.x * 0.017f + 31f, p.y * 0.017f + 57f);
            float Woods(Vector2 p) => Mathf.Clamp01((Forest(p) - 0.42f) * 4f) + 0.05f;
            float Open(Vector2 p) => Mathf.Clamp01((0.62f - Forest(p)) * 3f) + 0.15f;
            float Hills(Vector2 p) => Woods(p) * Mathf.Clamp01(((p - valley).magnitude - 90f) / 60f);

            GameObject Own(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}{name}.prefab");
            MakeCover($"{Prefabs}Rock.prefab", made);
            Scatter(Own("Rock"), 210, 5f, 0.8f, 1.5f, 0.75f, p => Open(p) + rock(p.x, p.y), Group("Rocks"));
            GameObject[] crates = CrateBuilder.Crates;
            Scatter(crates[0], 190, 6f, 1f, 1f, 0.3f, Open, Group("Crates"), crates[1]);
            // One tree in many sizes, all turned differently. Real trees are taller, but they would hide the fighters.
            GameObject tree = Plant("SnowTree", TreeBuilder.Tree, 0.4f), bush = Plant("SnowBush", TreeBuilder.Bush, 0f);
            Transform trees = Group("Trees");
            Scatter(tree, 560, 4f, 0.7f, 1.05f, 0.55f, Woods, trees);
            Scatter(tree, 450, 4.3f, 0.95f, 1.35f, 0.6f, Hills, trees);
            Scatter(tree, 60, 4.5f, 0.9f, 1.25f, 0.5f, Open, trees);
            Scatter(bush, 90, 3f, 0.8f, 1.3f, 0.6f, Open, Group("Bushes"));
            // The newer trees come last, so everything above stays where it always was.
            Scatter(NewTreeBuilder.Pine, 200, 4.3f, 0.8f, 1.2f, 0.55f, Woods, trees);
            Transform twisty = Group("Twisty Trees");
            foreach (GameObject kind in NewTreeBuilder.Twisty) Scatter(kind, 70, 6f, 0.9f, 1.15f, 0.22f, Open, twisty, leans: true);
            ShadowBuilder.Lay(scenery, shade, height, half);
        }

        void Scatter(GameObject prefab, int count, float spacing, float small, float big, float steepest,
            Func<Vector2, float> likes, Transform parent, GameObject everySecond = null, bool leans = false)
        {
            int placed = 0;
            for (int attempt = 0; attempt < count * 60 && placed < count; attempt++)
            {
                var p = new Vector2(Range(-half + 4f, half - 4f), Range(-half + 4f, half - 4f));
                if (Range(0f, 1f) > likes(p) || ice(p.x, p.y) > 0.02f || slope(p.x, p.y) > steepest || Crowded(p, spacing)) continue;
                float scale = Range(small, big);
                var at = new Vector3(p.x, height(p.x, p.y), p.y);
                Remember(p, spacing);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(everySecond != null && placed % 2 == 1 ? everySecond : prefab, parent);
                // Sink it a little, so no gap shows on the downhill side.
                made.transform.SetPositionAndRotation(at + Vector3.down * (0.08f + slope(p.x, p.y) * 0.3f), Quaternion.Euler(0f, Range(0f, 360f), 0f));
                if (leans)
                {
                    // It stands on a wide flat piece of snow, which has to lie on the hill.
                    var up = new Vector3(height(p.x - 1f, p.y) - height(p.x + 1f, p.y), 2f, height(p.x, p.y - 1f) - height(p.x, p.y + 1f));
                    made.transform.SetPositionAndRotation(at + Vector3.down * 0.3f, Quaternion.FromToRotation(Vector3.up, up) * made.transform.rotation);
                }
                if (everySecond != null) made.transform.rotation = CrateBuilder.ShowYeti(made.transform.rotation);
                made.transform.localScale = Vector3.one * scale;
                // Our own pieces carry a flat shadow that would cut into hills. It is drawn on the snow below instead.
                var look = made.GetComponent<MeshRenderer>();
                look.shadowCastingMode = ShadowCastingMode.On;
                look.receiveShadows = true;
                if (look.sharedMaterials.Length > 1) look.sharedMaterials = new[] { look.sharedMaterials[0] };
                placed++;
            }
            if (placed < count) Debug.LogWarning($"SnowRoyale: only {placed} of {count} {prefab.name} fitted on the map.");
        }

        static Vector2Int Square(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / 8f), Mathf.FloorToInt(p.y / 8f));

        bool Crowded(Vector2 p, float spacing)
        {
            Vector2Int s = Square(p);
            for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    if (!taken.TryGetValue(s + new Vector2Int(x, z), out List<Vector3> near)) continue;
                    foreach (Vector3 t in near)
                    {
                        float need = (spacing + t.z) * 0.5f;
                        if ((new Vector2(t.x, t.y) - p).sqrMagnitude < need * need) return true;
                    }
                }
            return false;
        }

        void Remember(Vector2 p, float spacing)
        {
            Vector2Int s = Square(p);
            if (!taken.TryGetValue(s, out List<Vector3> near)) taken[s] = near = new List<Vector3>();
            near.Add(new Vector3(p.x, p.y, spacing));
        }

        /// <summary>Makes the prefab of a tree, or of a bush, which has no trunk: fighters can walk through it.</summary>
        GameObject Plant(string name, Mesh mesh, float trunk)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = TreeBuilder.Material;
            look.shadowCastingMode = ShadowCastingMode.On;
            if (trunk > 0f)
            {
                var body = go.AddComponent<CapsuleCollider>();
                body.radius = trunk;
                body.height = 4f;
                body.center = new Vector3(0f, 1.6f, 0f);
            }
            string path = $"{Prefabs}{name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            // Only things with a trunk are big enough to hide behind.
            if (trunk > 0f)
            {
                MakeCover(path, made);
                // A white tree over a white yeti hides it even when see-through, so this one turns into green glass.
                Material ghost = Ghost(TreeBuilder.Material, made);
                ghost.SetColor("_BaseColor", new Color(0.35f, 0.55f, 0.47f));
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Measures an object and gives it a see-through material, so it can fade when it covers the player.</summary>
        internal static void MakeCover(string path, string folder)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Mesh mesh = root.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] points = mesh.vertices;
            float tall = 0f, bottom = 0f, top = 0f;
            int[] body = mesh.GetTriangles(0);
            foreach (int i in body) tall = Mathf.Max(tall, points[i].y);
            foreach (int i in body)
            {
                float wide = new Vector2(points[i].x, points[i].z).magnitude;
                if (points[i].y < tall * 0.5f) bottom = Mathf.Max(bottom, wide);
                if (points[i].y > tall * 0.8f) top = Mathf.Max(top, wide);
            }
            if (!root.TryGetComponent(out Cover cover)) cover = root.AddComponent<Cover>();
            var so = new SerializedObject(cover);
            so.FindProperty("ghost").objectReferenceValue = Ghost(root.GetComponent<MeshRenderer>().sharedMaterials[0], folder);
            so.FindProperty("height").floatValue = tall;
            so.FindProperty("bottomRadius").floatValue = bottom;
            so.FindProperty("topRadius").floatValue = top;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static Material Ghost(Material solid, string folder)
        {
            string path = $"{folder}/{solid.name}Ghost.mat";
            var ghost = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = ghost == null;
            if (isNew) ghost = new Material(solid);
            else ghost.CopyPropertiesFromMaterial(solid);
            // Saved first, because Unity tidies up a new material and would undo some of the settings below.
            if (isNew) AssetDatabase.CreateAsset(ghost, path);
            EditorUtility.SetDirty(ghost);
            ghost.SetFloat("_Surface", 1f);
            ghost.SetFloat("_Blend", 0f);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            ghost.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            // Still blocks what is behind its own front, or every branch would show through the others.
            ghost.SetFloat("_ZWrite", 1f);
            ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghost.SetOverrideTag("RenderType", "Transparent");
            // Drawn after the shadows on the snow, so those can be seen through it.
            ghost.SetFloat("_QueueOffset", 50f);
            ghost.renderQueue = (int)RenderQueue.Transparent + 50;
            return ghost;
        }
    }
}
