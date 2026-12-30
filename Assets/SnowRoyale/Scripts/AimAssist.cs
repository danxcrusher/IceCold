using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Helps the player aim, in two separate ways. It only ever turns the player's own aim: the gun, its bullets and
    /// its damage work exactly as without help, and it never shoots by itself.
    /// Lock: after pressing the lock button, the aim follows one enemy until that enemy dies, hides or gets away.
    /// Magnet: while the player aims by hand and follows an enemy, the last bit is smoothed. A still aim is never moved.
    /// How far and how strongly a gun helps is set on each gun, see WeaponData.
    /// </summary>
    public sealed class AimAssist : MonoBehaviour
    {
        const float LooksPerSecond = 12f;
        /// <summary>Nobody runs further than this before a bullet arrives, in metres.</summary>
        const float LongestLead = 5f;

        [Header("Finding enemies")]
        [Tooltip("How wide the player can see enemies to lock, in degrees around where they look or aim.")]
        [SerializeField, Range(20f, 360f)] float viewAngle = 130f;
        [Tooltip("How much a close enemy is preferred over one near the aim. 1 looks only at distance.")]
        [SerializeField, Range(0f, 1f)] float preferClose = 0.65f;
        [Tooltip("Another enemy must be this much better before the mark on the screen moves to it.")]
        [SerializeField, Range(0f, 0.5f)] float stayBonus = 0.12f;

        [Header("Lock")]
        [Tooltip("A locked enemy may get this much further away than the range of the gun.")]
        [SerializeField, Range(1f, 1.5f)] float keepRange = 1.12f;
        [Tooltip("How long a locked enemy may be hidden, so running past a thin tree does not break the lock.")]
        [SerializeField, Range(0f, 1f)] float hiddenSeconds = 0.25f;
        [Tooltip("Pushing the aim stick this many degrees away lets go of the enemy.")]
        [SerializeField, Range(20f, 180f)] float breakAngle = 80f;
        [SerializeField, Range(0f, 1f)] float breakSeconds = 0.25f;
        [Tooltip("How quickly the aim turns to the enemy, for a gun with lock strength 0 and with 1.")]
        [SerializeField] Vector2 turnSpeed = new Vector2(3f, 16f);

        [Header("Magnet (never locks, only smooths your own aiming)")]
        [Tooltip("The size of the zone round every enemy, in metres.")]
        [SerializeField, Range(0f, 5f)] float magnetRadius = 1.5f;
        [Tooltip("The most the magnet may change your aim, in degrees.")]
        [SerializeField, Range(0f, 20f)] float magnetLimit = 6f;
        [Tooltip("How quickly the magnet helps while you follow an enemy, and how quickly it lets go.")]
        [SerializeField, Range(0f, 20f)] float magnetSpeed = 14f;
        [Tooltip("Degrees a second you have to move your aim before the magnet helps at all, and before it helps fully.")]
        [SerializeField] Vector2 trackingSpeed = new Vector2(2f, 16f);
        [Tooltip("Aim ahead of a running enemy, because bullets need time to arrive. 0 points at the body, 1 fully ahead.")]
        [SerializeField, Range(0f, 1f)] float magnetLead = 1f;

        [Header("Testing")]
        [Tooltip("Draws the zones and the spots to aim at in the Scene view.")]
        [SerializeField] bool drawZones;

        MatchManager match;
        float nextLook, hiddenFor, awayFor, turnLeft;
        float handAngle, handSpeed, help;
        bool aimedBefore;

        /// <summary>The enemy that pressing the button would lock, or null.</summary>
        public Combatant Candidate { get; private set; }
        /// <summary>The locked enemy, or null.</summary>
        public Combatant Target { get; private set; }
        /// <summary>How many degrees the magnet turns the aim right now.</summary>
        public float MagnetHelp => help;
        /// <summary>Counts up when the button was pressed but nobody could be locked.</summary>
        public int Misses { get; private set; }

        public void Init(MatchManager owner) => match = owner;

        public void Release()
        {
            if (Target != null) Sounds.Note(Sound.Unlock, 0.3f);
            Target = null;
        }

        /// <summary>Forgets everything, for when the player is out or the match is over.</summary>
        public void Forget()
        {
            Target = Candidate = null;
            help = 0f;
            aimedBefore = false;
        }

        /// <param name="steering">The player is pushing the aim stick. A mouse always points somewhere, so it does not count.</param>
        /// <param name="aim">Where the player aims by hand, or zero. Comes back changed when there is help.</param>
        /// <param name="distance">How far away the aimed spot is. Only grenades care.</param>
        public void Guide(Combatant player, bool lockPressed, bool steering, ref Vector3 aim, ref float distance, float dt)
        {
            bool byHand = aim.sqrMagnitude > 0.01f;
            Vector3 looking = byHand ? aim.normalized : Quaternion.Euler(0f, player.Yaw, 0f) * Vector3.forward;

            if (Target != null && !Holds(player, steering && byHand, looking, dt)) Release();
            if (Target == null && (lockPressed || Time.time >= nextLook))
            {
                nextLook = Time.time + 1f / LooksPerSecond;
                Candidate = Best(player, looking);
            }
            if (lockPressed) Press(player);

            if (Target != null)
            {
                help = 0f;
                aimedBefore = false;
                Follow(player, ref aim, ref distance, dt);
            }
            else if (byHand) Smooth(player, ref aim, dt);
            else
            {
                help = 0f;
                aimedBefore = false;
            }
        }

        void Press(Combatant player)
        {
            if (Target != null) { Release(); return; }
            if (Candidate == null) { Misses++; return; }
            Target = Candidate;
            hiddenFor = awayFor = 0f;
            // Starts from where the yeti looks now and turns from there, instead of jumping.
            turnLeft = Mathf.DeltaAngle(Angle(Target.Position - player.Position), player.Yaw);
            Sounds.Note(Sound.Lock, 0.35f);
        }

        // ---------- Finding enemies ----------

        /// <summary>No further than the gun reaches, and never past the edge of a normal screen.</summary>
        float Range(Combatant player, Vector3 way) =>
            Mathf.Min(player.Weapon.lockRange, match.CameraRig.EdgeDistance(player.Weapon, way));

        Combatant Best(Combatant player, Vector3 looking)
        {
            Combatant best = null;
            float bestScore = float.MaxValue;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant enemy = fighters[i];
                if (enemy == player || !enemy.IsAlive || enemy.Health <= 0f) continue;
                Vector3 to = Flat(enemy.Position - player.Position);
                float away = to.magnitude;
                // The quick checks come first, because looking for walls is the slow one.
                if (away > player.Weapon.lockRange || away < 0.1f || away > Range(player, to / away)) continue;
                float turn = Vector3.Angle(looking, to);
                if (turn > viewAngle * 0.5f || !OnScreen(enemy)) continue;
                float score = Mathf.Lerp(turn / (viewAngle * 0.5f), away / player.Weapon.lockRange, preferClose);
                if (enemy == Candidate) score -= stayBonus;
                if (score >= bestScore || !match.CanSee(player, enemy)) continue;
                bestScore = score;
                best = enemy;
            }
            return best;
        }

        /// <summary>Really visible: on the screen, and not behind a tree or rock from where the camera looks.</summary>
        bool OnScreen(Combatant enemy)
        {
            if (!enemy.IsShown) return false;
            Vector3 at = match.CameraRig.View.WorldToViewportPoint(enemy.Position + Vector3.up * Combatant.MuzzleHeight);
            return at.z > 0f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f;
        }

        bool Holds(Combatant player, bool steering, Vector3 looking, float dt)
        {
            if (!Target.IsAlive || Target.Health <= 0f) return false;
            Vector3 to = Flat(Target.Position - player.Position);
            float away = to.magnitude;
            if (away > 0.1f && away > Range(player, to / away) * keepRange) return false;

            hiddenFor = OnScreen(Target) && match.CanSee(player, Target) ? 0f : hiddenFor + dt;
            if (hiddenFor > hiddenSeconds) return false;
            awayFor = steering && Vector3.Angle(looking, to) > breakAngle ? awayFor + dt : 0f;
            return awayFor <= breakSeconds;
        }

        // ---------- Aiming ----------

        /// <summary>Where to aim so that a bullet and a running enemy arrive at the same spot.</summary>
        static Vector3 Meet(Combatant player, Combatant enemy, float lead)
        {
            Vector3 to = Flat(enemy.Position - player.Position), run = enemy.GroundVelocity;
            WeaponData weapon = player.Weapon;
            float time = 0f;
            for (int i = 0; i < 3; i++)
            {
                time = (to + run * time).magnitude / weapon.bulletSpeed;
                if (weapon.Explodes) time = Mathf.Max(GrenadeSystem.ShortestFlight, time);
            }
            return to + Vector3.ClampMagnitude(run * time, LongestLead) * lead;
        }

        void Follow(Combatant player, ref Vector3 aim, ref float distance, float dt)
        {
            Vector3 to = Meet(player, Target, player.Weapon.lockLead);
            if (to.sqrMagnitude < 0.01f) return;
            // Only the turn that is left gets smaller, so a running enemy is followed without falling behind.
            turnLeft *= Mathf.Exp(-Mathf.Lerp(turnSpeed.x, turnSpeed.y, player.Weapon.lockStrength) * dt);
            aim = Quaternion.Euler(0f, turnLeft, 0f) * to.normalized;
            distance = to.magnitude;
        }

        /// <summary>
        /// Helps only while the hand moves inside the zone of an enemy. A resting hand gets no new help, so the aim is
        /// never pulled anywhere by itself.
        /// </summary>
        void Smooth(Combatant player, ref Vector3 aim, float dt)
        {
            float hand = Angle(aim);
            float moved = aimedBefore ? Mathf.DeltaAngle(handAngle, hand) : 0f;
            aimedBefore = true;
            handAngle = hand;
            if (dt <= 0f) return;
            handSpeed = Mathf.Lerp(handSpeed, moved / dt, 1f - Mathf.Exp(-15f * dt));

            float wanted = 0f, strength = player.Weapon.magnetStrength;
            Combatant near = strength > 0f ? Nearest(player, aim.normalized, out wanted, out float inside) : NoOne(out inside);
            float tracking = Mathf.InverseLerp(trackingSpeed.x, trackingSpeed.y, Mathf.Abs(handSpeed));
            if (near != null && tracking > 0f)
            {
                // Near the enemy the aim moves a little slower than the hand, and at the rim of the zone exactly like it.
                float goal = Mathf.Clamp(wanted * strength * inside, -magnetLimit, magnetLimit);
                help = Mathf.Lerp(help, goal, 1f - Mathf.Exp(-magnetSpeed * tracking * dt));
            }
            // Resting inside the zone keeps the help as it is. Outside it fades away.
            else if (near == null) help *= Mathf.Exp(-magnetSpeed * 2f * dt);
            if (Mathf.Abs(help) > 0.001f) aim = Quaternion.Euler(0f, help, 0f) * aim;
        }

        static Combatant NoOne(out float inside) { inside = 0f; return null; }

        /// <summary>The enemy whose zone the aim goes through, if any.</summary>
        /// <param name="turn">Degrees from the aim to the best spot to aim at.</param>
        /// <param name="inside">0 at the rim of the zone and 1 well inside it.</param>
        Combatant Nearest(Combatant player, Vector3 aim, out float turn, out float inside)
        {
            Combatant best = null;
            turn = inside = 0f;
            float closest = magnetRadius;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant enemy = fighters[i];
                if (enemy == player || !enemy.IsAlive) continue;
                Vector3 to = Flat(enemy.Position - player.Position);
                float away = to.magnitude;
                if (away > player.Weapon.lockRange || away < 0.5f || away > Range(player, to / away)) continue;
                Vector3 spot = Meet(player, enemy, magnetLead);
                if (Vector3.Dot(spot, aim) <= 0f || Vector3.Dot(to, aim) <= 0f) continue;
                // The zone reaches from the body to the spot ahead of it, so both ways of following a runner are helped.
                float body = aim.x * to.z - aim.z * to.x, ahead = aim.x * spot.z - aim.z * spot.x;
                float miss = body * ahead < 0f ? 0f : Mathf.Min(Mathf.Abs(body), Mathf.Abs(ahead));
                if (miss >= closest || !OnScreen(enemy) || !match.CanSee(player, enemy)) continue;
                closest = miss;
                best = enemy;
                turn = Vector3.SignedAngle(aim, spot, Vector3.up);
                inside = Mathf.SmoothStep(0f, 1f, 1.6f * (1f - miss / magnetRadius));
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Angle(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        void OnDrawGizmos()
        {
            if (!drawZones || match == null || match.Player == null) return;
            foreach (Combatant enemy in match.Fighters)
            {
                if (enemy == match.Player || !enemy.IsAlive) continue;
                Vector3 spot = GroundMap.OnGround(match.Player.Position + Meet(match.Player, enemy, magnetLead), Combatant.MuzzleHeight);
                Gizmos.color = enemy == Target ? Color.red : enemy == Candidate ? Color.yellow : Color.cyan;
                Gizmos.DrawWireSphere(spot, magnetRadius);
                Gizmos.DrawLine(enemy.Position + Vector3.up, spot);
            }
        }
    }
}
