using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Gives every gun its own colours with a touch of white. It paints on a copy, so the picture that WeaponBuilder made
    /// stays as it is, and the scratches and shadows of that picture can still be seen. Change the colours in Coats below.
    /// </summary>
    public static class GunPainter
    {
        const string Weapons = "Assets/SnowRoyale/Weapons", Made = Weapons + "/Models/Made";
        static readonly Color White = new Color(0.93f, 0.96f, 1f);

        /// <summary>
        /// Places are given as parts of the whole gun: 0 is the back or the lowest point, 1 the tip or the highest point.
        /// </summary>
        sealed class Coat
        {
            public Color Main, Dark, Extra;
            /// <summary>The handle, the magazine and all else below this height get the extra colour.</summary>
            public float Low = 0.4f;
            /// <summary>Sights above this height get it too.</summary>
            public float High = 2f;
            /// <summary>Where the two slanted white stripes cross the gun, and how wide they are.</summary>
            public float Stripe = 0.4f, Wide = 0.022f;
            /// <summary>White from here to the tip of the barrel, and from the back to there.</summary>
            public float Tip = 0.95f, Back = 0.045f;
        }

        static Color C(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);

        static readonly Dictionary<WeaponClass, Coat> Coats = new()
        {
            [WeaponClass.AssaultRifle] = new Coat { Main = C(0x0FA36B), Dark = C(0x0B3B33), Extra = C(0xF2B632), Low = 0.42f },
            [WeaponClass.FastRifle] = new Coat { Main = C(0xFFC61A), Dark = C(0x2B2B33), Extra = C(0x2B2B33), Low = 0.4f },
            [WeaponClass.HeavyRifle] = new Coat { Main = C(0xC81E32), Dark = C(0x33141C), Extra = C(0x3A3F4A), Low = 0.42f, High = 0.84f },
            [WeaponClass.GrenadeLauncher] = new Coat { Main = C(0x7A35D6), Dark = C(0x2A1748), Extra = C(0x9BE52B), Low = 0.36f, High = 0.8f },
            [WeaponClass.BigLauncher] = new Coat { Main = C(0xFF7A14), Dark = C(0x4A2413), Extra = C(0x4A2413), Low = 0.3f, Tip = 0.93f },
            [WeaponClass.LightSniper] = new Coat { Main = C(0xFF3D94), Dark = C(0x4B1440), Extra = C(0x4B1440), Low = 0.4f },
            [WeaponClass.RoyalSniper] = new Coat { Main = C(0x5B1FA8), Dark = C(0x24104A), Extra = C(0xF0B92E), Low = 0.3f, High = 0.8f },
            [WeaponClass.Sniper] = new Coat { Main = C(0x1746D1), Dark = C(0x0C1F5C), Extra = C(0x35B8FF), Low = 0.35f, High = 0.8f },
            [WeaponClass.MachinePistol] = new Coat { Main = C(0x12B5C4), Dark = C(0x12343F), Extra = C(0x12343F), Low = 0.48f },
            [WeaponClass.Pistol] = new Coat { Main = C(0xE8A317), Dark = C(0x5A1220), Extra = C(0x8E1B2F), Low = 0.45f },
            [WeaponClass.QuickPistol] = new Coat { Main = C(0x8EDB1E), Dark = C(0x1E3A1C), Extra = C(0x1E3A1C), Low = 0.5f },
        };

        [MenuItem("SnowRoyale/Paint Guns")]
        public static void Build()
        {
            foreach ((WeaponClass gun, Coat coat) in Coats)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{Weapons}/{gun}.asset");
                string from = $"{Made}/{gun}.png", to = $"{Made}/{gun}Paint.png";
                Paint(weapon.mesh, coat, from, to);
                AssetDatabase.ImportAsset(to);
                // The same settings as the first picture: size, blur and packing.
                var settings = new TextureImporterSettings();
                var first = (TextureImporter)AssetImporter.GetAtPath(from);
                var mine = (TextureImporter)AssetImporter.GetAtPath(to);
                first.ReadTextureSettings(settings);
                mine.SetTextureSettings(settings);
                mine.maxTextureSize = first.maxTextureSize;
                mine.textureCompression = first.textureCompression;
                foreach (string platform in new[] { "Android", "WebGL" }) mine.SetPlatformTextureSettings(first.GetPlatformTextureSettings(platform));
                mine.SaveAndReimport();
                weapon.material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(to));
                EditorUtility.SetDirty(weapon.material);
            }
            AssetDatabase.SaveAssets();
        }

        static void Paint(Mesh mesh, Coat coat, string from, string to)
        {
            var picture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            picture.LoadImage(File.ReadAllBytes(from));
            int size = picture.width;
            Color32[] old = picture.GetPixels32(), made = (Color32[])old.Clone();
            // How well each point of the picture is covered by a triangle already. The space between triangles gets the
            // colour of the closest one, so no old colour shines through at the edges.
            var covered = new float[old.Length];
            for (int i = 0; i < covered.Length; i++) covered[i] = float.MinValue;

            // Is the gun partly dark? Then those parts stay the dark ones.
            float dark = 0f, light = 0f, all = 0f;
            Vector3[] v = mesh.vertices;
            Vector2[] uv = mesh.uv;
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                float area = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude;
                Vector2 middle = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f * size;
                float bright = Bright(old[Mathf.Clamp((int)middle.y, 0, size - 1) * size + Mathf.Clamp((int)middle.x, 0, size - 1)]);
                all += area;
                light += area * bright;
                if (bright < 0.28f) dark += area;
            }
            light /= all;
            bool twoTone = dark / all is > 0.08f and < 0.7f;

            Bounds b = mesh.bounds;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector2 p0 = uv[t[i]] * size, p1 = uv[t[i + 1]] * size, p2 = uv[t[i + 2]] * size;
                float whole = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
                if (Mathf.Abs(whole) < 1e-4f) continue;
                Vector2 low = Vector2.Min(p0, Vector2.Min(p1, p2)), high = Vector2.Max(p0, Vector2.Max(p1, p2));
                for (int y = Mathf.Max(0, (int)low.y - 2); y <= Mathf.Min(size - 1, (int)high.y + 2); y++)
                    for (int x = Mathf.Max(0, (int)low.x - 2); x <= Mathf.Min(size - 1, (int)high.x + 2); x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float g = ((p1.x - px) * (p2.y - py) - (p2.x - px) * (p1.y - py)) / whole;
                        float h = ((p2.x - px) * (p0.y - py) - (p0.x - px) * (p2.y - py)) / whole;
                        float inside = Mathf.Min(g, h, 1f - g - h);
                        int at = y * size + x;
                        if (inside <= covered[at]) continue;
                        covered[at] = inside;
                        Vector3 p = v[t[i]] * g + v[t[i + 1]] * h + v[t[i + 2]] * (1f - g - h) - b.min;
                        made[at] = Pick(coat, p.z / b.size.z, p.y / b.size.y, b.size.y / b.size.z, Bright(old[at]), light, twoTone);
                    }
            }
            picture.SetPixels32(made);
            File.WriteAllBytes(to, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }

        static Color Pick(Coat coat, float along, float up, float shape, float bright, float light, bool twoTone)
        {
            // Slanted, so the stripes look fast.
            float slant = along - (up - 0.6f) * shape * 0.5f - coat.Stripe;
            bool white = along > coat.Tip || along < coat.Back || Mathf.Abs(slant) < coat.Wide || Mathf.Abs(slant - coat.Wide * 3.2f) < coat.Wide * 0.55f;
            bool extra = up < coat.Low || up > coat.High;
            Color colour = white && !(up < coat.Low && along >= coat.Back) ? White : extra ? coat.Extra : coat.Main;
            float usual = light;
            if (twoTone)
            {
                float shade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.34f, 0.2f, bright));
                if (!white && !extra) colour = Color.Lerp(colour, coat.Dark, shade);
                usual = Mathf.Lerp(Mathf.Max(light, 0.4f), 0.15f, shade);
            }
            // The scratches and shadows of the first picture.
            return colour * Mathf.Lerp(1f, Mathf.Clamp(bright / Mathf.Max(usual, 0.05f), 0.6f, 1.25f), 0.5f);
        }

        static float Bright(Color32 c) => (c.r * 0.35f + c.g * 0.5f + c.b * 0.15f) / 255f;
    }
}
