using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// The four corners round an enemy. Orange: the aim is locked on them. Grey and growing: lost.
    /// </summary>
    public sealed class TargetMark : MonoBehaviour
    {
        const float LostSeconds = 0.35f, CaughtSeconds = 0.22f;
        /// <summary>The size of the mark round a yeti, in metres.</summary>
        const float Size = 3.1f;

        [SerializeField] MatchManager match;
        [SerializeField] AimAssist assist;
        [SerializeField] RectTransform mark;
        [SerializeField] Image corners;
        [SerializeField] Color locked = new Color(1f, 0.42f, 0.1f, 1f);
        [SerializeField] Color lost = new Color(0.55f, 0.6f, 0.7f, 0.9f);

        Combatant shown;
        bool wasLocked;
        float caughtAt = -9f, lostAt = -9f;
        Vector3 spot;

        // After MatchManager has moved the camera.
        void LateUpdate()
        {
            Combatant me = match.Player;
            bool playing = me != null && me.IsAlive && match.State == MatchState.Running;
            bool isLocked = playing && assist.Target != null;
            float now = Time.unscaledTime;
            if (isLocked && !wasLocked) caughtAt = now;
            if (!isLocked && wasLocked) lostAt = now;
            wasLocked = isLocked;

            bool losing = playing && !isLocked && now - lostAt < LostSeconds;
            if (!losing) shown = isLocked ? assist.Target : null;
            if (corners.enabled != (shown != null)) corners.enabled = shown != null;
            if (shown != null) Place(me, isLocked, losing, now);
        }

        void Place(Combatant me, bool isLocked, bool losing, float now)
        {
            if (shown.IsAlive || isLocked) spot = shown.Position + Vector3.up * 0.9f;
            Camera view = match.CameraRig.View;
            mark.position = (Vector2)view.WorldToScreenPoint(spot);

            float size;
            Color colour = locked;
            if (losing)
            {
                float t = (now - lostAt) / LostSeconds;
                size = 1f + 0.5f * t;
                colour = lost;
                colour.a *= 1f - t;
            }
            else
            {
                // Closes in on the enemy when it is caught, and then breathes a little.
                float t = Mathf.Clamp01((now - caughtAt) / CaughtSeconds);
                size = Mathf.Lerp(1.8f, 1f, t * (2f - t)) + 0.04f * Mathf.Sin(now * 7f);
            }
            // Metres to pixels: the view size is how many metres fit on the short side of the screen.
            float pixels = Mathf.Min(view.pixelWidth, view.pixelHeight) / me.Weapon.viewSize;
            mark.localScale = Vector3.one * (Size * size * pixels / (mark.rect.width * mark.parent.lossyScale.x));
            if (corners.color != colour) corners.color = colour;
        }
    }
}
