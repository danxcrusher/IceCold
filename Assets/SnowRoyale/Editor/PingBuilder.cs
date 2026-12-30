using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale.EditorTools
{
    /// <summary>Puts the ping number at the left edge of the screen, halfway up. Safe to run again.</summary>
    public static class PingBuilder
    {
        [MenuItem("SnowRoyale/Build Ping Number")]
        public static void Build()
        {
            Transform area = Object.FindAnyObjectByType<Hud>().transform.Find("Safe Area");
            Transform old = area.Find("Ping");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // Same letters and dark edge as the other texts.
            var like = (Text)new SerializedObject(Object.FindAnyObjectByType<Hud>()).FindProperty("killsText").objectReferenceValue;
            Text label = Object.Instantiate(like, area);
            label.name = "Ping";
            label.text = "35 ms";
            label.fontSize = 24;
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(14f, 40f);
            rect.sizeDelta = new Vector2(120f, 34f);
            label.gameObject.AddComponent<PingLabel>();

            EditorSceneManager.MarkSceneDirty(area.gameObject.scene);
            EditorSceneManager.SaveScene(area.gameObject.scene);
        }
    }
}
