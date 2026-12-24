using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace SnowRoyale
{
    public enum MatchState { Ready, Running, Won, Lost }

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
        [SerializeField] LootSystem loot;
        [SerializeField] Storm storm;
        [SerializeField] CameraRig cameraRig;
        [SerializeField] PlayerControls controls;
        [SerializeField] Hud hud;

        readonly List<Combatant> fighters = new List<Combatant>(64);
        readonly List<BotBrain> brains = new List<BotBrain>(64);
        readonly List<Combatant> bodies = new List<Combatant>(64);
        readonly Dictionary<Collider, Combatant> byCollider = new Dictionary<Collider, Combatant>(64);

        public event Action<MatchState> StateChanged;

        public MatchState State { get; private set; } = MatchState.Ready;
        public Combatant Player { get; private set; }
        public int AliveCount { get; private set; }
        /// <summary>The player's finishing position, set when the match ends for them.</summary>
        public int Placement { get; private set; }
        public float MapHalfSize => mapHalfSize;
        public IReadOnlyList<Combatant> Fighters => fighters;
        public BulletSystem Bullets => bullets;
        public LootSystem Loot => loot;
        public Storm Storm => storm;
        public CameraRig CameraRig => cameraRig;

        void Start()
        {
            // Phones default to 30 in the app. Browsers pace themselves, so leave those alone.
            if (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer)
                Application.targetFrameRate = 60;

            storm.Init(this);
            bullets.Init(this);
            controls.Init();

            Player = Spawn(playerPrefab, "You", true);
            for (int i = 0; i < botCount; i++)
            {
                Combatant bot = Spawn(botPrefab, BotNames[i % BotNames.Length], false);
                bodies.Add(bot);
                brains.Add(new BotBrain(this, bot));
            }
            AliveCount = fighters.Count;

            for (int i = 0; i < lootCount; i++)
                loot.Drop(lootWeapons[i % lootWeapons.Length], FindOpenPoint(0f));

            cameraRig.Snap(Player.Position);
            hud.Init(this);
        }

        public void StartMatch()
        {
            if (State == MatchState.Ready) SetState(MatchState.Running);
        }

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        /// <summary>Takes the gun the player is standing on.</summary>
        public void SwapWeapon()
        {
            if (State == MatchState.Running && Player.IsAlive) loot.TryTake(Player);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            // Bots keep fighting after the player is out, but the world holds still before the start and after a win.
            if (State == MatchState.Running || State == MatchState.Lost) Simulate(dt);

            if (Player.IsAlive) cameraRig.Follow(Player, dt);
            else cameraRig.Settle(dt);
            hud.Tick();
        }

        void Simulate(float dt)
        {
            if (Player.IsAlive)
            {
                controls.Drive(Player, cameraRig.View);
                if (controls.SwapPressed || Player.Weapon.weaponClass == WeaponClass.Pistol) SwapWeapon();
            }

            float time = Time.time;
            Vector3 focus = Player.Position;
            for (int i = 0; i < brains.Count; i++)
                if (bodies[i].IsAlive) brains[i].Tick(dt, time, focus);
            for (int i = 0; i < fighters.Count; i++)
                if (fighters[i].IsAlive) fighters[i].Tick(dt);

            bullets.Tick(dt);
            storm.Tick(dt);
            loot.Tick(dt, focus);
        }

        public void OnDeath(Combatant victim, Combatant attacker)
        {
            int place = AliveCount;
            AliveCount--;
            if (attacker != null && attacker != victim) attacker.Kills++;
            if (victim.Weapon.weaponClass != WeaponClass.Pistol) loot.Drop(victim.Weapon, victim.Position);
            hud.ShowElimination(victim, attacker);

            if (State != MatchState.Running) return;
            if (victim == Player)
            {
                Placement = place;
                SetState(MatchState.Lost);
            }
            else if (AliveCount == 1 && Player.IsAlive)
            {
                Placement = 1;
                SetState(MatchState.Won);
            }
        }

        public Combatant FindByCollider(Collider body) =>
            byCollider.TryGetValue(body, out Combatant fighter) ? fighter : null;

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

        /// <summary>A random spot clear of obstacles and at least the given distance from other fighters.</summary>
        Vector3 FindOpenPoint(float separation)
        {
            float limit = mapHalfSize - 5f;
            Vector3 point = Vector3.zero;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                point = new Vector3(Random.Range(-limit, limit), 0f, Random.Range(-limit, limit));
                if (Physics.CheckSphere(point + Vector3.up, 0.8f)) continue;
                bool crowded = false;
                for (int i = 0; i < fighters.Count && !crowded; i++)
                    crowded = (fighters[i].Position - point).sqrMagnitude < separation * separation;
                if (!crowded) return point;
            }
            return point;
        }
    }
}
