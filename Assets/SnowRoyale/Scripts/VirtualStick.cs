using UnityEngine;
using UnityEngine.EventSystems;

namespace SnowRoyale
{
    /// <summary>A thumb stick that appears wherever the thumb lands inside its half of the screen.</summary>
    public sealed class VirtualStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const int NoPointer = int.MinValue;

        [SerializeField] RectTransform ring;
        [SerializeField] RectTransform knob;
        [SerializeField, Min(10f)] float radius = 110f;
        [SerializeField, Range(0f, 0.9f)] float deadZone = 0.15f;

        RectTransform area;
        Vector2 home;
        int pointer = NoPointer;

        public Vector2 Value { get; private set; }

        void Awake()
        {
            area = (RectTransform)transform;
            home = ring.anchoredPosition;
        }

        void OnDisable() => Release();

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != NoPointer) return;
            pointer = e.pointerId;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(area, e.position, e.pressEventCamera, out Vector3 at))
                ring.position = at;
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
        }
    }
}
