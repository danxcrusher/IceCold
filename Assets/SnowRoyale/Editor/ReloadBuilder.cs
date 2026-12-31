using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Cuts the magazine, the drum or the barrel out of each finished gun, so that they can move during a reload, and
    /// makes the shells. Run it after "Give Fighters Their Guns". Nothing about how a gun shoots changes.
    /// It also gives guns their surface: bumps from the detailed model, and what is metal, paint or rubber.
    /// </summary>
    static class ReloadBuilder
    {
        const string Made = "Assets/SnowRoyale/Weapons/Models/Made", Weapons = "Assets/SnowRoyale/Weapons";
        const int Side = 512;

        /// <summary>Everything is in metres from the grip, forward is +Z.</summary>
        sealed class Way
        {
            public ReloadKind Kind;
            /// <summary>The box around the loose part: from (Z, Y) to (Z, Y).</summary>
            public Vector2 From, To;
            /// <summary>How far the part reaches up into the gun where you cannot see it.</summary>
            public float Inside;
            public Vector3 Bolt, Out = new Vector3(0f, -0.16f, 0f);
            public Vector3 Pivot, Turn, Shift, At;
            public int Shells;
        }

        static readonly Dictionary<WeaponClass, Way> Ways = new()
        {
            [WeaponClass.AssaultRifle] = new Way { Kind = ReloadKind.Magazine, From = new(0.115f, -0.2f), To = new(0.25f, 0.052f), Inside = 0.05f, Bolt = new(-0.04f, 0.1f, 0.12f) },
            [WeaponClass.FastRifle] = new Way { Kind = ReloadKind.Magazine, From = new(-0.29f, -0.2f), To = new(-0.17f, 0.05f), Inside = 0.05f, Bolt = new(-0.04f, 0.13f, 0.18f) },
            [WeaponClass.HeavyRifle] = new Way { Kind = ReloadKind.Magazine, From = new(-0.25f, -0.25f), To = new(-0.075f, 0.033f), Inside = 0.05f, Bolt = new(-0.05f, 0.17f, 0.15f) },
            [WeaponClass.LightSniper] = new Way { Kind = ReloadKind.Magazine, From = new(0.14f, -0.1f), To = new(0.25f, 0.02f), Inside = 0.05f, Bolt = new(0.05f, 0.12f, 0.1f) },
            [WeaponClass.RoyalSniper] = new Way { Kind = ReloadKind.Magazine, From = new(0.19f, -0.1f), To = new(0.31f, 0.05f), Inside = 0.05f, Bolt = new(0.05f, 0.13f, 0.1f) },
            [WeaponClass.Sniper] = new Way { Kind = ReloadKind.Magazine, From = new(0.19f, -0.05f), To = new(0.32f, 0.043f), Inside = 0.07f, Bolt = new(0.06f, 0.17f, 0.12f) },
            [WeaponClass.MachinePistol] = new Way { Kind = ReloadKind.Magazine, From = new(0.195f, -0.3f), To = new(0.36f, 0.083f), Inside = 0.03f, Bolt = new(0f, 0.21f, 0.18f) },
            [WeaponClass.QuickPistol] = new Way { Kind = ReloadKind.Magazine, From = new(-0.09f, -0.3f), To = new(0.09f, -0.122f), Inside = 0.15f, Bolt = new(0f, 0.16f, 0.02f) },
            // The drum of the revolver tips out to the left, and six empty shells fall out.
            [WeaponClass.Pistol] = new Way { Kind = ReloadKind.Revolver, From = new(0.14f, 0.09f), To = new(0.255f, 0.192f), Pivot = new(-0.02f, 0.1f, 0.2f), Turn = new(0f, 0f, 75f), Shift = new(-0.05f, -0.03f, 0f), At = new(0f, 0.14f, 0.14f), Out = new(0f, 0.01f, -0.14f), Shells = 6 },
            // The barrel tips down like a door, and one big shell comes out of its back end.
            [WeaponClass.BigLauncher] = new Way { Kind = ReloadKind.BreakOpen, From = new(0.145f, -0.2f), To = new(1f, 0.5f), Pivot = new(0f, -0.01f, 0.15f), Turn = new(34f, 0f, 0f), At = new(0f, 0.05f, 0.15f), Out = new(0f, 0.02f, -0.17f), Shells = 1 },
            [WeaponClass.GrenadeLauncher] = new Way { Kind = ReloadKind.Drum, At = new(-0.1f, 0.05f, 0.2f), Out = new(-0.13f, 0f, -0.08f), Shells = 6 },
        };

        [MenuItem("SnowRoyale/Build Reloads")]
        public static void Build()
        {
            Material frozen = ShellIce();
            foreach ((WeaponClass weaponClass, Way way) in Ways)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{Weapons}/{weaponClass}.asset");
                Mesh whole = weapon.mesh;
                weapon.reload = way.Kind;
                weapon.shells = way.Shells;
                weapon.bolt = way.Bolt;
                weapon.partWay = way.Out;
                weapon.swingPivot = way.Pivot;
                weapon.swingTurn = way.Turn;
                weapon.swingShift = way.Shift;
                weapon.workTurn = way.Kind == ReloadKind.BreakOpen ? new Vector3(-6f, 12f, -8f) : weapon.shouldered ? new Vector3(-14f, 14f, -26f) : new Vector3(-28f, 16f, -20f);
                weapon.muzzle = Muzzle(whole);
                weapon.frame = weapon.part = weapon.swing = weapon.shell = null;
                weapon.partPaint = null;
                weapon.partAt = way.At;

                bool InBox(Vector3 p) => p.z > way.From.x && p.z < way.To.x && p.y > way.From.y && p.y < way.To.y;
                if (way.To != way.From)
                {
                    weapon.frame = Cut(whole, p => !InBox(p), weaponClass + "Frame", 0f);
                    Mesh loose = Cut(whole, InBox, weaponClass + "Part", way.Inside);
                    if (way.Kind == ReloadKind.Magazine)
                    {
                        weapon.part = loose;
                        // The hand holds it a little above its lower end.
                        Bounds b = loose.bounds;
                        weapon.partAt = new Vector3(b.min.x, Mathf.Lerp(b.min.y, b.max.y - way.Inside, 0.35f), b.center.z);
                        weapon.partWay = Vector3.down * (b.size.y + 0.03f);
                    }
                    else weapon.swing = loose;
                }
                if (way.Kind != ReloadKind.Magazine)
                {
                    bool small = way.Kind == ReloadKind.Revolver;
                    weapon.partPaint = frozen;
                    weapon.shell = small ? Shells("RevolverShell", 1, 0.011f, 0.05f) : Shells("LauncherShell", 1, 0.034f, 0.11f);
                    // The new bullets sit where the hand brings them: a ring of six, or one thick grenade.
                    weapon.part = small ? Shells("RevolverLoader", 6, 0.011f, 0.055f, way.At) : Shells(weaponClass + "Round", 1, 0.034f, 0.13f, way.At);
                }
                EditorUtility.SetDirty(weapon);
            }
            AssetDatabase.SaveAssets();
        }

        static Vector3 Muzzle(Mesh mesh)
        {
            float far = mesh.bounds.max.z;
            Vector3[] tip = mesh.vertices.Where(p => p.z > far - 0.03f).ToArray();
            return new Vector3(0f, (tip.Min(p => p.y) + tip.Max(p => p.y)) * 0.5f, far);
        }

        static Mesh Keep(Mesh mesh, string name)
        {
            string path = $"{Made}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            mesh.RecalculateBounds();
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(old);
            return old;
        }

        /// <summary>Copies the triangles whose middle is on one side of the cut.</summary>
        static Mesh Cut(Mesh whole, System.Func<Vector3, bool> wanted, string name, float inside)
        {
            Vector3[] v = whole.vertices, n = whole.normals;
            Vector4[] g = whole.tangents;
            Vector2[] uv = whole.uv;
            int[] t = whole.triangles;
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var picture = new List<Vector2>();
            for (int i = 0; i < t.Length; i += 3)
            {
                if (!wanted((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f)) continue;
                for (int k = 0; k < 3; k++)
                {
                    points.Add(v[t[i + k]]);
                    normals.Add(n[t[i + k]]);
                    if (g.Length > 0) tangents.Add(g[t[i + k]]);
                    picture.Add(uv[t[i + k]]);
                }
            }
            if (inside > 0f)
            {
                // The upper end was never modelled, because it is hidden in the gun. A plain piece takes its place.
                float top = points.Max(p => p.y), under = points.Min(p => p.y);
                Vector3[] near = points.Where(p => p.y > Mathf.Lerp(under, top, 0.86f)).ToArray();
                var low = new Vector3(near.Min(p => p.x), Mathf.Lerp(under, top, 0.7f), near.Min(p => p.z));
                var high = new Vector3(near.Max(p => p.x), top + inside, near.Max(p => p.z));
                Vector3 middle = (low + high) * 0.5f, half = Vector3.Scale(high - low, new Vector3(0.36f, 0.5f, 0.4f));
                // Paint it like the biggest triangle of the visible part.
                int best = 0;
                float size = 0f;
                for (int i = 0; i < points.Count; i += 3)
                {
                    float area = Vector3.Cross(points[i + 1] - points[i], points[i + 2] - points[i]).magnitude;
                    if (area > size) { size = area; best = i; }
                }
                Vector2 spot = (picture[best] + picture[best + 1] + picture[best + 2]) / 3f;
                foreach (Vector3 out1 in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, Vector3.back })
                {
                    Vector3 a = out1 == Vector3.up ? Vector3.forward : Vector3.up, b = Vector3.Cross(out1, a);
                    Vector3 Corner(float s, float u) => middle + Vector3.Scale(out1 + b * s + a * u, half);
                    foreach (Vector3 p in new[] { Corner(-1, -1), Corner(-1, 1), Corner(1, 1), Corner(-1, -1), Corner(1, 1), Corner(1, -1) })
                    {
                        points.Add(p);
                        normals.Add(out1);
                        if (g.Length > 0) tangents.Add(new Vector4(b.x, b.y, b.z, 1f));
                        picture.Add(spot);
                    }
                    // Turn the two triangles round when they face inwards.
                    int f = points.Count - 6;
                    if (Vector3.Dot(Vector3.Cross(points[f + 1] - points[f], points[f + 2] - points[f]), out1) < 0f)
                    {
                        (points[f + 1], points[f + 2]) = (points[f + 2], points[f + 1]);
                        (points[f + 4], points[f + 5]) = (points[f + 5], points[f + 4]);
                    }
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            if (g.Length > 0) mesh.SetTangents(tangents);
            mesh.SetUVs(0, picture);
            mesh.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
            mesh.Optimize();
            return Keep(mesh, name);
        }

        /// <summary>One shell with a round tip, or a ring of them, pointing forward.</summary>
        static Mesh Shells(string name, int count, float radius, float length, Vector3 at = default)
        {
            const int sides = 10;
            // How far along, how wide, and which colour: light ice at the back and a deep blue tip.
            (float z, float r, float u)[] rings = { (0f, 0f, 0.25f), (0f, 1.12f, 0.25f), (0.08f, 1.12f, 0.25f), (0.08f, 0.95f, 0.25f), (0.62f, 0.95f, 0.25f), (0.62f, 0.9f, 0.75f), (0.85f, 0.7f, 0.75f), (1f, 0.12f, 0.75f) };
            var points = new List<Vector3>();
            var picture = new List<Vector2>();
            var triangles = new List<int>();
            for (int c = 0; c < count; c++)
            {
                float a = c * Mathf.PI * 2f / count;
                Vector3 middle = at + (count > 1 ? new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * 2.6f : Vector3.zero);
                for (int r = 0; r + 1 < rings.Length; r++)
                {
                    if (rings[r].u != rings[r + 1].u) continue;
                    int first = points.Count;
                    for (int s = 0; s <= sides; s++)
                    {
                        float b = s * Mathf.PI * 2f / sides;
                        var side = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * radius;
                        points.Add(middle + side * rings[r].r + Vector3.forward * (rings[r].z * length));
                        points.Add(middle + side * rings[r + 1].r + Vector3.forward * (rings[r + 1].z * length));
                        picture.Add(new Vector2(rings[r].u, 0.5f));
                        picture.Add(new Vector2(rings[r].u, 0.5f));
                    }
                    for (int s = 0; s < sides; s++)
                    {
                        int k = first + s * 2;
                        triangles.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    }
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0, picture);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return Keep(mesh, name);
        }

        static Material ShellIce()
        {
            string picture = $"{Made}/Shell.png", path = $"{Made}/Shell.mat";
            var texture = new Texture2D(8, 4, TextureFormat.RGB24, false);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 8; x++) texture.SetPixel(x, y, x < 4 ? new Color(0.62f, 0.88f, 1f) : new Color(0.12f, 0.45f, 0.95f));
            File.WriteAllBytes(picture, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(picture);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(picture));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.9f);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------- Surfaces ----------

        /// <summary>One gun takes a few seconds. Give no names to do all of them. Then run Build again.</summary>
        public static void Surfaces(params WeaponClass[] only)
        {
            foreach (WeaponClass weaponClass in Ways.Keys)
            {
                if (only.Length > 0 && !only.Contains(weaponClass)) continue;
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{Weapons}/{weaponClass}.asset");
                WeaponBuilder.Source(weaponClass, out GameObject model, out Matrix4x4 place, out float size);
                Mesh mesh = weapon.mesh;
                mesh.RecalculateTangents();
                EditorUtility.SetDirty(mesh);
                // Before GunPainter: metal is told apart by its first colour.
                Bake(mesh, model, place, size, AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/{weaponClass}.png"), $"{Made}/{weaponClass}");

                Material paint = weapon.material;
                paint.shader = Shader.Find("Universal Render Pipeline/Lit");
                paint.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/{weaponClass}Bumps.png"));
                paint.SetFloat("_BumpScale", 1f);
                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Made}/{weaponClass}Surface.png");
                // Metal and shine need no fine detail, and a small picture loads faster on the web.
                var small = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mask));
                small.maxTextureSize = Side / 2;
                small.SaveAndReimport();
                paint.SetTexture("_MetallicGlossMap", mask);
                paint.SetTexture("_OcclusionMap", mask);
                paint.SetFloat("_Smoothness", 1f);
                paint.EnableKeyword("_NORMALMAP");
                paint.EnableKeyword("_METALLICSPECGLOSSMAP");
                paint.EnableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(paint);
            }
            AssetDatabase.SaveAssets();
        }

        static void Bake(Mesh mesh, GameObject model, Matrix4x4 place, float size, Texture2D look, string name)
        {
            var points = new List<Vector3>();
            var fine = new List<Vector3>();
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 move = place * part.transform.localToWorldMatrix, turn = move.inverse.transpose;
                points.AddRange(part.sharedMesh.vertices.Select(move.MultiplyPoint3x4));
                fine.AddRange(part.sharedMesh.normals.Select(n => turn.MultiplyVector(n).normalized));
            }
            float step = 0.012f * size;
            var grid = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < points.Count; i++)
            {
                Vector3Int s = Vector3Int.FloorToInt(points[i] / step);
                if (!grid.TryGetValue(s, out List<int> list)) grid[s] = list = new List<int>();
                list.Add(i);
            }
            Vector3 Fine(Vector3 p, Vector3 smooth)
            {
                Vector3Int s = Vector3Int.FloorToInt(p / step);
                Vector3 sum = Vector3.zero;
                float most = step * step;
                for (int z = -1; z <= 1; z++)
                    for (int y = -1; y <= 1; y++)
                        for (int x = -1; x <= 1; x++)
                        {
                            if (!grid.TryGetValue(s + new Vector3Int(x, y, z), out List<int> list)) continue;
                            foreach (int i in list)
                            {
                                float d = (points[i] - p).sqrMagnitude;
                                if (d < most && Vector3.Dot(fine[i], smooth) > 0.35f) sum += fine[i] / (d + most * 0.02f);
                            }
                        }
                return sum == Vector3.zero ? smooth : sum.normalized;
            }

            Vector3[] v = mesh.vertices, n = mesh.normals;
            Vector4[] g = mesh.tangents;
            Vector2[] uv = mesh.uv;
            int[] t = mesh.triangles;
            float[] open = Openness(mesh, v, n);
            Color32[] paint = Small(look);
            var bumps = Enumerable.Repeat(new Color32(128, 128, 255, 255), Side * Side).ToArray();
            var surface = Enumerable.Repeat(new Color32(0, 255, 0, 100), Side * Side).ToArray();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector2 a = uv[t[i]] * Side, b = uv[t[i + 1]] * Side, c = uv[t[i + 2]] * Side;
                float wide = b.x - a.x, tall = c.y - a.y;
                int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - 1f)), x1 = Mathf.Min(Side - 1, (int)(Mathf.Max(a.x, b.x) + 1f));
                int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, c.y) - 1f)), y1 = Mathf.Min(Side - 1, (int)(Mathf.Max(a.y, c.y) + 1f));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        // The builder of the guns gives every triangle half a square, so two numbers say where we are.
                        float f = (x + 0.5f - a.x) / wide, h = (y + 0.5f - a.y) / tall;
                        if (f + h > 1f + 1.2f / Mathf.Max(1f, Mathf.Abs(wide)) || f < -0.3f || h < -0.3f) continue;
                        f = Mathf.Clamp01(f);
                        h = Mathf.Clamp(h, 0f, 1f - f);
                        float e = 1f - f - h;
                        Vector3 smooth = (n[t[i]] * e + n[t[i + 1]] * f + n[t[i + 2]] * h).normalized;
                        Vector4 g4 = g[t[i]];
                        Vector3 along = Vector3.ProjectOnPlane((Vector3)g4, smooth).normalized, across = Vector3.Cross(smooth, along) * g4.w;
                        Vector3 real = Fine(v[t[i]] * e + v[t[i + 1]] * f + v[t[i + 2]] * h, smooth);
                        var tilt = new Vector3(Vector3.Dot(real, along), Vector3.Dot(real, across), Mathf.Max(0.2f, Vector3.Dot(real, smooth))).normalized;
                        int at = y * Side + x;
                        bumps[at] = new Color(tilt.x * 0.5f + 0.5f, tilt.y * 0.5f + 0.5f, tilt.z * 0.5f + 0.5f, 1f);

                        Color p = paint[at];
                        float light = p.maxColorComponent, colour = light - Mathf.Min(p.r, p.g, p.b);
                        // Gray is bare metal, black is rubber or plastic, and colours are paint.
                        float metal = Mathf.Clamp01((0.16f - colour) * 9f) * Mathf.Clamp01((light - 0.16f) * 6f) * Mathf.Clamp01((0.92f - light) * 8f);
                        float shine = Mathf.Lerp(Mathf.Lerp(0.3f, 0.52f, Mathf.Clamp01(light * 2f)), 0.66f, metal);
                        surface[at] = new Color(metal * 0.8f, open[t[i]] * e + open[t[i + 1]] * f + open[t[i + 2]] * h, 0f, shine);
                    }
            }
            Write(bumps, name + "Bumps.png", true);
            Write(surface, name + "Surface.png", false);
        }

        /// <summary>How much of the sky each point sees (ambient occlusion). Corners and gaps are darker.</summary>
        static float[] Openness(Mesh mesh, Vector3[] v, Vector3[] n)
        {
            var go = new GameObject("Bake") { hideFlags = HideFlags.HideAndDontSave };
            var body = go.AddComponent<MeshCollider>();
            body.sharedMesh = mesh;
            var random = new System.Random(5);
            var ways = new Vector3[20];
            for (int i = 0; i < ways.Length; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / ways.Length, r = Mathf.Sqrt(1f - y * y), a = i * 2.4f + (float)random.NextDouble();
                ways[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }
            var open = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float free = 0f, all = 0f;
                foreach (Vector3 w in ways)
                {
                    Vector3 way = Vector3.Dot(w, n[i]) < 0f ? -w : w;
                    float share = Vector3.Dot(way, n[i]);
                    all += share;
                    if (!body.Raycast(new Ray(v[i] + n[i] * 0.003f, way), out _, 0.12f)) free += share;
                }
                open[i] = Mathf.Lerp(0.35f, 1f, free / all);
            }
            Object.DestroyImmediate(go);
            return open;
        }

        static Color32[] Small(Texture2D from)
        {
            RenderTexture target = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            Graphics.Blit(from, target);
            RenderTexture.active = target;
            var copy = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Color32[] pixels = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return pixels;
        }

        internal static void Write(Color32[] pixels, string path, bool isBumps, int wide = Side)
        {
            var texture = new Texture2D(wide, pixels.Length / wide, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = isBumps ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = Mathf.Max(wide, pixels.Length / wide);
            importer.SaveAndReimport();
        }
    }
}
