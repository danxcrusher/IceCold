using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SnowRoyale.EditorTools.ArenaBuilder;

namespace SnowRoyale.EditorTools
{
    /// <summary>Takes a picture of the whole map from above and puts the small and the big map on the screen. Safe to run again.</summary>
    public static class MiniMapBuilder
    {
        const string Picture = "Assets/SnowRoyale/Map/Made/MapFromAbove.png";
        const int Side = 1024;
        const float Half = MapBuilder.MapHalf + 10f;

        [MenuItem("SnowRoyale/Build Mini Map")]
        public static void Build()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            Transform safe = hud.transform.Find("Safe Area");
            Photograph();
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Picture);

            Transform old = safe.Find("Mini Map");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform root = Rect("Mini Map", safe, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // It lies above the sticks, and it changes often, so it gets its own canvas.
            root.SetSiblingIndex(Mathf.Max(safe.Find("Touch Controls").GetSiblingIndex(), safe.Find("Boost").GetSiblingIndex()) + 1);
            root.gameObject.AddComponent<Canvas>();
            root.gameObject.AddComponent<GraphicRaycaster>();
            var map = root.gameObject.AddComponent<MiniMap>();

            RectTransform small = View("Small", root, Vector2.up, new Vector2(30f, -122f), 210f, picture, out RawImage smallPicture, out MapMarks smallMarks, out Button open);
            RectTransform big = View("Big", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 38f), 680f, picture, out _, out MapMarks bigMarks, out Button close);
            Set(bigMarks, "size", 17f);
            Text tip = Label("Tip", big, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(700f, 36f), 24, TextAnchor.LowerCenter);
            tip.text = "Tap the map to close it";

