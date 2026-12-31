using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Things that help at once when you walk over them. Online messages remember the numbers.</summary>
    public enum PowerUp : byte { None = 0, Armor = 1, Speed = 2, Uav = 3 }

    /// <summary>What is in a box. Half of them are empty. The others hold a gun, armor, speed or a UAV. Guns come twice as often as each of the others, because boxes are the only place to find one.</summary>
    public static class BoxLoot
    {
        /// <summary>One box in this many has something.</summary>
        public const int OneIn = 2;
        /// <summary>One small number says what lies on the snow: this plus the power-up, or else the kind of gun.</summary>
        const int Powers = 100;

        /// <returns>False when the box was empty.</returns>
        public static bool Open(WeaponData[] guns, out byte item)
        {
            item = 0;
            if (Random.Range(0, OneIn) != 0) return false;
            item = Random.Range(0, 5) switch
            {
                0 => Pack(PowerUp.Armor),
                1 => Pack(PowerUp.Speed),
                2 => Pack(PowerUp.Uav),
                _ => (byte)guns[Random.Range(0, guns.Length)].weaponClass,
            };
            return true;
        }

        public static byte Pack(PowerUp power) => (byte)(Powers + (int)power);
        public static PowerUp PowerIn(byte item) => item > Powers ? (PowerUp)(item - Powers) : PowerUp.None;
    }
}
