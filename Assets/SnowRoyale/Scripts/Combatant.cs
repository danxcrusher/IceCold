using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// A fighter, player or bot. Whoever drives it sets MoveInput, AimInput and WantsFire;
    /// MatchManager calls Tick. Online, only the copy that owns the fighter does that; the others just show it.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Combatant : MonoBehaviour
    {
        public const float MuzzleHeight = 1f;
        const float RegenDelay = 4f;
        const float RegenPerSecond = 12f;
        const float AskAgain = 0.5f;
        /// <summary>How long we trust our own hit before the fighter's owner has to agree.</summary>
        const float TrustHit = 1.5f;

        [SerializeField] float moveSpeed = 6f;
        [SerializeField] float acceleration = 45f;
        [SerializeField] float maxHealth = 100f;
        [SerializeField] Transform visual;
        [SerializeField] MeshFilter gun;
        [SerializeField] Transform healthFill;

        CharacterController controller;
        MatchManager match;
        NetFighter net;
        MeshRenderer gunLook;
        YetiModel yeti;
        Vector3 velocity;
        float cooldown;
        float reloadLeft;
        float sinceHit;
        float punch;
        float shownHealth = -1f;
        float nextDownReport;
        Combatant downedBy;
        float nextLootAsk;
        float unconfirmed;
        float trustUntil;
        float confirmedHealth;

        public string DisplayName { get; private set; }
        public bool IsPlayer { get; private set; }
        public bool IsAlive { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public WeaponData Weapon { get; private set; }
        public int Ammo { get; private set; }
        public bool IsReloading => reloadLeft > 0f;
        public int Kills { get; set; }
        /// <summary>True when this copy of the game is in charge of the fighter. Always true when playing alone.</summary>
        public bool IsMine => net == null || !net.IsSpawned || net.IsOwner;
        public bool IsOnline => net != null && net.IsSpawned;
        public ulong NetworkId => IsOnline ? net.NetworkObjectId : 0;
        public Collider Body => controller;
        public Vector3 Position => transform.position;
        public float Yaw => visual.eulerAngles.y;
        public NetFighter Net => net;

        /// <summary>World-space planar direction, length 0 to 1.</summary>
        public Vector3 MoveInput { get; set; }
        /// <summary>World-space planar aim direction, or zero when not aiming.</summary>
        public Vector3 AimInput { get; set; }
        /// <summary>How far away the aimed spot is, in metres. Only grenades care.</summary>
        public float AimDistance { get; set; }
        public bool WantsFire { get; set; }
        /// <summary>Where a grenade shot now would land: never at our own feet and never off the screen.</summary>
        public float ThrowDistance =>
            Mathf.Clamp(AimDistance, GrenadeSystem.Shortest, match.CameraRig.EdgeDistance(Weapon, AimInput.normalized));

        public void Init(MatchManager owner, string displayName, bool isPlayer, WeaponData weapon)
        {
            match = owner;
            controller = GetComponent<CharacterController>();
            net = GetComponent<NetFighter>();
            gunLook = gun.GetComponent<MeshRenderer>();
            yeti = visual.GetComponentInChildren<YetiModel>();
            DisplayName = displayName;
            IsPlayer = isPlayer;
            IsAlive = true;
            Health = maxHealth;
            sinceHit = RegenDelay;
            StandOnGround();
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
            if (weapon.material != null) gunLook.sharedMaterial = weapon.material;
            if (yeti != null) yeti.Hold(weapon);
        }

        /// <summary>The gun kicks back. Called for every shot, also those of other players.</summary>
        public void ShowKick(WeaponData weapon)
        {
            if (yeti != null) yeti.Kick(weapon.damage * weapon.pellets > 35f ? 1f : 0.4f);
        }

        public void Reload()
        {
            if (!IsReloading && Ammo < Weapon.magazine) reloadLeft = Weapon.reloadTime;
        }

        /// <summary>The coloured bar over the fighter's head. Other people get the enemy colour.</summary>
        public Mesh BarMesh
        {
            get => healthFill.GetComponent<MeshFilter>().sharedMesh;
            set => healthFill.GetComponent<MeshFilter>().sharedMesh = value;
        }

        public void ShowHealthBar(bool show)
        {
            GameObject bar = healthFill.parent.gameObject;
            if (bar.activeSelf != show) bar.SetActive(show);
        }

        /// <summary>Continues from the last shared values when another player's fighter becomes ours.</summary>
        public void TakeOver()
        {
            Health = net.Health;
            unconfirmed = 0f;
            velocity = Vector3.zero;
            nextDownReport = 0f;
        }

        /// <summary>Limits how often we ask the referee for the same gun while waiting for the answer.</summary>
        public bool MayAskForLoot()
        {
            if (Time.time < nextLootAsk) return false;
            nextLootAsk = Time.time + AskAgain;
            return true;
        }

        public void Tick(float dt)
        {
            if (!IsMine) { TickRemote(dt); return; }
            if (Health <= 0f) { ReportDown(); return; }

            Move(dt);
            Turn(dt);
            TickWeapon(dt);
            // A mouse always points somewhere, so aiming alone does not count while running, or for pistols.
            bool aiming = !Weapon.pistol && AimInput.sqrMagnitude > 0.01f && MoveInput.sqrMagnitude < 0.01f;
            if (yeti != null && (WantsFire || aiming)) yeti.RaiseGun();

            sinceHit += dt;
            if (sinceHit > RegenDelay && Health < maxHealth)
                Health = Mathf.Min(maxHealth, Health + RegenPerSecond * dt);
            RefreshHealthBar();
            TickPunch(dt);
            if (IsOnline) net.Share(Health, Weapon.weaponClass);
        }

        /// <summary>Only the flat position is sent over the internet. The height is the same on every device.</summary>
        public void StandOnGround() => transform.position = GroundMap.OnGround(transform.position);

        /// <summary>Shows a fighter that somebody else's game controls.</summary>
        void TickRemote(float dt)
        {
            if (net.ShowMove(dt, out Vector2 spot, out float yaw))
            {
                transform.position = GroundMap.OnGround(new Vector3(spot.x, 0f, spot.y));
                visual.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            ShowHealth();
            RefreshHealthBar();
            TickPunch(dt);
        }

        /// <summary>
        /// The owner's answer to our hits takes a moment to come back over the internet. Until then we already
        /// take our own hits off, so the bar drops when the bullet lands. Only the owner can knock the fighter out.
        /// </summary>
        void ShowHealth()
        {
            float told = net.Health;
            if (told < confirmedHealth) unconfirmed = Mathf.Max(0f, unconfirmed - (confirmedHealth - told));
            confirmedHealth = told;
            if (Time.time > trustUntil) unconfirmed = 0f;
            Health = told > 0f ? Mathf.Max(1f, told - unconfirmed) : 0f;
        }

        void TickPunch(float dt)
        {
            if (punch > 0f)
            {
                punch = Mathf.Max(0f, punch - dt * 6f);
                visual.localScale = Vector3.one * (1f + 0.18f * punch);
            }
        }

        void Move(float dt)
        {
            Vector3 input = Vector3.ClampMagnitude(MoveInput, 1f);
            Vector3 here = transform.position;
            // Going uphill is slower, so the high ground has a price.
            float climb = Mathf.Max(0f, GroundMap.Height(here + input) - GroundMap.Height(here));
            Vector3 wanted = input * (moveSpeed / (1f + climb));
            velocity = Vector3.MoveTowards(velocity, wanted, acceleration * dt);
            Vector3 step = velocity * dt;
            step.y = GroundMap.Height(here + step) - here.y;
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
            int seed = Random.Range(int.MinValue, int.MaxValue);
            float distance = Weapon.Explodes ? ThrowDistance : 1f;
            match.Shoot(this, origin, aim, distance, Weapon, seed);
            ShowKick(Weapon);
            if (IsOnline)
                net.ShotRpc(new Vector2(origin.x, origin.z), new Vector2(aim.x, aim.z) * distance, (byte)Weapon.weaponClass, seed);
            if (IsPlayer) match.CameraRig.Shake(Weapon.pellets > 1 || Weapon.damage > 40f ? 0.35f : 0.1f);
        }

        /// <summary>A bullet we are in charge of hit this fighter. Its owner decides what that does.</summary>
        public void Hit(float amount, Combatant attacker)
        {
            if (IsMine) { TakeDamage(amount, attacker); return; }
            punch = 1f;
            unconfirmed += amount;
            trustUntil = Time.time + TrustHit;
            net.HitRpc(amount, attacker != null ? attacker.NetworkId : 0);
        }

        /// <summary>Only has an effect on the copy that owns the fighter.</summary>
        public void TakeDamage(float amount, Combatant attacker)
        {
            if (!IsAlive || !IsMine || Health <= 0f) return;
            Health -= amount;
            sinceHit = 0f;
            punch = 1f;
            if (IsPlayer) match.CameraRig.Shake(0.3f);
            if (Health > 0f) return;

            Health = 0f;
            if (!IsOnline) { match.Eliminate(this, attacker, match.AliveCount); return; }
            net.Share(0f, Weapon.weaponClass);
            nextDownReport = 0f;
            downedBy = attacker;
            ReportDown();
        }

        /// <summary>Asks the referee to confirm the knockout, and again if the referee left before answering.</summary>
        void ReportDown()
        {
            if (Time.time < nextDownReport) return;
            nextDownReport = Time.time + 1f;
            match.ReportDown(this, downedBy);
        }

        /// <summary>Takes the fighter out of the match. Its root object stays, so online messages still arrive.</summary>
        public void Remove()
        {
            IsAlive = false;
            controller.enabled = false;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != visual || yeti == null) child.gameObject.SetActive(false);
            }
            if (yeti == null) return;
            gun.gameObject.SetActive(false);
            yeti.KnockOut();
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
