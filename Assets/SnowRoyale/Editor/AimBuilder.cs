using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Puts the aim help into the scene: the shoot and roll buttons for phones, the mark round enemies,
    /// and the dodge roll on the fighters.
    /// Safe to run again. It keeps numbers you changed on AimAssist and does not touch anything else.
    /// </summary>
    public static class AimBuilder
    {
        const string Folder = "Assets/SnowRoyale/Aim";
        const int Side = 128;

        [MenuItem("SnowRoyale/Build Aim Help")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Sprite corners = Draw("Corners", Corners), bullet = Draw("ShootIcon", Bullet), tumble = Draw("RollIcon", RoundArrow);

            var match = Object.FindAnyObjectByType<MatchManager>();
            var controls = Object.FindAnyObjectByType<PlayerControls>();
            var hud = Object.FindAnyObjectByType<Hud>();
            var assist = match.GetComponentInChildren<AimAssist>();
            if (assist == null)
            {
                assist = new GameObject("Aim Assist").AddComponent<AimAssist>();
                assist.transform.SetParent(match.transform, false);
            }
            Set(match, "assist", assist);

            var touch = (RectTransform)hud.transform.Find("Safe Area/Touch Controls");
            // After the aim stick, so that these get the finger first.
            HoldButton shoot = RoundButton("Shoot", touch, bullet, new Vector2(-115f, 425f), 160f, new Color(1f, 0.54f, 0.19f, 0.75f));
            Set(controls, "shootButton", shoot);
            Set(controls, "rollButton", RoundButton("Roll", touch, tumble, new Vector2(-435f, 325f), 140f, new Color(0.16f, 0.5f, 0.85f, 0.7f)));
            Set(controls, "reloadButton", ReloadButton(touch));
            Set(controls, "jumpButton", RoundButton("Jump", touch, Draw("JumpIcon", UpArrow), new Vector2(-435f, 160f), 130f, new Color(0.36f, 0.42f, 0.86f, 0.75f)));
            foreach (string fighter in new[] { "Player", "Bot" }) AddRoll($"Assets/SnowRoyale/Prefabs/{fighter}.prefab");

            // The lock works by itself now, so its button goes.
            Transform button = touch.Find("Lock");
            if (button != null) Object.DestroyImmediate(button.gameObject);
            AssetDatabase.DeleteAsset($"{Folder}/LockIcon.png");
            Transform old = hud.transform.Find("Target Mark");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform mark = Rect("Target Mark", hud.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 128f);
            // Under all the text and buttons.
            mark.SetAsFirstSibling();
            var look = mark.gameObject.AddComponent<Image>();
            look.sprite = corners;
            look.raycastTarget = false;
            look.enabled = false;
            var logic = mark.gameObject.AddComponent<TargetMark>();
            Set(logic, "match", match);
            Set(logic, "assist", assist);
            Set(logic, "mark", mark);
            Set(logic, "corners", look);

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>First numbers for every gun. Change them on the guns in the Weapons folder.</summary>
        [MenuItem("SnowRoyale/Reset Aim Help Numbers Of All Guns")]
        public static void SetNumbers()
        {
            void Gun(WeaponClass gun, float range, float turn, float lead, float magnet)
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/SnowRoyale/Weapons/{gun}.asset");
                weapon.lockRange = range;
                weapon.lockStrength = turn;
                weapon.lockLead = lead;
                weapon.magnetStrength = magnet;
                EditorUtility.SetDirty(weapon);
            }
            // Every gun now locks on anybody on the screen; AimAssist stops at its edge. Quick guns hold on the hardest.
            Gun(WeaponClass.MachinePistol, 23f, 1f, 0.95f, 0.6f);
            Gun(WeaponClass.Pistol, 23f, 0.9f, 0.95f, 0.6f);
            Gun(WeaponClass.QuickPistol, 23f, 0.95f, 0.95f, 0.6f);
            Gun(WeaponClass.FastRifle, 29f, 0.9f, 0.95f, 0.55f);
            Gun(WeaponClass.AssaultRifle, 30f, 0.85f, 0.95f, 0.55f);
            Gun(WeaponClass.HeavyRifle, 31f, 0.8f, 0.95f, 0.5f);
            Gun(WeaponClass.GrenadeLauncher, 26f, 0.7f, 0.75f, 0.4f);
            Gun(WeaponClass.BigLauncher, 26f, 0.65f, 0.75f, 0.4f);
            // One hit of these hurts a lot, so they turn a little slower.
            Gun(WeaponClass.LightSniper, 36f, 0.7f, 0.95f, 0.45f);
            Gun(WeaponClass.RoyalSniper, 39f, 0.65f, 0.95f, 0.4f);
            Gun(WeaponClass.Sniper, 39f, 0.6f, 0.95f, 0.4f);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Lets a fighter do dodge rolls. Numbers that were changed on the prefab stay.</summary>
        static void AddRoll(string path)
        {
            GameObject fighter = PrefabUtility.LoadPrefabContents(path);
            if (fighter.GetComponent<DodgeRoll>() == null)
            {
                fighter.AddComponent<DodgeRoll>();
                PrefabUtility.SaveAsPrefabAsset(fighter, path);
            }
            PrefabUtility.UnloadPrefabContents(fighter);
        }

        internal static HoldButton ReloadButton(RectTransform touch) =>
            RoundButton("Reload", touch, Draw("ReloadIcon", Magazine), new Vector2(-285f, 455f), 120f, new Color(0.2f, 0.62f, 0.42f, 0.75f));

        static HoldButton RoundButton(string name, RectTransform parent, Sprite icon, Vector2 at, float size, Color colour)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform rect = Rect(name, parent, Vector2.right, at, size);
            var plate = rect.gameObject.AddComponent<Image>();
            plate.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            plate.color = colour;
            var picture = Rect("Icon", rect, new Vector2(0.5f, 0.5f), Vector2.zero, size * 0.6f).gameObject.AddComponent<Image>();
            picture.sprite = icon;
            picture.raycastTarget = false;
            return rect.gameObject.AddComponent<HoldButton>();
        }

        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 at, float size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = at;
            return rect;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Pictures. Each says how far a point is outside the shape; the picture reaches from -1 to 1. ----------

        /// <summary>An arrow up over a line.</summary>
        static float UpArrow(Vector2 p)
        {
            float side = Mathf.Abs(p.x);
            float head = Mathf.Max((side + p.y - 0.82f) * 0.7071f, 0.18f - p.y), stem = Mathf.Max(side - 0.2f, Mathf.Max(p.y - 0.2f, -0.42f - p.y));
            float line = Mathf.Max(side - 0.6f, Mathf.Abs(p.y + 0.72f) - 0.1f);
            return Mathf.Min(head, Mathf.Min(stem, line));
        }

        static float Corners(Vector2 p)
        {
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            float frame = Mathf.Abs(Round(p, 0.88f, 0.2f)) - 0.045f;
            // Only the corners of the frame stay.
            return Mathf.Max(frame, 0.52f - Mathf.Min(p.x, p.y));
        }

        /// <summary>A magazine with bullets on top, and an arrow that says it goes in.</summary>
        static float Magazine(Vector2 p)
        {
            // It bends a little to the front.
            Vector2 q = p - new Vector2(-0.28f + 0.12f * p.y * p.y, -0.15f);
            float box = Round(q, new Vector2(0.3f, 0.6f), 0.08f);
            float bullet = Mathf.Max(new Vector2(q.x / 0.22f, (q.y - 0.66f) / 0.3f).magnitude - 1f, 0f) * 0.22f - 0.001f;
            Vector2 r = p - new Vector2(0.55f, 0f);
            float shaft = Mathf.Max(Mathf.Abs(r.x) - 0.09f, Mathf.Max(-r.y - 0.55f, r.y - 0.1f));
            float tip = Mathf.Max(-r.y, (Mathf.Abs(r.x) * 1.3f + r.y - 0.5f) * 0.61f);
            return Mathf.Min(Mathf.Min(box, bullet), Mathf.Min(shaft, tip));
        }

        /// <summary>A box with round corners.</summary>
        static float Round(Vector2 p, Vector2 half, float corner)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * corner;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - corner;
        }

        /// <summary>Three quarters of a ring that ends in an arrow.</summary>
        static float RoundArrow(Vector2 p)
        {
            float ring = Mathf.Abs(p.magnitude - 0.6f) - 0.11f;
            float gap = Mathf.Max(-p.x, -p.y);
            // The tip of the arrow points down, at the right end of the ring.
            Vector2 tip = p - new Vector2(0.6f, -0.12f);
            float arrow = Mathf.Max(tip.y - 0.42f, (Mathf.Abs(tip.x) * 1.25f - tip.y) * 0.62f);
            return Mathf.Min(Mathf.Max(ring, -gap), arrow);
        }

        static float Bullet(Vector2 p)
        {
            p = new Vector2(p.x - p.y, p.x + p.y) * 0.7071f;
            float half = p.y > 0.15f ? 0.3f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((p.y - 0.15f) / 0.75f, 2f))) : 0.3f;
            float body = Mathf.Max(Mathf.Abs(p.x) - half, -0.85f - p.y, p.y - 0.9f);
            // A gap between the tip and the case.
            return Mathf.Max(body, 0.05f - Mathf.Abs(p.y + 0.02f));
        }

        static float Round(Vector2 p, float half, float corner)
        {
            Vector2 q = p - Vector2.one * (half - corner);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(0f, Mathf.Max(q.x, q.y)) - corner;
        }

        internal static Sprite Draw(string name, Func<Vector2, float> shape)
        {
            var picture = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
            picture.SetPixels32(Enumerable.Range(0, Side * Side).Select(i =>
            {
                Vector2 p = new Vector2(i % Side + 0.5f, i / Side + 0.5f) * (2f / Side) - Vector2.one;
                return (Color32)new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - shape(p) * Side * 0.5f));
            }).ToArray());
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
