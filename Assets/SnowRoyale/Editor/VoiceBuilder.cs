using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Puts the voice chat into the scene: the microphone button beside the small map, and the pictures over the heads of
    /// friends who talk. Safe to run again. Run "Build Home Page" after it, for the button in the lobby.
    /// </summary>
    public static class VoiceBuilder
    {
        const int Marks = 4;

        [MenuItem("SnowRoyale/Build Voice Chat")]
        public static void Build()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            Transform safe = hud.transform.Find("Safe Area");
            VoiceChat voice = Object.FindAnyObjectByType<VoiceChat>();
            if (voice == null) voice = new GameObject("Voice Chat").AddComponent<VoiceChat>();

            Remove(hud.transform, "Voice Marks");
            RectTransform root = Rect("Voice Marks", hud.transform, new Vector2(0.5f, 0.5f), Vector2.zero, 0f);
            root.SetSiblingIndex(hud.transform.Find("Sound Marks").GetSiblingIndex() + 1);
            // They move all the time. With a canvas of their own the rest of the screen is not built again for them.
            root.gameObject.AddComponent<Canvas>();
            Sprite waves = AimBuilder.Draw("TalkIcon", Waves);
            var so = new SerializedObject(voice);
            SerializedProperty marks = so.FindProperty("marks");
            marks.arraySize = Marks;
            for (int i = 0; i < Marks; i++)
            {
                RectTransform mark = Rect("Talk", root, new Vector2(0.5f, 0.5f), Vector2.zero, 58f);
                Picture(mark, Knob, new Color(0.16f, 0.62f, 0.36f, 0.95f));
                Picture(Rect("Icon", mark, new Vector2(0.5f, 0.5f), Vector2.zero, 38f), waves, Color.white);
                marks.GetArrayElementAtIndex(i).objectReferenceValue = mark;
                mark.gameObject.SetActive(false);
            }
            so.FindProperty("match").objectReferenceValue = match;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Beside the small map, where no thumb is.
            Remove(safe, "Voice");
            RectTransform holder = Rect("Voice", safe, Vector2.up, new Vector2(300f, -164f), 84f);
            holder.SetSiblingIndex(safe.Find("Mini Map").GetSiblingIndex());
            RectTransform plate = Rect("Button", holder, new Vector2(0.5f, 0.5f), Vector2.zero, 84f);
            Image look = Picture(plate, Knob, Color.white);
            look.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Link(holder.gameObject.AddComponent<VoiceButton>(), button, look, Microphone(plate, Vector2.zero, 52f), null);

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The big button in the lobby.</summary>
        internal static void LobbyButton(Transform inside, Button button, Text words)
        {
            words.rectTransform.anchoredPosition += new Vector2(26f, 0f);
            Link(inside.gameObject.AddComponent<VoiceButton>(), button, button.GetComponent<Image>(),
                Microphone(button.transform, new Vector2(-190f, 0f), 50f), words);
        }

        static void Link(VoiceButton logic, Button button, Image plate, GameObject slash, Text words)
        {
            button.transition = Selectable.Transition.None;
            var so = new SerializedObject(logic);
            so.FindProperty("voice").objectReferenceValue = Object.FindAnyObjectByType<VoiceChat>();
            so.FindProperty("button").objectReferenceValue = button;
            so.FindProperty("plate").objectReferenceValue = plate;
            so.FindProperty("slash").objectReferenceValue = slash;
            so.FindProperty("words").objectReferenceValue = words;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Draws a microphone and gives back the red line through it.</summary>
        static GameObject Microphone(Transform parent, Vector2 at, float size)
        {
            RectTransform icon = Rect("Icon", parent, new Vector2(0.5f, 0.5f), at, size);
            Picture(icon, AimBuilder.Draw("MicIcon", Mic), Color.white);
            RectTransform slash = Rect("Slash", icon, new Vector2(0.5f, 0.5f), Vector2.zero, size * 1.15f);
            Picture(slash, AimBuilder.Draw("MicOff", Slash), new Color(1f, 0.32f, 0.3f));
            return slash.gameObject;
        }

        static Sprite Knob => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        static void Remove(Transform parent, string name)
        {
            Transform old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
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

        static Image Picture(RectTransform rect, Sprite sprite, Color colour)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        // ---------- Pictures. Each says how far a point is outside the shape; the picture reaches from -1 to 1. ----------

        static float Line(Vector2 p, Vector2 a, Vector2 b, float thick)
        {
            Vector2 way = b - a;
            return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude - thick;
        }

        static float Mic(Vector2 p)
        {
            float body = Line(p, new Vector2(0f, 0.1f), new Vector2(0f, 0.56f), 0.29f);
            Vector2 q = p - new Vector2(0f, 0.08f);
            float cup = Mathf.Max(Mathf.Abs(q.magnitude - 0.52f) - 0.075f, q.y);
            float stand = Line(p, new Vector2(0f, -0.46f), new Vector2(0f, -0.78f), 0.075f);
            float foot = Line(p, new Vector2(-0.3f, -0.82f), new Vector2(0.3f, -0.82f), 0.085f);
            return Mathf.Min(Mathf.Min(body, cup), Mathf.Min(stand, foot));
        }

        static float Slash(Vector2 p) => Line(p, new Vector2(-0.68f, 0.72f), new Vector2(0.68f, -0.72f), 0.1f);

        /// <summary>A loudspeaker with two waves.</summary>
        static float Waves(Vector2 p)
        {
            float box = Mathf.Max(Mathf.Abs(p.x + 0.66f) - 0.18f, Mathf.Abs(p.y) - 0.24f);
            float horn = Mathf.Max(Mathf.Max(-0.6f - p.x, p.x + 0.1f), Mathf.Abs(p.y) - 0.62f - (p.x + 0.1f) * 0.75f);
            Vector2 q = p + new Vector2(0.15f, 0f);
            float side = (Mathf.Abs(p.y) - q.x) * 0.7f;
            float near = Mathf.Max(Mathf.Abs(q.magnitude - 0.48f) - 0.08f, side), wide = Mathf.Max(Mathf.Abs(q.magnitude - 0.86f) - 0.08f, side);
            return Mathf.Min(Mathf.Min(box, horn), Mathf.Min(near, wide));
        }
    }
}
