using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace SnowRoyale
{
    public enum MatchState { Ready, Countdown, Running, Finale, Won, Lost, Disconnected }

    /// <summary>Owns the match: spawns everyone, updates each system in a fixed order, and decides who wins.</summary>
    public sealed class MatchManager : MonoBehaviour
    {
        static readonly string[] BotNames =
        {
            "Frosty", "Icicle", "Blizz", "Yuki", "Snowcap", "Glacier", "Pinecone", "Mittens", "Flurry", "Avalanche",
            "Husky", "Sleet", "Tundra", "Penguin", "Chilly", "Boreal", "Slush Pup", "Aurora", "Nippy", "Snowdrift",
            "Igloo", "Polar", "Cocoa", "Wooly", "Marmot", "Frostbite", "Skates", "Zero", "Northy"
        };

        [SerializeField] Combatant playerPrefab;
        [SerializeField] Combatant botPrefab;
        [SerializeField] WeaponData startingWeapon;
        [SerializeField] WeaponData[] lootWeapons;
        [SerializeField, Range(1, 60)] int botCount = 29;
        [SerializeField, Min(0)] int lootCount = 70;
        [SerializeField] float mapHalfSize = 100f;

        [SerializeField] BulletSystem bullets;
        [SerializeField] GrenadeSystem grenades;
        [SerializeField] LootSystem loot;
        [SerializeField] Storm storm;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] PlayerControls controls;
        [SerializeField] AimAssist assist;
        [SerializeField] Hud hud;
        [SerializeField] OnlineSession online;
        [SerializeField] Breakables breakables;

        readonly List<Combatant> fighters = new List<Combatant>(64);
        readonly List<BotBrain> brains = new List<BotBrain>(64);
        readonly List<Combatant> bodies = new List<Combatant>(64);
        readonly Dictionary<Collider, Combatant> byCollider = new Dictionary<Collider, Combatant>(64);
        readonly Dictionary<ulong, Combatant> byNetworkId = new Dictionary<ulong, Combatant>(64);
        readonly List<NetFighter> early = new List<NetFighter>(32);
        readonly List<Vector3> taken = new List<Vector3>(64);

        NetMatch referee;
        double onlineStart;
        double onlineClock;
        bool restarting;

        public event Action<MatchState> StateChanged;

        public MatchState State { get; private set; } = MatchState.Ready;
        public Combatant Player { get; private set; }
        public int AliveCount { get; private set; }
        /// <summary>How many fighters the match began with.</summary>
        public int TotalCount { get; private set; }
        public bool IsJoining { get; private set; }
        public bool IsOnline => referee != null;
        public string OnlineStatus => online.Status;
        public int OnlineCapacity => Mathf.Min(online.MaxPlayers, botCount + 1);
        public int SecondsToStart => IsOnline ? Mathf.Max(0, Mathf.CeilToInt((float)(onlineStart - referee.Now))) : 0;
        /// <summary>The player's finishing position, set when the match ends for them.</summary>
        public int Placement { get; private set; }
        public float MapHalfSize => mapHalfSize;
        readonly FramePace pace = new FramePace();
        public IReadOnlyList<Combatant> Fighters => fighters;
        public BulletSystem Bullets => bullets;
        public LootSystem Loot => loot;
        public Storm Storm => storm;
        public CameraRig CameraRig => cameraRig;
        public Breakables Breakables => breakables;
        /// <summary>The last knockout of the match in slow motion.</summary>
        public FinalKill Final => final;
        readonly FinalKill final = new FinalKill();
        /// <summary>The spot everything is about: the player, or whoever falls last.</summary>
        public Vector3 Watched => State == MatchState.Finale && final.Victim != null ? final.Victim.BodyPosition
            : Player != null ? Player.Position : Vector3.zero;

        void Start()
        {
            pace.Begin();
            if (Debug.isDebugBuild && !Application.isEditor) gameObject.AddComponent<SpeedLabel>().Pace = pace;

            bullets.Init(this);
            grenades.Init(this);
            breakables.Init(this);
            assist.Init(this);
            controls.Init(assist);
            BuildOfflineWorld();
            hud.Init(this);
        }

        // The speed of time belongs to the whole game and not to this scene, so it must never stay slow.
        void OnDestroy() => final.End();

        /// <summary>One player and bots, all on this device.</summary>
        void BuildOfflineWorld()
        {
            storm.Init(this, Random.Range(1, int.MaxValue));
            Player = Spawn(playerPrefab, "You", true);
            for (int i = 0; i < botCount; i++)
            {
                AddBrain(Spawn(botPrefab, BotNames[i % BotNames.Length], false));
            }
            AliveCount = TotalCount = fighters.Count;

            for (int i = 0; i < lootCount; i++)
                loot.Drop(lootWeapons[i % lootWeapons.Length], FindOpenPoint(0f));

            cameraRig.Snap(Player);
        }

        void ClearWorld()
        {
            for (int i = 0; i < fighters.Count; i++)
                if (fighters[i] != null && !fighters[i].IsOnline) Destroy(fighters[i].gameObject);
            fighters.Clear();
            brains.Clear();
            bodies.Clear();
            byCollider.Clear();
            byNetworkId.Clear();
            taken.Clear();
            bullets.Clear();
            grenades.Clear();
            loot.Clear();
            assist.Forget();
            Player = null;
            AliveCount = TotalCount = 0;
        }

        public void StartMatch()
        {
            if (State == MatchState.Ready && Player != null) SetState(MatchState.Running);
        }

        /// <summary>Goes looking for other people. If that fails, the offline world comes back.</summary>
        public async void PlayOnline()
        {
            if (State != MatchState.Ready || IsJoining) return;
            IsJoining = true;
            ClearWorld();
            bool joined = await online.JoinAsync();
            if (this == null || joined) return;
            IsJoining = false;
            BuildOfflineWorld();
        }

        public async void Restart()
        {
            if (restarting) return;
            restarting = true;
            // With bad internet, saying goodbye can take very long, so do not wait for it forever.
            System.Threading.Tasks.Task leaving = online.LeaveAsync();
            float giveUp = Time.realtimeSinceStartup + 2f;
            while (!leaving.IsCompleted && Time.realtimeSinceStartup < giveUp) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            // The connection object outlives scenes, and the fresh scene brings its own.
            if (NetworkManager.Singleton != null) Destroy(NetworkManager.Singleton.gameObject);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Takes the gun the player is standing on.</summary>
        public void SwapWeapon()
        {
            if (State == MatchState.Running && Player != null && Player.IsAlive && (Player.Roll == null || !Player.Roll.Active)) loot.TryTake(Player);
        }

        void Update()
        {
            pace.Tick(Time.unscaledDeltaTime);
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            // Bots keep fighting after the player is out, but the world holds still before the start and after a win.
            if (onlineStart > 0.0) TickOnline();
            if (Player != null && (State == MatchState.Running || State == MatchState.Finale || State == MatchState.Lost)) Simulate(dt);

            if (State == MatchState.Finale)
            {
                cameraRig.Watch(Watched, Time.unscaledDeltaTime);
                if (final.Tick(Time.unscaledDeltaTime)) SetState(final.Result);
            }
            else if (Player != null && Player.IsAlive) cameraRig.Follow(Player, dt);
            else cameraRig.Settle(dt);
            hud.Tick();
        }

        void Simulate(float dt)
        {
            if (Player.IsAlive)
            {
                controls.Drive(Player, cameraRig, dt);
                if (controls.SwapPressed || Player.Weapon.weaponClass == WeaponClass.Pistol) SwapWeapon();
            }
            else assist.Forget();

            float time = Time.time;
            Vector3 focus = Player.Position;
            for (int i = 0; i < brains.Count; i++)
                if (bodies[i].IsAlive) brains[i].Tick(dt, time, focus);
            for (int i = 0; i < fighters.Count; i++)
                if (fighters[i].IsAlive) fighters[i].Tick(dt);

            bullets.Tick(dt);
            grenades.Tick(dt);
            storm.Tick(IsOnline ? OnlineStep() : dt);
            loot.Tick(dt, focus);
        }

        /// <summary>Online, the referee settles knockouts so that everyone agrees on the order.</summary>
        public void ReportDown(Combatant victim, Combatant attacker)
        {
            if (referee != null && referee.IsSpawned)
                referee.ReportDownRpc(victim.NetworkId, attacker != null ? attacker.NetworkId : 0);
        }

        public void Eliminate(Combatant victim, Combatant attacker, int place)
        {
            if (!victim.IsAlive) return;
            // The knockout that decides the match, as long as this player had a part in it.
            bool last = State == MatchState.Running && AliveCount == 2 && Player != null && (victim == Player || Player.IsAlive);
            victim.Remove(attacker, last);
            AliveCount--;
            if (attacker != null && attacker != victim) attacker.Kills++;
            if (!victim.IsOnline && victim.Weapon.weaponClass != WeaponClass.Pistol) loot.Drop(victim.Weapon, victim.Position);
            hud.ShowElimination(victim, attacker);

            if (State != MatchState.Running) return;
            if (last && final.Begin(victim, victim == Player ? MatchState.Lost : MatchState.Won))
            {
                Placement = victim == Player ? place : 1;
                Vector3 way = attacker != null ? (victim.Position - attacker.Position).normalized : Vector3.up;
                Flashes.Impact(victim.Position + Vector3.up * 1.15f, way);
                SnowSpray.Burst(victim.Position + Vector3.up * 1.1f, way * 2f, 30);
                cameraRig.Shake(0.5f);
                SetState(MatchState.Finale);
                return;
            }
            if (victim == Player)
            {
                Placement = place;
                SetState(MatchState.Lost);
            }
            else CheckWin();
        }

        void CheckWin()
        {
            if (State != MatchState.Running || AliveCount != 1 || Player == null || !Player.IsAlive) return;
            Placement = 1;
            SetState(MatchState.Won);
        }

        // ---------- Online ----------

        /// <summary>The referee picks where the guns lie and where everyone starts.</summary>
        public void PlanOnline(out Vector2[] lootSpots, out Vector2[] spawns)
        {
            taken.Clear();
            spawns = new Vector2[botCount + 1];
            for (int i = 0; i < spawns.Length; i++) spawns[i] = Flat(FindOpenPoint(14f));
            taken.Clear();
            lootSpots = new Vector2[lootCount];
            for (int i = 0; i < lootSpots.Length; i++) lootSpots[i] = Flat(FindOpenPoint(0f));
        }

        /// <summary>Runs on every player's device at the same moment.</summary>
        public void BeginOnline(NetMatch match, int seed, double startTime, ulong[] players, Vector2[] spawns, Vector2[] lootSpots)
        {
            ulong me = NetworkManager.Singleton.LocalClientId;
            int mySpot = Array.IndexOf(players, me);
            if (mySpot < 0) { Restart(); return; }

            ClearWorld();
            IsJoining = false;
            referee = match;
            onlineStart = startTime;
            onlineClock = 0.0;
            storm.Init(this, seed);
            for (int i = 0; i < lootSpots.Length; i++)
                loot.Drop(lootWeapons[i % lootWeapons.Length], new Vector3(lootSpots[i].x, 0f, lootSpots[i].y), i);

            for (int i = 0; i < early.Count; i++)
                if (early[i] != null) Enlist(early[i], early[i].GetComponent<Combatant>());
            early.Clear();

            SpawnOnline(playerPrefab, $"Player {mySpot + 1}", spawns[mySpot]);
            if (match.IsOwner)
            {
                for (int i = players.Length; i < spawns.Length; i++)
                    SpawnOnline(botPrefab, BotNames[(i - 1) % BotNames.Length], spawns[i]);
            }
            online.CloseRoom();
            SetState(MatchState.Countdown);
        }

        static void SpawnOnline(Combatant prefab, string displayName, Vector2 spot)
        {
            Combatant fighter = Instantiate(prefab, new Vector3(spot.x, 0f, spot.y), Quaternion.identity);
            fighter.GetComponent<NetFighter>().Prepare(displayName);
            fighter.GetComponent<NetworkObject>().Spawn();
        }

        /// <summary>A fighter appeared, ours or somebody else's.</summary>
        public void AddOnlineFighter(NetFighter net, Combatant fighter)
        {
            // Another player's fighter can arrive before the start message does.
            if (referee == null) early.Add(net);
            else Enlist(net, fighter);
        }

        void Enlist(NetFighter net, Combatant fighter)
        {
            bool isMe = net.IsOwner && !net.IsBot;
            fighter.name = net.DisplayName;
            fighter.Init(this, net.DisplayName, isMe, WeaponOf(net.Weapon));
            fighters.Add(fighter);
            byCollider.Add(fighter.Body, fighter);
            byNetworkId.Add(net.NetworkObjectId, fighter);
            AliveCount++;
            TotalCount++;
            if (isMe)
            {
                Player = fighter;
                cameraRig.Snap(fighter);
            }
            else if (!net.IsBot) fighter.BarMesh = botPrefab.BarMesh;
            if (net.IsBot && net.IsOwner) AddBrain(fighter);
        }

        /// <summary>A fighter vanished because its player left.</summary>
        public void RemoveOnlineFighter(Combatant fighter)
        {
            early.Remove(fighter.GetComponent<NetFighter>());
            if (!fighters.Remove(fighter)) return;
            byCollider.Remove(fighter.Body);
            byNetworkId.Remove(fighter.GetComponent<NetworkObject>().NetworkObjectId);
            RemoveBrain(fighter);
            if (!fighter.IsAlive) return;
            AliveCount--;
            // Everything vanishes when our own connection closes, and that is not a win.
            NetworkManager net = NetworkManager.Singleton;
            if (fighter == Player || net == null || net.ShutdownInProgress || !net.IsConnectedClient) return;
            hud.ShowLeft(fighter);
            CheckWin();
        }

        /// <summary>When a player leaves, the bots they were running move to somebody else.</summary>
        public void OnOwnerChanged(Combatant fighter)
        {
            if (!fighters.Contains(fighter) || !fighter.GetComponent<NetFighter>().IsBot) return;
            RemoveBrain(fighter);
            if (!fighter.IsMine) return;
            fighter.TakeOver();
            AddBrain(fighter);
        }

        void AddBrain(Combatant bot)
        {
            bodies.Add(bot);
            brains.Add(new BotBrain(this, bot));
        }

        void RemoveBrain(Combatant bot)
        {
            int i = bodies.IndexOf(bot);
            if (i < 0) return;
            bodies.RemoveAt(i);
            brains.RemoveAt(i);
        }

        void TickOnline()
        {
            if (State == MatchState.Disconnected) return;
            if (!online.IsConnected || referee == null)
            {
                bool playing = State == MatchState.Countdown || State == MatchState.Running;
                onlineStart = 0.0;
                if (playing) SetState(MatchState.Disconnected);
                return;
            }
            if (State != MatchState.Countdown) return;
            for (int i = 0; i < fighters.Count; i++) fighters[i].StandOnGround();
            if (referee.Now < onlineStart) return;
            SetState(MatchState.Running);
            CheckWin();
        }

        /// <summary>Follows the shared clock, so the storm is in the same place for everyone.</summary>
        float OnlineStep()
        {
            double clock = Math.Max(onlineClock, referee.Now - onlineStart);
            float step = (float)(clock - onlineClock);
            onlineClock = clock;
            return step;
        }

        public Combatant FindOnline(ulong networkId) =>
            byNetworkId.TryGetValue(networkId, out Combatant fighter) ? fighter : null;

        public WeaponData WeaponOf(WeaponClass weaponClass)
        {
            for (int i = 0; i < lootWeapons.Length; i++)
                if (lootWeapons[i].weaponClass == weaponClass) return lootWeapons[i];
            return startingWeapon;
        }

        public void EquipFromNetwork(Combatant fighter, WeaponClass weaponClass)
        {
            if (fighters.Contains(fighter)) fighter.Equip(WeaponOf(weaponClass));
        }

        /// <summary>One pull of the trigger, ours or somebody else's. Only grenades use the distance.</summary>
        public void Shoot(Combatant shooter, Vector3 origin, Vector3 aim, float distance, WeaponData weapon, int seed)
        {
            Sounds.Shot(weapon, origin, shooter == Player);
            Flashes.Shot(shooter.Muzzle(aim, weapon), aim, weapon);
            if (weapon.Explodes) grenades.Launch(shooter, origin, aim, distance, weapon);
            else bullets.FireShot(shooter, origin, aim, weapon, seed);
        }

        public void ShowShot(Combatant shooter, Vector2 origin, Vector2 aim, WeaponClass weaponClass, int seed)
        {
            if (State != MatchState.Running && State != MatchState.Finale && State != MatchState.Lost) return;
            if (!fighters.Contains(shooter)) return;
            WeaponData weapon = WeaponOf(weaponClass);
            float distance = aim.magnitude;
            if (distance < 0.01f) return;
            Vector3 way = new Vector3(aim.x, 0f, aim.y) / distance;
            Shoot(shooter, new Vector3(origin.x, Combatant.MuzzleHeight, origin.y), way, distance, weapon, seed);
            shooter.ShowKick(weapon);
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        public Combatant FindByCollider(Collider body) =>
            byCollider.TryGetValue(body, out Combatant fighter) ? fighter : null;

        /// <summary>True when no hill, tree, rock or wall is between two fighters. Other fighters do not count.</summary>
        public bool CanSee(Combatant from, Combatant to)
        {
            Vector3 eye = from.Position + Vector3.up * Combatant.MuzzleHeight;
            Vector3 way = to.Position + Vector3.up * Combatant.MuzzleHeight - eye;
            if (GroundMap.RidgeBetween(eye, eye + way)) return false;
            return !Physics.Raycast(eye, way.normalized, out RaycastHit hit, way.magnitude,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                   || FindByCollider(hit.collider) != null;
        }

        public Vector3 RandomPointInNextZone()
        {
            Vector2 p = Random.insideUnitCircle * Mathf.Max(2f, storm.NextRadius * 0.9f);
            float limit = mapHalfSize - 3f;
            return new Vector3(
                Mathf.Clamp(storm.NextCenter.x + p.x, -limit, limit), 0f,
                Mathf.Clamp(storm.NextCenter.z + p.y, -limit, limit));
        }

        void SetState(MatchState next)
        {
            State = next;
            if (next != MatchState.Running) assist.Forget();
            if (next == MatchState.Won) Sounds.Note(Sound.Win);
            else if (next == MatchState.Lost) Sounds.Note(Sound.Lose);
            StateChanged?.Invoke(next);
        }

        Combatant Spawn(Combatant prefab, string displayName, bool isPlayer)
        {
            Combatant fighter = Instantiate(prefab, FindOpenPoint(14f), Quaternion.identity, transform);
            fighter.name = displayName;
            fighter.Init(this, displayName, isPlayer, startingWeapon);
            fighters.Add(fighter);
            byCollider.Add(fighter.Body, fighter);
            return fighter;
        }

        /// <summary>A random spot clear of obstacles and at least the given distance from spots handed out before.</summary>
        Vector3 FindOpenPoint(float separation)
        {
            float limit = mapHalfSize - 5f;
            Vector3 point = Vector3.zero;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                point = new Vector3(Random.Range(-limit, limit), 0f, Random.Range(-limit, limit));
                point = GroundMap.OnGround(point);
                // Nobody should start on a cliff.
                if (GroundMap.Normal(point).y < 0.86f) continue;
                if (Physics.CheckSphere(point + Vector3.up, 0.8f)) continue;
                bool crowded = false;
                for (int i = 0; i < taken.Count && !crowded; i++)
                    crowded = (taken[i] - point).sqrMagnitude < separation * separation;
                if (!crowded) break;
            }
            taken.Add(point);
            return point;
        }
    }
}
