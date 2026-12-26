using System;
using System.Runtime.InteropServices;

namespace Rts.Sim
{
    /// <summary>Thrown inside loading only; <see cref="World.TryLoad"/> turns it into a <see cref="LoadError"/>.</summary>
    internal sealed class StateFormatException : Exception
    {
        public readonly LoadError Error;

        public StateFormatException(LoadError error) : base(error.ToString())
        {
            Error = error;
        }
    }

    /// <summary>
    /// Reads or writes the world through one and the same code path (<c>Sync</c>), so saving and loading cannot
    /// drift apart. Data is little-endian, like every platform Unity runs on.
    /// </summary>
    internal sealed class StateStream
    {
        public readonly bool IsWriting;
        public byte[] Buffer;
        public int Position;
        /// <summary>Layout of the data, for older saves.</summary>
        public int Version;
        private int _end;

        private StateStream(bool writing, byte[] buffer, int position, int end)
        {
            IsWriting = writing;
            Buffer = buffer;
            Position = position;
            _end = end;
        }

        public static StateStream Writer(int capacity) => new StateStream(true, new byte[capacity], 0, 0);
        public static StateStream Reader(byte[] data, int from, int to) => new StateStream(false, data, from, to);

        public bool AtEnd => Position == _end;
        public int Remaining => _end - Position;

        public void Rewind() => Position = 0;

        /// <summary>
        /// Copies the values bit by bit. T must have no padding, or equal states could hash differently.
        /// </summary>
        public void Sync<T>(Span<T> values) where T : unmanaged
        {
            Span<byte> bytes = MemoryMarshal.AsBytes(values);
            if (IsWriting)
            {
                Reserve(bytes.Length);
                bytes.CopyTo(new Span<byte>(Buffer, Position, bytes.Length));
            }
            else
            {
                if (bytes.Length > _end - Position) throw new StateFormatException(LoadError.Truncated);
                new ReadOnlySpan<byte>(Buffer, Position, bytes.Length).CopyTo(bytes);
            }
            Position += bytes.Length;
        }

        public void Sync<T>(T[] values, int count) where T : unmanaged => Sync(new Span<T>(values, 0, count));

        public void Sync<T>(ref T value) where T : unmanaged => Sync(MemoryMarshal.CreateSpan(ref value, 1));

        /// <summary>A count or index that must be within the limits when read back.</summary>
        public void SyncRange(ref int value, int min, int max)
        {
            Sync(ref value);
            if (!IsWriting) Check(value >= min && value <= max);
        }

        /// <summary>Rejects the file when reading. Does nothing useful when writing, so call it freely.</summary>
        public void Check(bool valid)
        {
            if (!valid && !IsWriting) throw new StateFormatException(LoadError.InvalidData);
        }

        private void Reserve(int bytes)
        {
            if (Position + bytes <= Buffer.Length) return;
            Array.Resize(ref Buffer, Math.Max(Buffer.Length * 2, Position + bytes));
        }

        /// <summary>64-bit hash that works on eight bytes at a time, because it runs over megabytes.</summary>
        public static ulong Hash(ReadOnlySpan<byte> data)
        {
            unchecked
            {
                const ulong prime = 0x9E3779B97F4A7C15UL;
                ulong hash = 0xCBF29CE484222325UL ^ ((ulong)data.Length * prime);
                ReadOnlySpan<ulong> words = MemoryMarshal.Cast<byte, ulong>(data);
                for (int i = 0; i < words.Length; i++)
                {
                    hash = (hash ^ words[i]) * prime;
                    hash ^= hash >> 32;
                }
                for (int i = words.Length * 8; i < data.Length; i++)
                {
                    hash = (hash ^ data[i]) * prime;
                    hash ^= hash >> 32;
                }
                return hash;
            }
        }
    }
}
