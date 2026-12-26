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
        const string Prefabs = "Assets/SnowRoyale/Prefabs/", Pack = "Assets/SnowRoyale/Map/Source/SnowyAlpine/Trees/";
        const int ShadowSquares = 9, Around = 12;

        readonly Func<float, float, float> height, slope, ice, rock;
        readonly float half;
        readonly Vector2 valley;
        readonly string made;
        readonly System.Random random = new System.Random(2026);
        /// <summary>Taken spots, sorted into squares of 8 metres so looking for a free one is quick.</summary>
        readonly Dictionary<Vector2Int, List<Vector3>> taken = new();
        readonly List<(Vector3 at, float radius)> shadows = new();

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
            foreach (string name in new[] { "Rock", "Crate", "Tree" }) MakeCover($"{Prefabs}{name}.prefab");
            Scatter(Own("Rock"), 210, 5f, 0.8f, 1.5f, 1.55f, 0.75f, p => Open(p) + rock(p.x, p.y), Group("Rocks"));
            Scatter(Own("Crate"), 190, 6f, 1f, 1f, 1.2f, 0.3f, Open, Group("Crates"));
            Scatter(Own("Tree"), 560, 4f, 0.9f, 1.45f, 1.45f, 0.55f, Woods, Group("Trees"));
            // Heights in metres. The pack's trees are real size, which would hide the fighters from our high camera.
            Transform pines = Group("Snowy Pines");
            Scatter(PackTree("SnowyPineA", 5.2f, 0.4f), 130, 4.2f, 0.85f, 1.25f, 1f, 0.6f, Hills, pines);
            Scatter(PackTree("SnowyPineB", 5f, 0.4f), 120, 4.2f, 0.85f, 1.25f, 1f, 0.6f, Hills, pines);
            Scatter(PackTree("SnowyPineC", 5.4f, 0.4f), 110, 4.2f, 0.85f, 1.2f, 1.1f, 0.6f, Hills, pines);
            Scatter(PackTree("SnowyPineHeavy", 6f, 0.45f), 90, 4.6f, 0.85f, 1.15f, 1.3f, 0.6f, Hills, pines);
            Scatter(PackTree("BareTreeSnowy", 5f, 0.3f), 60, 4.5f, 0.85f, 1.2f, 0.9f, 0.5f, Open, Group("Bare Trees"));
            Scatter(PackTree("BareBush", 1.5f, 0f), 90, 3f, 0.8f, 1.3f, 0.6f, 0.6f, Open, Group("Bushes"));
            DrawShadows(shade);
        }

        void Scatter(GameObject prefab, int count, float spacing, float small, float big, float shadow, float steepest,
            Func<Vector2, float> likes, Transform parent)
        {
            int placed = 0;
            for (int attempt = 0; attempt < count * 60 && placed < count; attempt++)
            {
                var p = new Vector2(Range(-half + 4f, half - 4f), Range(-half + 4f, half - 4f));
                if (Range(0f, 1f) > likes(p) || ice(p.x, p.y) > 0.02f || slope(p.x, p.y) > steepest || Crowded(p, spacing)) continue;
                float scale = Range(small, big);
                var at = new Vector3(p.x, height(p.x, p.y), p.y);
                Remember(p, spacing);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                // Sink it a little, so no gap shows on the downhill side.
                made.transform.SetPositionAndRotation(at + Vector3.down * (0.08f + slope(p.x, p.y) * 0.3f), Quaternion.Euler(0f, Range(0f, 360f), 0f));
                made.transform.localScale = Vector3.one * scale;
                // Our own pieces carry a flat shadow that would cut into hills. It is drawn on the snow below instead.
                var look = made.GetComponent<MeshRenderer>();
                if (look.sharedMaterials.Length > 1) look.sharedMaterials = new[] { look.sharedMaterials[0] };
                shadows.Add((at + new Vector3(0.2f, 0f, -0.18f) * scale, shadow * scale));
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

        /// <summary>Makes a prefab from a tree in the pack, at a size that suits the game.</summary>
        GameObject PackTree(string name, float tall, float trunk)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Pack}{name}.fbx");
            var from = model.GetComponentInChildren<MeshRenderer>();
            Mesh original = from.GetComponent<MeshFilter>().sharedMesh;
            string meshPath = $"{made}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = name };

            // Bake the size and the file's own turn into the points, standing on zero.
            Vector3[] points = Array.ConvertAll(original.vertices, from.transform.TransformPoint);
            Vector3[] normals = Array.ConvertAll(original.normals, from.transform.TransformDirection);
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 p in points) { low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y); }
            float size = tall / (high - low);
            for (int i = 0; i < points.Length; i++) points[i] = (points[i] - Vector3.up * low) * size;
            mesh.Clear();
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = original.uv;
            mesh.triangles = original.triangles;
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, meshPath);
            EditorUtility.SetDirty(mesh);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = from.sharedMaterial;
            look.shadowCastingMode = ShadowCastingMode.Off;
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
            if (trunk > 0f) MakeCover(path);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Measures an object and gives it a see-through material, so it can fade when it covers the player.</summary>
        void MakeCover(string path)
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
            // The snowy trees are pictures of a tree on flat cards, so their corners are empty.
            if (root.GetComponent<MeshRenderer>().sharedMaterials[0].IsKeywordEnabled("_ALPHATEST_ON"))
            {
                bottom *= 0.85f;
                top = bottom * 0.2f;
            }
            if (!root.TryGetComponent(out Cover cover)) cover = root.AddComponent<Cover>();
            var so = new SerializedObject(cover);
            so.FindProperty("ghost").objectReferenceValue = Ghost(root.GetComponent<MeshRenderer>().sharedMaterials[0]);
            so.FindProperty("height").floatValue = tall;
            so.FindProperty("bottomRadius").floatValue = bottom;
            so.FindProperty("topRadius").floatValue = top;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        Material Ghost(Material solid)
        {
            string path = $"{made}/{solid.name}Ghost.mat";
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

        /// <summary>All shadows lie on the snow, joined into a few big pieces so they cost almost nothing to draw.</summary>
        void DrawShadows(Transform parent)
        {
            string path = $"{made}/SceneryShadows.asset";
            AssetDatabase.DeleteAsset(path);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/SnowRoyale/Art/Shadow.mat");
            var squares = new Dictionary<int, (List<Vector3> points, List<int> triangles)>();
            foreach ((Vector3 at, float radius) in shadows)
            {
                int sx = Mathf.Clamp((int)((at.x + half) / (half * 2f) * ShadowSquares), 0, ShadowSquares - 1);
                int sz = Mathf.Clamp((int)((at.z + half) / (half * 2f) * ShadowSquares), 0, ShadowSquares - 1);
                if (!squares.TryGetValue(sz * ShadowSquares + sx, out var square))
                    squares[sz * ShadowSquares + sx] = square = (new List<Vector3>(), new List<int>());
                Vector3 Lay(float x, float z) => new Vector3(x, height(x, z) + 0.09f, z);
                int first = square.points.Count;
                square.points.Add(Lay(at.x, at.z));
                for (int ring = 1; ring <= 2; ring++)
                    for (int i = 0; i < Around; i++)
                    {
                        float a = i * Mathf.PI * 2f / Around;
                        square.points.Add(Lay(at.x + Mathf.Cos(a) * radius * ring * 0.5f, at.z + Mathf.Sin(a) * radius * ring * 0.5f));
                    }
                for (int i = 0; i < Around; i++)
                {
                    int a = first + 1 + i, b = first + 1 + (i + 1) % Around, c = a + Around, d = b + Around;
                    square.triangles.AddRange(new[] { first, b, a, a, b, c, b, d, c });
                }
            }
            bool made1 = false;
            foreach (var pair in squares)
            {
                var mesh = new Mesh { name = $"Shadows {pair.Key}" };
                mesh.SetVertices(pair.Value.points);
                mesh.SetTriangles(pair.Value.triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                if (made1) AssetDatabase.AddObjectToAsset(mesh, path);
                else AssetDatabase.CreateAsset(mesh, path);
                made1 = true;
                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var look = go.AddComponent<MeshRenderer>();
                look.sharedMaterial = material;
                look.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
