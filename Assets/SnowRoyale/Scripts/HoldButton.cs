using UnityEngine;
using UnityEngine.EventSystems;

namespace SnowRoyale
{
    /// <summary>A touch button that knows when it goes down and whether a finger still holds it.</summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        const int NoPointer = int.MinValue;
        const float Pressed = 0.9f;

        int pointer = NoPointer;
        bool pressed;
        float size = 1f;

        /// <summary>1 is the normal size.</summary>
        public float Size
        {
            set
            {
                size = value;
                transform.localScale = Vector3.one * (IsHeld ? size * Pressed : size);
            }
        }

        public bool IsHeld => pointer != NoPointer;

        /// <summary>True once for every press.</summary>
        public bool TakePress()
        {
            bool was = pressed;
            pressed = false;
            return was;
        }

        void OnDisable()
        {
            pressed = false;
            Release();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (IsHeld) return;
            pointer = e.pointerId;
            pressed = true;
            transform.localScale = Vector3.one * (size * Pressed);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointer) Release();
        }

        void Release()
        {
            pointer = NoPointer;
            transform.localScale = Vector3.one * size;
        }
    }
}
