using System;
using System.Collections.Generic;

namespace Rts.Protocol
{
    /// <summary>Entities of one tick, sorted by id.</summary>
    internal sealed class Baseline
    {
        public uint Tick;
        public bool Valid;
        public readonly List<EntityState> Entities = new List<EntityState>();
    }

    public static class SnapshotFormat
    {
        public const int History = 32;
        public const int MaxEntities = 8192;
        public static readonly IComparer<EntityState> ById = Comparer<EntityState>.Create((a, b) => a.Id.CompareTo(b.Id));
    }

    /// <summary>
    /// Server side, one per client. Encodes what that client can see as the difference to the newest
    /// snapshot it confirmed. Lost packets need no resend: the next snapshot still builds on a confirmed one.
    /// </summary>
    public sealed class SnapshotEncoder
    {
        private readonly Baseline[] history = new Baseline[SnapshotFormat.History];
        private readonly Baseline empty = new Baseline();
        private readonly BitWriter writer = new BitWriter();
        private uint ackedTick;
        private bool hasAck;
        private uint lastTick;
        private bool hasSent;

        public SnapshotEncoder()
        {
            for (int i = 0; i < history.Length; i++) { history[i] = new Baseline(); }
        }

        /// <summary>The client confirmed a snapshot. Unknown, old and made-up ticks are ignored.</summary>
        public void Acknowledge(uint tick)
        {
            if (hasAck && tick <= ackedTick) { return; }
            Baseline baseline = history[tick % SnapshotFormat.History];
            if (!baseline.Valid || baseline.Tick != tick) { return; }
            ackedTick = tick;
            hasAck = true;
        }

        /// <summary>
        /// Encodes the visible entities, in any order but with unique ids. Ticks have to increase.
        /// The result is valid until the next call.
        /// </summary>
        public ArraySegment<byte> Encode(uint tick, List<EntityState> visible)
        {
            if (hasSent && tick <= lastTick) { throw new ArgumentException("ticks have to increase", nameof(tick)); }
            if (visible.Count > SnapshotFormat.MaxEntities) { throw new ArgumentException("too many entities", nameof(visible)); }
            lastTick = tick;
            hasSent = true;

            // Look up the baseline before its slot can be reused for this tick
            Baseline from = empty;
            if (hasAck)
            {
                Baseline acked = history[ackedTick % SnapshotFormat.History];
                if (acked.Valid && acked.Tick == ackedTick && tick % SnapshotFormat.History != ackedTick % SnapshotFormat.History) { from = acked; }
                else { hasAck = false; }
            }

            Baseline to = history[tick % SnapshotFormat.History];
            to.Tick = tick;
            to.Valid = true;
            to.Entities.Clear();
            to.Entities.AddRange(visible);
            to.Entities.Sort(SnapshotFormat.ById);

            writer.Reset();
            writer.Write(tick, 32);
            writer.WriteBool(from != empty);
            if (from != empty) { writer.WriteVar(tick - from.Tick); }
            WriteDifference(from.Entities, to.Entities);
            return writer.Finish();
        }

        private void WriteDifference(List<EntityState> from, List<EntityState> to)
        {
            // Removed: positions in the old list, as gaps
            int removed = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) { writer.WriteVar((uint)removed); }
                int j = 0, previous = -1;
                for (int i = 0; i < from.Count; i++)
                {
                    while (j < to.Count && to[j].Id < from[i].Id) { j++; }
                    if (j < to.Count && to[j].Id == from[i].Id) { continue; }
                    if (pass == 0) { removed++; continue; }
                    writer.WriteVar((uint)(i - previous - 1));
                    previous = i;
                }
            }

            // Kept: one bit each, plus the fields that changed
            int added = 0, k = 0;
            for (int i = 0; i < to.Count; i++)
            {
                while (k < from.Count && from[k].Id < to[i].Id) { k++; }
                if (k < from.Count && from[k].Id == to[i].Id) { WriteChange(from[k], to[i]); }
                else { added++; }
            }

