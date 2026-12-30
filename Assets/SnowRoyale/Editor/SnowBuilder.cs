using System.IO;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the small bumps of the snow out of noise: ripples blown by the wind, soft lumps and rough grains.
    /// The picture stores which way the surface leans at every spot, and where the snow has an icy crust.
    /// </summary>
    public static class SnowBuilder
    {
        const string Path = "Assets/SnowRoyale/Map/Made/SnowBumps.png";
        const int Side = 512;

        public static Texture2D Picture => AssetDatabase.LoadAssetAtPath<Texture2D>(Path);

        [MenuItem("SnowRoyale/Build Snow Bumps")]
        public static void Build()
        {
            var random = new Random(77);
            float[] bend = Noise(random, 3, 3), lumps = Noise(random, 7, 7), small = Noise(random, 19, 19);
            float[] ripples = Noise(random, 5, 16), crossing = Noise(random, 9, 30), grain = Noise(random, 110, 110), crust = Noise(random, 5, 5);
            var height = new float[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    int i = y * Side + x;
                    // Bend the ripples, because the wind never blows perfectly straight.
                    int from = Mod(y + (int)((bend[i] - 0.5f) * 190f)) * Side + x;
                    float ridge = 1f - Mathf.Abs(ripples[from] * 2f - 1f), ridge2 = 1f - Mathf.Abs(crossing[from] * 2f - 1f);
                    height[i] = ridge * ridge * 0.55f + ridge2 * ridge2 * 0.16f + lumps[i] * 1.5f + small[i] * 0.32f + grain[i] * 0.05f;
                }

            var pixels = new Color[Side * Side];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    float left = height[y * Side + Mod(x - 1)], right = height[y * Side + Mod(x + 1)];
                    float down = height[Mod(y - 1) * Side + x], up = height[Mod(y + 1) * Side + x];
                    float icy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.7f, crust[y * Side + x])) * (0.6f + 0.4f * grain[y * Side + x]);
                    pixels[y * Side + x] = new Color(Lean(left - right), Lean(down - up), icy);
                }

            var picture = new Texture2D(Side, Side, TextureFormat.RGB24, false);
            picture.SetPixels(pixels);
            File.WriteAllBytes(Path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = Side;
            importer.anisoLevel = 2;
            // The usual strong packing would make steps in the light.
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static float Lean(float drop) => Mathf.Clamp01(0.5f + drop * 4.5f);
        static int Mod(int i) => (i % Side + Side) % Side;

        /// <summary>Soft random hills from 0 to 1. They fit together at the edges, so the picture can repeat.</summary>
        static float[] Noise(Random random, int across, int along)
        {
            var grid = new Vector2[across * along];
            // Every corner gets a slope in a random direction. Random heights would show the straight lines of the grid.
            for (int i = 0; i < grid.Length; i++)
            {
                float turn = (float)random.NextDouble() * Mathf.PI * 2f;
                grid[i] = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
            }
            var all = new float[Side * Side];
            for (int y = 0; y < Side; y++)
            {
                float v = (float)y / Side * along;
                int iy = (int)v, ny = (iy + 1) % along;
                float dy = v - iy, fy = Ease(dy);
                for (int x = 0; x < Side; x++)
                {
                    float u = (float)x / Side * across;
                    int ix = (int)u, nx = (ix + 1) % across;
                    float dx = u - ix, fx = Ease(dx);
                    float Slope(int gx, int gy, float ax, float ay) => Vector2.Dot(grid[gy * across + gx], new Vector2(ax, ay));
                    all[y * Side + x] = 0.5f + 0.75f * Mathf.Lerp(Mathf.Lerp(Slope(ix, iy, dx, dy), Slope(nx, iy, dx - 1f, dy), fx),
                        Mathf.Lerp(Slope(ix, ny, dx, dy - 1f), Slope(nx, ny, dx - 1f, dy - 1f), fx), fy);
                }
            }
            return all;
        }

        /// <summary>Starts and stops so gently that the light shows no lines between the cells.</summary>
        static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}
