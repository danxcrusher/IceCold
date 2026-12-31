using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// Lets a game controller use every page: the cross or the left stick moves a ring from button to button, A presses,
    /// B goes back. It finds the buttons by itself, so new pages only need a line in the list.
    /// </summary>
    public sealed partial class PadMenu : MonoBehaviour
    {
        [Serializable]
        public struct Page
        {
            public GameObject shown;
            [Tooltip("Where the ring starts.")]
            public Selectable first;
            [Tooltip("What B presses, or nothing.")]
            public Button back;
        }

        const float Push = 0.55f, FirstRepeat = 0.4f, NextRepeat = 0.14f, Margin = 9f;

        [Tooltip("The page on top comes first.")]
        [SerializeField] Page[] pages;
        [SerializeField] RectTransform ring;

        /// <summary>True while a page is open, so that the yeti does not move together with the ring.</summary>
        [AutoStaticsCleanup] public static bool IsOpen { get; private set; }

        readonly Vector3[] corners = new Vector3[4];
        int open = -1;
        Selectable chosen;
        bool used;
        Vector2 lastWay;
        float repeatAt;

        void OnDisable() => IsOpen = false;

        void LateUpdate()
        {
            int now = Array.FindIndex(pages, p => p.shown.activeInHierarchy);
            if (now != open)
            {
                open = now;
                chosen = null;
            }
            IsOpen = open >= 0;

            Gamepad pad = Gamepad.current;
            if (pad == null) used = false;
            else if (Pointer.current != null && (Pointer.current.delta.ReadValue().sqrMagnitude > 9f || Pointer.current.press.isPressed)) used = false;

            if (pad != null && open >= 0) Read(pad);
            bool visible = used && open >= 0 && IsUsable(chosen);
            if (ring.gameObject.activeSelf != visible) ring.gameObject.SetActive(visible);
            if (visible) Frame();
        }

        void Read(Gamepad pad)
        {
            Vector2 way = pad.dpad.ReadValue(), stick = pad.leftStick.ReadValue();
            if (way.sqrMagnitude < 0.1f && stick.magnitude > Push) way = stick;
            // One of the four ways, never something in between.
            way = way.sqrMagnitude < 0.1f ? Vector2.zero : Mathf.Abs(way.x) > Mathf.Abs(way.y) ? new Vector2(Mathf.Sign(way.x), 0f) : new Vector2(0f, Mathf.Sign(way.y));
            bool press = pad.buttonSouth.wasPressedThisFrame, back = pad.buttonEast.wasPressedThisFrame;
            bool step = way != Vector2.zero && (way != lastWay || Time.unscaledTime >= repeatAt);
            if (step) repeatAt = Time.unscaledTime + (way != lastWay ? FirstRepeat : NextRepeat);
            lastWay = way;
            if (!step && !press && !back) return;

            // A button that was clicked with the mouse before must not be pressed a second time by the A button.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            bool wasUsed = used;
            used = true;
            if (back)
            {
                if (IsUsable(pages[open].back)) Click(pages[open].back);
                return;
            }
            if (!IsUsable(chosen))
            {
                chosen = IsUsable(pages[open].first) ? pages[open].first : Nearest(Vector2.zero);
                return;
            }
            // The first touch only shows where the ring is.
            if (!wasUsed) return;
            if (press) { Click(chosen); return; }
            if (chosen is Slider slider && way.x != 0f)
            {
                float by = (slider.maxValue - slider.minValue) * 0.05f;
                slider.value += way.x * (slider.wholeNumbers ? Mathf.Max(1f, by) : by);
                return;
            }
            Selectable next = Nearest(way);
            if (next != null) chosen = next;
        }

        static void Click(Selectable what)
        {
            if (what is Button button) button.onClick.Invoke();
            else if (what is Toggle toggle) toggle.isOn = !toggle.isOn;
        }

        // A controller cannot type, so the ring never goes into a text field.
        static bool IsUsable(Selectable what) => what != null && what is not InputField && what.isActiveAndEnabled && what.IsInteractable();

        /// <summary>The closest button in one of the four ways, or any button when there is no way.</summary>
        Selectable Nearest(Vector2 way)
        {
            Selectable best = null;
            float bestScore = float.PositiveInfinity;
            Vector2 from = chosen != null ? Middle(chosen) : Vector2.zero;
            foreach (Selectable other in pages[open].shown.GetComponentsInChildren<Selectable>())
            {
                if (other == chosen || !IsUsable(other)) continue;
                Vector2 to = Middle(other) - from;
                float along = Vector2.Dot(to, way), beside = (to - way * along).magnitude;
                if (way != Vector2.zero && along < 4f) continue;
                float score = way == Vector2.zero ? -Middle(other).y : along + beside * 2.2f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = other;
            }
            return best;
        }

        Vector2 Middle(Selectable of)
        {
            ((RectTransform)of.transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        void Frame()
        {
            ((RectTransform)chosen.transform).GetWorldCorners(corners);
            float scale = ring.lossyScale.x;
            ring.position = (corners[0] + corners[2]) * 0.5f;
            ring.sizeDelta = (Vector2)(corners[2] - corners[0]) / Mathf.Max(0.001f, scale) + Vector2.one * (2f * Margin);
        }
    }
}
