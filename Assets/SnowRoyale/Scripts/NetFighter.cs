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
        readonly NetworkVariable<byte> sharedHealth = new(100, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> sharedWeapon = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<byte> sharedYaw = new(writePerm: NetworkVariableWritePermission.Owner);

        MatchManager match;
        Combatant fighter;
        string startName;

        public bool IsBot => isBot;
        public string DisplayName => sharedName.Value.ToString();
        public float Health => sharedHealth.Value;
        public WeaponClass Weapon => (WeaponClass)sharedWeapon.Value;
        public float Yaw => sharedYaw.Value * (360f / 256f);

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
            if (match != null && previous != current) match.OnOwnerChanged(fighter);
        }

        /// <summary>Owner only: passes on whatever changed. Unchanged values are not sent.</summary>
        public void Share(float health, WeaponClass weapon, float yaw)
        {
            sharedHealth.Value = (byte)Mathf.Clamp(Mathf.CeilToInt(health), 0, 255);
            sharedWeapon.Value = (byte)weapon;
            sharedYaw.Value = (byte)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) * (256f / 360f));
        }

        void OnWeaponChanged(byte previous, byte current)
        {
            if (!IsOwner && match != null) match.EquipFromNetwork(fighter, (WeaponClass)current);
        }

        /// <summary>Shows the owner's shot on every other screen. For grenades the length of aim says how far they go.</summary>
        [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Owner)]
        public void ShotRpc(Vector2 origin, Vector2 aim, byte weapon, int seed)
        {
            if (match != null) match.ShowShot(fighter, origin, aim, (WeaponClass)weapon, seed);
        }

        /// <summary>Tells the owner of this fighter that a bullet hit it.</summary>
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Everyone)]
        public void HitRpc(float damage, ulong attackerId)
        {
            if (match != null) fighter.TakeDamage(damage, match.FindOnline(attackerId));
        }
    }
}
