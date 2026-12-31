using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Grenades fly in a curve over low things and explode where they land, or on the first thing they touch.
    /// Like bullets, everybody sees them but only the shooter's own game decides who is hurt.
    /// </summary>
    public sealed class GrenadeSystem : MonoBehaviour
    {
        /// <summary>Nobody can drop a grenade on their own feet.</summary>
        public const float Shortest = 4f;
        /// <summary>Even the shortest throw takes this many seconds.</summary>
        public const float ShortestFlight = 0.35f;
        const float CurvePerMetre = 0.22f;
        /// <summary>The share of the damage left at the very edge of the explosion.</summary>
        const float EdgeDamage = 0.35f;
        const float BodyRadius = 0.4f;
        const float ShakeDistance = 22f;

        struct Grenade
        {
            public Transform view;
            public TrailRenderer trail;
            public Vector3 from, to, position;
            public float top;
            public float time, duration;
            public float damage, radius, knockback;
            public Combatant owner;
            public bool real;
        }

        [SerializeField] GameObject grenadePrefab;
        [Tooltip("Shows you where your grenade will land and how far it reaches.")]
        [SerializeField] Transform circle;
        [SerializeField] Mesh chunk;
        [SerializeField] Material paint;
        [Tooltip("What flies away when it bursts.")]
        [SerializeField] Mesh shard;
        [SerializeField] Material ice;
        [SerializeField, Min(4)] int capacity = 48;

        /// <summary>From the middle of the burst to its rim.</summary>
        static readonly Color[] Cold =
        {
            new Color(0.95f, 1f, 1f), new Color(0.6f, 0.92f, 1f), new Color(0.25f, 0.7f, 1f), new Color(0.1f, 0.42f, 0.95f), new Color(0.45f, 0.62f, 0.88f), new Color(0.78f, 0.87f, 0.97f)
        };

        Grenade[] grenades;
        int active;
        MatchManager match;
        ParticleSystem flash, chunks;

        public int ActiveCount => active;

        public void Init(MatchManager owner)
        {
            match = owner;
            grenades = new Grenade[capacity];
            for (int i = 0; i < capacity; i++)
            {
                GameObject view = Instantiate(grenadePrefab, transform);
                view.SetActive(false);
                grenades[i].view = view.transform;
                grenades[i].trail = view.GetComponent<TrailRenderer>();
            }
            flash = Burst("Flash", 200, chunk, paint, 0f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
            chunks = Burst("Chunks", 400, shard, ice, 2f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        }

        ParticleSystem Burst(string label, int most, Mesh piece, Material skin, float gravity, AnimationCurve size)
        {
            var holder = new GameObject(label);
            holder.transform.SetParent(transform, false);
            var system = holder.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.gravityModifier = gravity;
            // Pieces are only added when something explodes.
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, size);
            var look = holder.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = piece;
            look.sharedMaterial = skin;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        public void Launch(Combatant owner, Vector3 origin, Vector3 aim, float distance, WeaponData weapon)
        {
            if (active >= capacity) return;
            ref Grenade g = ref grenades[active++];
            g.owner = owner;
            g.real = owner.IsMine;
            origin.y = owner.Position.y + Combatant.MuzzleHeight;
            g.from = g.position = origin;
            g.to = GroundMap.OnGround(origin + aim * distance);
            g.top = Mathf.Max(1f, distance * CurvePerMetre);
            g.time = 0f;
            g.duration = Mathf.Max(ShortestFlight, distance / weapon.bulletSpeed);
            g.damage = weapon.damage;
            g.knockback = weapon.knockback;
            g.radius = weapon.blastRadius;
            g.view.position = g.position;
            g.view.gameObject.SetActive(true);
            g.trail.Clear();
        }

        /// <summary>True when a grenade that can be seen by now comes down close enough to hurt somebody who stands there.</summary>
        public bool LandsNear(Vector3 spot, Combatant who, out Vector3 middle)
        {
            const float noticed = 0.2f, margin = 0.8f;
            for (int i = 0; i < active; i++)
            {
                Grenade g = grenades[i];
                float x = g.to.x - spot.x, z = g.to.z - spot.z, reach = g.radius + margin;
                if (g.owner == who || g.time < noticed || x * x + z * z > reach * reach) continue;
                middle = g.to;
                return true;
            }
            middle = default;
            return false;
        }

        public void Clear()
        {
            while (active > 0) Remove(active - 1);
        }

        void Remove(int i)
        {
            grenades[i].view.gameObject.SetActive(false);
            grenades[i].owner = null;
            active--;
            (grenades[i], grenades[active]) = (grenades[active], grenades[i]);
        }

        public void Tick(float dt)
        {
            for (int i = active - 1; i >= 0; i--)
            {
                if (Fly(ref grenades[i], dt)) continue;
                Explode(grenades[i]);
                Remove(i);
            }
        }

        /// <returns>False when it touches something. Its position is then where it explodes.</returns>
        bool Fly(ref Grenade g, float dt)
        {
            g.time += dt;
            float t = Mathf.Min(1f, g.time / g.duration);
            Vector3 next = Vector3.Lerp(g.from, g.to, t) + Vector3.up * (4f * g.top * t * (1f - t));
            Vector3 path = next - g.position;
            if (Physics.Raycast(g.position, path, out RaycastHit hit, path.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && match.FindByCollider(hit.collider) != g.owner)
            {
                // A little back, so the explosion is on this side of a wall and not inside it.
                g.position = hit.point - path.normalized * 0.2f;
                return false;
            }
            g.position = next;
            g.view.position = next;
            if (t < 1f && next.y > GroundMap.Height(next)) return true;
            g.position = GroundMap.OnGround(next);
            return false;
        }

        void Explode(in Grenade g)
        {
            ShowBlast(g.position, g.radius);
            Sounds.Boom(g.position);
            Hearing.Fight(null, g.position);
            Flashes.Blast(g.position, g.radius);
            if (!g.real) return;
            match.Breakables.Blast(g.position, g.radius, g.damage);

            Vector3 center = g.position + Vector3.up * 0.6f;
            var fighters = match.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                Combatant who = fighters[i];
                if (who == g.owner || !who.IsAlive) continue;
                Vector3 chest = who.Position + Vector3.up * Combatant.MuzzleHeight;
                float distance = Mathf.Max(0f, (chest - center).magnitude - BodyRadius);
                if (distance >= g.radius) continue;
                // Walls, rocks and trees protect whoever stands behind them. Other fighters do not.
                if (Physics.Linecast(center, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && match.FindByCollider(hit.collider) == null) continue;
                // Everybody flies away from the middle, and less far near the edge.
                Vector3 away = chest - center;
                away.y = 0f;
                float power = Mathf.Lerp(1f, EdgeDamage, distance / g.radius);
                who.Hit(g.damage * power, g.owner, away.normalized * (g.knockback * power));
            }
        }

        void ShowBlast(Vector3 at, float radius)
        {
            // Bright frost in the middle and snow clouds around it, each in its own shade so the flat colours do not melt together.
            const int count = 18;
            for (int i = 0; i < count; i++)
            {
                float middle = 1f - (float)i / count;
                float turn = i * 2.4f;
                Vector2 side = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * ((1f - middle) * radius * 0.6f);
                flash.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(side.x, Random.Range(0.2f, 0.5f) + middle * radius * 0.35f, side.y),
                    velocity = new Vector3(side.x, 1.5f, side.y) * 0.8f,
                    rotation3D = Random.insideUnitSphere * 180f,
                    startLifetime = Random.Range(0.3f, 0.5f) + (1f - middle) * 0.2f,
                    startSize = radius * Random.Range(0.3f, 0.5f),
                    startColor = Cold[i * Cold.Length / count]
                }, 1);
            }
            // Thrown so that they come down close to the real edge of the explosion.
            int pieces = Mathf.RoundToInt(radius * 9f);
            for (int i = 0; i < pieces; i++)
            {
                float turn = Mathf.PI * 2f * i / pieces;
                float life = Random.Range(0.45f, 0.65f);
                Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (radius * Random.Range(0.7f, 1f) / life);
                chunks.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.3f, velocity = way + Vector3.up * Random.Range(3f, 6.5f), startLifetime = life,
                    rotation3D = Random.insideUnitSphere * 180f, angularVelocity3D = Random.insideUnitSphere * 600f,
                    startSize = Random.Range(0.4f, 0.9f), startColor = i % 3 == 0 ? new Color(0.65f, 0.8f, 0.95f) : Color.white
                }, 1);
            }

            if (match.Player == null) return;
            float near = 1f - (match.Player.Position - at).magnitude / ShakeDistance;
            if (near > 0f) match.CameraRig.Shake(0.7f * near);
        }

        // After the fighters and the camera have moved.
        void LateUpdate()
        {
            if (match == null) return;
            Combatant me = match.Player;
            bool show = me != null && me.IsAlive && match.State == MatchState.Running
                && me.Weapon.Explodes && me.AimInput.sqrMagnitude > 0.01f;
            if (circle.gameObject.activeSelf != show) circle.gameObject.SetActive(show);
            if (!show) return;
            Vector3 spot = me.Position + me.AimInput.normalized * me.ThrowDistance;
            circle.SetPositionAndRotation(GroundMap.OnGround(spot, 0.15f), Quaternion.FromToRotation(Vector3.up, GroundMap.Normal(spot)));
            circle.localScale = new Vector3(me.Weapon.blastRadius, 1f, me.Weapon.blastRadius);
        }
    }
}
