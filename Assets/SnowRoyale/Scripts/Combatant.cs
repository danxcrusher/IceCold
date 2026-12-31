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
        public const float MuzzleHeight = 1f, HeadHeight = 1.55f;
        /// <summary>Metres a second at the start of a jump, and how hard it is pulled down. Together about a metre high.</summary>
        const float JumpSpeed = 6f, JumpGravity = 17f;
        /// <summary>Seconds on the ground before the next jump, and how well a fighter can steer in the air.</summary>
        const float JumpPause = 0.25f, AirGrip = 0.35f;
        /// <summary>Nobody is ever pushed further than this, however many hits land together. In metres.</summary>
        public const float LongestPush = 3f;
        /// <summary>How suddenly a push happens. Most of it is over in a fifth of a second.</summary>
        const float PushSpeed = 10f;
        const float RegenDelay = 4f;
        const float RegenPerSecond = 12f;
        const float AskAgain = 0.5f;
        /// <summary>How long we trust our own hit before the fighter's owner has to agree.</summary>
        const float TrustHit = 1.5f;

        [SerializeField] float moveSpeed = 6f;
        [SerializeField] float acceleration = 45f;
        [SerializeField] float maxHealth = 150f;
        [Tooltip("How much of the speed is lost in deep snow.")]
        [SerializeField, Range(0f, 0.8f)] float deepSnowDrag = 0.25f;
        [Tooltip("How well feet hold on ice. 1 is as good as on snow.")]
        [SerializeField, Range(0.05f, 1f)] float iceGrip = 0.16f;
        [SerializeField] Transform visual;
        [SerializeField] MeshFilter gun;
        [SerializeField] Transform healthFill;
        [Tooltip("The blue bar over the health bar. It is only there with a vest.")]
        [SerializeField] Transform armorFill;

        CharacterController controller;
        MatchManager match;
        NetFighter net;
        MeshRenderer gunLook;
        YetiModel yeti;
        DodgeRoll roll;
        Vector3 velocity;
        /// <summary>The part of a push that is still to come, in metres.</summary>
        Vector3 pushLeft;
        /// <summary>In a jump, or standing on something: the snow does not carry it. And how fast it goes up.</summary>
        bool airborne;
        float rising, mayJumpAt;
        /// <summary>For fighters that somebody else moves: seconds until their jump begins here, and how high they are.</summary>
        float jumpIn = -1f, lifted;
        float cooldown;
        float reloadLeft;
        /// <summary>True once the new magazine is in, although the hands are not back yet.</summary>
        bool loaded = true;
        float sinceHit;
        float punch;
        float shownHealth = -1f, shownArmor = -1f;
        float boostUntil, scanUntil;
        float nextDownReport;
        Combatant downedBy;
        float nextLootAsk;
        float unconfirmed;
        float trustUntil;
        float confirmedHealth;
        Vector3 remoteVelocity, remoteSpot;
        WeaponData earlierWeapon;
        float swappedAt = float.NegativeInfinity;
        float hitAllowance, hitAllowanceAt = float.NegativeInfinity;

        public string DisplayName { get; private set; }
        public bool IsPlayer { get; private set; }
        public bool IsAlive { get; private set; }
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        /// <summary>What a vest gives, how much faster a speed boost lets somebody run (and nothing else), and how many seconds that and the UAV last.</summary>
        public const float FullArmor = 100f, Boost = 1.15f, BoostSeconds = 10f, ScanSeconds = 30f;
        /// <summary>Extra health from a vest. It goes first and does not come back by itself.</summary>
        public float Armor { get; private set; }
        /// <summary>Seconds of the speed boost that are left.</summary>
        public float BoostLeft => Mathf.Max(0f, boostUntil - Time.time);
        /// <summary>Seconds in which the UAV still shows everybody on the map.</summary>
        public float ScanLeft => Mathf.Max(0f, scanUntil - Time.time);
        float RunSpeed => BoostLeft > 0f ? moveSpeed * Boost : moveSpeed;
        public WeaponData Weapon { get; private set; }
        public int Ammo { get; private set; }
        public bool IsReloading => reloadLeft > 0f;
        /// <summary>Where the body lies, or where the fighter stands.</summary>
        public Vector3 BodyPosition => yeti != null && yeti.IsFalling ? yeti.BodyMiddle : transform.position + Vector3.up * 0.9f;
        public int Kills { get; set; }
        /// <summary>True when this copy of the game is in charge of the fighter. Always true when playing alone.</summary>
        public bool IsMine => net == null || !net.IsSpawned || net.IsOwner;
        public bool IsOnline => net != null && net.IsSpawned;
        public ulong NetworkId => IsOnline ? net.NetworkObjectId : 0;
        public Collider Body => controller;
        public Vector3 Position => transform.position;
        /// <summary>How fast it runs over the ground. For other people's fighters this is worked out from where they go.</summary>
        public Vector3 GroundVelocity => IsMine ? new Vector3(velocity.x, 0f, velocity.z) : remoteVelocity;
        /// <summary>False while a tree or rock hides it from the camera. See SeeThrough.</summary>
        public bool IsShown => healthFill.parent.gameObject.activeSelf;
        public float Yaw => visual.eulerAngles.y;
        public NetFighter Net => net;
        /// <summary>True while a dodge roll makes bullets and explosions miss.</summary>
        public bool IsDodging => roll != null && roll.IsSafe;
        public DodgeRoll Roll => roll;
        /// <summary>How far its feet are over the snow, in metres.</summary>
        public float Lift => IsMine ? airborne ? Mathf.Max(0f, transform.position.y - GroundMap.Height(transform.position)) : 0f : lifted;
        /// <summary>True while its picture is drawn, so that its feet can be seen.</summary>
        public bool IsDrawn => yeti != null && yeti.IsDrawn;
        /// <summary>Seconds since somebody hurt it.</summary>
        public float SinceHit => sinceHit;
        /// <summary>Who shot it last, and when. The storm does not count.</summary>
        public Combatant LastAttacker { get; private set; }
        public float LastShotAt { get; private set; } = float.NegativeInfinity;
        /// <summary>When it last fired its own gun, for whoever listens.</summary>
        public float LastFired { get; private set; } = float.NegativeInfinity;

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
            // Nobody stumbles over bodies and pieces.
            controller.excludeLayers = 1 << LooseThings.Layer;
            gunLook = gun.GetComponent<MeshRenderer>();
            yeti = visual.GetComponentInChildren<YetiModel>();
            roll = GetComponent<DodgeRoll>();
            if (yeti != null) yeti.Roll = roll;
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
            if (IsPlayer && Weapon != null) Sounds.Note(Sound.PickUp, 0.35f);
            earlierWeapon = Weapon;
            swappedAt = Time.time;
            Weapon = weapon;
            Ammo = weapon.magazine;
            reloadLeft = 0f;
            loaded = true;
            cooldown = 0.25f;
            gun.sharedMesh = weapon.mesh;
            if (weapon.material != null) gunLook.sharedMaterial = weapon.material;
            if (yeti != null) yeti.Hold(weapon);
        }

        /// <summary>False when it would be wasted, so that it stays there for later.</summary>
        public bool CanUse(PowerUp power) => power switch
        {
            PowerUp.Armor => Armor < FullArmor,
            PowerUp.Speed => BoostLeft < 1f,
            // Bots do not look at maps, so they leave it for people.
            _ => IsPlayer && ScanLeft < 1f,
        };

        public void Use(PowerUp power)
        {
            if (power == PowerUp.Armor) Armor = FullArmor;
            else if (power == PowerUp.Speed) boostUntil = Time.time + BoostSeconds;
            else scanUntil = Time.time + ScanSeconds;
            if (IsPlayer) Sounds.Note(Sound.PickUp, 0.5f);
        }

        /// <summary>The gun kicks back. Called for every shot, also those of other players.</summary>
        public void ShowKick(WeaponData weapon)
        {
            LastFired = Time.time;
            if (yeti != null) yeti.Kick(weapon.damage * weapon.pellets > 35f ? 1f : 0.4f);
        }

        public void Reload()
        {
            if (IsReloading || Ammo >= Weapon.magazine) return;
            reloadLeft = Weapon.reloadTime;
            loaded = false;
            ShowReload();
            if (IsOnline) net.ReloadRpc();
        }

        /// <summary>Plays the reload. Also called for fighters of other players.</summary>
        public void ShowReload()
        {
            if (yeti != null && IsAlive) yeti.Reload(IsPlayer);
        }

        /// <summary>The end of the barrel, where the flash comes out.</summary>
        public Vector3 Muzzle(Vector3 aim, WeaponData weapon)
        {
            // The gun may still be on its way up, but the bullet already flies straight.
            float reach = weapon.muzzle.z + (weapon.shouldered ? 0.35f : 0.7f);
            return transform.position + Vector3.up * 1.35f + aim * reach;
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
            Armor = net.Armor;
            Health = net.Health - Armor;
            unconfirmed = 0f;
            velocity = pushLeft = Vector3.zero;
            if (roll != null) roll.Stop();
            airborne = lifted > 0f;
            jumpIn = -1f;
            nextDownReport = 0f;
        }

        public bool CanJump => IsAlive && Health > 0f && (!airborne || rising == 0f) && Time.time >= mayJumpAt && (roll == null || !roll.Active);

        /// <summary>Jumps when it stands. In a roll or in the air nothing happens.</summary>
        public void Jump()
        {
            if (!IsMine || !CanJump) return;
            airborne = true;
            rising = JumpSpeed;
            TakeOff();
            if (IsOnline) net.JumpRpc();
        }

        /// <summary>Another player's fighter jumps, as late as we show its other movement.</summary>
        public void ShowJump(float wait)
        {
            if (IsAlive) jumpIn = wait;
        }

        void TakeOff()
        {
            Sounds.Step(Position, GroundMap.Snow(Position));
            if (IsDrawn) SnowSpray.Kick(GroundMap.OnGround(Position, 0.1f), GroundVelocity.normalized, 0.6f);
        }

        void Land()
        {
            mayJumpAt = Time.time + JumpPause;
            Sounds.Step(Position, GroundMap.Snow(Position));
            if (IsDrawn) SnowSpray.Kick(GroundMap.OnGround(Position, 0.1f), Vector3.zero, 1f);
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

            if (roll != null && !airborne && roll.TryStart(Looking, AimInput.sqrMagnitude > 0.01f, RunSpeed) && IsOnline) net.RollRpc(roll.Way);
            Move(dt);
            Turn(dt);
            TickWeapon(dt);
            // A mouse always points somewhere, so aiming alone does not count while running, or for pistols.
            bool aiming = (roll == null || !roll.Active) && !Weapon.pistol && AimInput.sqrMagnitude > 0.01f && MoveInput.sqrMagnitude < 0.01f;
            if (yeti != null && (WantsFire || aiming)) yeti.RaiseGun();

            sinceHit += dt;
            if (sinceHit > RegenDelay && Health < maxHealth)
                Health = Mathf.Min(maxHealth, Health + RegenPerSecond * dt);
            RefreshHealthBar();
            TickPunch(dt);
            if (IsOnline) net.Share(Health + Armor, Armor, Weapon.weaponClass);
        }

        Vector3 Looking => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        /// <summary>Another player's fighter rolls. The movement itself arrives like all other movement.</summary>
        public void ShowRoll(Vector3 way, float wait)
        {
            if (roll != null && IsAlive) roll.Hear(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, wait);
        }

        /// <summary>Only the flat position is sent over the internet. The height is the same on every device.</summary>
        public void StandOnGround() => transform.position = GroundMap.OnGround(transform.position);

        /// <summary>Shows a fighter that somebody else's game controls.</summary>
        void TickRemote(float dt)
        {
            if (net.ShowMove(dt, out Vector2 spot, out float yaw))
            {
                transform.position = GroundMap.OnGround(new Vector3(spot.x, 0f, spot.y), lifted);
                visual.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            TickRemoteJump(dt);
            if (roll != null) roll.Advance(dt, Looking, false);
            Vector3 run = (transform.position - remoteSpot) / Mathf.Max(0.001f, dt);
            remoteSpot = transform.position;
            run.y = 0f;
            // Faster than anybody can run means it just appeared here.
            if (run.sqrMagnitude < 200f) remoteVelocity = Vector3.Lerp(remoteVelocity, run, 1f - Mathf.Exp(-10f * dt));
            ShowHealth();
            RefreshHealthBar();
            TickPunch(dt);
        }

        void TickRemoteJump(float dt)
        {
            if (jumpIn >= 0f)
            {
                jumpIn -= dt;
                if (jumpIn < 0f)
                {
                    rising = JumpSpeed;
                    lifted = 0.001f;
                    TakeOff();
                }
            }
            if (lifted > 0f)
            {
                rising -= JumpGravity * dt;
                lifted = Mathf.Max(0f, lifted + rising * dt);
                transform.position = GroundMap.OnGround(transform.position, lifted);
                if (lifted <= 0f) Land();
            }
            if (yeti != null) yeti.Lift = lifted;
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
            float left = told > 0f ? Mathf.Max(1f, told - unconfirmed) : 0f;
            // The vest takes the hits first.
            Armor = Mathf.Clamp(net.Armor - unconfirmed, 0f, Mathf.Max(0f, left - 1f));
            Health = left - Armor;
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
            bool rolling = roll != null && roll.Active;
            if (rolling) input = roll.Way * roll.Push;
            // Going uphill is slower, so the high ground has a price. Downhill gives a little push.
            float climb = GroundMap.Height(here + input) - GroundMap.Height(here);
            float speed = climb > 0f ? RunSpeed / (1f + climb) : RunSpeed * (1f + Mathf.Min(0.12f, -climb * 0.4f));
            if (airborne) speed = RunSpeed;
            else speed *= 1f - deepSnowDrag * GroundMap.Deep(here);
            // On ice it takes a while to get going, to turn and to stop.
            float grip = airborne ? AirGrip : Mathf.Lerp(iceGrip, 1f, GroundMap.Snow(here));
            Vector3 step;
            if (rolling)
            {
                // A roll is as fast as running. Whoever still pushes the stick at the end runs on without a stop.
                step = roll.Advance(dt, Looking, true, speed * roll.Push);
                velocity = roll.Active || MoveInput.sqrMagnitude < 0.01f ? Vector3.zero : roll.Way * (speed * roll.Push);
            }
            else
            {
                velocity = Vector3.MoveTowards(velocity, input * speed, acceleration * grip * dt);
                step = velocity * dt;
            }
            // Trees and walls stop a push like they stop walking.
            Vector3 pushed = pushLeft * (1f - Mathf.Exp(-PushSpeed * dt));
            pushLeft -= pushed;
            step += pushed;
            float toSnow = GroundMap.Height(here + step) - here.y;
            step.y = toSnow;
            bool lands = false;
            if (airborne)
            {
                rising -= JumpGravity * dt;
                step.y = rising * dt;
                lands = rising <= 0f && step.y <= toSnow;
                step.y = Mathf.Max(step.y, toSnow);
            }
            CollisionFlags touched = controller.Move(step);
            if (lands && (touched & CollisionFlags.Below) == 0)
            {
                airborne = false;
                Land();
            }
            // On top of a box it stands like on the snow, until it walks off.
            else if (airborne && rising < 0f && (touched & CollisionFlags.Below) != 0) rising = 0f;
            else if (airborne && rising > 0f && (touched & CollisionFlags.Above) != 0) rising = 0f;
            if (yeti != null) yeti.Lift = Lift;
        }

        void Turn(float dt)
        {
            Vector3 facing = AimInput.sqrMagnitude > 0.01f ? AimInput : MoveInput;
            // Without aiming nothing turns it in the middle of a roll, so the roll stays one clean movement.
            if (roll != null && roll.Active && AimInput.sqrMagnitude <= 0.01f) return;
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
                // The bullets are there at the moment the magazine clicks into the gun, and not before.
                if (!loaded && reloadLeft <= Weapon.reloadTime * (1f - YetiModel.LoadedAt))
                {
                    loaded = true;
                    Ammo = Weapon.magazine;
                }
                if (reloadLeft > 0f) return;
                reloadLeft = 0f;
            }

            // A roll needs both hands for a moment. Reloading goes on.
            if (roll != null && !roll.GunReady) return;
            if (Ammo <= 0) { Reload(); return; }
            if (!WantsFire || cooldown > 0f || AimInput.sqrMagnitude < 0.01f) return;

            cooldown = Weapon.fireInterval;
            Ammo--;
            Vector3 aim = AimInput.normalized;
            Vector3 origin = transform.position + Vector3.up * MuzzleHeight;
            int seed = Random.Range(int.MinValue, int.MaxValue);
            float distance = Weapon.Explodes ? ThrowDistance : MatchManager.LevelShot + Mathf.Clamp(match.Bullets.Rise(this, aim, Weapon), -0.9f, 0.9f);
            match.Shoot(this, origin, aim, distance, Weapon, seed);
            ShowKick(Weapon);
            if (IsOnline)
                net.ShotRpc(new Vector2(origin.x, origin.z), new Vector2(aim.x, aim.z) * distance, (byte)Weapon.weaponClass, seed);
            if (IsPlayer) match.CameraRig.Shake(Weapon.pellets > 1 || Weapon.damage > 40f ? 0.35f : 0.1f);
        }

        /// <summary>A bullet we are in charge of hit this fighter. Its owner decides what that does.</summary>
        /// <param name="push">Which way and how many metres the hit pushes the fighter.</param>
        public void Hit(float amount, Combatant attacker, Vector3 push = default)
        {
            // Seen from the shooter: the bullet went past while this fighter rolled.
            if (IsDodging) return;
            if (attacker != null && attacker.IsPlayer) Sounds.Hit(Position);
            if (IsMine) { TakeDamage(amount, attacker); Push(push); return; }
            punch = 1f;
            unconfirmed += amount;
            trustUntil = Time.time + TrustHit;
            net.HitRpc(amount, attacker != null ? attacker.NetworkId : 0, new Vector2(push.x, push.z));
        }

        /// <summary>The hardest push this fighter's guns can give. A bullet may still fly after its gun was changed.</summary>
        public float StrongestPush => earlierWeapon == null ? Weapon.knockback : Mathf.Max(Weapon.knockback, earlierWeapon.knockback);

        /// <summary>Slides the fighter over the snow. Only the copy that owns the fighter does this; the others see it move.</summary>
        public void Push(Vector3 metres)
        {
            metres.y = 0f;
            // Written so that broken numbers from the internet are thrown away too.
            if (!(metres.sqrMagnitude < 100f) || !IsAlive || Health <= 0f || IsDodging) return;
            pushLeft = Vector3.ClampMagnitude(pushLeft + metres, LongestPush);
        }

        /// <summary>
        /// Could this fighter really have done that? Asked by the game of the player who was hit, about a hit that
        /// somebody else's game reports. Looks at the gun, the distance and how quickly that gun can shoot.
        /// </summary>
        public bool CouldHit(Combatant victim, float damage)
        {
            const float lateMetres = 12f, burstSeconds = 1.5f, flightSeconds = 2.5f;
            WeaponData gun = Weapon;
            // Bullets that were already flying when the gun was changed still count.
            if (earlierWeapon != null && Time.time - swappedAt < flightSeconds && earlierWeapon.damage > gun.damage) gun = earlierWeapon;
            if (!(damage > 0f) || damage > gun.damage + 0.5f) return false;

            Vector3 way = victim.Position - Position;
            way.y = 0f;
            float reach = match.CameraRig.EdgeDistance(gun, way.normalized) + gun.flyPastScreen + gun.blastRadius + lateMetres;
            if (way.sqrMagnitude > reach * reach) return false;

            // Like a bucket that fills as fast as the gun can hurt. Several hits may arrive together, more than that may not.
            float shot = gun.damage * gun.pellets, most = Mathf.Max(shot * 3f, shot / gun.fireInterval * burstSeconds);
            hitAllowance = Mathf.Min(most, hitAllowance + (Time.time - hitAllowanceAt) * shot / gun.fireInterval * 1.2f);
            hitAllowanceAt = Time.time;
            if (hitAllowance < damage) return false;
            hitAllowance -= damage;
            return true;
        }

        /// <summary>Only has an effect on the copy that owns the fighter.</summary>
        public void TakeDamage(float amount, Combatant attacker)
        {
            if (!IsAlive || !IsMine || Health <= 0f) return;
            // The match is decided, so the winner cannot be hurt any more.
            if (match.State == MatchState.Finale) return;
            // Nobody hurts a rolling fighter, but the storm does.
            if (attacker != null && IsDodging) return;
            if (attacker != null)
            {
                LastAttacker = attacker;
                LastShotAt = Time.time;
            }
            float caught = Mathf.Min(Armor, amount);
            Armor -= caught;
            Health -= amount - caught;
            sinceHit = 0f;
            punch = 1f;
            if (IsPlayer) match.CameraRig.Shake(0.3f);
            if (IsPlayer) Sounds.Hurt(Position);
            if (Health > 0f) return;

            Health = 0f;
            if (!IsOnline) { match.Eliminate(this, attacker, match.AliveCount); return; }
            net.Share(0f, 0f, Weapon.weaponClass);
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
        /// <param name="attacker">Who did it, or null for the storm. The body flies away from there.</param>
        /// <param name="last">The knockout that ends the match, which everybody looks at.</param>
        public void Remove(Combatant attacker, bool last)
        {
            IsAlive = false;
            Vector3 speed = GroundVelocity, blow = Vector3.up * 0.6f;
            if (attacker != null && attacker != this)
            {
                Vector3 way = Position - attacker.Position;
                way.y = 0f;
                WeaponData by = attacker.Weapon;
                // Every device works this out by itself, so nothing extra has to be sent.
                blow = way.normalized * (2.4f + by.knockback * 1.2f) + Vector3.up * (by.Explodes ? 4.5f : 1.6f);
                if (last) blow *= 1.25f;
            }
            if (roll != null) roll.Stop();
            controller.enabled = false;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != visual || yeti == null) child.gameObject.SetActive(false);
            }
            if (yeti == null) return;
            gun.gameObject.SetActive(false);
            // Better guns stay behind to be taken. The starting pistol just falls into the snow.
            if (Weapon.weaponClass == WeaponClass.Pistol)
                LooseThings.Throw(Weapon.mesh, Weapon.material, gun.transform.position, gun.transform.rotation, speed * 0.5f + blow * 0.6f + Vector3.up * 1.5f, UnityEngine.Random.insideUnitSphere * 8f, 4f);
            yeti.KnockOut(speed, blow, last);
        }

        void RefreshHealthBar()
        {
            if (!Mathf.Approximately(shownArmor, Armor))
            {
                shownArmor = Armor;
                if (armorFill.gameObject.activeSelf != Armor > 0f) armorFill.gameObject.SetActive(Armor > 0f);
                armorFill.localScale = new Vector3(Mathf.Max(0.001f, Armor / FullArmor), 1f, 1f);
            }
            if (Mathf.Approximately(shownHealth, Health)) return;
            // It glides to the new amount. A new fighter starts with the right one.
            shownHealth = shownHealth < 0f || Mathf.Abs(shownHealth - Health) < 0.5f ? Health : Mathf.Lerp(Health, shownHealth, Mathf.Exp(-14f * Time.deltaTime));
            float t = Mathf.Clamp01(shownHealth / maxHealth);
            Vector3 scale = healthFill.localScale;
            scale.x = Mathf.Max(0.001f, t);
            healthFill.localScale = scale;
        }
    }
}