            Set(map, "match", match);
            Set(map, "small", small.gameObject);
            Set(map, "smallPicture", smallPicture);
            Set(map, "smallMarks", smallMarks);
            Set(map, "openButton", open);
            Set(map, "big", big.gameObject);
            Set(map, "bigMarks", bigMarks);
            Set(map, "closeButton", close);
            Set(map, "pictureHalf", Half);
            small.gameObject.SetActive(false);
            big.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static RectTransform View(string name, Transform parent, Vector2 anchor, Vector2 at, float size, Texture2D photo, out RawImage picture, out MapMarks marks, out Button button)
        {
            RectTransform rim = Rect(name, parent, anchor, anchor, at, Vector2.one * size);
            Image edge = Panel(rim, new Color(0.92f, 0.96f, 1f, 0.95f));
            edge.raycastTarget = true;
            button = rim.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            RectTransform inside = Rect("Inside", rim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.one * -8f);
            inside.pivot = new Vector2(0.5f, 0.5f);
            inside.anchoredPosition = Vector2.zero;
            inside.gameObject.AddComponent<RectMask2D>();
            RectTransform sheet = Rect("Picture", inside, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            picture = sheet.gameObject.AddComponent<RawImage>();
            picture.texture = photo;
            picture.raycastTarget = false;
            RectTransform top = Rect("Marks", inside, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            top.pivot = new Vector2(0.5f, 0.5f);
            top.anchoredPosition = Vector2.zero;
            marks = top.gameObject.AddComponent<MapMarks>();
            marks.raycastTarget = false;
            return rim;
        }

        /// <summary>
        /// The bare hills as a photo. Trees, rocks and the lake are painted on it, because seen from this high up they
        /// would be hard to make out.
        /// </summary>
        static void Photograph()
        {
            var hidden = new List<Renderer>();
            void Hide(Component from)
            {
                foreach (Renderer look in from.GetComponentsInChildren<Renderer>())
                {
                    if (!look.enabled) continue;
                    look.enabled = false;
                    hidden.Add(look);
                }
            }
            Transform map = GameObject.Find("Map").transform;
            Hide(map.Find("Scenery"));
            Hide(map.Find("Shadows"));
            Hide(Object.FindAnyObjectByType<Storm>());
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;

            var paper = new RenderTexture(Side, Side, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var eye = new GameObject("Map Camera") { hideFlags = HideFlags.HideAndDontSave };
            var photo = new Texture2D(Side, Side, TextureFormat.RGB24, false);
            try
            {
                var view = eye.AddComponent<Camera>();
                eye.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                view.orthographic = true;
                view.orthographicSize = Half;
                view.aspect = 1f;
                view.nearClipPlane = 1f;
                view.farClipPlane = 500f;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = new Color(0.55f, 0.66f, 0.82f);
                view.allowHDR = false;
                view.targetTexture = paper;
                eye.transform.SetPositionAndRotation(Vector3.up * 300f, Quaternion.Euler(90f, 0f, 0f));
                view.Render();
                RenderTexture.active = paper;
                photo.ReadPixels(new Rect(0f, 0f, Side, Side), 0, 0);
                RenderTexture.active = null;
                view.targetTexture = null;

                // Snow is nearly white from edge to edge. More contrast and some blue make the hills easy to see.
                Color[] dots = photo.GetPixels();
                for (int i = 0; i < dots.Length; i++)
                {
                    Color c = dots[i];
                    float light = Mathf.Clamp01(c.grayscale);
                    float strong = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((light - 0.2f) / 0.75f));
                    Color cold = Color.Lerp(new Color(0.16f, 0.27f, 0.45f), new Color(0.88f, 0.94f, 1f), strong);
                    dots[i] = Color.Lerp(cold, c * 0.9f, 0.35f);
                }
                foreach (Vector2Int dot in new RectInt(0, 0, Side, Side).allPositionsWithin)
                {
                    float frozen = Frozen(At(dot));
                    if (frozen <= 0.02f) continue;
                    ref Color here = ref dots[dot.y * Side + dot.x];
                    here = Color.Lerp(here, new Color(0.3f, 0.68f, 0.95f), frozen * 0.85f);
                }
                foreach (Renderer look in map.Find("Scenery").GetComponentsInChildren<Renderer>())
                    if (look.name.StartsWith("Rock")) Blot(dots, look.bounds, 0.42f, new Color(0.42f, 0.47f, 0.56f), new Color(0.24f, 0.28f, 0.36f));
                foreach (Breakable tree in Object.FindObjectsByType<Breakable>())
                    if (tree.tree) Blot(dots, tree.GetComponent<Renderer>().bounds, 0.36f, new Color(0.25f, 0.52f, 0.42f), new Color(0.1f, 0.27f, 0.25f));
                photo.SetPixels(dots);
                File.WriteAllBytes(Picture, photo.EncodeToPNG());
            }
            finally
            {
                RenderSettings.fog = fog;
                foreach (Renderer look in hidden) look.enabled = true;
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(paper);
                Object.DestroyImmediate(photo);
            }
            ice = null;
            AssetDatabase.ImportAsset(Picture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Picture);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = Side;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.crunchedCompression = true;
            importer.compressionQuality = 60;
            importer.SaveAndReimport();
        }

        static byte[] ice;
        static int iceSize;
        static float iceScale;

        static Vector2 At(Vector2Int dot) => new Vector2((dot.x + 0.5f) / Side * 2f - 1f, (dot.y + 0.5f) / Side * 2f - 1f) * Half;

        /// <summary>1 on the lake, 0 on snow. Read the same way as GroundMap does it.</summary>
        static float Frozen(Vector2 at)
        {
            if (ice == null)
            {
                ice = File.ReadAllBytes("Assets/SnowRoyale/Map/Made/Ice.bytes");
                var ground = new SerializedObject(Object.FindAnyObjectByType<GroundMap>());
                iceSize = ground.FindProperty("iceSize").intValue;
                iceScale = iceSize / ((ground.FindProperty("size").intValue - 1) * ground.FindProperty("cell").floatValue);
            }
            int x = (int)(at.x * iceScale + iceSize * 0.5f), z = (int)(at.y * iceScale + iceSize * 0.5f);
            // Two bytes for every point: the ice and the deep snow.
            return x < 0 || z < 0 || x >= iceSize || z >= iceSize ? 0f : ice[(z * iceSize + x) * 2] / 255f;
        }

        /// <summary>A round spot with a dark edge.</summary>
        /// <param name="share">How much of its real width it gets.</param>
        static void Blot(Color[] dots, Bounds real, float share, Color fill, Color edge)
        {
            float dot = Half * 2f / Side, radius = Mathf.Max((real.size.x + real.size.z) * 0.5f * share, 1.6f);
            float px = (real.center.x + Half) / dot, py = (real.center.z + Half) / dot, reach = radius / dot;
            for (int y = Mathf.Max(0, (int)(py - reach - 1f)); y <= Mathf.Min(Side - 1, py + reach + 1f); y++)
                for (int x = Mathf.Max(0, (int)(px - reach - 1f)); x <= Mathf.Min(Side - 1, px + reach + 1f); x++)
                {
                    float away = new Vector2(x + 0.5f - px, y + 0.5f - py).magnitude;
                    float cover = Mathf.Clamp01(reach - away + 0.5f);
                    if (cover <= 0f) continue;
                    Color colour = Color.Lerp(fill, edge, Mathf.Clamp01(away - reach + 2f));
                    dots[y * Side + x] = Color.Lerp(dots[y * Side + x], colour, cover * 0.92f);
                }
        }
    }
}
