using System;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>
    /// Makes voice four times smaller, so it fits through slow internet: about 6 KB a second while somebody speaks.
    /// It is the old "IMA ADPCM" way: instead of every number it only sends how much the sound goes up or down.
    /// Every message can be understood alone, so a lost one does not spoil the next.
    /// </summary>
    public static class VoiceCodec
    {
        /// <summary>Numbers in one second of voice, and in one message (0.04 seconds).</summary>
        public const int Rate = 12000, Frame = 480;
        /// <summary>Bytes in one message: where the sound begins, how big the steps are, then half a byte for each number.</summary>
        public const int Size = 3 + Frame / 2;

        static readonly int[] Turn = { -1, -1, -1, -1, 2, 4, 6, 8 };
        static readonly int[] Steps =
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060,
            1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484,
            7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };

        /// <param name="guess">Where the last message ended. Keep it for the next one.</param>
        /// <param name="size">How big the steps were at the end. Keep it too.</param>
        public static byte[] Pack(float[] sound, ref int guess, ref int size)
        {
            var data = new byte[Size];
            data[0] = (byte)guess;
            data[1] = (byte)(guess >> 8);
            data[2] = (byte)size;
            for (int i = 0; i < Frame; i++)
            {
                int wanted = (int)(Mathf.Clamp(sound[i], -1f, 1f) * 32767f);
                int away = wanted - guess, step = Steps[size], code = 0;
                if (away < 0) { code = 8; away = -away; }
                if (away >= step) { code |= 4; away -= step; }
                if (away >= step >> 1) { code |= 2; away -= step >> 1; }
                if (away >= step >> 2) code |= 1;
                Follow(code, ref guess, ref size);
                data[3 + i / 2] |= (byte)(i % 2 == 0 ? code : code << 4);
            }
            return data;
        }

        /// <summary>False when the message is not a voice message.</summary>
        public static bool Unpack(byte[] data, float[] sound)
        {
            if (data == null || data.Length != Size || data[2] >= Steps.Length) return false;
            int guess = (short)(data[0] | data[1] << 8), size = data[2];
            for (int i = 0; i < Frame; i++)
            {
                int pair = data[3 + i / 2];
                Follow(i % 2 == 0 ? pair & 15 : pair >> 4, ref guess, ref size);
                sound[i] = guess / 32768f;
            }
            return true;
        }

        static void Follow(int code, ref int guess, ref int size)
        {
            int step = Steps[size], change = step >> 3;
            if ((code & 4) != 0) change += step;
            if ((code & 2) != 0) change += step >> 1;
            if ((code & 1) != 0) change += step >> 2;
            guess = Math.Clamp((code & 8) != 0 ? guess - change : guess + change, short.MinValue, short.MaxValue);
            size = Math.Clamp(size + Turn[code & 7], 0, Steps.Length - 1);
        }
    }
}
