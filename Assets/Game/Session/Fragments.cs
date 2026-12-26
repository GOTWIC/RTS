using System;

namespace Rts.Session
{
    /// <summary>
    /// Splits a snapshot into packets that fit the network and puts them back together. Only the newest snapshot
    /// is assembled; a lost part drops that snapshot, and the next one replaces it.
    /// Packet: message type, sequence (4 bytes), part index, part count, data.
    /// </summary>
    public static class Fragments
    {
        public const int Header = 7;
        public const int MaxParts = 200;
        public const int PartSize = ProtocolInfo.MaxPacket - Header;

        /// <summary>False if the snapshot is too large to send at all.</summary>
        public static bool Send(uint sequence, ArraySegment<byte> data, byte[] scratch, Action<ArraySegment<byte>> send)
        {
            int parts = Math.Max(1, (data.Count + PartSize - 1) / PartSize);
            if (parts > MaxParts) { return false; }

            for (int i = 0; i < parts; i++)
            {
                int offset = i * PartSize;
                int count = Math.Min(PartSize, data.Count - offset);
                scratch[0] = (byte)ServerMessage.Snapshot;
                scratch[1] = (byte)sequence;
                scratch[2] = (byte)(sequence >> 8);
                scratch[3] = (byte)(sequence >> 16);
                scratch[4] = (byte)(sequence >> 24);
                scratch[5] = (byte)i;
                scratch[6] = (byte)parts;
                Buffer.BlockCopy(data.Array, data.Offset + offset, scratch, Header, count);
                send(new ArraySegment<byte>(scratch, 0, Header + count));
            }
            return true;
        }
    }

    public sealed class FragmentAssembler
    {
        private readonly byte[] buffer = new byte[Fragments.MaxParts * Fragments.PartSize];
        private readonly bool[] received = new bool[Fragments.MaxParts];
        private int missing;
        private uint sequence;
        private int parts;
        private int length;
        private bool started;

        /// <summary>True when this packet completes a snapshot. The data is valid until the next call.</summary>
        public bool TryAdd(ArraySegment<byte> packet, out ArraySegment<byte> data)
        {
            data = default;
            int size = packet.Count - Fragments.Header;
            if (packet.Array == null || size < 0 || size > Fragments.PartSize) { return false; }

            byte[] a = packet.Array;
            int o = packet.Offset;
            uint seq = a[o + 1] | (uint)a[o + 2] << 8 | (uint)a[o + 3] << 16 | (uint)a[o + 4] << 24;
            int index = a[o + 5], count = a[o + 6];
            if (count == 0 || count > Fragments.MaxParts || index >= count) { return false; }
            // Every part but the last is full
            if (index < count - 1 && size != Fragments.PartSize) { return false; }

            if (started && seq < sequence) { return false; }
            if (!started || seq > sequence)
            {
                started = true;
                sequence = seq;
                parts = count;
                Array.Clear(received, 0, received.Length);
                missing = count;
                length = 0;
            }
            if (count != parts) { return false; }

            if (received[index]) { return false; }
            received[index] = true;
            missing--;
            Buffer.BlockCopy(a, o + Fragments.Header, buffer, index * Fragments.PartSize, size);
            if (index == count - 1) { length = index * Fragments.PartSize + size; }

            if (missing > 0) { return false; }
            data = new ArraySegment<byte>(buffer, 0, length);
            return true;
        }
    }
}