            // Added: complete
            writer.WriteVar((uint)added);
            k = 0;
            uint previousId = 0;
            for (int i = 0; i < to.Count; i++)
            {
                while (k < from.Count && from[k].Id < to[i].Id) { k++; }
                if (k < from.Count && from[k].Id == to[i].Id) { continue; }
                writer.WriteVar(to[i].Id - previousId);
                previousId = to[i].Id;
                WriteFull(to[i]);
            }
        }

        private void WriteFull(in EntityState s)
        {
            writer.Write(s.Kind, 8);
            writer.WriteVar(s.Owner);
            writer.Write(s.X, 16);
            writer.Write(s.Z, 16);
            writer.Write(s.Heading, 8);
            writer.Write(s.Hp, 8);
            writer.Write(s.Flags, 8);
            writer.WriteBool(s.Extra != 0);
            if (s.Extra != 0) { writer.Write(s.Extra, 8); }
        }

        private void WriteChange(in EntityState a, in EntityState b)
        {
            bool changed = !a.Equals(b);
            writer.WriteBool(changed);
            if (!changed) { return; }

            bool moved = a.X != b.X || a.Z != b.Z;
            writer.WriteBool(moved);
            if (moved)
            {
                writer.WriteSignedVar(b.X - a.X);
                writer.WriteSignedVar(b.Z - a.Z);
            }

            writer.WriteBool(a.Heading != b.Heading);
            if (a.Heading != b.Heading) { writer.WriteSignedVar((sbyte)(b.Heading - a.Heading)); }

            // These rarely change, so they share one bit
            bool rare = a.Hp != b.Hp || a.Flags != b.Flags || a.Extra != b.Extra || a.Owner != b.Owner || a.Kind != b.Kind;
            writer.WriteBool(rare);
            if (!rare) { return; }
            writer.Write(b.Hp, 8);
            writer.WriteBool(a.Flags != b.Flags);
            if (a.Flags != b.Flags) { writer.Write(b.Flags, 8); }
            writer.WriteBool(a.Extra != b.Extra);
            if (a.Extra != b.Extra) { writer.Write(b.Extra, 8); }
            bool identity = a.Owner != b.Owner || a.Kind != b.Kind;
            writer.WriteBool(identity);
            if (identity) { writer.WriteVar(b.Owner); writer.Write(b.Kind, 8); }
        }
    }

    /// <summary>Client side. Rebuilds complete snapshots. Damaged or outdated data is rejected and changes nothing.</summary>
    public sealed class SnapshotDecoder
    {
        private readonly Baseline[] history = new Baseline[SnapshotFormat.History];
        private readonly Baseline empty = new Baseline();
        private readonly List<EntityState> kept = new List<EntityState>();
        private readonly List<EntityState> added = new List<EntityState>();
        private bool hasTick;

        /// <summary>Newest decoded tick. Send this back to the server as the acknowledgement.</summary>
        public uint Tick { get; private set; }

        /// <summary>Entities of the newest snapshot, sorted by id. Replaced by the next successful decode.</summary>
        public IReadOnlyList<EntityState> Entities { get; private set; } = Array.Empty<EntityState>();

        public SnapshotDecoder()
        {
            for (int i = 0; i < history.Length; i++) { history[i] = new Baseline(); }
        }

        public bool TryDecode(ArraySegment<byte> data)
        {
            if (data.Array == null) { return false; }
            var reader = new BitReader(data);
            uint tick = reader.Read(32);
            if (reader.Failed || (hasTick && tick <= Tick)) { return false; }

            Baseline from = empty;
            if (reader.ReadBool())
            {
                uint age = reader.ReadVar();
                if (reader.Failed || age == 0 || age > tick) { return false; }
                from = history[(tick - age) % SnapshotFormat.History];
                if (!from.Valid || from.Tick != tick - age || age >= SnapshotFormat.History) { return false; }
            }

            if (!ReadDifference(ref reader, from.Entities)) { return false; }

            Baseline to = history[tick % SnapshotFormat.History];
            to.Tick = tick;
            to.Valid = true;
            Merge(to.Entities);
            Tick = tick;
            hasTick = true;
            Entities = to.Entities;
            return true;
        }

        private bool ReadDifference(ref BitReader reader, List<EntityState> from)
        {
            kept.Clear();
            added.Clear();

            uint removedCount = reader.ReadVar();
            if (reader.Failed || removedCount > from.Count) { return false; }

            kept.AddRange(from);
            long index = -1;
            for (uint i = 0; i < removedCount; i++)
            {
                index += (long)reader.ReadVar() + 1;
                if (reader.Failed || index >= from.Count) { return false; }
                EntityState gone = kept[(int)index];
                gone.Id = 0; // real ids start at 1
                kept[(int)index] = gone;
            }
            kept.RemoveAll(e => e.Id == 0);

            for (int i = 0; i < kept.Count; i++)
            {
                EntityState state = kept[i];
                ReadChange(ref reader, ref state);
                if (reader.Failed) { return false; }
                kept[i] = state;
            }

            uint addedCount = reader.ReadVar();
            if (reader.Failed || addedCount + kept.Count > SnapshotFormat.MaxEntities) { return false; }
            uint id = 0;
            for (uint i = 0; i < addedCount; i++)
            {
                uint gap = reader.ReadVar();
                if (gap == 0 || gap > uint.MaxValue - id) { return false; }
                id += gap;
                var state = new EntityState
                {
                    Id = id,
                    Kind = (byte)reader.Read(8),
                    Owner = (ushort)reader.ReadVar(),
                    X = (ushort)reader.Read(16),
                    Z = (ushort)reader.Read(16),
                    Heading = (byte)reader.Read(8),
                    Hp = (byte)reader.Read(8),
                    Flags = (byte)reader.Read(8),
                    Extra = reader.ReadBool() ? (byte)reader.Read(8) : (byte)0
                };
                if (reader.Failed) { return false; }
                added.Add(state);
            }
            return true;
        }

        private static void ReadChange(ref BitReader reader, ref EntityState s)
        {
            if (!reader.ReadBool()) { return; }
            if (reader.ReadBool())
            {
                s.X = (ushort)(s.X + reader.ReadSignedVar());
                s.Z = (ushort)(s.Z + reader.ReadSignedVar());
            }
            if (reader.ReadBool()) { s.Heading = (byte)(s.Heading + reader.ReadSignedVar()); }
            if (!reader.ReadBool()) { return; }
            s.Hp = (byte)reader.Read(8);
            if (reader.ReadBool()) { s.Flags = (byte)reader.Read(8); }
            if (reader.ReadBool()) { s.Extra = (byte)reader.Read(8); }
            if (reader.ReadBool()) { s.Owner = (ushort)reader.ReadVar(); s.Kind = (byte)reader.Read(8); }
        }

        // Both lists are sorted, so one pass keeps the result sorted
        private void Merge(List<EntityState> result)
        {
            result.Clear();
            int a = 0, b = 0;
            while (a < kept.Count || b < added.Count)
            {
                bool takeKept = b >= added.Count || (a < kept.Count && kept[a].Id < added[b].Id);
                result.Add(takeKept ? kept[a++] : added[b++]);
            }
        }
    }
}
