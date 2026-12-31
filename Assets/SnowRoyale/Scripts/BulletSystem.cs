using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Moves every bullet from one loop and reuses their objects, so shooting never allocates.
    /// The bullets look like shards of ice (see IceSpray), but they fly and hurt like bullets.
    /// </summary>
    public sealed class BulletSystem : MonoBehaviour
    {
        struct Bullet
        {
            public float knockback;
            public Transform view;
            public Vector3 position;
            public Vector3 direction;
            /// <summary>The straight line to the target, which hills can block.</summary>
            public float lineHeight;
            public float tilt;
            public float speed;
            public float distanceLeft;
            public float damage;
            public Combatant owner;
            public bool real;
            /// <summary>Metres until the next crystal falls off.</summary>
            public float nextCrystal;
            /// <summary>Shards spin around their long side, so their flat sides sparkle.</summary>
            public float spin;
        }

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

        /// <summary>One pull of the trigger. The same seed gives the same spread on every player's screen.</summary>
        public void FireShot(Combatant owner, Vector3 origin, Vector3 aim, WeaponData weapon, int seed)
        {
            origin = GroundMap.OnGround(origin, Combatant.MuzzleHeight);
            float range = match.CameraRig.EdgeDistance(weapon, aim) + weapon.flyPastScreen;
            float tilt = Tilt(owner, origin, aim, range);
            Random.State before = Random.state;
            Random.InitState(seed);
            for (int i = 0; i < weapon.pellets; i++)
            {
                float angle = Random.Range(-0.5f, 0.5f) * weapon.spread;
                Fire(owner, origin, Quaternion.Euler(0f, angle, 0f) * aim, tilt, range, weapon);
            }
            Random.state = before;
        }

        /// <summary>
        /// Players aim left and right only. This tilts the shot up or down to the first fighter in the way,
        /// or along the slope when nobody is there.
        /// </summary>
        float Tilt(Combatant owner, Vector3 origin, Vector3 aim, float range)
        {
            Vector3 ahead = GroundMap.OnGround(origin + aim * Mathf.Min(range, 10f), Combatant.MuzzleHeight);
            float nearest = range;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                if (fighters[i] == owner || !fighters[i].IsAlive) continue;
                Vector3 to = fighters[i].Position - origin;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance >= nearest || distance < 0.5f || Vector3.Dot(to / distance, aim) < 0.98f) continue;
                nearest = distance;
                ahead = fighters[i].Position + Vector3.up * Combatant.MuzzleHeight;
            }
            float rise = ahead.y - origin.y;
            ahead.y = origin.y;
            return rise / Mathf.Max(0.5f, (ahead - origin).magnitude);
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

        void Fire(Combatant owner, Vector3 origin, Vector3 direction, float tilt, float range, WeaponData weapon)
        {
            if (active >= capacity) return;
            ref Bullet b = ref bullets[active++];
            b.owner = owner;
            // Bullets shot by other players are only for show here. The shooter's own game decides what they hit.
            b.real = owner.IsMine;
            b.position = origin;
            b.direction = direction;
            b.lineHeight = origin.y;
            b.tilt = tilt;
            b.speed = weapon.bulletSpeed;
            b.distanceLeft = range;
            b.damage = weapon.damage;
            b.knockback = weapon.knockback;
            b.nextCrystal = 0.8f;
            b.spin = active * 77f;
            b.view.SetPositionAndRotation(origin, Quaternion.LookRotation(direction, Vector3.up));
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
            float step = Mathf.Min(b.speed * dt, b.distanceLeft);
            // Bullets skim over the snow, but a real hill between the two fighters stops them.
            Vector3 next = GroundMap.OnGround(b.position + b.direction * step, Combatant.MuzzleHeight);
            b.lineHeight += b.tilt * step;
            if (next.y - Combatant.MuzzleHeight > b.lineHeight + GroundMap.RidgeHeight) 
            {
                SnowSpray.Hit(b.position, b.direction);
                IceSpray.Shatter(b.position, b.direction);
                return false;
            }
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
                IceSpray.Shatter(hit.point, b.direction);
                if (victim == null)
                {
                    SnowSpray.Hit(hit.point, b.direction);
                    match.Breakables.Hit(hit.collider, b.damage, hit.point, b.direction, b.real);
                    return false;
                }
                if (b.real) victim.Hit(b.damage, b.owner, b.direction * b.knockback);
                return false;
            }
            b.position = next;
            b.distanceLeft -= step;
            b.view.position = b.position;
            if (path.sqrMagnitude > 0.0001f)
            {
                b.spin += 1100f * dt;
                b.view.rotation = Quaternion.LookRotation(path) * Quaternion.Euler(0f, 0f, b.spin);
                IceSpray.Trail(ref b.nextCrystal, from, path);
            }
            return b.distanceLeft > 0.001f;
        }
    }
}
