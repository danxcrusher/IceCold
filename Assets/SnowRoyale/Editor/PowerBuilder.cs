using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SnowRoyale.EditorTools.ArenaBuilder;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Makes the vest and the speed boost that come out of boxes, and the bars and words that show them.
    /// Safe to run again.
    /// </summary>
    public static class PowerBuilder
    {
        const string Folder = "Assets/SnowRoyale/Prefabs/";
        static readonly Color Yellow = new Color(1f, 0.85f, 0.25f);

        [MenuItem("SnowRoyale/Build Power-ups")]
        public static void Build()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            var loot = Object.FindAnyObjectByType<LootSystem>();
            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/SnowRoyale/Art/Lit.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/SnowRoyale/Art/Unlit.mat");

            Set(loot, "vest", Lean("PowerVest", Vest()));
            Set(loot, "bolt", Lean("PowerBolt", Bolt()));
            Set(loot, "drone", SaveMesh("PowerDrone", Drone()));
            Set(loot, "paint", lit);
            Set(loot, "shine", Shine());
            Set(loot, "gunGlow", AssetDatabase.LoadAssetAtPath<Mesh>("Assets/SnowRoyale/Art/PickupGlow.asset"));
            Set(loot, "vestGlow", Glow("PowerVestGlow", Skin));
            Set(loot, "boltGlow", Glow("PowerBoltGlow", Orange));
            Set(loot, "droneGlow", Glow("PowerDroneGlow", Purple));

            Mesh bar = SaveMesh("ArmorBarFill", new LowPolyMesh().Quad(
                new Vector3(0f, -0.045f, 0f), new Vector3(0f, 0.045f, 0f), new Vector3(1.2f, 0.045f, 0f), new Vector3(1.2f, -0.045f, 0f), Skin));
            foreach (string fighter in new[] { "Player", "Bot" }) AddBar($"{Folder}{fighter}.prefab", bar, unlit);

            Transform safe = hud.transform.Find("Safe Area");
            foreach (string name in new[] { "Armor", "Boost" })
            {
                Transform old = safe.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            int under = safe.Find("Health").GetSiblingIndex();
            var bottom = new Vector2(0.5f, 0f);
            RectTransform armor = Rect("Armor", safe, bottom, bottom, new Vector2(0f, 18f), new Vector2(420f, 18f));
            armor.SetSiblingIndex(under);
            Panel(armor, new Color(0.1f, 0.13f, 0.18f, 0.85f));
            armor.gameObject.SetActive(false);
            Text boost = Label("Boost", safe, bottom, new Vector2(0f, 265f), new Vector2(420f, 76f), 28, TextAnchor.LowerCenter);
            boost.transform.SetSiblingIndex(under);
            boost.color = Yellow;
            boost.text = string.Empty;
            // The big map covers the texts in the middle.
            if (safe.Find("Mini Map") is Transform map && map != null) map.SetSiblingIndex(boost.transform.GetSiblingIndex() + 1);
            Set(hud, "boostText", boost);

            // A new button must not move the ones that are there already.
            var controls = Object.FindAnyObjectByType<PlayerControls>();
            // The page for moving the buttons knows this one, so an old one stays.
            Transform touch = safe.Find("Touch Controls"), reload = touch.Find("Reload");
            Set(controls, "reloadButton", reload != null ? reload.GetComponent<HoldButton>() : AimBuilder.ReloadButton((RectTransform)touch));

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
            LiquidBuilder.Build();
        }

        /// <summary>Hangs a thin blue bar over the health bar.</summary>
        static void AddBar(string path, Mesh bar, Material paint)
        {
            GameObject fighter = PrefabUtility.LoadPrefabContents(path);
            var body = fighter.GetComponent<Combatant>();
            Transform bars = fighter.transform.Find("Health Bar"), old = bars.Find("Armor");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            GameObject armor = Visual("Armor", bars, bar, paint);
            armor.layer = bars.gameObject.layer;
            armor.transform.localPosition = new Vector3(-0.6f, 0.17f, -0.03f);
            armor.SetActive(false);
            Set(body, "armorFill", armor.transform);
            PrefabUtility.SaveAsPrefabAsset(fighter, path);
            PrefabUtility.UnloadPrefabContents(fighter);
        }

        static Mesh Glow(string name, int color) => SaveMesh(name, new LowPolyMesh().Disc(new Vector3(0f, 0.05f, 0f), 0.85f, 14, color));

        /// <summary>Like the light under guns, but it keeps the colours as they are.</summary>
        static Material Shine()
        {
            const string path = "Assets/SnowRoyale/Light/PowerGlow.mat";
            var shine = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (shine == null)
            {
                shine = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/SnowRoyale/Light/RingGlow.mat"));
                AssetDatabase.CreateAsset(shine, path);
            }
            shine.SetColor("_BaseColor", Color.white * 1.25f);
            EditorUtility.SetDirty(shine);
            return shine;
        }

        /// <summary>Leans back, so that the camera high up sees the front.</summary>
        static Mesh Lean(string name, LowPolyMesh source)
        {
            Mesh mesh = SaveMesh(name, source);
            Quaternion back = Quaternion.Euler(50f, 0f, 0f);
            mesh.vertices = System.Array.ConvertAll(mesh.vertices, v => back * v);
            mesh.normals = System.Array.ConvertAll(mesh.normals, n => back * n);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>A small flying robot with four propellers: the UAV.</summary>
        static LowPolyMesh Drone()
        {
            var mesh = new LowPolyMesh()
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.16f, 0.4f), Purple)
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(1f, 0.06f, 0.09f), Gun, 45f)
                .Box(new Vector3(0f, 0.1f, 0f), new Vector3(1f, 0.06f, 0.09f), Gun, -45f)
                .Box(new Vector3(0f, 0.1f, 0.21f), new Vector3(0.12f, 0.1f, 0.06f), Tracer);
            foreach (float x in new[] { -0.36f, 0.36f })
                foreach (float z in new[] { -0.36f, 0.36f })
                    mesh.Cylinder(new Vector3(x, 0.14f, z), 0.24f, 0.24f, 0.03f, 12, Snow).Cylinder(new Vector3(x, 0.12f, z), 0.07f, 0.07f, 0.1f, 6, Red);
            return mesh;
        }

        /// <summary>A thick blue vest with a white plate on the chest and on the back.</summary>
        static LowPolyMesh Vest() => new LowPolyMesh()
            .Box(new Vector3(0f, 0.22f, 0f), new Vector3(0.62f, 0.5f, 0.3f), Skin)
            .Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.36f, 0.3f, 0.38f), Snow)
            .Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.66f, 0.08f, 0.34f), Gun)
            .Box(new Vector3(-0.21f, 0.55f, 0f), new Vector3(0.14f, 0.18f, 0.26f), Skin)
            .Box(new Vector3(0.21f, 0.55f, 0f), new Vector3(0.14f, 0.18f, 0.26f), Skin)
            .Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.12f, 0.2f, 0.42f), Orange);

        /// <summary>A yellow flash of lightning.</summary>
        static LowPolyMesh Bolt()
        {
            var mesh = new LowPolyMesh();
            Slab(mesh, new Vector2(-0.12f, 0.75f), new Vector2(0.26f, 0.75f), new Vector2(0.1f, 0.3f), new Vector2(-0.3f, 0.22f));
            Slab(mesh, new Vector2(-0.3f, 0.36f), new Vector2(0.32f, 0.36f), new Vector2(0.26f, 0.2f), new Vector2(-0.3f, 0.2f));
            Slab(mesh, new Vector2(-0.02f, 0.3f), new Vector2(0.32f, 0.3f), new Vector2(-0.16f, -0.22f), new Vector2(-0.2f, -0.2f));
            return mesh;
        }

        /// <summary>A flat piece with four corners, given clockwise from the top left.</summary>
        static void Slab(LowPolyMesh mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            Vector3 front = Vector3.back * 0.09f, back = Vector3.forward * 0.09f;
            Vector3 A = a, B = b, C = c, D = d;
            mesh.Quad(A + front, B + front, C + front, D + front, Tracer);
            mesh.Quad(B + back, A + back, D + back, C + back, Tracer);
            var corners = new[] { A, B, C, D };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = corners[i], q = corners[(i + 1) % 4];
                mesh.Quad(p + back, q + back, q + front, p + front, Orange);
            }
        }
    }
}
