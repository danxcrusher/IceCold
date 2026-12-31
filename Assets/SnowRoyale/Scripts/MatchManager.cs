using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace SnowRoyale
{
    public enum MatchState { Ready, Countdown, Running, Finale, Won, Lost, Disconnected }

    /// <summary>Owns the match: spawns everyone, updates each system in a fixed order, and decides who wins.</summary>
    public sealed partial class MatchManager : MonoBehaviour
    {
        static readonly string[] BotNames =
        {
            "Frosty", "Icicle", "Blizz", "Yuki", "Snowcap", "Glacier", "Pinecone", "Mittens", "Flurry", "Avalanche",
            "Husky", "Sleet", "Tundra", "Penguin", "Chilly", "Boreal", "Slush Pup", "Aurora", "Nippy", "Snowdrift",
            "Igloo", "Polar", "Cocoa", "Wooly", "Marmot", "Frostbite", "Skates", "Zero", "Northy",
            "Snowball", "Shiver", "Beanie", "Walrus", "Toboggan", "Narwhal", "Brrr", "Fluff", "Iceberg", "Puffin"
        };

        [SerializeField] Combatant playerPrefab;
        [SerializeField] Combatant botPrefab;
        [SerializeField] WeaponData startingWeapon;
        [SerializeField] WeaponData[] lootWeapons;
        [SerializeField, Range(1, 60)] int botCount = 39;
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
        readonly List<NetFighter> early = new List<NetFighter>(40);
        readonly List<Vector3> taken = new List<Vector3>(64);

        NetMatch referee;
        double onlineStart;
        double onlineClock;
        bool restarting;
        /// <summary>Set by Play Again, so the fresh scene starts at once in the same mode.</summary>
        [AutoStaticsCleanup] static bool playAtOnce;

        public event Action<MatchState> StateChanged;

        public MatchState State { get; private set; } = MatchState.Ready;
        public Combatant Player { get; private set; }
        public int AliveCount { get; private set; }
        /// <summary>How many fighters the match began with.</summary>
        public int TotalCount { get; private set; }
        public bool IsJoining { get; private set; }
        public bool IsOnline => referee != null;
        /// <summary>What the player chose on the home page.</summary>
        public GameMode Mode => (GameMode)GameSettings.Get(Setting.Mode);
        /// <summary>The rules of the match that is going on.</summary>
        public ModeRules Rules { get; private set; }
        public string OnlineStatus => online.Status;
        public int OnlineCapacity => Mathf.Min(online.MaxPlayers, botCount + 1);
        public int SecondsToStart => IsOnline ? Mathf.Max(0, Mathf.CeilToInt((float)(onlineStart - referee.Now))) : 0;
        /// <summary>The player's finishing position, set when the match ends for them.</summary>
        public int Placement { get; private set; }
        public float MapHalfSize => mapHalfSize;
        readonly FramePace pace = new FramePace();
        /// <summary>A direction needs a length to be sent, so a level shot has this one.</summary>
        public const float LevelShot = 2f;
        public IReadOnlyList<Combatant> Fighters => fighters;
        public BulletSystem Bullets => bullets;
        public GrenadeSystem Grenades => grenades;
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
            GameSettings.Changed += OnSetting;
            if (Debug.isDebugBuild && !Application.isEditor) gameObject.AddComponent<SpeedLabel>().Pace = pace;

            bullets.Init(this);
            grenades.Init(this);
            breakables.Init(this);
            assist.Init(this);
            controls.Init(assist);
            storm.Init(this, 1, ModeRules.Of(GameMode.Online, botCount));
            hud.Init(this);
            if (!playAtOnce) return;
            playAtOnce = false;
            Play();
        }

        // The speed of time belongs to the whole game and not to this scene, so it must never stay slow.
        void OnDestroy()
        {
            final.End();
            GameSettings.Changed -= OnSetting;
        }

        void OnSetting(Setting setting)
        {
            if (setting is Setting.Quality or Setting.Speed) pace.Choose();
        }

        /// <summary>One player and bots, all on this device.</summary>
        void BuildOfflineWorld()
        {
            Rules = ModeRules.Of(Mode, botCount);
            storm.Init(this, Random.Range(1, int.MaxValue), Rules);
            Player = Spawn(playerPrefab, "You", true);
            for (int i = 0; i < Rules.Bots; i++)
            {
                AddBrain(Spawn(botPrefab, BotNames[i % BotNames.Length], false));
            }
            AliveCount = TotalCount = fighters.Count;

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

        public void Play()
        {
            if (Mode == GameMode.Online) PlayOnline();
            else StartMatch();
        }

        /// <summary>A match on this device only.</summary>
        public void StartMatch()
        {
            if (State != MatchState.Ready || IsJoining) return;
            BuildOfflineWorld();
            SetState(MatchState.Running);
        }

        /// <summary>Goes looking for other people. If that fails, the home page stays.</summary>
        async void PlayOnline()
        {
            if (State != MatchState.Ready || IsJoining) return;
            IsJoining = true;
            bool joined = await online.JoinAsync();
            if (this == null || joined) return;
            IsJoining = false;
        }

        /// <param name="code">What a friend told us, or null to open a lobby of our own.</param>
        public async void PlayWithFriends(string code)
        {
            if (State != MatchState.Ready || IsJoining) return;
            IsJoining = true;
            bool joined = await online.JoinFriendsAsync(code);
            if (this == null || joined) return;
            IsJoining = false;
        }

        /// <summary>The code of the lobby with friends that we are in, or null.</summary>
        public string LobbyCode => online.LobbyCode;

        public void LeaveLobby()
        {
            if (State == MatchState.Ready) online.LeaveLobby();
        }

        /// <param name="again">True to play the same mode at once, false to go to the home page.</param>
        public async void Restart(bool again)
        {
            if (restarting) return;
            restarting = true;
            // Friends meet in their lobby again.
            playAtOnce = again && online.LobbyCode == null;
            FriendsPage.OpenAtOnce = again && online.LobbyCode != null;
            // With bad internet, saying goodbye can take very long, so do not wait for it forever.
            System.Threading.Tasks.Task leaving = online.LeaveAsync();
            float giveUp = Time.realtimeSinceStartup + 2f;
            while (!leaving.IsCompleted && Time.realtimeSinceStartup < giveUp) await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            // The connection object outlives scenes, and the fresh scene brings its own.
            if (NetworkManager.Singleton != null) Destroy(NetworkManager.Singleton.gameObject);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>
        /// A box is gone and may leave something behind. Only for whoever decides: the referee, or the one player when
        /// playing alone.
        /// </summary>
        public void Spill(int box, Vector3 way)
        {
            if (breakables[box].tree || !BoxLoot.Open(lootWeapons, out byte item)) return;
            Vector3 spot = breakables.SpotFor(box, way);
            if (IsOnline) referee.Drop(item, spot);
            else DropItem(item, spot, loot.NextId);
        }

        public void DropItem(byte item, Vector3 spot, int id)
        {
            PowerUp power = BoxLoot.PowerIn(item);
            if (power == PowerUp.None) loot.Drop(WeaponOf((WeaponClass)item), spot, id);
            else loot.Drop(power, spot, id);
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
            loot.Tick(dt, focus, fighters);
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
                IceSpray.Shatter(victim.Position + Vector3.up * 1.15f, way, 2.5f);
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

        /// <summary>The referee picks where everyone starts.</summary>
        public void PlanOnline(out Vector2[] spawns)
        {
            taken.Clear();
            spawns = new Vector2[botCount + 1];
            for (int i = 0; i < spawns.Length; i++) spawns[i] = Flat(FindOpenPoint(14f));
        }

        /// <summary>Runs on every player's device at the same moment.</summary>
        public void BeginOnline(NetMatch match, int seed, double startTime, ulong[] players, Vector2[] spawns, bool bots)
        {
            ulong me = NetworkManager.Singleton.LocalClientId;
            int mySpot = Array.IndexOf(players, me);
            if (mySpot < 0) { Restart(false); return; }

            ClearWorld();
            Rules = ModeRules.Of(GameMode.Online, botCount);
            IsJoining = false;
            referee = match;
            onlineStart = startTime;
            onlineClock = 0.0;
            storm.Init(this, seed, Rules);

            for (int i = 0; i < early.Count; i++)
                if (early[i] != null) Enlist(early[i], early[i].GetComponent<Combatant>());
            early.Clear();

            SpawnOnline(playerPrefab, $"Player {mySpot + 1}", spawns[mySpot]);
            if (match.IsOwner && bots)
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
        /// <param name="distance">Metres that a grenade flies. For bullets it is LevelShot plus how steeply they go up.</param>
        public void Shoot(Combatant shooter, Vector3 origin, Vector3 aim, float distance, WeaponData weapon, int seed)
        {
            Sounds.Shot(weapon, origin, shooter == Player);
            Hearing.Fight(shooter, origin);
            Flashes.Shot(shooter.Muzzle(aim, weapon), aim, weapon);
            if (weapon.Explodes) grenades.Launch(shooter, origin, aim, distance, weapon);
            else bullets.FireShot(shooter, origin, aim, distance - LevelShot, weapon, seed);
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
            if (GroundMap.HillBetween(eye, eye + way))
            {
                // Over the edge of a hill the head may still be seen.
                way += Vector3.up * (Combatant.HeadHeight - Combatant.MuzzleHeight);
                if (GroundMap.HillBetween(eye, eye + way)) return false;
            }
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
            // The referee plans before the match has its rules, and then the whole map is used.
            float limit = State == MatchState.Ready && !IsJoining && Rules.Area > 0f ? Rules.Area : mapHalfSize - 5f;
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
