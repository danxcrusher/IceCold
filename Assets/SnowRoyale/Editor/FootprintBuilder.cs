using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the picture of a footprint from the yeti's own feet, by looking at the soles from below. It also tells
    /// the yeti where that picture sits on its feet, so a print lands exactly where the foot does.
    /// </summary>
    static class FootprintBuilder
    {
        public const float Size = 0.64f;
        const string Made = "Assets/SnowRoyale/Map/Made/Footprint";
        const int Side = 128, Fine = 4;

        [MenuItem("SnowRoyale/Build Footprints")]
        public static void Build()
        {
            var picture = new Texture2D(Side * 2, Side, TextureFormat.RGB24, false);
            foreach (string name in new[] { "Player", "Bot" })
            {
                string path = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                var yeti = root.GetComponentInChildren<YetiModel>();
                var so = new SerializedObject(yeti);
                for (int i = 0; i < 2; i++)
                {
                    Vector3[] sole = Sole(yeti, i == 0 ? "LeftFoot" : "RightFoot", out Transform foot);
                    float low = sole.Min(p => p.y);
                    // The ankle leans out over the heel, so only what is near the ground counts for the middle.
                    Vector3[] near = sole.Where(p => p.y < low + 0.05f).ToArray();
                    Vector3 middle = new Vector3(near.Min(p => p.x) + near.Max(p => p.x), low * 2f, near.Min(p => p.z) + near.Max(p => p.z)) * 0.5f;
                    string side = i == 0 ? "left" : "right";
                    so.FindProperty(side + "Sole").vector3Value = foot.InverseTransformPoint(middle);
                    so.FindProperty(side + "Toes").vector3Value = foot.InverseTransformDirection(yeti.transform.forward);
                    Draw(picture, i * Side, sole, middle, yeti.transform);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            File.WriteAllBytes(Made + ".png", picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Made + ".png");
            var importer = (TextureImporter)AssetImporter.GetAtPath(Made + ".png");
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            var paint = AssetDatabase.LoadAssetAtPath<Material>(Made + ".mat");
            if (paint == null)
            {
                paint = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/SnowRoyale/Map/Footprint.shader"));
                AssetDatabase.CreateAsset(paint, Made + ".mat");
            }
            paint.SetTexture("_Print", AssetDatabase.LoadAssetAtPath<Texture2D>(Made + ".png"));
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssets();
        }

        public static Material Material => AssetDatabase.LoadAssetAtPath<Material>(Made + ".mat");

        /// <summary>The corners of every triangle that moves with this foot, three by three.</summary>
        static Vector3[] Sole(YetiModel yeti, string name, out Transform foot)
        {
            Transform bone = foot = yeti.GetComponentsInChildren<Transform>().First(t => t.name == name);
            var skin = yeti.GetComponentInChildren<SkinnedMeshRenderer>();
            var pose = new Mesh();
            skin.BakeMesh(pose, true);
            Vector3[] points = pose.vertices;
            Object.DestroyImmediate(pose);
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            Transform[] bones = skin.bones;
            bool Mine(int v) => bones[weights[v].boneIndex0].IsChildOf(bone);
            int[] triangles = skin.sharedMesh.triangles;
            return Enumerable.Range(0, triangles.Length / 3)
                .Where(t => Mine(triangles[t * 3]) && Mine(triangles[t * 3 + 1]) && Mine(triangles[t * 3 + 2]))
                .SelectMany(t => new[] { triangles[t * 3], triangles[t * 3 + 1], triangles[t * 3 + 2] })
                .Select(v => skin.transform.TransformPoint(points[v])).ToArray();
        }

        static void Draw(Texture2D picture, int left, Vector3[] sole, Vector3 middle, Transform yeti)
        {
            const int big = Side * Fine;
            var height = new float[big * big];
            System.Array.Fill(height, 1f);
            Vector2 Place(Vector3 p)
            {
                p -= middle;
                return new Vector2(Vector3.Dot(p, yeti.right) / Size + 0.5f, Vector3.Dot(p, yeti.forward) / Size + 0.5f) * big;
            }
            for (int t = 0; t < sole.Length; t += 3)
            {
                Vector2 a = Place(sole[t]), b = Place(sole[t + 1]), c = Place(sole[t + 2]);
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 0.0001f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.Min(big - 1, (int)Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.Min(big - 1, (int)Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float v = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / area;
                        float w = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / area;
                        if (v < 0f || w < 0f || v + w > 1f) continue;
                        float h = sole[t].y + (sole[t + 1].y - sole[t].y) * v + (sole[t + 2].y - sole[t].y) * w - middle.y;
                        height[y * big + x] = Mathf.Min(height[y * big + x], h);
                    }
            }

            // The foot sinks a few centimetres into the snow, so everything lower than that leaves a mark.
            var deep = new float[Side * Side];
            for (int i = 0; i < height.Length; i++)
                deep[i / big / Fine * Side + i % big / Fine] += (1f - Mathf.SmoothStep(0f, 1f, (height[i] - 0.03f) / 0.05f)) / (Fine * Fine);
            float[] soft = Blur(deep, 1), wide = Blur(Blur(deep, 4), 3);
            for (int i = 0; i < deep.Length; i++)
            {
                // Never touch the edge, or the prints would get square borders.
                int x = i % Side, y = i / Side;
                float edge = Mathf.Clamp01((Mathf.Min(Mathf.Min(x, Side - 1 - x), Mathf.Min(y, Side - 1 - y)) - 2) / 4f);
                float rim = Mathf.Clamp01(wide[i] * 1.6f) * (1f - soft[i]);
                picture.SetPixel(left + x, y, new Color(soft[i] * edge, rim * edge, 0f));
            }
        }

        static float[] Blur(float[] from, int reach)
        {
            var to = new float[from.Length];
            for (int y = 0; y < Side; y++)
                for (int x = 0; x < Side; x++)
                {
                    float sum = 0f;
                    int count = 0;
                    for (int v = Mathf.Max(0, y - reach); v <= Mathf.Min(Side - 1, y + reach); v++)
                        for (int u = Mathf.Max(0, x - reach); u <= Mathf.Min(Side - 1, x + reach); u++, count++) sum += from[v * Side + u];
                    to[y * Side + x] = sum / count;
                }
            return to;
        }
    }
}
