using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The dodge roll of one fighter: where it goes, how far, how fast, and when bullets miss it. Combatant moves the
    /// fighter with it and YetiModel shows it. All numbers can be changed on the Player and Bot prefabs.
    /// Online, the owner rolls and tells the others, who play the same roll and check that it is not too early.
    /// </summary>
    public sealed class DodgeRoll : MonoBehaviour
    {
        /// <summary>The way of a roll seen from the fighter, clockwise from straight ahead.</summary>
        public enum Direction { Forward, ForwardRight, Right, BackwardRight, Backward, BackwardLeft, Left, ForwardLeft }

        /// <summary>How a roll in one of the eight directions looks. Ways in between are mixed from their two neighbours.</summary>
        [System.Serializable]
        public struct Style
        {
            [Tooltip("The share of the full roll distance.")]
            [Range(0.3f, 1.2f)] public float distance;
            [Tooltip("Degrees the body turns into the roll. The rest of it keeps facing where it aims.")]
            [Range(-90f, 90f)] public float turn;
            [Tooltip("Degrees the roll leans over to one shoulder, instead of straight over the neck.")]
            [Range(-45f, 45f)] public float shoulder;

            public Style(float distance, float turn, float shoulder)
            {
                this.distance = distance;
                this.turn = turn;
                this.shoulder = shoulder;
            }

            public static Style Mix(Style a, Style b, float t) =>
                new Style(Mathf.Lerp(a.distance, b.distance, t), Mathf.Lerp(a.turn, b.turn, t), Mathf.Lerp(a.shoulder, b.shoulder, t));
        }

        const int Ways = 8;
        const float Sector = 360f / Ways;

        [Header("Movement")]
        [Tooltip("Metres for a roll straight ahead on flat, firm snow.")]
        [SerializeField, Range(1f, 10f)] float distance = 4.6f;
        [Tooltip("Seconds from the first lean until standing again.")]
        [SerializeField, Range(0.3f, 1.5f)] float duration = 0.72f;
        [Tooltip("How much of the way is done at each moment: a push, a fast middle and a soft end.")]
        [SerializeField] AnimationCurve path = new AnimationCurve(
            new Keyframe(0f, 0f, 0.3f, 0.3f), new Keyframe(0.35f, 0.4f, 1.55f, 1.55f), new Keyframe(0.75f, 0.92f, 0.75f, 0.75f), new Keyframe(1f, 1f, 0.2f, 0.2f));
        [Tooltip("The share of running speed that is left at the end when you keep running.")]
        [SerializeField, Range(0f, 1f)] float keptSpeed = 0.85f;
        [Tooltip("Seconds after a roll before the next one.")]
        [SerializeField, Range(0f, 5f)] float cooldown = 0.9f;
        [Tooltip("Pressing this many seconds too early still counts.")]
        [SerializeField, Range(0f, 0.5f)] float earlyPress = 0.18f;

        [Header("Standing still")]
        [Tooltip("Degrees from where the fighter looks: 0 is ahead, 180 is back. Used when the stick is not pushed.")]
        [SerializeField, Range(-180f, 180f)] float idleWay;
        [Tooltip("The same while aiming or locked on somebody.")]
        [SerializeField, Range(-180f, 180f)] float idleWayAiming = 180f;

        [Header("Bullets miss")]
        [Tooltip("From and until when nothing can hurt the fighter, in seconds after the start. The storm always hurts.")]
        [SerializeField] Vector2 safeSeconds = new Vector2(0.08f, 0.42f);

        [Header("Obstacles")]
        [Tooltip("With less room than this, another way is taken.")]
        [SerializeField, Range(0.5f, 4f)] float leastRoom = 1.6f;
        [Tooltip("How far another way may point from the wanted one, in degrees. 0 never changes it.")]
        [SerializeField, Range(0f, 180f)] float widestChange = 90f;
        [Tooltip("Snow that rises or drops more than this many metres for each metre is a cliff.")]
        [SerializeField, Range(0.5f, 4f)] float steepest = 1.5f;

        [Header("Look")]
        [Tooltip("How far it has turned over at each moment. Below zero is the swing before the roll.")]
        [SerializeField] AnimationCurve spin = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.1f, -0.02f, 0f, 0f), new Keyframe(0.45f, 0.5f, 1.9f, 1.9f), new Keyframe(0.8f, 1f, 0.3f, 0f), new Keyframe(1f, 1f));
        [Tooltip("How curled up it is at each moment: 0 is standing and 1 is a ball.")]
        [SerializeField] AnimationCurve tuck = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.24f, 1f, 0f, 0f), new Keyframe(0.58f, 1f, 0f, 0f), new Keyframe(0.96f, 0f, 0f, 0f), new Keyframe(1f, 0f));
        [Tooltip("The gun works again from this moment, while the fighter still gets up.")]
        [SerializeField, Range(0f, 1f)] float gunReadyAt = 0.8f;
        [Tooltip("One for each direction, clockwise from straight ahead.")]
        [SerializeField] Style[] styles =
        {
            new Style(1f, 0f, 16f), new Style(0.98f, 22f, 12f), new Style(0.92f, 30f, 6f), new Style(0.85f, -18f, -8f),
            new Style(0.78f, 0f, -14f), new Style(0.85f, 18f, 8f), new Style(0.92f, -30f, -6f), new Style(0.98f, -22f, -12f)
        };

        CharacterController body;
        float elapsed = float.PositiveInfinity;
        float length;
        float readyAt;
        float pressedAt = float.NegativeInfinity;
        Vector3 pressedWay;
        float remoteIn = -1f;
        float remoteAngle;
        float heardAt = float.NegativeInfinity;
        bool trusted = true;
        Style style;

        public bool Active => elapsed < duration;
        /// <summary>0 at the start and 1 when it stands again.</summary>
        public float Progress => Mathf.Clamp01(elapsed / duration);
        /// <summary>True while bullets and explosions miss.</summary>
        public bool IsSafe => Active && trusted && elapsed >= safeSeconds.x && elapsed < safeSeconds.y;
        public bool GunReady => !Active || Progress >= gunReadyAt;
        /// <summary>1 when it can roll again, for the button.</summary>
        public float Readiness => Active ? 0f : cooldown <= 0f ? 1f : Mathf.Clamp01(1f - (readyAt - Time.time) / cooldown);
        /// <summary>The way it rolls over the snow.</summary>
        public Vector3 Way { get; private set; } = Vector3.forward;
        /// <summary>The nearest of the eight directions, seen from where the fighter looks.</summary>
        public Direction Seen { get; private set; }
        public float Length => length;
        public float Spin => spin.Evaluate(Progress) * 360f;
        public float Tuck => Mathf.Clamp01(tuck.Evaluate(Progress));
        public float Turn => style.turn;
        public float Shoulder => style.shoulder;

        void Awake() => body = GetComponent<CharacterController>();

        /// <summary>Remembers the wish to roll. It starts as soon as it may, or is forgotten after a moment.</summary>
        /// <param name="stick">Where the stick or the keys point on the map, or zero.</param>
        public void Press(Vector3 stick)
        {
            pressedAt = Time.time;
            pressedWay = stick;
        }

        /// <summary>Starts the remembered roll if there is one and there is room for it.</summary>
        /// <param name="looking">Where the body points.</param>
        public bool TryStart(Vector3 looking, bool aiming)
        {
            if (Active || Time.time < readyAt || Time.time - pressedAt > earlyPress) return false;
            pressedAt = float.NegativeInfinity;
            Vector3 way = pressedWay;
            way.y = 0f;
            if (way.sqrMagnitude < 0.01f) way = Quaternion.Euler(0f, aiming ? idleWayAiming : idleWay, 0f) * looking;
            if (!FindWay(way.normalized, looking, out way, out float room)) return false;
            Begin(way, looking, room);
            return true;
        }

        /// <summary>Another player's fighter rolls. We show its movement a little late, so the roll waits just as long.</summary>
        public void Hear(float angle, float wait)
        {
            // Rolling again sooner than the rules allow gives no protection on our screen. Messages may be a bit uneven.
            trusted = Time.time - heardAt > (duration + cooldown) * 0.8f;
            if (trusted) heardAt = Time.time;
            remoteAngle = angle;
            remoteIn = wait;
        }

        public void Stop()
        {
            elapsed = float.PositiveInfinity;
            remoteIn = -1f;
            pressedAt = float.NegativeInfinity;
        }

        void Begin(Vector3 way, Vector3 looking, float room)
        {
            Way = way;
            elapsed = 0f;
            float angle = Vector3.SignedAngle(looking, way, Vector3.up);
            Seen = Nearest(angle);
            style = StyleFor(angle);
            length = Mathf.Min(room, distance * style.distance);
            readyAt = Time.time + duration + cooldown;
            Sounds.Roll(transform.position);
        }

        public static Direction Nearest(float angle) => (Direction)(Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / Sector) % Ways);

        Style StyleFor(float angle)
        {
            float at = Mathf.Repeat(angle, 360f) / Sector;
            int first = Mathf.FloorToInt(at) % Ways;
            return Style.Mix(styles[first], styles[(first + 1) % Ways], at - Mathf.Floor(at));
        }

        /// <summary>Call every frame. Returns how far to move in this frame. Zero for fighters that somebody else moves.</summary>
        public Vector3 Advance(float dt, Vector3 looking, bool mine)
        {
            if (remoteIn >= 0f)
            {
                remoteIn -= dt;
                if (remoteIn < 0f) Begin(Quaternion.Euler(0f, remoteAngle, 0f) * Vector3.forward, looking, float.PositiveInfinity);
            }
            if (!Active) return Vector3.zero;
            float before = path.Evaluate(Progress);
            elapsed += dt;
            return mine ? Way * ((path.Evaluate(Progress) - before) * length) : Vector3.zero;
        }

        /// <summary>The speed to go on with, so that running out of a roll feels like one movement.</summary>
        public Vector3 SpeedAfter(Vector3 running) => running * keptSpeed;

        // ---------- Room ----------

        /// <summary>Takes the wanted way when there is room, or else the nearest way that has some.</summary>
        bool FindWay(Vector3 wanted, Vector3 looking, out Vector3 way, out float room)
        {
            way = wanted;
            float full = distance * StyleFor(Vector3.SignedAngle(looking, wanted, Vector3.up)).distance;
            room = Room(wanted, full);
            if (room >= leastRoom) return true;

            float side = Random.value < 0.5f ? -1f : 1f;
            for (float turn = Sector * 0.5f; turn <= widestChange + 0.1f; turn += Sector * 0.5f)
            {
                Vector3 a = Quaternion.Euler(0f, turn * side, 0f) * wanted, b = Quaternion.Euler(0f, -turn * side, 0f) * wanted;
                float roomA = Room(a, full), roomB = Room(b, full);
                way = roomA >= roomB ? a : b;
                room = Mathf.Max(roomA, roomB);
                if (room >= leastRoom) return true;
            }
            return false;
        }

        /// <summary>How far the body can go before it meets a wall, a tree, another fighter or a cliff.</summary>
        float Room(Vector3 way, float full)
        {
            const float gap = 0.12f, step = 0.5f;
            Vector3 middle = transform.position + body.center;
            Vector3 half = Vector3.up * Mathf.Max(0f, body.height * 0.5f - body.radius);
            float room = full;
            // Raised a little, so that the snow itself or a low bump is not taken for a wall.
            if (Physics.CapsuleCast(middle - half + Vector3.up * 0.3f, middle + half, body.radius * 0.95f, way, out RaycastHit hit, full + gap,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) room = Mathf.Max(0f, hit.distance - gap);

            float height = GroundMap.Height(transform.position);
            for (float at = step; at < room + step; at += step)
            {
                float next = GroundMap.Height(transform.position + way * Mathf.Min(at, room));
                if (Mathf.Abs(next - height) > steepest * step) return Mathf.Max(0f, at - step);
                height = next;
            }
            return room;
        }
    }
}
