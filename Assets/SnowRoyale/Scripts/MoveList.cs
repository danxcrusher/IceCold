using Unity.Netcode;
using UnityEngine;

namespace SnowRoyale
{
    /// <summary>One movement message: where some fighters were at one moment. About 9 bytes per fighter.</summary>
    public sealed class MoveList
    {
        const int Most = 64;
        const float Centimetres = 100f;

        public struct Move { public ulong id; public Vector2 spot; public float yaw; }

        readonly Move[] moves = new Move[Most];
        byte count;
        ushort stamp;

        public int Count => count;
        /// <summary>The sender's clock in milliseconds. Starts again at 0 every 65 seconds.</summary>
        public ushort Stamp => stamp;
        public Move this[int i] => moves[i];

        public void Clear(ushort newStamp) { count = 0; stamp = newStamp; }

        public void Add(ulong id, Vector2 spot, float yaw)
        {
            if (count < Most) moves[count++] = new Move { id = id, spot = spot, yaw = yaw };
        }

        public void Serialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref stamp);
            serializer.SerializeValue(ref count);
            if (count > Most) count = Most;
            for (int i = 0; i < count; i++)
            {
                short x = 0, z = 0;
                byte turn = 0;
                if (serializer.IsWriter)
                {
                    x = Pack(moves[i].spot.x);
                    z = Pack(moves[i].spot.y);
                    turn = (byte)Mathf.RoundToInt(Mathf.Repeat(moves[i].yaw, 360f) * (256f / 360f));
                    BytePacker.WriteValuePacked(serializer.GetFastBufferWriter(), moves[i].id);
                }
                else ByteUnpacker.ReadValuePacked(serializer.GetFastBufferReader(), out moves[i].id);

                serializer.SerializeValue(ref x);
                serializer.SerializeValue(ref z);
                serializer.SerializeValue(ref turn);
                if (serializer.IsReader)
                {
                    moves[i].spot = new Vector2(x / Centimetres, z / Centimetres);
                    moves[i].yaw = turn * (360f / 256f);
                }
            }
        }

        static short Pack(float metres) => (short)Mathf.Clamp(Mathf.RoundToInt(metres * Centimetres), short.MinValue, short.MaxValue);
    }

    /// <summary>Carries a MoveList over the internet. Every arriving message reuses one list, so nothing piles up in memory.</summary>
    public struct MoveMessage : INetworkSerializable
    {
        static readonly MoveList Arriving = new();
        public MoveList list;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            if (serializer.IsReader) list = Arriving;
            list.Serialize(serializer);
        }
    }
}
