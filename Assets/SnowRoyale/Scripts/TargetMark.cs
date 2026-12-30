using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// The four corners round an enemy. Thin and white: this enemy can be locked. Orange: locked. Grey and growing:
    /// lost. The lock button changes its colour in the same way.
    /// </summary>
    public sealed class TargetMark : MonoBehaviour
    {
        const float LostSeconds = 0.35f, CaughtSeconds = 0.22f, RefusedSeconds = 0.3f;
        /// <summary>The size of the mark round a yeti, in metres.</summary>
        const float Size = 3.1f;

        [SerializeField] MatchManager match;
        [SerializeField] AimAssist assist;
        [SerializeField] RectTransform mark;
        [SerializeField] Image corners;
        [SerializeField] Image button;
        [SerializeField] Color free = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] Color locked = new Color(1f, 0.42f, 0.1f, 1f);
        [SerializeField] Color lost = new Color(0.55f, 0.6f, 0.7f, 0.9f);
        [SerializeField] Color buttonIdle = new Color(0.1f, 0.2f, 0.35f, 0.4f);
        [SerializeField] Color buttonReady = new Color(0.25f, 0.6f, 1f, 0.8f);

        Combatant shown;
        bool wasLocked;
        float caughtAt = -9f, lostAt = -9f, refusedAt = -9f;
        int misses;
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
            if (misses != assist.Misses) { misses = assist.Misses; refusedAt = now; }

            bool losing = playing && !isLocked && now - lostAt < LostSeconds;
            if (!losing) shown = !playing ? null : isLocked ? assist.Target : assist.Candidate;
            if (corners.enabled != (shown != null)) corners.enabled = shown != null;
            if (shown != null) Place(me, isLocked, losing, now);

            Color colour = isLocked ? locked : playing && assist.Candidate != null ? buttonReady : buttonIdle;
            // A short red flash says: nobody there to lock.
            if (now - refusedAt < RefusedSeconds) colour = new Color(0.9f, 0.2f, 0.2f, 0.8f);
            if (button.color != colour) button.color = colour;
        }

        void Place(Combatant me, bool isLocked, bool losing, float now)
        {
            if (shown.IsAlive || isLocked) spot = shown.Position + Vector3.up * 0.9f;
            Camera view = match.CameraRig.View;
            mark.position = (Vector2)view.WorldToScreenPoint(spot);

            float size = 1f;
            Color colour = free;
            if (losing)
            {
                float t = (now - lostAt) / LostSeconds;
                size = 1f + 0.5f * t;
                colour = lost;
                colour.a *= 1f - t;
            }
            else if (isLocked)
            {
                // Closes in on the enemy when it is caught, and then breathes a little.
                float t = Mathf.Clamp01((now - caughtAt) / CaughtSeconds);
                size = Mathf.Lerp(1.8f, 1f, t * (2f - t)) + 0.04f * Mathf.Sin(now * 7f);
                colour = locked;
            }
            // Metres to pixels: the view size is how many metres fit on the short side of the screen.
            float pixels = Mathf.Min(view.pixelWidth, view.pixelHeight) / me.Weapon.viewSize;
            mark.localScale = Vector3.one * (Size * size * pixels / (mark.rect.width * mark.parent.lossyScale.x));
            if (corners.color != colour) corners.color = colour;
        }
    }
}
