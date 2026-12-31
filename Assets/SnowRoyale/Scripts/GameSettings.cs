using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>Everything a player can choose. New ones go at the end, together with a number in Normal.</summary>
    public enum Setting
    {
        Quality, Speed, ShowSpeed, Shake, Volume, Wind, AutoLock, Solid, LeftHanded, Mode, SoundMarks, Music, Voices
    }

    /// <summary>Remembers the player's choices on this device, also after the game was closed.</summary>
    public static partial class GameSettings
    {
        /// <summary>How each setting starts. Quality and Speed 0 mean: the game decides.</summary>
        static readonly float[] Normal = { 0f, 0f, 0f, 1f, 1f, 1f, 1f, 1f, 0f, 0f, 1f, 0.7f, 1f };

        [AutoStaticsCleanup] static float[] values;

        public static event Action<Setting> Changed;

        public static float Get(Setting setting)
        {
            if (values == null)
            {
                values = new float[Normal.Length];
                for (int i = 0; i < values.Length; i++) values[i] = PlayerPrefs.GetFloat(Key((Setting)i), Normal[i]);
            }
            return values[(int)setting];
        }

        public static bool IsOn(Setting setting) => Get(setting) > 0.5f;

        public static void Set(Setting setting, float value)
        {
            if (Mathf.Approximately(Get(setting), value)) return;
            values[(int)setting] = value;
            PlayerPrefs.SetFloat(Key(setting), value);
            Changed?.Invoke(setting);
        }

        static string Key(Setting setting) => "set." + setting;

        // ---------- Where the player put the sticks and buttons ----------

        public static Vector2 Spot(string piece, Vector2 normal) =>
            new Vector2(PlayerPrefs.GetFloat($"spot.{piece}.x", normal.x), PlayerPrefs.GetFloat($"spot.{piece}.y", normal.y));

        public static void SetSpot(string piece, Vector2 spot)
        {
            PlayerPrefs.SetFloat($"spot.{piece}.x", spot.x);
            PlayerPrefs.SetFloat($"spot.{piece}.y", spot.y);
        }

        /// <summary>1 is the normal size.</summary>
        public static float Size(string piece) => PlayerPrefs.GetFloat($"size.{piece}", 1f);

        public static void SetSize(string piece, float size) => PlayerPrefs.SetFloat($"size.{piece}", size);

        /// <summary>Back to the normal place and size.</summary>
        public static void ForgetSpot(string piece)
        {
            PlayerPrefs.DeleteKey($"size.{piece}");
            PlayerPrefs.DeleteKey($"spot.{piece}.x");
            PlayerPrefs.DeleteKey($"spot.{piece}.y");
        }
    }
}
