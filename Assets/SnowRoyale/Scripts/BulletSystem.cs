using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Moves every bullet from one loop and reuses their objects, so shooting never allocates.
    /// The bullets look like shards of ice (see IceSpray), but they fly and hurt like bullets: through the air on
    /// their own way, pulled down a little by gravity, and stopped by the first thing or hill they meet.
    /// </summary>
    public sealed class BulletSystem : MonoBehaviour
    {
        struct Bullet
        {
            public float knockback;
            public Transform view;
            public Vector3 position;
            /// <summary>Metres a second. Gravity changes it on the way.</summary>
            public Vector3 velocity;
            /// <summary>Metres over the map that are left.</summary>
            public float distanceLeft;
            public float damage;
            public Combatant owner;
            public bool real;
            /// <summary>Metres until the next crystal falls off.</summary>
            public float nextCrystal;
            /// <summary>Shards spin around their long side, so their flat sides sparkle.</summary>
            public float spin;
        }

        const float Gravity = 9.81f;
        /// <summary>A shot at nobody stays at least this far over the snow on its way, in metres.</summary>
        const float LowestFlight = 0.4f;
        /// <summary>How high over the snow a shot at a spot on the ground arrives.</summary>
        const float SpotHeight = 0.8f;
        /// <summary>Nobody aims up or down more steeply than this, in metres for each metre.</summary>
        const float Steepest = 0.9f;

        [SerializeField] GameObject bulletPrefab;
        [SerializeField, Min(16)] int capacity = 256;

        Bullet[] bullets;
        int active;
        MatchManager match;

        public int ActiveCount => active;

        public void Init(MatchManager owner)
        {
            match = owner;
            bullets = new Bullet[capacity];
            for (int i = 0; i < capacity; i++)
            {
                GameObject view = Instantiate(bulletPrefab, transform);
                view.SetActive(false);
                bullets[i].view = view.transform;
            }
        }

        /// <summary>One pull of the trigger. The same numbers give the same flight and spread on every player's screen.</summary>
        /// <param name="rise">How steeply it flies up or down, from Rise.</param>
        public void FireShot(Combatant owner, Vector3 origin, Vector3 aim, float rise, WeaponData weapon, int seed)
        {
            origin.y = owner.Position.y + Combatant.MuzzleHeight;
            float range = Range(aim, weapon);
            rise = Mathf.Clamp(rise, -Steepest, Steepest);
            Random.State before = Random.state;
            Random.InitState(seed);
            for (int i = 0; i < weapon.pellets; i++)
            {
                float angle = Random.Range(-0.5f, 0.5f) * weapon.spread;
                Fire(owner, origin, Quaternion.Euler(0f, angle, 0f) * aim, rise, range, weapon);
            }
            Random.state = before;
        }

        float Range(Vector3 aim, WeaponData weapon) => match.CameraRig.EdgeDistance(weapon, aim) + weapon.flyPastScreen;

        /// <summary>
        /// Players aim left and right only. This says how steeply the shot has to leave, so that with gravity it arrives at
        /// the chest of the first fighter in the way, or at the aimed spot on the snow when nobody is there.
        /// </summary>
        /// <returns>Metres up for each metre forward.</returns>
        public float Rise(Combatant owner, Vector3 aim, WeaponData weapon)
        {
            Vector3 origin = owner.Position + Vector3.up * Combatant.MuzzleHeight;
            float range = Range(aim, weapon), nearest = range;
            Combatant first = null;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant other = fighters[i];
                if (other == owner || !other.IsAlive) continue;
                Vector3 to = other.Position - origin;
                float along = to.x * aim.x + to.z * aim.z;
                if (along < 0.5f || along >= nearest) continue;
                // A running enemy is somewhere beside the aim now, and in the way when the bullet arrives.
                float beside = Mathf.Abs(to.x * aim.z - to.z * aim.x);
                if (beside > 0.8f + 7f * along / weapon.bulletSpeed) continue;
                nearest = along;
                first = other;
            }
            if (first != null)
            {
                Vector3 chest = first.Position + Vector3.up * Combatant.MuzzleHeight;
                // Only the head looks over the edge of a hill.
                if (GroundMap.HillBetween(origin, chest)) chest.y += Combatant.HeadHeight - Combatant.MuzzleHeight;
                return (chest.y - origin.y + Drop(nearest, weapon)) / nearest;
            }

            // The lowest way to the aimed spot that does not touch the snow before.
            float reach = Mathf.Clamp(owner.AimDistance, 3f, range), steepest = float.NegativeInfinity;
            for (float at = 1f; at < reach + 1f; at += 1f)
            {
                float here = Mathf.Min(at, reach), over = here < reach ? LowestFlight : SpotHeight;
                steepest = Mathf.Max(steepest, (GroundMap.Height(origin + aim * here) + over - origin.y + Drop(here, weapon)) / here);
            }
            return steepest;
        }

        /// <summary>How many metres gravity pulls a bullet down on such a way.</summary>
        static float Drop(float distance, WeaponData weapon)
        {
            float time = distance / weapon.bulletSpeed;
            return 0.5f * Gravity * time * time;
        }

        public void Clear()
        {
            for (int i = 0; i < active; i++)
            {
                bullets[i].view.gameObject.SetActive(false);
                bullets[i].owner = null;
            }
            active = 0;
        }

        void Fire(Combatant owner, Vector3 origin, Vector3 direction, float rise, float range, WeaponData weapon)
        {
            if (active >= capacity) return;
            ref Bullet b = ref bullets[active++];
            b.owner = owner;
            // Bullets shot by other players are only for show here. The shooter's own game decides what they hit.
            b.real = owner.IsMine;
            b.position = origin;
            b.velocity = (direction + Vector3.up * rise) * weapon.bulletSpeed;
            b.distanceLeft = range;
            b.damage = weapon.damage;
            b.knockback = weapon.knockback;
            b.nextCrystal = 0.8f;
            b.spin = active * 77f;
            b.view.SetPositionAndRotation(origin, Quaternion.LookRotation(b.velocity, Vector3.up));
            b.view.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            for (int i = active - 1; i >= 0; i--)
            {
                if (Step(ref bullets[i], dt)) continue;
                bullets[i].view.gameObject.SetActive(false);
                bullets[i].owner = null;
                active--;
                (bullets[i], bullets[active]) = (bullets[active], bullets[i]);
            }
        }

        /// <returns>False when the bullet is finished.</returns>
        bool Step(ref Bullet b, float dt)
        {
            var flat = new Vector3(b.velocity.x, 0f, b.velocity.z);
            float speed = flat.magnitude;
            dt = Mathf.Min(dt, b.distanceLeft / speed);
            Vector3 way = flat / speed;
            Vector3 next = b.position + b.velocity * dt + Vector3.down * (0.5f * Gravity * dt * dt);
            b.velocity.y -= Gravity * dt;
            bool snow = MeetsSnow(b.position, ref next);

            Vector3 path = next - b.position;
            Vector3 from = b.position;
            while (Physics.Raycast(from, path, out RaycastHit hit, (next - from).magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Combatant victim = match.FindByCollider(hit.collider);
                if (victim != null && (victim == b.owner || victim.IsDodging))
                {
                    // It flies past and may still hit what is behind. A ray that begins inside a body does not find it again.
                    from = hit.point + path.normalized * 0.01f;
                    if (Vector3.Dot(next - from, path) <= 0f) break;
                    continue;
                }
                IceSpray.Shatter(hit.point, way);
                if (victim == null)
                {
                    SnowSpray.Hit(hit.point, way);
                    match.Breakables.Hit(hit.collider, b.damage, hit.point, way, b.real);
                    return false;
                }
                if (b.real) victim.Hit(b.damage, b.owner, way * b.knockback);
                return false;
            }
            if (snow)
            {
                SnowSpray.Hit(next, way);
                IceSpray.Shatter(next, way);
                return false;
            }
            b.position = next;
            b.distanceLeft -= speed * dt;
            b.view.position = b.position;
            if (path.sqrMagnitude > 0.0001f)
            {
                b.spin += 1100f * dt;
                b.view.rotation = Quaternion.LookRotation(path) * Quaternion.Euler(0f, 0f, b.spin);
                IceSpray.Trail(ref b.nextCrystal, from, path);
            }
            return b.distanceLeft > 0.001f;
        }

        /// <summary>Looks for the snow on the way, and ends the way there.</summary>
        static bool MeetsSnow(Vector3 from, ref Vector3 to)
        {
            const float every = 0.7f;
            Vector3 path = to - from;
            int steps = Mathf.Max(1, Mathf.CeilToInt(path.magnitude / every));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 at = from + path * ((float)i / steps);
                float ground = GroundMap.Height(at);
                if (at.y > ground) continue;
                to = new Vector3(at.x, ground + 0.05f, at.z);
                return true;
            }
            return false;
        }
    }
}
