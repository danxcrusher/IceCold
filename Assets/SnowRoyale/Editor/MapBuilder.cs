using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Merges the two snow maps into one big map and puts it in the Arena scene. The mountain ring and the look
    /// come from the Rodin terrain. The hills, rocks and frozen lake come from Snowy Alpine, without its roads.
    /// Safe to run again: it replaces the map it made before.
    /// </summary>
    public static class MapBuilder
    {
        const string Folder = "Assets/SnowRoyale/Map", Made = Folder + "/Made", Source = Folder + "/Source";
        const string Rodin = Source + "/RodinTerrain/Terrain", Alpine = Source + "/SnowyAlpine/";
        const string ScenePath = "Assets/SnowRoyale/Scenes/Arena.unity";

        /// <summary>540 metres across: 90 seconds at a yeti's 6 metres a second.</summary>
        const float MapHalf = 270f;
        const float Around = 300f;
        const float Cell = 2f;
        const int Size = 301, Chunks = 10, ChunkCells = 30;
        const int Photo = 2048;

        const float MountainTop = 24f, HillTop = 15f, Steepest = 0.8f, EdgeCliff = 11f;
        static readonly Vector2 Valley = new Vector2(-14f, 6f);
        const float LakeLength = 150f;

        static float[] land;
        static float[] rock;
        static float[] ice;

        [MenuItem("SnowRoyale/Build Big Map")]
        public static void Build()
        {
            BuildGround();
            PlaceInScene();
        }

        // ---------- Shape and picture ----------

        /// <summary>Slow part: reads both maps, then saves the heights, the picture and the ground pieces.</summary>
        public static void BuildGround()
        {
            if (!AssetDatabase.IsValidFolder(Made)) AssetDatabase.CreateFolder(Folder, "Made");
            UnityEngine.SceneManagement.Scene studio = EditorSceneManager.NewPreviewScene();
            try
            {
                Color32[] rodinPhoto, alpinePhoto, icePhoto;
                float[] mountains, hills;

                // The Rodin map, stretched over the whole area.
                GameObject model = Put(studio, Rodin + ".fbx");
                Bounds b = model.GetComponentInChildren<Renderer>().bounds;
                Fit(model, b, new Vector3(Around * 2.05f / b.size.x, Around * 2f / b.size.x, Around * 2.05f / b.size.z));
                Paint(model, AssetDatabase.LoadAssetAtPath<Texture2D>(Rodin + ".png"));
                rodinPhoto = TakePhoto(studio, Vector2.zero, Around, Photo, Color.white);
                Color32[] snowClose = TakePhoto(studio, new Vector2(205f, 40f), 55f, 512, Color.white);
                Color32[] rockClose = TakePhoto(studio, new Vector2(8f, -190f), 40f, 512, Color.white);
                mountains = Heights(studio, model);
                Object.DestroyImmediate(model);

                // The Alpine map, once for its hills and once more just for the lake.
                model = Put(studio, Alpine + "SnowyTerrain.fbx");
                b = model.GetComponentInChildren<Renderer>().bounds;
                Fit(model, b, new Vector3(Around * 2.02f / b.size.x, 0.6f, Around * 2.02f / b.size.z));
                var renderer = model.GetComponentInChildren<MeshRenderer>();
                Material[] real = renderer.sharedMaterials.Select(Flat).ToArray();
                // Dirt, walls and road edges only ever stood beside the old roads, so just the wild rocks are kept.
                var gone = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                gone.SetColor("_BaseColor", Color.white);
                renderer.sharedMaterials = real.Select(m => m.name is "SnowRocks" or "SnowCliff" ? m : gone).ToArray();
                alpinePhoto = TakePhoto(studio, Vector2.zero, Around, Photo, Color.clear);
                hills = Heights(studio, model);

                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                int lake = System.Array.FindIndex(real, m => m.name == "Ice");
                Vector3[] points = mesh.vertices;
                var lakeBounds = new Bounds();
                bool first = true;
                foreach (int i in mesh.GetTriangles(lake))
                {
                    Vector3 p = renderer.transform.TransformPoint(points[i]);
                    if (first) lakeBounds = new Bounds(p, Vector3.zero);
                    first = false;
                    lakeBounds.Encapsulate(p);
                }
                // Photograph only the ice, framed so that it lands in the valley at the right size.
                float zoom = lakeBounds.size.z / LakeLength;
                var hidden = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                hidden.SetColor("_BaseColor", Color.magenta);
                renderer.sharedMaterials = real.Select(m => m.name == "Ice" ? m : hidden).ToArray();
                var from = new Vector2(lakeBounds.center.x, lakeBounds.center.z) - Valley * zoom;
                icePhoto = TakePhoto(studio, from, Around * zoom, Photo, Color.magenta);
                Object.DestroyImmediate(model);

                icePhoto = CleanLake(icePhoto);
                Shape(mountains, hills, icePhoto, rodinPhoto);
                SavePicture(rodinPhoto, alpinePhoto, icePhoto);
                SaveClose("SnowClose", snowClose);
                SaveClose("RockClose", rockClose);
            }
            finally { EditorSceneManager.ClosePreviewScene(studio); }

            float highest = land.Max();
            var bytes = new byte[Size * Size * 2];
            for (int i = 0; i < land.Length; i++)
            {
                int value = Mathf.RoundToInt(land[i] / highest * 65535f);
                bytes[i * 2] = (byte)value;
                bytes[i * 2 + 1] = (byte)(value >> 8);
            }
            File.WriteAllBytes($"{Made}/Heights.bytes", bytes);
            File.WriteAllText($"{Made}/Highest.txt", highest.ToString(System.Globalization.CultureInfo.InvariantCulture));
            AssetDatabase.Refresh();
            SavePieces();
        }

        static GameObject Put(UnityEngine.SceneManagement.Scene studio, string path)
        {
            var made = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            EditorSceneManager.MoveGameObjectToScene(made, studio);
            return made;
        }

        /// <summary>Stretches the map and centres it on zero.</summary>
        static void Fit(GameObject model, Bounds b, Vector3 stretch)
        {
            var frame = new GameObject("Frame");
            EditorSceneManager.MoveGameObjectToScene(frame, model.scene);
            model.transform.SetParent(frame.transform, true);
            model.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            frame.transform.localScale = stretch;
        }

        static void Paint(GameObject model, Texture2D picture)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetTexture("_BaseMap", picture);
            model.GetComponentInChildren<Renderer>().sharedMaterial = material;
        }

        /// <summary>The same picture without any light on it, because the game adds its own light.</summary>
        static Material Flat(Material from)
        {
            var flat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = from.name };
            flat.SetTexture("_BaseMap", from.GetTexture("_BaseMap"));
            flat.SetTextureScale("_BaseMap", from.GetTextureScale("_BaseMap"));
            return flat;
        }

        /// <summary>A picture from straight above. Right is east, up is north.</summary>
        static Color32[] TakePhoto(UnityEngine.SceneManagement.Scene studio, Vector2 middle, float half, int pixels, Color empty)
        {
            var go = new GameObject("Camera");
            EditorSceneManager.MoveGameObjectToScene(go, studio);
            var camera = go.AddComponent<Camera>();
            camera.scene = studio;
            camera.orthographic = true;
            camera.orthographicSize = half;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = empty;
            camera.farClipPlane = 1000f;
            camera.transform.SetPositionAndRotation(new Vector3(middle.x, 500f, middle.y), Quaternion.Euler(90f, 0f, 0f));
            var target = new RenderTexture(pixels, pixels, 24);
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            var photo = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false);
            photo.ReadPixels(new Rect(0, 0, pixels, pixels), 0, 0);
            RenderTexture.active = null;
            Color32[] result = photo.GetPixels32();
            Object.DestroyImmediate(photo);
            Object.DestroyImmediate(go);
            target.Release();
            return result;
        }

        /// <summary>Feels the height of a map at every grid point. Holes, such as the old roads, are filled in smoothly.</summary>
        static float[] Heights(UnityEngine.SceneManagement.Scene studio, GameObject model)
        {
            var filter = model.GetComponentInChildren<MeshFilter>();
            Mesh mesh = filter.sharedMesh;
            Vector3[] points = mesh.vertices.Select(filter.transform.TransformPoint).ToArray();
            int[] triangles = mesh.triangles;
            var found = new float[Size * Size];
            System.Array.Fill(found, float.NaN);
            // Drop every triangle onto the grid and keep the highest one.
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                if (Mathf.Abs(area) < 1e-7f) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) + Around) / Cell));
                int x1 = Mathf.Min(Size - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + Around) / Cell));
                int z0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) + Around) / Cell));
                int z1 = Mathf.Min(Size - 1, Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + Around) / Cell));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x * Cell - Around, pz = z * Cell - Around;
                        float v = ((px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z)) / area;
                        float w = ((b.x - a.x) * (pz - a.z) - (px - a.x) * (b.z - a.z)) / area;
                        if (v < -0.001f || w < -0.001f || v + w > 1.001f) continue;
                        float y = a.y + (b.y - a.y) * v + (c.y - a.y) * w;
                        int i = z * Size + x;
                        if (float.IsNaN(found[i]) || y > found[i]) found[i] = y;
                    }
            }
            FillHoles(found);
            return found;
        }

        static void FillHoles(float[] h)
        {
            var holes = Enumerable.Range(0, h.Length).Where(i => float.IsNaN(h[i])).ToList();
            if (holes.Count == h.Length) throw new System.InvalidOperationException("The map model has no ground to read.");
            var open = new List<int>(holes);
            while (open.Count > 0)
            {
                var ready = new List<(int, float)>();
                foreach (int i in open)
                {
                    float sum = 0f;
                    int count = 0;
                    foreach (int n in Beside(i)) if (!float.IsNaN(h[n])) { sum += h[n]; count++; }
                    if (count > 0) ready.Add((i, sum / count));
                }
                foreach ((int i, float value) in ready) h[i] = value;
                open.RemoveAll(i => !float.IsNaN(h[i]));
            }
            for (int round = 0; round < 60; round++)
                foreach (int i in holes) h[i] = Beside(i).Average(n => h[n]);
        }

        static IEnumerable<int> Beside(int i)
        {
            int x = i % Size, z = i / Size;
            if (x > 0) yield return i - 1;
            if (x < Size - 1) yield return i + 1;
            if (z > 0) yield return i - Size;
            if (z < Size - 1) yield return i + Size;
        }

        static float[] Blur(float[] h, int rounds)
        {
            for (int r = 0; r < rounds; r++)
            {
                var next = new float[h.Length];
                for (int z = 0; z < Size; z++)
                    for (int x = 0; x < Size; x++)
                    {
                        float sum = 0f, weight = 0f;
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, nz = z + dz;
                                if (nx < 0 || nz < 0 || nx >= Size || nz >= Size) continue;
                                float w = (dx == 0 ? 2f : 1f) * (dz == 0 ? 2f : 1f);
                                sum += h[nz * Size + nx] * w;
                                weight += w;
                            }
                        next[z * Size + x] = sum / weight;
                    }
                h = next;
            }
            return h;
        }

        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static void Shape(float[] mountains, float[] hills, Color32[] icePhoto, Color32[] look)
        {
            // Smooth away the sharp little ridges, which would make walking bumpy.
            mountains = Blur(mountains, 3);
            hills = Blur(hills, 4);
            float[] sorted = mountains.OrderBy(v => v).ToArray();
            float floor = sorted[sorted.Length / 2], peak = sorted[(int)(sorted.Length * 0.999f)];
            float low = hills.Min(), high = hills.Max();

            ice = new float[Size * Size];
            rock = new float[Size * Size];
            for (int i = 0; i < ice.Length; i++)
            {
                Color32 c = icePhoto[PhotoAt(i)];
                ice[i] = c.a / 255f;
                rock[i] = Mathf.Clamp01((0.78f - Brightness(look[PhotoAt(i)])) * 2.2f);
            }
            rock = Blur(rock, 3);
            float[] shore = Blur(ice, 6);
            ice = Blur(ice, 1);

            land = new float[Size * Size];
            for (int i = 0; i < land.Length; i++)
            {
                Vector2 at = Spot(i);
                float mountain = Mathf.Max(-0.05f, (mountains[i] - floor) / (peak - floor)) * MountainTop;
                float outside = Smooth(150f, 265f, (at - Valley).magnitude);
                land[i] = mountain + outside * (hills[i] - low) / (high - low) * HillTop;
            }

            // The lake lies flat, a little below the snow round it.
            float level = Enumerable.Range(0, land.Length).Where(i => ice[i] > 0.5f).Select(i => land[i]).DefaultIfEmpty(0f).Average() - 0.7f;
            for (int i = 0; i < land.Length; i++) land[i] = Mathf.Lerp(land[i], level, Smooth(0.05f, 0.5f, shore[i]));

            // Nothing may be too steep to walk up. Steep places slide down until they are gentle enough.
            float most = Steepest * Cell;
            for (int round = 0; round < 400; round++)
            {
                bool moved = false;
                for (int i = 0; i < land.Length; i++)
                {
                    int x = i % Size, z = i / Size;
                    if (x < Size - 1) moved |= Settle(i, i + 1, most);
                    if (z < Size - 1) moved |= Settle(i, i + Size, most);
                }
                if (!moved) break;
            }
            land = Blur(land, 1);

            for (int i = 0; i < land.Length; i++)
            {
                Vector2 at = Spot(i);
                float edge = Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.y));
                land[i] += Smooth(MapHalf - 2f, MapHalf + 14f, edge) * EdgeCliff;
            }
            float bottom = land.Min();
            for (int i = 0; i < land.Length; i++) land[i] -= bottom;
        }

        static bool Settle(int a, int b, float most)
        {
            float over = Mathf.Abs(land[a] - land[b]) - most;
            if (over <= 0.01f) return false;
            float move = over * 0.5f * Mathf.Sign(land[a] - land[b]);
            land[a] -= move;
            land[b] += move;
            return true;
        }

        static Vector2 Spot(int i) => new Vector2(i % Size * Cell - Around, i / Size * Cell - Around);

        static int PhotoAt(int i)
        {
            int x = Mathf.Min(Photo - 1, (int)((float)(i % Size) / (Size - 1) * Photo));
            int y = Mathf.Min(Photo - 1, (int)((float)(i / Size) / (Size - 1) * Photo));
            return y * Photo + x;
        }

        /// <summary>
        /// Keeps only the big lake with a soft round shore. Little strips of ice beside the old roads go away.
        /// The answer's alpha says how much ice there is.
        /// </summary>
        static Color32[] CleanLake(Color32[] photo)
        {
            var group = new int[photo.Length];
            var walk = new Stack<int>();
            int groups = 0, best = 0, bestCount = 0;
            for (int start = 0; start < photo.Length; start++)
            {
                if (group[start] != 0 || !IsIce(photo[start])) continue;
                int count = 0;
                groups++;
                group[start] = groups;
                walk.Push(start);
                while (walk.Count > 0)
                {
                    int i = walk.Pop();
                    count++;
                    int x = i % Photo, y = i / Photo;
                    if (x > 0) Visit(i - 1);
                    if (x < Photo - 1) Visit(i + 1);
                    if (y > 0) Visit(i - Photo);
                    if (y < Photo - 1) Visit(i + Photo);
                }
                if (count > bestCount) { bestCount = count; best = groups; }
            }
            void Visit(int n)
            {
                if (group[n] != 0 || !IsIce(photo[n])) return;
                group[n] = groups;
                walk.Push(n);
            }

            float[] mask = group.Select(g => g == best ? 1f : 0f).ToArray();
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < photo.Length; i++) if (group[i] == best) sum += new Vector3(photo[i].r, photo[i].g, photo[i].b);
            sum /= bestCount;
            float[] soft = BoxBlur(BoxBlur(mask, Photo, 9), Photo, 9);
            float[] deep = BoxBlur(mask, Photo, 5);
            var clean = new Color32[photo.Length];
            for (int i = 0; i < photo.Length; i++)
            {
                // Near the shore the photo is mixed with its background, so the lake's own average colour is used there.
                float real = Smooth(0.9f, 1f, deep[i]);
                clean[i] = new Color32((byte)Mathf.Lerp(sum.x, photo[i].r, real), (byte)Mathf.Lerp(sum.y, photo[i].g, real),
                    (byte)Mathf.Lerp(sum.z, photo[i].b, real), (byte)(Smooth(0.35f, 0.6f, soft[i]) * 255f));
            }
            return clean;
        }

        static bool IsIce(Color32 c) => !(c.r > 200 && c.g < 90 && c.b > 200);
        static float Brightness(Color32 c) => (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f) / 255f;

        /// <summary>One picture of the whole map: the Rodin snow, with the Alpine rocks and lake laid into it.</summary>
        static void SavePicture(Color32[] look, Color32[] alpine, Color32[] icePhoto)
        {
            var picture = new Color32[look.Length];
            // Alpine rocks are the dark, brownish spots. Its plain snow is left out, so the Rodin look stays.
            // Anything long and thin is left out too: those were the edges of the old roads.
            float[] stones = alpine.Select(a => a.a < 128 ? 0f : Smooth(0.06f, 0.22f, 0.72f - Brightness(a))).ToArray();
            float[] thick = BoxBlur(stones, Photo, 14);
            float[] wide = BoxBlur(BoxBlur(look.Select(Brightness).ToArray(), Photo, 14), Photo, 14);
            for (int i = 0; i < look.Length; i++)
            {
                Color c = look[i];
                var at = new Vector2((i % Photo + 0.5f) / Photo * Around * 2f - Around, (i / Photo + 0.5f) / Photo * Around * 2f - Around);
                Color a = alpine[i];
                float stone = stones[i] * Smooth(0.22f, 0.45f, thick[i]) * Smooth(150f, 230f, (at - Valley).magnitude);
                c = Color.Lerp(c, a * new Color(0.95f, 1f, 1.1f), stone * 0.85f);
                // Open snow is brightened, so fighters and bullets stand out. The mountains keep their dark cracks.
                float cracks = Smooth(0.03f, 0.22f, 0.82f - wide[i]);
                c = Color.Lerp(Color.Lerp(c, new Color(0.92f, 0.95f, 1f), 0.5f), c, cracks);
                Color lake = icePhoto[i];
                c = Color.Lerp(c, new Color(lake.r * 0.95f, lake.g * 1.1f, lake.b * 1.25f), lake.a * 0.85f);
                c.a = 1f;
                picture[i] = c;
            }
            SaveImage("MapPicture", picture, Photo, true);
        }

        /// <summary>
        /// Turns a photo into a repeating picture: the big light and dark areas are taken out, so only the small
        /// drifts stay, and the edges are blended so they meet.
        /// </summary>
        static void SaveClose(string name, Color32[] photo)
        {
            const int size = 512, reach = 24;
            float[] grey = photo.Select(Brightness).ToArray();
            float[] wide = BoxBlur(BoxBlur(grey, size, reach), size, reach);
            for (int i = 0; i < grey.Length; i++) grey[i] -= wide[i];
            // Soften it, and join left to right first, then top to bottom, so no line shows.
            float[] joined = Join(Join(BoxBlur(grey, size, 1), size, 1, size), size, size, 1);
            float mean = joined.Average();
            float spread = Mathf.Sqrt(joined.Average(v => (v - mean) * (v - mean)));
            SaveImage(name, joined.Select(v =>
            {
                byte g = (byte)Mathf.Clamp(127.5f + (v - mean) / spread * 32f, 0f, 255f);
                return new Color32(g, g, g, 255);
            }).ToArray(), size, false);
        }

        static float[] Join(float[] h, int size, int step, int line)
        {
            var next = new float[h.Length];
            for (int row = 0; row < size; row++)
                for (int k = 0; k < size; k++)
                {
                    float t = Smooth(0f, size * 0.18f, Mathf.Min(k, size - 1 - k));
                    float moved = h[row * line + (k + size / 2) % size * step];
                    next[row * line + k * step] = Mathf.Lerp(moved, h[row * line + k * step], t) / Mathf.Sqrt(t * t + (1f - t) * (1f - t));
                }
            return next;
        }

        static float[] BoxBlur(float[] from, int size, int reach)
        {
            float[] Pass(float[] h, int step, int line)
            {
                var next = new float[h.Length];
                for (int row = 0; row < size; row++)
                {
                    float sum = 0f;
                    int start = row * line;
                    for (int k = -reach; k <= reach; k++) sum += h[start + Mathf.Clamp(k, 0, size - 1) * step];
                    for (int k = 0; k < size; k++)
                    {
                        next[start + k * step] = sum / (reach * 2 + 1);
                        sum += h[start + Mathf.Min(k + reach + 1, size - 1) * step] - h[start + Mathf.Max(k - reach, 0) * step];
                    }
                }
                return next;
            }
            return Pass(Pass(from, 1, size), size, 1);
        }

        static void SaveImage(string name, Color32[] pixels, int size, bool colour)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            texture.SetPixels32(pixels);
            string path = $"{Made}/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = colour;
            importer.wrapMode = colour ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.maxTextureSize = size;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 2;
            importer.SaveAndReimport();
        }

        /// <summary>The ground is cut into squares, so a phone only draws the few on screen.</summary>
        static void SavePieces()
        {
            string path = $"{Made}/GroundPieces.asset";
            AssetDatabase.DeleteAsset(path);
            for (int cz = 0; cz < Chunks; cz++)
                for (int cx = 0; cx < Chunks; cx++)
                {
                    var mesh = new Mesh { name = $"Ground {cx} {cz}" };
                    const int side = ChunkCells + 1;
                    var vertices = new Vector3[side * side];
                    var normals = new Vector3[side * side];
                    var colors = new Color32[side * side];
                    var triangles = new List<int>(ChunkCells * ChunkCells * 6);
                    for (int z = 0; z < side; z++)
                        for (int x = 0; x < side; x++)
                        {
                            int gx = cx * ChunkCells + x, gz = cz * ChunkCells + z, i = gz * Size + gx, v = z * side + x;
                            vertices[v] = new Vector3(gx * Cell - Around, land[i], gz * Cell - Around);
                            float left = land[gz * Size + Mathf.Max(0, gx - 1)], right = land[gz * Size + Mathf.Min(Size - 1, gx + 1)];
                            float down = land[Mathf.Max(0, gz - 1) * Size + gx], up = land[Mathf.Min(Size - 1, gz + 1) * Size + gx];
                            normals[v] = new Vector3(left - right, Cell * 2f, down - up).normalized;
                            colors[v] = new Color32((byte)(Mathf.Clamp01(rock[i]) * 255f), (byte)(Mathf.Clamp01(ice[i]) * 255f), 0, 255);
                            if (x == ChunkCells || z == ChunkCells) continue;
                            // The same corner-to-corner cut as GroundMap.Sample.
                            triangles.AddRange(new[] { v, v + side + 1, v + 1, v, v + side, v + side + 1 });
                        }
                    mesh.vertices = vertices;
                    mesh.normals = normals;
                    mesh.colors32 = colors;
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateBounds();
                    if (cx == 0 && cz == 0) AssetDatabase.CreateAsset(mesh, path);
                    else AssetDatabase.AddObjectToAsset(mesh, path);
                }
            AssetDatabase.SaveAssets();
        }

        // ---------- Scene ----------

        /// <summary>Quick part: puts the saved ground in the scene and scatters trees, rocks and crates on it.</summary>
        public static void PlaceInScene()
        {
            LoadLand();
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new System.InvalidOperationException("Open the Arena scene first.");
            foreach (string name in new[] { "Ground", "Map Edge", "Scenery", "Map" })
            {
                GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
                if (old != null) Object.DestroyImmediate(old);
            }

            Transform map = new GameObject("Map").transform;
            var ground = map.gameObject.AddComponent<GroundMap>();
            Set(ground, so =>
            {
                so.FindProperty("heights").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>($"{Made}/Heights.bytes");
                so.FindProperty("size").intValue = Size;
                so.FindProperty("cell").floatValue = Cell;
                so.FindProperty("highest").floatValue = Highest();
            });

            Material snow = GroundMaterial();
            Transform pieces = Child(map, "Ground");
            foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath($"{Made}/GroundPieces.asset").OfType<Mesh>().OrderBy(m => m.name))
            {
                Transform piece = Child(pieces, mesh.name);
                piece.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var look = piece.gameObject.AddComponent<MeshRenderer>();
                look.sharedMaterial = snow;
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
            }

            Transform edge = Child(map, "Edge");
            for (int i = 0; i < 4; i++)
            {
                var box = Child(edge, "Invisible Wall").gameObject.AddComponent<BoxCollider>();
                box.transform.rotation = Quaternion.Euler(0f, i * 90f, 0f);
                box.transform.position = box.transform.forward * (MapHalf + 2f);
                box.size = new Vector3(MapHalf * 2f + 12f, 160f, 4f);
            }

            new MapScenery(Height, Slope, Ice, Rock, MapHalf, Valley, Made).Place(Child(map, "Scenery"), Child(map, "Shadows"));

            var match = Object.FindAnyObjectByType<MatchManager>();
            Set(map.gameObject.AddComponent<SeeThrough>(), so => so.FindProperty("match").objectReferenceValue = match);
            Set(match, so =>
            {
                so.FindProperty("mapHalfSize").floatValue = MapHalf;
                so.FindProperty("lootCount").intValue = 170;
            });
            Set(Object.FindAnyObjectByType<Storm>(), so =>
            {
                so.FindProperty("startRadius").floatValue = 390f;
                // wait, shrink, radius, damage each second
                var plan = new[,] { { 45f, 45f, 190f, 2f }, { 35f, 35f, 105f, 4f }, { 30f, 25f, 50f, 7f }, { 20f, 20f, 18f, 12f }, { 15f, 15f, 0f, 20f } };
                SerializedProperty phases = so.FindProperty("phases");
                phases.arraySize = plan.GetLength(0);
                for (int i = 0; i < phases.arraySize; i++)
                {
                    SerializedProperty phase = phases.GetArrayElementAtIndex(i);
                    phase.FindPropertyRelative("wait").floatValue = plan[i, 0];
                    phase.FindPropertyRelative("shrink").floatValue = plan[i, 1];
                    phase.FindPropertyRelative("radius").floatValue = plan[i, 2];
                    phase.FindPropertyRelative("damagePerSecond").floatValue = plan[i, 3];
                }
            });
            LoosenShadows();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The round shadow under a fighter gets its own object, so it can lean with the hill.</summary>
        public static void LoosenShadows()
        {
            foreach (string name in new[] { "Player", "Bot" })
            {
                string path = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Transform visual = root.transform.Find("Visual");
                var filter = visual.GetComponent<MeshFilter>();
                if (filter != null)
                {
                    var look = visual.GetComponent<MeshRenderer>();
                    Transform older = visual.Find("Shadow");
                    if (older != null) Object.DestroyImmediate(older.gameObject);
                    Transform shadow = Child(visual, "Shadow");
                    shadow.localPosition = new Vector3(0f, 0.05f, 0f);
                    shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var copy = shadow.gameObject.AddComponent<MeshRenderer>();
                    copy.sharedMaterials = look.sharedMaterials;
                    copy.shadowCastingMode = ShadowCastingMode.Off;
                    Object.DestroyImmediate(look);
                    Object.DestroyImmediate(filter);
                    Set(visual.GetComponentInChildren<YetiModel>(), so => so.FindProperty("shadow").objectReferenceValue = shadow);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static float Highest() => float.Parse(File.ReadAllText($"{Made}/Highest.txt"), System.Globalization.CultureInfo.InvariantCulture);

        static void LoadLand()
        {
            byte[] bytes = File.ReadAllBytes($"{Made}/Heights.bytes");
            float highest = Highest();
            land = new float[Size * Size];
            for (int i = 0; i < land.Length; i++) land[i] = (bytes[i * 2] | bytes[i * 2 + 1] << 8) / 65535f * highest;
            rock = new float[land.Length];
            ice = new float[land.Length];
            foreach (Mesh mesh in AssetDatabase.LoadAllAssetsAtPath($"{Made}/GroundPieces.asset").OfType<Mesh>())
            {
                Vector3[] vertices = mesh.vertices;
                Color32[] colors = mesh.colors32;
                for (int v = 0; v < vertices.Length; v++)
                {
                    int i = Mathf.RoundToInt((vertices[v].z + Around) / Cell) * Size + Mathf.RoundToInt((vertices[v].x + Around) / Cell);
                    rock[i] = colors[v].r / 255f;
                    ice[i] = colors[v].g / 255f;
                }
            }
        }

        static int Nearest(float x, float z) =>
            Mathf.Clamp(Mathf.RoundToInt((z + Around) / Cell), 0, Size - 1) * Size + Mathf.Clamp(Mathf.RoundToInt((x + Around) / Cell), 0, Size - 1);

        static float Ice(float x, float z) => ice[Nearest(x, z)];
        static float Rock(float x, float z) => rock[Nearest(x, z)];

        static float Height(float x, float z)
        {
            float gx = Mathf.Clamp((x + Around) / Cell, 0f, Size - 1.001f), gz = Mathf.Clamp((z + Around) / Cell, 0f, Size - 1.001f);
            int ix = (int)gx, iz = (int)gz, i = iz * Size + ix;
            float fx = gx - ix, fz = gz - iz, a = land[i], b = land[i + 1], c = land[i + Size], d = land[i + Size + 1];
            return fx > fz ? a + (b - a) * fx + (d - b) * fz : a + (d - c) * fx + (c - a) * fz;
        }

        static float Slope(float x, float z) =>
            new Vector2(Height(x + 1f, z) - Height(x - 1f, z), Height(x, z + 1f) - Height(x, z - 1f)).magnitude * 0.5f;

        static Material GroundMaterial()
        {
            string path = $"{Made}/Ground.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AssetDatabase.LoadAssetAtPath<Shader>($"{Folder}/Ground.shader"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_Macro", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/MapPicture.png"));
            material.SetTexture("_Snow", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/SnowClose.png"));
            material.SetTexture("_Rock", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/RockClose.png"));
            material.SetFloat("_MapSize", Around * 2f);
            material.SetFloat("_Detail", 0.35f);
            material.SetFloat("_RockDetail", 1.1f);
            material.SetFloat("_RockTile", 16f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static void Set(Object target, System.Action<SerializedObject> change)
        {
            var so = new SerializedObject(target);
            change(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
