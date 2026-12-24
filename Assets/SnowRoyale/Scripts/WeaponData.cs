using UnityEngine;

namespace SnowRoyale
{
    public enum WeaponClass { Pistol, AssaultRifle, Sniper, Shotgun }

    /// <summary>Balance numbers for one gun. Edit the assets in Assets/SnowRoyale/Weapons to tune them.</summary>
    [CreateAssetMenu(menuName = "SnowRoyale/Weapon", fileName = "Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        public string displayName = "Pistol";
        public WeaponClass weaponClass = WeaponClass.Pistol;
        public Mesh mesh;

        [Header("Damage")]
        [Min(0f)] public float damage = 14f;
        [Min(1)] public int pellets = 1;
        [Tooltip("Total cone width in degrees.")]
        [Range(0f, 60f)] public float spread = 3f;

        [Header("Handling")]
        [Min(0.02f)] public float fireInterval = 0.28f;
        [Min(1)] public int magazine = 12;
        [Min(0.1f)] public float reloadTime = 1.2f;

        [Header("Bullet")]
        [Min(1f)] public float range = 16f;
        [Min(1f)] public float bulletSpeed = 38f;

        [Tooltip("How far the camera slides toward the aim direction.")]
        [Min(0f)] public float cameraLead = 2.5f;
    }
}
