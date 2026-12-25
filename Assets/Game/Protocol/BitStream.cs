using System;

namespace Rts.Protocol
{
    /// <summary>Appends values of any bit width to a growing buffer. Reused between messages.</summary>
    public sealed class BitWriter
    {
        private byte[] buffer;
        private ulong scratch;
        private int scratchBits;
        private int length;

        public BitWriter(int capacity = 4096) { buffer = new byte[Math.Max(capacity, 16)]; }

        public int BitCount => length * 8 + scratchBits;

        public void Reset() { scratch = 0; scratchBits = 0; length = 0; }

        public void Write(uint value, int bits)
        {
            if (bits < 1 || bits > 32) { throw new ArgumentOutOfRangeException(nameof(bits)); }
            if (bits < 32) { value &= (1u << bits) - 1; }

            scratch |= (ulong)value << scratchBits;
            scratchBits += bits;
            while (scratchBits >= 8)
            {
                if (length == buffer.Length) { Array.Resize(ref buffer, buffer.Length * 2); }
                buffer[length++] = (byte)scratch;
                scratch >>= 8;
                scratchBits -= 8;
            }
        }

        public void WriteBool(bool value) => Write(value ? 1u : 0u, 1);

        /// <summary>Small numbers in few bits: 2 bits pick a width of 4, 8, 16 or 32.</summary>
        public void WriteVar(uint value)
        {
            int size = value < 16 ? 0 : value < 256 ? 1 : value < 65536 ? 2 : 3;
            Write((uint)size, 2);
            Write(value, 4 << size);
        }

        /// <summary>Signed version of WriteVar, zigzag coded so small negatives stay small.</summary>
        public void WriteSignedVar(int value) => WriteVar((uint)((value << 1) ^ (value >> 31)));

        /// <summary>Pads to a whole byte. The segment is valid until the next write or Reset.</summary>
        public ArraySegment<byte> Finish()
        {
            if (scratchBits > 0) { Write(0, 8 - scratchBits); }
            return new ArraySegment<byte>(buffer, 0, length);
        }
    }

    /// <summary>
    /// Reads what BitWriter wrote. Input comes from the network, so reading past the end never throws:
    /// it returns zeros and sets Failed, which callers check before using the result.
    /// </summary>
    public struct BitReader
    {
        private readonly byte[] buffer;
        private readonly long end;
        private long position;

        public bool Failed { get; private set; }
        public long BitsLeft => end - position;

        public BitReader(ArraySegment<byte> data)
        {
            buffer = data.Array;
            position = (long)data.Offset * 8;
            end = position + (long)data.Count * 8;
            Failed = false;
        }

        public uint Read(int bits)
        {
            if (Failed || bits < 1 || bits > 32 || position + bits > end) { Failed = true; return 0; }

            ulong value = 0;
            int got = 0;
            while (got < bits)
            {
                int offset = (int)(position & 7);
                int take = Math.Min(8 - offset, bits - got);
                value |= (ulong)((buffer[position >> 3] >> offset) & ((1 << take) - 1)) << got;
                got += take;
                position += take;
            }
            return (uint)value;
        }

        public bool ReadBool() => Read(1) != 0;

        public uint ReadVar() => Read(4 << (int)Read(2));

        public int ReadSignedVar()
        {
            uint raw = ReadVar();
            return (int)(raw >> 1) ^ -(int)(raw & 1);
        }
    }
}
