using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// The referee of an online match. One player's game owns it and settles anything two players could
    /// disagree about: when the match starts, who got a gun first, and who was knocked out.
    /// If that player leaves, another player's game takes over.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class NetMatch : NetworkBehaviour
    {
        const double Countdown = 4.0;

        readonly NetworkVariable<double> lobbyEnds = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> started = new(writePerm: NetworkVariableWritePermission.Owner);

        MatchManager match;
        float lobbySeconds;

        public static NetMatch Current { get; private set; }

        public double Now => NetworkManager.ServerTime.Time;
        public bool Started => started.Value;
        public int PlayerCount => NetworkManager.ConnectedClientsIds.Count;
        public int SecondsToStart => Mathf.Max(0, Mathf.CeilToInt((float)(lobbyEnds.Value - Now)));

        /// <summary>Called by the referee just before this object appears for everyone.</summary>
        public void Prepare(float waitSeconds) => lobbySeconds = waitSeconds;

        public override void OnNetworkSpawn()
        {
            Current = this;
            match = FindAnyObjectByType<MatchManager>();
            if (IsOwner && !started.Value) lobbyEnds.Value = Now + lobbySeconds;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || started.Value || match == null) return;
            if (Now < lobbyEnds.Value && PlayerCount < match.OnlineCapacity) return;

            started.Value = true;
            var ids = NetworkManager.ConnectedClientsIds;
            var players = new ulong[Mathf.Min(ids.Count, match.OnlineCapacity)];
            for (int i = 0; i < players.Length; i++) players[i] = ids[i];
            match.PlanOnline(out Vector2[] loot, out Vector2[] spawns);
            StartRpc(Random.Range(1, int.MaxValue), Now + Countdown, players, spawns, loot);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void StartRpc(int seed, double startTime, ulong[] players, Vector2[] spawns, Vector2[] loot)
        {
            if (match != null) match.BeginOnline(this, seed, startTime, players, spawns, loot);
        }

        /// <summary>A fighter's owner says it ran out of health.</summary>
        [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportDownRpc(ulong victimId, ulong attackerId)
        {
            // The last fighter standing has already won, so nothing can knock them out any more.
            Combatant victim = match.FindOnline(victimId);
            if (victim == null || !victim.IsAlive || match.AliveCount <= 1) return;

            WeaponClass weapon = victim.Weapon.weaponClass;
            Vector3 position = victim.Position;
            DownRpc(victimId, attackerId, (byte)match.AliveCount);
            if (weapon != WeaponClass.Pistol) DropRpc(match.Loot.NextId, (byte)weapon, new Vector2(position.x, position.z));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void DownRpc(ulong victimId, ulong attackerId, byte place)
        {
            Combatant victim = match.FindOnline(victimId);
            if (victim != null) match.Eliminate(victim, match.FindOnline(attackerId), place);
        }

        /// <summary>A fighter's owner asks for a gun on the ground. The first to ask gets it.</summary>
        [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
        public void AskForLootRpc(int lootId, ulong fighterId, byte oldWeapon)
        {
            Combatant fighter = match.FindOnline(fighterId);
            if (fighter == null || !fighter.IsAlive || !match.Loot.Contains(lootId)) return;

            Vector3 position = fighter.Position;
            TakenRpc(lootId, fighterId);
            if ((WeaponClass)oldWeapon != WeaponClass.Pistol)
                DropRpc(match.Loot.NextId, oldWeapon, new Vector2(position.x, position.z));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void TakenRpc(int lootId, ulong fighterId)
        {
            WeaponData weapon = match.Loot.Remove(lootId);
            Combatant fighter = match.FindOnline(fighterId);
            if (weapon != null && fighter != null && fighter.IsMine) fighter.Equip(weapon);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void DropRpc(int lootId, byte weapon, Vector2 position)
        {
            match.Loot.Drop(match.WeaponOf((WeaponClass)weapon), new Vector3(position.x, 0f, position.y), lootId);
        }
    }
}
