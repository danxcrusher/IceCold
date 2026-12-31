using UnityEngine;
using UnityEngine.EventSystems;

namespace SnowRoyale
{
    /// <summary>
    /// A thumb stick that comes to wherever the thumb lands inside its half of the screen. It can be invisible while nobody
    /// touches it.
    /// </summary>
    public sealed class VirtualStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const int NoPointer = int.MinValue;

        [SerializeField] RectTransform ring;
        [SerializeField] RectTransform knob;
        [SerializeField, Min(10f)] float radius = 110f;
        [SerializeField, Range(0f, 0.9f)] float deadZone = 0.15f;

        [Tooltip("Invisible until a thumb touches its half of the screen.")]
        [SerializeField] bool appearsOnTouch;
        [SerializeField] CanvasGroup look;

        RectTransform area;
        bool alwaysShown;
        Vector2 home;
        int pointer = NoPointer;

        public Vector2 Value { get; private set; }
        public bool AppearsOnTouch => appearsOnTouch;

        /// <summary>Also visible without a touch, while the player arranges the buttons.</summary>
        public bool AlwaysShown
        {
            set
            {
                alwaysShown = value;
                Show();
            }
        }

        /// <summary>Where the ring waits while nobody touches it.</summary>
        public Vector2 Home
        {
            set
            {
                home = value;
                if (pointer == NoPointer) ring.anchoredPosition = home;
            }
        }

        void Awake()
        {
            area = (RectTransform)transform;
            if (home == Vector2.zero) home = ring.anchoredPosition;
            Show();
        }

        void Show() => look.alpha = !appearsOnTouch || alwaysShown || pointer != NoPointer ? 1f : 0f;

        void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != NoPointer) return;
            pointer = e.pointerId;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(area, e.position, e.pressEventCamera, out Vector3 at))
                ring.position = at;
            Show();
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointer) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(ring, e.position, e.pressEventCamera, out Vector2 local))
                return;
            Vector2 raw = Vector2.ClampMagnitude(local / radius, 1f);
            knob.anchoredPosition = raw * radius;
            Value = raw.magnitude < deadZone ? Vector2.zero : raw;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointer) Release();
        }

        void Release()
        {
            pointer = NoPointer;
            Value = Vector2.zero;
            if (area == null) return;
            ring.anchoredPosition = home;
            knob.anchoredPosition = Vector2.zero;
            Show();
        }
    }
}
