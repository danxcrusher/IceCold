using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SnowRoyale
{
    /// <summary>
    /// What your yeti hears: marks round it point at steps and fights that are not on the screen. Blue is somebody
    /// walking, orange is a fight. Who stands still makes no steps, so sneaking up stays possible.
    /// It also plays the steps of fighters outside the screen, whose feet are not drawn.
    /// </summary>
    public sealed partial class Hearing : MonoBehaviour
    {
        /// <summary>Seconds a mark stays after the last sound.</summary>
        const float StepStays = 0.8f, FightStays = 1.6f;
        /// <summary>Seconds between two steps, and the slowest walk that can be heard, in metres a second.</summary>
        const float Stride = 0.32f, Slowest = 1.5f;
        /// <summary>Sounds of one kind that are closer together than this share a mark, in degrees.</summary>
        const float SameWay = 28f;

        [SerializeField] MatchManager match;
        [Tooltip("The marks. Each has the icon as its child.")]
        [SerializeField] Image[] marks;
        [SerializeField] Image[] icons;
        [SerializeField] Sprite step, fight;
        [SerializeField] Color stepColour = new Color(0.16f, 0.55f, 1f), fightColour = new Color(1f, 0.38f, 0.08f);
        [Tooltip("From the yeti to the marks, for a screen that is 900 high.")]
        [SerializeField, Range(100f, 420f)] float radius = 250f;

        [AutoStaticsCleanup] static Hearing current;

        struct Heard
        {
            public bool fight;
            public Vector3 spot;
            public float loud, at;
        }

        struct Walker
        {
            public Combatant who;
            public Vector3 last;
            public float speed, nextStep;
        }

        Heard[] heard;
        readonly Walker[] walkers = new Walker[64];
        Canvas canvas;

        /// <summary>How many marks can be seen now.</summary>
        public int Shown { get; private set; }

        void Awake()
        {
            current = this;
            heard = new Heard[marks.Length];
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            Clear();
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }

        void Clear()
        {
            for (int i = 0; i < heard.Length; i++)
            {
                heard[i].at = float.NegativeInfinity;
                marks[i].gameObject.SetActive(false);
            }
            Shown = 0;
        }

        /// <summary>Somebody shot, or something blew up.</summary>
        /// <param name="who">Who did it, or null.</param>
        public static void Fight(Combatant who, Vector3 at)
        {
            if (current != null && (who == null || who != current.match.Player)) current.Hear(true, at, Sounds.ShotReach);
        }

        bool Listening => match.Player != null && match.Player.IsAlive && match.State == MatchState.Running;

        void Hear(bool isFight, Vector3 at, float reach)
        {
            if (!Listening || !GameSettings.IsOn(Setting.SoundMarks)) return;
            Vector3 to = Flat(at - match.Player.Position);
            float loud = 1f - to.magnitude / reach;
            if (loud <= 0f || IsOnScreen(at)) return;

            int best = 0;
            float weakest = float.MaxValue;
            for (int i = 0; i < heard.Length; i++)
            {
                float left = Left(heard[i]);
                if (left > 0f && heard[i].fight == isFight && Vector3.Angle(Flat(heard[i].spot - match.Player.Position), to) < SameWay)
                {
                    best = i;
                    weakest = 0f;
                    break;
                }
                float worth = left <= 0f ? 0f : left * heard[i].loud;
                if (worth >= weakest) continue;
                weakest = worth;
                best = i;
            }
            // All marks are busy with something louder.
            if (weakest > loud) return;
            heard[best] = new Heard { fight = isFight, spot = at, loud = loud, at = Time.time };
        }

        /// <summary>1 when it was just heard, 0 when it is forgotten.</summary>
        static float Left(in Heard one) => 1f - Mathf.Clamp01((Time.time - one.at) / (one.fight ? FightStays : StepStays));

        static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

        bool IsOnScreen(Vector3 at)
        {
            Vector3 p = match.CameraRig.View.WorldToViewportPoint(at + Vector3.up * 0.8f);
            return p.z > 0f && p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f;
        }

        // After MatchManager has moved the camera and the fighters.
        void LateUpdate()
        {
            if (!Listening)
            {
                if (Shown > 0) Clear();
                return;
            }
            ListenForSteps(Time.deltaTime);
            Draw();
        }

        void ListenForSteps(float dt)
        {
            if (dt <= 0f) return;
            var fighters = match.Fighters;
            Vector3 here = match.Player.Position;
            for (int i = 0; i < fighters.Count && i < walkers.Length; i++)
            {
                Combatant who = fighters[i];
                ref Walker walker = ref walkers[i];
                Vector3 at = who.Position;
                if (walker.who != who)
                {
                    walker = new Walker { who = who, last = at };
                    continue;
                }
                float now = Flat(at - walker.last).magnitude / dt;
                walker.last = at;
                // Faster than anybody can run: it just appeared here.
                walker.speed = now > 30f ? 0f : Mathf.Lerp(walker.speed, now, 1f - Mathf.Exp(-12f * dt));
                if (who == match.Player || !who.IsAlive || walker.speed < Slowest || Time.time < walker.nextStep) continue;
                if (Flat(at - here).sqrMagnitude > Sounds.StepReach * Sounds.StepReach) continue;
                walker.nextStep = Time.time + Stride;
                Hear(false, at, Sounds.StepReach);
                if (!who.IsDrawn) Sounds.Step(at, GroundMap.Snow(at));
            }
        }

        void Draw()
        {
            Vector3 here = match.Player.Position;
            Vector2 middle = match.CameraRig.View.WorldToScreenPoint(here + Vector3.up * 0.9f);
            float scale = canvas.scaleFactor;
            Shown = 0;
            for (int i = 0; i < heard.Length; i++)
            {
                float left = Left(heard[i]);
                bool show = left > 0f && !IsOnScreen(heard[i].spot);
                Image mark = marks[i];
                if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show);
                if (!show) continue;
                Shown++;
                Vector3 to = Flat(heard[i].spot - here).normalized;
                var way = new Vector2(to.x, to.z);
                mark.rectTransform.position = middle + way * (radius * scale);
                Quaternion turn = Quaternion.Euler(0f, 0f, Mathf.Atan2(-way.x, way.y) * Mathf.Rad2Deg);
                mark.rectTransform.localRotation = turn;
                // The picture inside always stands upright.
                icons[i].rectTransform.localRotation = Quaternion.Inverse(turn);
                // Closer is bigger, and each new sound gives a small jump.
                mark.rectTransform.localScale = Vector3.one * (Mathf.Lerp(0.7f, 1.15f, heard[i].loud) + 0.15f * Mathf.Clamp01(left * 4f - 3f));
                float solid = Mathf.Clamp01(left * 2.5f) * Mathf.Lerp(0.6f, 1f, heard[i].loud);
                Color colour = heard[i].fight ? fightColour : stepColour;
                colour.a = solid;
                mark.color = colour;
                icons[i].sprite = heard[i].fight ? fight : step;
                icons[i].color = new Color(1f, 1f, 1f, solid);
            }
        }
    }
}
