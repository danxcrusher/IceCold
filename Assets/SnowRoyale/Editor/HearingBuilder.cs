using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale.EditorTools
{
    /// <summary>
    /// Puts the marks for steps and fights round the player on the screen, and moves the ears from the camera to the yeti.
    /// Safe to run again.
    /// </summary>
    public static class HearingBuilder
    {
        const int Marks = 6;

        [MenuItem("SnowRoyale/Build Sound Marks")]
        public static void Build()
        {
            var match = Object.FindAnyObjectByType<MatchManager>();
            var hud = Object.FindAnyObjectByType<Hud>();
            Sprite pin = AimBuilder.Draw("Pin", Pin), step = AimBuilder.Draw("StepIcon", Foot), fight = AimBuilder.Draw("FightIcon", Bang);

            Transform old = hud.transform.Find("Sound Marks");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            RectTransform root = Rect("Sound Marks", hud.transform, 0f, 0f);
            root.SetSiblingIndex(1);
            // They move all the time. With a canvas of their own the rest of the screen is not built again for them.
            root.gameObject.AddComponent<Canvas>();
            var hearing = root.gameObject.AddComponent<Hearing>();
            var so = new SerializedObject(hearing);
            SerializedProperty marks = so.FindProperty("marks"), icons = so.FindProperty("icons");
            marks.arraySize = icons.arraySize = Marks;
            for (int i = 0; i < Marks; i++)
            {
                Image mark = Picture(Rect("Mark", root, 104f, 0f), pin), icon = Picture(Rect("Icon", mark.transform, 56f, -10f), step);
                marks.GetArrayElementAtIndex(i).objectReferenceValue = mark;
                icons.GetArrayElementAtIndex(i).objectReferenceValue = icon;
                mark.gameObject.SetActive(false);
            }
            so.FindProperty("match").objectReferenceValue = match;
            so.FindProperty("step").objectReferenceValue = step;
            so.FindProperty("fight").objectReferenceValue = fight;
            so.ApplyModifiedPropertiesWithoutUndo();

            var sounds = Object.FindAnyObjectByType<Sounds>();
            foreach (AudioListener ears in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
                if (ears.gameObject != sounds.gameObject) Object.DestroyImmediate(ears);
            if (sounds.GetComponent<AudioListener>() == null) sounds.gameObject.AddComponent<AudioListener>();
            sounds.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            EditorSceneManager.MarkSceneDirty(match.gameObject.scene);
            EditorSceneManager.SaveScene(match.gameObject.scene);
        }

        static RectTransform Rect(string name, Transform parent, float size, float y)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = new Vector2(0f, y);
            return rect;
        }

        static Image Picture(RectTransform rect, Sprite sprite)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // ---------- Pictures. Each says how far a point is outside the shape; the picture reaches from -1 to 1. ----------

        /// <summary>A disc with a point at the top.</summary>
        static float Pin(Vector2 p)
        {
            float disc = (p - new Vector2(0f, -0.19f)).magnitude - 0.7f;
            float point = Mathf.Max((Mathf.Abs(p.x) * 1.15f + p.y - 0.93f) * 0.66f, 0.2f - p.y);
            return Mathf.Min(disc, point);
        }

        /// <summary>A big paw with three toes.</summary>
        static float Foot(Vector2 p)
        {
            float shape = Oval(p, new Vector2(0f, -0.3f), new Vector2(0.44f, 0.54f));
            shape = Mathf.Min(shape, Oval(p, new Vector2(-0.46f, 0.42f), new Vector2(0.17f, 0.24f)));
            shape = Mathf.Min(shape, Oval(p, new Vector2(0f, 0.62f), new Vector2(0.18f, 0.27f)));
            return Mathf.Min(shape, Oval(p, new Vector2(0.46f, 0.42f), new Vector2(0.17f, 0.24f)));
        }

        static float Oval(Vector2 p, Vector2 middle, Vector2 half)
        {
            Vector2 q = p - middle;
            return (new Vector2(q.x / half.x, q.y / half.y).magnitude - 1f) * Mathf.Min(half.x, half.y);
        }

        /// <summary>The star of an explosion.</summary>
        static float Bang(Vector2 p)
        {
            float turn = Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) * 8f, 1f);
            float tip = 1f - Mathf.Abs(turn * 2f - 1f);
            return (p.magnitude - Mathf.Lerp(0.95f, 0.45f, tip)) * 0.6f;
        }
    }
}
