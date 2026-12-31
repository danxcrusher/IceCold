using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Shares one fighter with everybody in an online match. The copy of the game that owns the fighter
    /// decides where it is, how much health it has and when it shoots. Does nothing when playing alone.
    /// </summary>
    [RequireComponent(typeof(Combatant))]
    public sealed class NetFighter : NetworkBehaviour
    {
        [SerializeField] bool isBot;

        readonly NetworkVariable<FixedString32Bytes> sharedName = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> sharedHealth = new(150, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> sharedArmor = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> sharedWeapon = new(writePerm: NetworkVariableWritePermission.Owner);

        /// <summary>Stopping is said a few times, because a movement message may get lost.</summary>
        const int Repeats = 4;
        const float StillAlive = 1f;

        readonly RemoteMotion motion = new();
        MatchManager match;
        Combatant fighter;
        string startName;
        Vector2 sentSpot;
        float sentYaw;
        float sentAt = float.NegativeInfinity;
        int repeats;

        public bool IsBot => isBot;
        public string DisplayName => sharedName.Value.ToString();
        /// <summary>Health and armor together.</summary>
        public float Health => sharedHealth.Value;
        public float Armor => sharedArmor.Value;
        public WeaponClass Weapon => (WeaponClass)sharedWeapon.Value;

        /// <summary>Called by the owner just before the fighter appears for everyone.</summary>
        public void Prepare(string displayName) => startName = displayName;

        public override void OnNetworkSpawn()
        {
            fighter = GetComponent<Combatant>();
            if (IsOwner && startName != null) sharedName.Value = startName;
            sharedWeapon.OnValueChanged += OnWeaponChanged;
            match = FindAnyObjectByType<MatchManager>();
            if (match != null) match.AddOnlineFighter(this, fighter);
        }

        public override void OnNetworkDespawn()
        {
            sharedWeapon.OnValueChanged -= OnWeaponChanged;
            if (match != null) match.RemoveOnlineFighter(fighter);
        }

        protected override void OnOwnershipChanged(ulong previous, ulong current)
        {
            motion.Forget();
            if (match != null && previous != current) match.OnOwnerChanged(fighter);
        }

        /// <summary>Owner only: passes on whatever changed. Unchanged values are not sent.</summary>
        /// <param name="health">Together with the armor.</param>
        public void Share(float health, float armor, WeaponClass weapon)
        {
            sharedArmor.Value = (byte)Mathf.Clamp(Mathf.CeilToInt(armor), 0, 255);
            sharedHealth.Value = (byte)Mathf.Clamp(Mathf.CeilToInt(health), 0, 255);
            sharedWeapon.Value = (byte)weapon;
        }

        /// <summary>Owner only: true when the others need to hear where this fighter is now.</summary>
        public bool HasMoved(Vector2 spot, float yaw)
        {
            bool moved = (spot - sentSpot).sqrMagnitude > 0.0004f || Mathf.Abs(Mathf.DeltaAngle(yaw, sentYaw)) > 1.5f;
            if (moved) repeats = Repeats;
            else if (repeats > 0) repeats--;
            else if (Time.unscaledTime - sentAt < StillAlive) return false;
            sentSpot = spot;
            sentYaw = yaw;
            sentAt = Time.unscaledTime;
            return true;
        }

        /// <summary>The fighter's owner told us where it was at the given moment.</summary>
        public void HearMove(SenderClock clock, double time, Vector2 spot, float yaw)
        {
            if (IsOwner) return;
            Vector3 here = transform.position;
            motion.Add(clock, time, spot, yaw, new Vector2(here.x, here.z));
        }

        public bool ShowMove(float dt, out Vector2 spot, out float yaw) => motion.Show(dt, out spot, out yaw);

        void OnWeaponChanged(byte previous, byte current)
        {
            if (!IsOwner && match != null) match.EquipFromNetwork(fighter, (WeaponClass)current);
        }

        /// <summary>Shows the owner's shot on every other screen. The length of aim says how far a grenade goes, or how steeply a bullet.</summary>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        public void ShotRpc(Vector2 origin, Vector2 aim, byte weapon, int seed)
        {
            if (match != null) match.ShowShot(fighter, origin, aim, (WeaponClass)weapon, seed);
        }

        /// <summary>Starts a dodge roll on every other screen, at the moment its movement is shown there.</summary>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        public void RollRpc(Vector3 way)
        {
            if (match != null) fighter.ShowRoll(way, motion.Delay);
        }

        /// <summary>The same for a jump.</summary>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        public void JumpRpc()
        {
            if (match != null) fighter.ShowJump(motion.Delay);
        }

        /// <summary>Shows the owner's reload on every other screen.</summary>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        public void ReloadRpc()
        {
            if (match != null) fighter.ShowReload();
        }

        /// <summary>
        /// Tells the owner of this fighter that a bullet hit it. There is no referee computer that sees every bullet, so
        /// the owner checks that the message comes from the attacker's own game and that the gun can do such a thing.
        /// </summary>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        public void HitRpc(float damage, ulong attackerId, Vector2 push, RpcParams info = default)
        {
            if (match == null) return;
            Combatant attacker = match.FindOnline(attackerId);
            if (attacker == null || attacker == fighter) return;
            if (attacker.Net.OwnerClientId != info.Receive.SenderClientId || !attacker.CouldHit(fighter, damage))
            {
                if (Debug.isDebugBuild) Debug.LogWarning($"Ignored a hit of {damage} by {attacker.DisplayName} from {info.Receive.SenderClientId}");
                return;
            }
            fighter.TakeDamage(damage, attacker);
            fighter.Push(Vector3.ClampMagnitude(new Vector3(push.x, 0f, push.y), attacker.StrongestPush));
        }
    }
}
