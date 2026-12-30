using System.Collections.Generic;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Lets you see your own fighter through whatever covers it. This happens on your screen only: for everyone
    /// else the tree stays solid, and the health bars of fighters hidden behind things are hidden too.
    /// </summary>
    public sealed class SeeThrough : MonoBehaviour
    {
        const float Near = 45f;

        [SerializeField] MatchManager match;
        [Tooltip("How solid a covering object stays. 0 is invisible.")]
        [SerializeField, Range(0.1f, 0.9f)] float opacity = 0.28f;
        [SerializeField, Min(0.01f)] float fadeSeconds = 0.18f;

        Cover[] covers;
        readonly List<Cover> near = new List<Cover>(128);
        readonly List<Cover> fading = new List<Cover>(16);

        void Start() => covers = GetComponentsInChildren<Cover>();

        // After MatchManager has moved the fighters and the camera.
        void LateUpdate()
        {
            Combatant me = match.Player;
            if (me == null) return;
            Vector3 eye = match.CameraRig.View.transform.position;
            // In the slow motion of the last knockout the camera looks at that fighter, dead or not.
            bool final = match.State == MatchState.Finale;
            bool watch = final || me.IsAlive;
            Vector3 here = match.Watched;

            near.Clear();
            for (int i = 0; i < covers.Length; i++)
            {
                Vector3 foot = covers[i].Foot;
                float x = foot.x - here.x, z = foot.z - here.z;
                if (x * x + z * z < Near * Near) near.Add(covers[i]);
            }

            for (int i = 0; watch && i < near.Count; i++)
                if (Touches(near[i], here, eye) && !fading.Contains(near[i])) fading.Add(near[i]);

            float step = (final ? Time.unscaledDeltaTime : Time.deltaTime) * (1f - opacity) / fadeSeconds;
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                float wanted = watch && Touches(fading[i], here, eye) ? opacity : 1f;
                fading[i].Fade(Mathf.MoveTowards(fading[i].Opacity, wanted, step));
                if (wanted == 1f && fading[i].Opacity >= 1f) fading.RemoveAt(i);
            }

            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
                // Nobody further away than this fits on the screen.
                if (fighters[i] != me && fighters[i].IsAlive && (fighters[i].Position - here).sqrMagnitude < Near * Near)
                    fighters[i].ShowHealthBar(!IsHidden(fighters[i].Position, eye));
        }

        /// <summary>Covers any part of the fighter.</summary>
        static bool Touches(Cover cover, Vector3 feet, Vector3 eye) =>
            cover.Hides(feet + Vector3.up * 0.5f, eye) || cover.Hides(feet + Vector3.up * 1.1f, eye) || cover.Hides(feet + Vector3.up * 1.7f, eye);

        /// <summary>Legs and chest are both behind something that is still solid.</summary>
        bool IsHidden(Vector3 feet, Vector3 eye) => IsCovered(feet + Vector3.up * 0.5f, eye) && IsCovered(feet + Vector3.up * 1.2f, eye);

        bool IsCovered(Vector3 point, Vector3 eye)
        {
            for (int i = 0; i < near.Count; i++)
                if (near[i].Opacity >= 1f && near[i].Hides(point, eye)) return true;
            return false;
        }
    }
}
