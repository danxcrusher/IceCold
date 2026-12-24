using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Moves every bullet from one loop and reuses their objects, so shooting never allocates.</summary>
    public sealed class BulletSystem : MonoBehaviour
    {
        struct Bullet
        {
            public Transform view;
            public Vector3 position;
            public Vector3 direction;
            public float speed;
            public float distanceLeft;
            public float damage;
            public Combatant owner;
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

        public void Fire(Combatant owner, Vector3 origin, Vector3 direction, WeaponData weapon)
        {
            if (active >= capacity) return;
            ref Bullet b = ref bullets[active++];
            b.owner = owner;
            b.position = origin;
            b.direction = direction;
            b.speed = weapon.bulletSpeed;
            b.distanceLeft = weapon.range;
            b.damage = weapon.damage;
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
            if (Physics.Raycast(b.position, b.direction, out RaycastHit hit, step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Combatant victim = match.FindByCollider(hit.collider);
                if (victim == null) return false;
                if (victim != b.owner)
                {
                    victim.TakeDamage(b.damage, b.owner);
                    return false;
                }
            }
            b.position += b.direction * step;
            b.distanceLeft -= step;
            b.view.position = b.position;
            return b.distanceLeft > 0.001f;
        }
    }
}
