using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// A fighter, player or bot. Whoever drives it sets MoveInput, AimInput and WantsFire;
    /// MatchManager calls Tick. Online play can drive the same three inputs later.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Combatant : MonoBehaviour
    {
        const float MuzzleHeight = 1f;
        const float RegenDelay = 4f;
        const float RegenPerSecond = 12f;

        [SerializeField] float moveSpeed = 6f;
        [SerializeField] float acceleration = 45f;
        [SerializeField] float maxHealth = 100f;
        [SerializeField] Transform visual;
        [SerializeField] MeshFilter gun;
        [SerializeField] Transform healthFill;

        CharacterController controller;
        MatchManager match;
        Vector3 velocity;
        float cooldown;
        float reloadLeft;
        float sinceHit;
        float punch;
        float shownHealth = -1f;

        public string DisplayName { get; private set; }
        public bool IsPlayer { get; private set; }
        public bool IsAlive { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public WeaponData Weapon { get; private set; }
        public int Ammo { get; private set; }
        public bool IsReloading => reloadLeft > 0f;
        public int Kills { get; set; }
        public Collider Body => controller;
        public Vector3 Position => transform.position;

        /// <summary>World-space planar direction, length 0 to 1.</summary>
        public Vector3 MoveInput { get; set; }
        /// <summary>World-space planar aim direction, or zero when not aiming.</summary>
        public Vector3 AimInput { get; set; }
        public bool WantsFire { get; set; }

        public void Init(MatchManager owner, string displayName, bool isPlayer, WeaponData weapon)
        {
            match = owner;
            controller = GetComponent<CharacterController>();
            DisplayName = displayName;
            IsPlayer = isPlayer;
            IsAlive = true;
            Health = maxHealth;
            sinceHit = RegenDelay;
            Equip(weapon);
            RefreshHealthBar();
        }

        public void Equip(WeaponData weapon)
        {
            Weapon = weapon;
            Ammo = weapon.magazine;
            reloadLeft = 0f;
            cooldown = 0.25f;
            gun.sharedMesh = weapon.mesh;
        }

        public void Reload()
        {
            if (!IsReloading && Ammo < Weapon.magazine) reloadLeft = Weapon.reloadTime;
        }

        public void Tick(float dt)
        {
            Move(dt);
            Turn(dt);
            TickWeapon(dt);

            sinceHit += dt;
            if (sinceHit > RegenDelay && Health < maxHealth)
                Health = Mathf.Min(maxHealth, Health + RegenPerSecond * dt);
            RefreshHealthBar();

            if (punch > 0f)
            {
                punch = Mathf.Max(0f, punch - dt * 6f);
                visual.localScale = Vector3.one * (1f + 0.18f * punch);
            }
        }

        void Move(float dt)
        {
            Vector3 wanted = Vector3.ClampMagnitude(MoveInput, 1f) * moveSpeed;
            velocity = Vector3.MoveTowards(velocity, wanted, acceleration * dt);
            Vector3 step = velocity * dt;
            step.y = -transform.position.y;
            controller.Move(step);
        }

        void Turn(float dt)
        {
            Vector3 facing = AimInput.sqrMagnitude > 0.01f ? AimInput : MoveInput;
            if (facing.sqrMagnitude < 0.01f) return;
            Quaternion wanted = Quaternion.LookRotation(facing, Vector3.up);
            visual.rotation = Quaternion.Slerp(visual.rotation, wanted, 1f - Mathf.Exp(-18f * dt));
        }

        void TickWeapon(float dt)
        {
            cooldown -= dt;
            if (reloadLeft > 0f)
            {
                reloadLeft -= dt;
                if (reloadLeft > 0f) return;
                reloadLeft = 0f;
                Ammo = Weapon.magazine;
            }

            if (Ammo <= 0) { Reload(); return; }
            if (!WantsFire || cooldown > 0f || AimInput.sqrMagnitude < 0.01f) return;

            cooldown = Weapon.fireInterval;
            Ammo--;
            Vector3 aim = AimInput.normalized;
            Vector3 origin = transform.position + Vector3.up * MuzzleHeight;
            for (int i = 0; i < Weapon.pellets; i++)
            {
                float angle = Random.Range(-0.5f, 0.5f) * Weapon.spread;
                match.Bullets.Fire(this, origin, Quaternion.Euler(0f, angle, 0f) * aim, Weapon);
            }
            if (IsPlayer) match.CameraRig.Shake(Weapon.pellets > 1 || Weapon.damage > 40f ? 0.35f : 0.1f);
        }

        public void TakeDamage(float amount, Combatant attacker)
        {
            if (!IsAlive) return;
            Health -= amount;
            sinceHit = 0f;
            punch = 1f;
            if (IsPlayer) match.CameraRig.Shake(0.3f);
            if (Health > 0f) return;

            Health = 0f;
            IsAlive = false;
            match.OnDeath(this, attacker);
            gameObject.SetActive(false);
        }

        void RefreshHealthBar()
        {
            if (Mathf.Approximately(shownHealth, Health)) return;
            shownHealth = Health;
            float t = Mathf.Clamp01(Health / maxHealth);
            Vector3 scale = healthFill.localScale;
            scale.x = Mathf.Max(0.001f, t);
            healthFill.localScale = scale;
        }
    }
}
