using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SnowRoyale.EditorTools.ArenaBuilder;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the health bars look like liquid: the big one, the one of the vest, and the small ones over the fighters. Runs
    /// after PowerBuilder, which adds the bars of the vest. Safe to run again.
    /// </summary>
    public static class LiquidBuilder
    {
        const string Folder = "Assets/SnowRoyale/Bars/";

        [MenuItem("SnowRoyale/Build Health Bars")]
        public static void Build()
        {
            var hud = Object.FindAnyObjectByType<Hud>();
            Transform safe = hud.transform.Find("Safe Area");
            Material tube = Paint("LiquidBar", "SnowRoyale/LiquidBar");
            var green = new Color(0.2f, 0.84f, 0.5f);
            LiquidBar health = Tube(safe.Find("Health"), new Vector2(0f, 38f), new Vector2(440f, 34f), tube, green, new Color(1f, 0.68f, 0.2f), new Color(1f, 0.26f, 0.26f));
            var ice = new Color(0.25f, 0.62f, 1f);
            LiquidBar vest = Tube(safe.Find("Armor"), new Vector2(0f, 13f), new Vector2(440f, 20f), tube, ice, ice, ice);
            Set(hud, "healthBar", health);
            Set(hud, "armorBar", vest);

            Material back = Small("BarBack", -0.6f, 0.07f, 0.8f, 0f, 0), full = Small("BarHealth", 0f, 0.07f, 1f, 0.35f, 1), blue = Small("BarArmor", 0f, 0.045f, 1f, 0.35f, 1);
            foreach (string name in new[] { "Player", "Bot" })
            {
                string path = $"Assets/SnowRoyale/Prefabs/{name}.prefab";
                GameObject fighter = PrefabUtility.LoadPrefabContents(path);
                Transform bars = fighter.transform.Find("Health Bar");
                Bounds edge = bars.Find("Back").GetComponent<MeshFilter>().sharedMesh.bounds;
                back.SetFloat("_Left", edge.min.x);
                back.SetFloat("_Long", edge.size.x);
                back.SetFloat("_Half", edge.extents.y);
                bars.Find("Back").GetComponent<Renderer>().sharedMaterial = back;
                bars.Find("Fill").GetComponent<Renderer>().sharedMaterial = full;
                bars.Find("Armor").GetComponent<Renderer>().sharedMaterial = blue;
                PrefabUtility.SaveAsPrefabAsset(fighter, path);
                PrefabUtility.UnloadPrefabContents(fighter);
            }
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            EditorSceneManager.SaveScene(hud.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        static LiquidBar Tube(Transform bar, Vector2 at, Vector2 size, Material paint, Color full, Color half, Color empty)
        {
            if (bar.Find("Fill") is Transform old && old != null) Object.DestroyImmediate(old.gameObject);
            var rect = (RectTransform)bar;
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            var image = bar.GetComponent<Image>();
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            image.raycastTarget = false;
            image.material = paint;
            var logic = bar.GetComponent<LiquidBar>();
            if (logic == null) logic = bar.gameObject.AddComponent<LiquidBar>();
            var so = new SerializedObject(logic);
            so.FindProperty("full").colorValue = full;
            so.FindProperty("half").colorValue = half;
            so.FindProperty("empty").colorValue = empty;
            so.ApplyModifiedPropertiesWithoutUndo();
            return logic;
        }

        static Material Small(string name, float left, float half, float solid, float shine, int above)
        {
            Material paint = Paint(name, "SnowRoyale/FighterBar");
            paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Material>("Assets/SnowRoyale/Art/Unlit.mat").GetTexture("_BaseMap"));
            paint.SetFloat("_Left", left);
            paint.SetFloat("_Half", half);
            paint.SetFloat("_Solid", solid);
            paint.SetFloat("_Shine", shine);
            // The liquid is drawn after its dark background.
            paint.renderQueue = paint.shader.renderQueue + above;
            return paint;
        }

        static Material Paint(string name, string shader)
        {
            string path = $"{Folder}{name}.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint == null)
            {
                paint = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(paint, path);
            }
            paint.shader = Shader.Find(shader);
            EditorUtility.SetDirty(paint);
            return paint;
        }
    }
}
