using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Paints the shadows for devices that are too slow for real ones. Every kind of thing is turned eight ways and
    /// flattened along the sunlight, which gives its true shape. All shapes share one picture, and the shadows are laid
    /// on the hills and joined into big pieces, so they cost almost nothing to draw.
    /// </summary>
    static class ShadowBuilder
    {
        const string Folder = "Assets/SnowRoyale/Light/", MeshPath = "Assets/SnowRoyale/Map/Made/SceneryShadows.asset";
        const string FighterPath = "Assets/SnowRoyale/Characters/Yeti/FighterShadow.asset";
        const int Tile = 128, Across = 16, Down = 5, Finer = 3, Turns = 8, Squares = 9;
        const float Lift = 0.09f;

        /// <summary>One shape: where it is in the picture, and which part of the ground it covers, in metres along (Y) and across (X) the light.</summary>
        sealed class Shape
        {
            public Vector2Int cell;
            public Vector2 low, high;
        }

        static Vector3 light;
        static Vector2 along, across;
        static float[] picture;
        static int used;
        static Dictionary<(Mesh, int), Shape> shapes;

        [MenuItem("SnowRoyale/Paint Shadows")]
        public static void Build()
        {
            MapBuilder.LoadLand();
            Transform map = GameObject.Find("Map").transform;
            Lay(map.Find("Scenery"), map.Find("Shadows"), MapBuilder.Height, MapBuilder.MapHalf);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
        }

        /// <summary>Things that stand on the snow get a shadow on it. Nothing in the scenery itself is changed.</summary>
        public static void Lay(Transform scenery, Transform parent, Func<float, float, float> height, float half)
        {
            light = LightBuilder.SunTurn * Vector3.forward;
            along = new Vector2(light.x, light.z).normalized;
            across = new Vector2(along.y, -along.x);
            picture = new float[Tile * Across * Tile * Down];
            used = 0;
            shapes = new Dictionary<(Mesh, int), Shape>();
            while (parent.childCount > 0) Object.DestroyImmediate(parent.GetChild(0).gameObject);
            Material material = Paint();

            var squares = new Dictionary<int, (List<Vector3> points, List<Vector4> uv, List<int> triangles)>();
            var breakable = new List<(int square, int first, int count, Vector3 foot)>();
            foreach (MeshRenderer thing in scenery.GetComponentsInChildren<MeshRenderer>())
            {
                Vector3 foot = thing.transform.position;
                float size = thing.transform.lossyScale.x;
                bool breaks = thing.TryGetComponent(out Breakable kind), box = breaks && !kind.tree;
                Vector3 stands = foot;
                // A crate on top of others: follow the light down to the snow. The shadow has the same shape there.
                float above = foot.y - height(foot.x, foot.z);
                if (above > 1f)
                {
                    foot += light * (above / -light.y);
                    foot.y = height(foot.x, foot.z);
                }
                // Twisty trees stand on a wide plate of snow, which would only make a round blob.
                bool plate = thing.transform.parent.name == "Twisty Trees";
                Shape shape = Find(thing.GetComponent<MeshFilter>().sharedMesh, thing.transform.eulerAngles.y, box ? 90f : 360f, plate);
                int key = Slot(foot.z) * Squares + Slot(foot.x);
                int Slot(float at) => Mathf.Clamp((int)((at + half) / (half * 2f) * Squares), 0, Squares - 1);
                if (!squares.TryGetValue(key, out var square)) squares[key] = square = (new List<Vector3>(), new List<Vector4>(), new List<int>());

                Vector2 wide = (shape.high - shape.low) * size;
                int nx = Mathf.Clamp(Mathf.CeilToInt(wide.x / 1.1f), 2, 9), ny = Mathf.Clamp(Mathf.CeilToInt(wide.y / 1.1f), 2, 13);
                int first = square.points.Count;
                // Uphill the light arrives early and the shadow is shorter, downhill it is longer. So go a little further.
                float longer = 1.25f;
                for (int y = 0; y <= ny; y++)
                    for (int x = 0; x <= nx; x++)
                    {
                        float a = Mathf.Lerp(shape.low.x, shape.high.x, (float)x / nx), b = Mathf.Lerp(shape.low.y, shape.high.y * longer, (float)y / ny);
                        Vector2 flat = (across * a + along * b) * size;
                        var at = new Vector3(foot.x + flat.x, 0f, foot.z + flat.y);
                        at.y = height(at.x, at.z);
                        // Follow the light through this point down to the level of the foot, and look the shape up there.
                        float further = (at.y - foot.y) / size * (new Vector2(light.x, light.z).magnitude / -light.y);
                        square.points.Add(at + Vector3.up * Lift);
                        square.uv.Add(Look(shape, new Vector2(a, b + further)));
                    }
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        int a = first + y * (nx + 1) + x, c = a + nx + 1;
                        square.triangles.AddRange(new[] { a, c, c + 1, a, c + 1, a + 1 });
                    }
                if (breaks) breakable.Add((key, first, square.points.Count - first, stands));
            }

            AssetDatabase.DeleteAsset(MeshPath);
            var pieces = new Dictionary<int, MeshFilter>();
            foreach (var pair in squares)
            {
                var mesh = new Mesh { name = $"Shadows {pair.Key}" };
                mesh.SetVertices(pair.Value.points);
                mesh.SetUVs(0, pair.Value.uv);
                mesh.SetTriangles(pair.Value.triangles, 0);
                mesh.RecalculateBounds();
                if (pieces.Count > 0) AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                else AssetDatabase.CreateAsset(mesh, MeshPath);
                var go = new GameObject(mesh.name) { layer = MapBuilder.OnGround };
                go.transform.SetParent(parent, false);
                pieces[pair.Key] = go.AddComponent<MeshFilter>();
                pieces[pair.Key].sharedMesh = mesh;
                Flat(go.AddComponent<MeshRenderer>(), material);
            }
            if (!parent.TryGetComponent(out SceneryShadows list)) list = parent.gameObject.AddComponent<SceneryShadows>();
            list.spots = breakable.Select(b => new SceneryShadows.Spot { foot = b.foot, piece = pieces[b.square], first = b.first, count = b.count }).ToArray();
            EditorUtility.SetDirty(list);
            // Whoever breaks crates has to know the list.
            ShardBuilder.PlaceInScene();

            Fighters(material);
            Save();
            AssetDatabase.SaveAssets();
        }

        static void Flat(MeshRenderer look, Material material)
        {
            look.sharedMaterials = new[] { material };
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            look.lightProbeUsage = LightProbeUsage.Off;
        }

        /// <summary>Where a point is in its shape (0 to 1, or outside of it), and which cell of the picture that shape has.</summary>
        static Vector4 Look(Shape shape, Vector2 at)
        {
            Vector2 inside = (at - shape.low) / (shape.high - shape.low);
            return new Vector4(inside.x, inside.y, shape.cell.x, shape.cell.y);
        }

        static Shape Find(Mesh mesh, float turn, float same, bool plate)
        {
            float step = same / Turns;
            int n = Mathf.RoundToInt(Mathf.Repeat(turn, same) / step) % Turns;
            if (!shapes.TryGetValue((mesh, n), out Shape shape))
                shapes[(mesh, n)] = shape = Draw(mesh.vertices, mesh.triangles, Matrix4x4.Rotate(Quaternion.Euler(0f, n * step, 0f)), plate);
            return shape;
        }

        /// <summary>Flattens a model along the light onto level ground and fills its triangles in.</summary>
        /// <param name="plate">Leaves out what is low and far from the middle, so only the trunk is left there.</param>
        static Shape Draw(Vector3[] points, int[] triangles, Matrix4x4 place, bool plate = false)
        {
            if (plate)
            {
                bool Plate(Vector3 p) => p.y < 0.9f && new Vector2(p.x, p.z).magnitude > 0.6f;
                int[] all = triangles;
                triangles = Enumerable.Range(0, all.Length / 3).Where(t => !Enumerable.Range(0, 3).Any(k => Plate(points[all[t * 3 + k]])))
                    .SelectMany(t => new[] { all[t * 3], all[t * 3 + 1], all[t * 3 + 2] }).ToArray();
            }
            var flat = new Vector2[points.Length];
            var under = new bool[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = place.MultiplyPoint3x4(points[i]);
                under[i] = p.y < 0.02f;
                p += light * (Mathf.Max(0f, p.y) / -light.y);
                flat[i] = new Vector2(p.x * across.x + p.z * across.y, p.x * along.x + p.z * along.y);
            }
            Vector2 low = Vector2.one * 999f, high = -low;
            for (int i = 0; i < triangles.Length; i++)
            {
                int first = i / 3 * 3;
                if (under[triangles[first]] && under[triangles[first + 1]] && under[triangles[first + 2]]) continue;
                low = Vector2.Min(low, flat[triangles[i]]);
                high = Vector2.Max(high, flat[triangles[i]]);
            }
            // Room for the soft edge.
            low -= Vector2.one * 0.22f;
            high += Vector2.one * 0.22f;

            const int side = Tile * Finer;
            var fine = new float[side * side];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                if (under[triangles[t]] && under[triangles[t + 1]] && under[triangles[t + 2]]) continue;
                Vector2 In(int i) => (flat[triangles[t + i]] - low) / (high - low) * side;
                Vector2 a = In(0), b = In(1), c = In(2);
                float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                if (Mathf.Abs(area) < 1e-4f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(side - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(side - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float u = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area, v = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area;
                        if (u >= -0.01f && v >= -0.01f && u + v <= 1.01f) fine[y * side + x] = 1f;
                    }
            }
            // A soft edge about six centimetres wide, whatever the size of the thing.
            Blur(fine, side, Mathf.Clamp(Mathf.RoundToInt(0.06f / (high.x - low.x) * side), 1, 12), 1);
            Blur(fine, side, Mathf.Clamp(Mathf.RoundToInt(0.06f / (high.y - low.y) * side), 1, 12), side);

            var cell = new Vector2Int(used % Across, used / Across);
            used++;
            if (cell.y >= Down) throw new InvalidOperationException("The shadow picture is full.");
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    // The shader stops at this empty rim, so no shape shows anything of its neighbour.
                    if (x < 3 || y < 3 || x > Tile - 4 || y > Tile - 4) continue;
                    float sum = 0f;
                    for (int k = 0; k < Finer * Finer; k++) sum += fine[(y * Finer + k / Finer) * side + x * Finer + k % Finer];
                    picture[(cell.y * Tile + y) * Tile * Across + cell.x * Tile + x] = sum / (Finer * Finer);
                }
            return new Shape { cell = cell, low = low, high = high };
        }

        static void Blur(float[] values, int side, int reach, int step)
        {
            int other = step == 1 ? side : 1;
            var line = new float[side];
            for (int pass = 0; pass < 2; pass++)
                for (int row = 0; row < side; row++)
                {
                    for (int i = 0; i < side; i++) line[i] = values[row * other + i * step];
                    float sum = 0f;
                    for (int i = -reach; i < side; i++)
                    {
                        if (i + reach < side) sum += line[i + reach];
                        if (i - reach - 1 >= 0) sum -= line[i - reach - 1];
                        if (i >= 0) values[row * other + i * step] = sum / (reach * 2 + 1);
                    }
                }
        }

        /// <summary>The yeti's own shape, holding a gun. It moves with the fighter, but always points away from the sun.</summary>
        static void Fighters(Material material)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SnowRoyale/Prefabs/Player.prefab"));
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 35f, 0f));
            var yeti = root.GetComponentInChildren<YetiModel>();
            var clip = AssetDatabase.FindAssets("YetiAim t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).First(c => c != null);
            clip.SampleAnimation(yeti.gameObject, 0f);
            var skin = yeti.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            Shape shape = Draw(baked.vertices, baked.triangles, skin.transform.localToWorldMatrix);
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(root);

            // Forward is the way the light goes, see YetiModel.
            var mesh = new Mesh { name = "FighterShadow" };
            mesh.vertices = new[] { new Vector3(shape.low.x, 0f, shape.low.y), new Vector3(shape.low.x, 0f, shape.high.y), new Vector3(shape.high.x, 0f, shape.high.y), new Vector3(shape.high.x, 0f, shape.low.y) };
            mesh.SetUVs(0, mesh.vertices.Select(p => Look(shape, new Vector2(p.x, p.z))).ToArray());
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(FighterPath);
            if (old == null) AssetDatabase.CreateAsset(old = mesh, FighterPath);
            else { old.Clear(); EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); }
            foreach (string name in new[] { "Player", "Bot" })
            {
                string path = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject prefab = PrefabUtility.LoadPrefabContents(path);
                Transform shadow = prefab.transform.Find("Visual/Shadow");
                shadow.GetComponent<MeshFilter>().sharedMesh = old;
                Flat(shadow.GetComponent<MeshRenderer>(), material);
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
                PrefabUtility.UnloadPrefabContents(prefab);
            }
        }

        static Material Paint()
        {
            string path = Folder + "PaintedShadow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Folder + "PaintedShadow.shader"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Save()
        {
            string path = Folder + "ShadowShapes.png";
            var texture = new Texture2D(Tile * Across, Tile * Down, TextureFormat.R8, false, true);
            texture.SetPixelData(picture.Select(p => (byte)(Mathf.Clamp01(p) * 255f)).ToArray(), 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.SingleChannel;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            importer.SetTextureSettings(settings);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            Material material = Paint();
            material.SetVector("_Grid", new Vector4(Across, Down, 1.5f / Tile, 0f));
            material.SetTexture("_Shapes", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            EditorUtility.SetDirty(material);
        }
    }
}
