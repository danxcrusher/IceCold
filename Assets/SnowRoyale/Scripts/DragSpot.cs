using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SnowRoyale
{
    /// <summary>Moves something with the finger and keeps it on the screen. Used while the player arranges the buttons.</summary>
    public sealed class DragSpot : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        RectTransform what, parent;
        Action picked, dropped;
        bool canMove;
        Vector2 hold;

        /// <param name="move">False: it can only be chosen, not moved.</param>
        public void Begin(RectTransform moved, bool move, Action whenPicked, Action whenDropped)
        {
            what = moved;
            parent = (RectTransform)moved.parent;
            canMove = move;
            picked = whenPicked;
            dropped = whenDropped;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Find(e, out Vector2 at)) hold = (Vector2)what.localPosition - at;
            picked();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!canMove || !Find(e, out Vector2 at)) return;
            what.localPosition = at + hold;
            StayInside();
        }

        /// <summary>Moves it back onto the screen. True when that was needed.</summary>
        public bool StayInside()
        {
            if (!canMove) return false;
            Vector2 half = what.rect.size * 0.5f * what.localScale.x, at = what.localPosition, was = at;
            Rect room = parent.rect;
            at.x = Mathf.Clamp(at.x, room.xMin + half.x, Mathf.Max(room.xMin + half.x, room.xMax - half.x));
            at.y = Mathf.Clamp(at.y, room.yMin + half.y, Mathf.Max(room.yMin + half.y, room.yMax - half.y));
            what.localPosition = at;
            return at != was;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (canMove) dropped();
        }

        bool Find(PointerEventData e, out Vector2 at) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out at);
    }
}
