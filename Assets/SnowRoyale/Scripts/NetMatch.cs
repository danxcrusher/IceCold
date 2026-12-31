using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Random = UnityEngine.Random;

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
        /// <summary>Whoever comes in gets at least this many seconds before the start, so friends can still catch up.</summary>
        const double AfterArrival = 8.0;
        /// <summary>From START to the match in a lobby of friends.</summary>
        const double AfterStart = 3.0;
        /// <summary>Seconds between two movement messages.</summary>
        public const float MoveInterval = 0.05f;

        readonly NetworkVariable<double> lobbyEnds = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> started = new(writePerm: NetworkVariableWritePermission.Owner);
        /// <summary>A lobby of friends waits until the host presses START.</summary>
        readonly NetworkVariable<bool> held = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> noBots = new(writePerm: NetworkVariableWritePermission.Owner);

        MatchManager match;
        float lobbySeconds;
        bool forFriends;
        int seenPlayers = 1;
        double nextMoves;
        double heardAt;
        readonly Dictionary<ulong, SenderClock> clocks = new();
        readonly MoveList moves = new();

        public static NetMatch Current { get; private set; }

        public double Now => NetworkManager.ServerTime.Time;
        public bool Started => started.Value;
        public int PlayerCount => NetworkManager.ConnectedClientsIds.Count;
        public int SecondsToStart => Mathf.Max(0, Mathf.CeilToInt((float)(lobbyEnds.Value - Now)));

        /// <summary>Called by the referee just before this object appears for everyone.</summary>
        public void Prepare(float waitSeconds, bool friends)
        {
            lobbySeconds = waitSeconds;
            forFriends = friends;
        }

        public bool IsHeld => held.Value;
        public bool HasBots => !noBots.Value;

        public void WantBots(bool on)
        {
            if (IsOwner && held.Value) noBots.Value = !on;
        }

        public void StartNow()
        {
            if (!IsOwner || !held.Value) return;
            lobbyEnds.Value = Now + AfterStart;
            held.Value = false;
        }

        public override void OnNetworkSpawn()
        {
            Current = this;
            match = FindAnyObjectByType<MatchManager>();
            if (!IsOwner || started.Value) return;
            lobbyEnds.Value = Now + lobbySeconds;
            held.Value = forFriends;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || started.Value || match == null) return;
            if (PlayerCount > seenPlayers && lobbyEnds.Value < Now + AfterArrival) lobbyEnds.Value = Now + AfterArrival;
            seenPlayers = PlayerCount;
            if (held.Value) return;
            if (Now < lobbyEnds.Value && PlayerCount < match.OnlineCapacity) return;

            started.Value = true;
            var ids = NetworkManager.ConnectedClientsIds;
            var players = new ulong[Mathf.Min(ids.Count, match.OnlineCapacity)];
            for (int i = 0; i < players.Length; i++) players[i] = ids[i];
            match.PlanOnline(out Vector2[] spawns);
            // Nobody can win a match alone, so then the bots come anyway.
            StartRpc(Random.Range(1, int.MaxValue), Now + Countdown, players, spawns, HasBots || players.Length < 2);
        }

        /// <summary>
        /// Tells everyone where our fighters are now, all in one small message. The exact time goes along,
        /// so the others can show the movement evenly even when our game or the internet stutters.
        /// </summary>
        void LateUpdate()
        {
            double now = Time.unscaledTimeAsDouble;
            if (!IsSpawned || match == null || now < nextMoves || PlayerCount < 2) return;
            nextMoves = Math.Max(nextMoves + MoveInterval, now);

            moves.Clear((ushort)((long)(now * 1000.0) & 0xFFFF));
            for (int i = 0; i < match.Fighters.Count; i++)
            {
                Combatant fighter = match.Fighters[i];
                if (!fighter.IsAlive || !fighter.IsOnline || !fighter.IsMine) continue;
                Vector3 position = fighter.Position;
                var spot = new Vector2(position.x, position.z);
                if (fighter.Net.HasMoved(spot, fighter.Yaw)) moves.Add(fighter.NetworkId, spot, fighter.Yaw);
            }
            if (moves.Count > 0) MovesRpc(new MoveMessage { list = moves });
        }

        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void MovesRpc(MoveMessage message, RpcParams from = default)
        {
            MoveList list = message.list;
            if (match == null) return;
            ulong sender = from.Receive.SenderClientId;
            heardAt = Time.unscaledTimeAsDouble;
            if (!clocks.TryGetValue(sender, out SenderClock clock)) clocks.Add(sender, clock = new SenderClock());
            double time = clock.Hear(list.Stamp, Time.unscaledTimeAsDouble);
            for (int i = 0; i < list.Count; i++)
            {
                MoveList.Move move = list[i];
                Combatant fighter = match.FindOnline(move.id);
                if (fighter != null && fighter.IsOnline) fighter.Net.HearMove(clock, time, move.spot, move.yaw);
            }
        }

        /// <summary>
        /// Seconds since anybody else said where they are. Zero when that means nothing: before the match, when we are
        /// alone, or when all the others may be out.
        /// </summary>
        public float Silence => heardAt > 0.0 && !IsOwner && PlayerCount > 1 && match != null
            && match.State == MatchState.Running && match.AliveCount > 2 ? (float)(Time.unscaledTimeAsDouble - heardAt) : 0f;

        /// <summary>How late we show the other players on purpose, in seconds. For the speed text.</summary>
        public float WorstDelay
        {
            get
            {
                float worst = 0f;
                foreach (SenderClock clock in clocks.Values) worst = Mathf.Max(worst, clock.Delay);
                return worst;
            }
        }

        /// <summary>Sends a bit of our voice, only to the players in the list.</summary>
        public void SendVoice(List<ulong> listeners, byte[] data) => VoiceRpc(data, RpcTarget.Group(listeners, RpcTargetUse.Temp));

        // A lost bit of voice is not sent again. It would come too late.
        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        void VoiceRpc(byte[] data, RpcParams info)
        {
            if (VoiceChat.Current != null) VoiceChat.Current.Hear(info.Receive.SenderClientId, data);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void StartRpc(int seed, double startTime, ulong[] players, Vector2[] spawns, bool bots)
        {
            if (match != null) match.BeginOnline(this, seed, startTime, players, spawns, bots);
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

        /// <summary>Somebody's bullet or explosion hit a crate.</summary>
        [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
        public void HitCrateRpc(ushort crate, float damage, Vector2 way)
        {
            if (match == null || !match.Breakables.TakeOff(crate, damage)) return;
            BreakCrateRpc(crate, way);
            match.Spill(crate, new Vector3(way.x, 0f, way.y));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void BreakCrateRpc(ushort crate, Vector2 way)
        {
            if (match != null) match.Breakables.Break(crate, new Vector3(way.x, 0f, way.y));
        }

        /// <summary>The referee puts something on the snow for everybody.</summary>
        public void Drop(byte item, Vector3 spot) => DropRpc(match.Loot.NextId, item, new Vector2(spot.x, spot.z));

        /// <summary>A fighter's owner asks for a gun or a power-up on the ground. The first to ask gets it.</summary>
        [Rpc(SendTo.Authority, InvokePermission = RpcInvokePermission.Everyone)]
        public void AskForLootRpc(int lootId, ulong fighterId, byte oldWeapon)
        {
            Combatant fighter = match.FindOnline(fighterId);
            if (fighter == null || !fighter.IsAlive || !match.Loot.Contains(lootId)) return;

            Vector3 position = fighter.Position;
            bool gun = match.Loot.IsGun(lootId);
            TakenRpc(lootId, fighterId);
            if (gun && (WeaponClass)oldWeapon != WeaponClass.Pistol)
                DropRpc(match.Loot.NextId, oldWeapon, new Vector2(position.x, position.z));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void TakenRpc(int lootId, ulong fighterId)
        {
            match.Loot.Settle(lootId, match.FindOnline(fighterId));
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Owner)]
        void DropRpc(int lootId, byte item, Vector2 position)
        {
            match.DropItem(item, new Vector3(position.x, 0f, position.y), lootId);
        }
    }
}
