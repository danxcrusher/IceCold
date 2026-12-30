using UnityEngine;

namespace SnowRoyale
{
    public enum WeaponClass
    {
        // Weapon files and online messages remember these numbers, so never change one or use it again.
        // 1 and 3 belonged to guns that were taken out.
        Pistol = 0, Sniper = 2, LightSniper = 4, MachinePistol = 5, RoyalSniper = 6, QuickPistol = 7,
        GrenadeLauncher = 8, BigLauncher = 9, FastRifle = 10, AssaultRifle = 11, HeavyRifle = 12
    }

    /// <summary>How a gun is loaded again.</summary>
    public enum ReloadKind { None, Magazine, Revolver, BreakOpen, Drum }

    /// <summary>Balance numbers for one gun. Edit the assets in Assets/SnowRoyale/Weapons to tune them.</summary>
    [CreateAssetMenu(menuName = "SnowRoyale/Weapon", fileName = "Weapon")]
    public sealed class WeaponData : ScriptableObject
    {
        public string displayName = "Pistol";
        public WeaponClass weaponClass = WeaponClass.Pistol;
        public Mesh mesh;
        public Material material;

        [Tooltip("Carried in one hand, and held with two only to shoot.")]
        public bool pistol;
        [Header("How it is held (metres from the grip, forward is +Z)")]
        [Tooltip("On: the end rests in the shoulder and each hand has its own place. Off: both hands together in front, like a pistol.")]
        public bool shouldered;
        [Tooltip("The end that rests in the shoulder.")]
        public Vector3 stock;
        [Tooltip("Where the left hand holds the gun from below.")]
        public Vector3 support;

        [Tooltip("The front has a handle, so the left hand wraps around it instead of lying under the gun.")]
        public bool frontHandle;
        [Tooltip("Degrees the barrel points up while shooting. Launchers throw in a curve.")]
        [Range(0f, 45f)] public float aimUp;

        [Header("Reload and barrel (made by ReloadBuilder)")]
        public ReloadKind reload;
        [Tooltip("The gun without its loose parts. Empty when nothing comes off.")]
        public Mesh frame;
        [Tooltip("What the free hand brings: a magazine, a handful of bullets or a grenade.")]
        public Mesh part;
        [Tooltip("Paint of the part. Empty means the same as the gun.")]
        public Material partPaint;
        [Tooltip("Where the hand holds the part when it is in the gun, and which way it comes out.")]
        public Vector3 partAt, partWay;
        [Tooltip("The part that opens, such as the barrel of a launcher.")]
        public Mesh swing;
        public Vector3 swingPivot, swingTurn, swingShift;
        [Tooltip("An empty shell, and how many fall out.")]
        public Mesh shell;
        [Min(0)] public int shells;
        [Tooltip("The handle that is pulled back at the end.")]
        public Vector3 bolt;
        [Tooltip("How the gun is turned while the hands work on it.")]
        public Vector3 workTurn;
        [Tooltip("The end of the barrel.")]
        public Vector3 muzzle;

        [Header("Damage")]
        [Min(0f)] public float damage = 14f;
        [Min(1)] public int pellets = 1;
        [Tooltip("Total cone width in degrees.")]
        [Range(0f, 60f)] public float spread = 3f;
        [Tooltip("How many metres one hit pushes somebody back. For grenades this is in the middle of the explosion.")]
        [Range(0f, Combatant.LongestPush)] public float knockback = 0.2f;

        [Header("Handling")]
        [Min(0.02f)] public float fireInterval = 0.28f;
        [Min(1)] public int magazine = 12;
        [Min(0.1f)] public float reloadTime = 1.2f;

        [Header("Bullet")]
        [Tooltip("How many metres bullets fly past the edge of the screen. Grenades land on the screen.")]
        [Min(0f)] public float flyPastScreen = 10f;
        [Min(1f)] public float bulletSpeed = 38f;
        [Tooltip("Above zero it shoots grenades, and this is how far the explosion reaches in metres.")]
        [Min(0f)] public float blastRadius;

        [Header("Camera")]
        [Tooltip("How much of the map you see with this gun: the metres that fit across the shorter side of the screen. Bigger sees further. Pistols use 16, rifles and grenade launchers 18, snipers 18.6.")]
        [Range(12f, 50f)] public float viewSize = 18f;
        [Tooltip("How far the camera slides toward the aim direction.")]
        [Min(0f)] public float cameraLead = 2.5f;

        [Header("Aim help (see AimAssist for the rest)")]
        [Tooltip("How far away an enemy can be locked or helped with, in metres. It also has to be on the screen.")]
        [Min(0f)] public float lockRange = 14f;
        [Tooltip("How quickly the aim turns to a locked enemy. 0 is slow, 1 is quick.")]
        [Range(0f, 1f)] public float lockStrength = 0.6f;
        [Tooltip("How far a locked aim points ahead of a running enemy. 0 points at the body, 1 is exactly right for the bullet speed.")]
        [Range(0f, 1f)] public float lockLead = 0.85f;
        [Tooltip("How much of the last bit the magnet does for you while you follow an enemy by hand. 0 turns it off.")]
        [Range(0f, 1f)] public float magnetStrength = 0.4f;

        public bool Explodes => blastRadius > 0f;
    }
}
