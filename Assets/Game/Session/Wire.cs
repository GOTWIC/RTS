using System;
using System.Text;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>
    /// Reads and writes game types. Readers get untrusted input: they never throw on bad data, they leave
    /// the reader in its failed state instead.
    /// </summary>
    public static class Wire
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, false);

        public static void WriteFloat(BitWriter w, float value) => w.Write((uint)BitConverter.SingleToInt32Bits(value), 32);

        public static float ReadFloat(ref BitReader r) => BitConverter.Int32BitsToSingle((int)r.Read(32));

        public static void WriteString(BitWriter w, string value)
        {
            byte[] bytes = Utf8.GetBytes(value ?? "");
            int count = Math.Min(bytes.Length, 1023);
            // Never cut a character in half
            while (count < bytes.Length && count > 0 && (bytes[count] & 0xC0) == 0x80) { count--; }
            w.Write((uint)count, 10);
            for (int i = 0; i < count; i++) { w.Write(bytes[i], 8); }
        }

        public static string ReadString(ref BitReader r)
        {
            int count = (int)r.Read(10);
            if (r.Failed || count * 8L > r.BitsLeft)
            {
                r.Read(32);
                while (!r.Failed) { r.Read(32); }
                return "";
            }
            var bytes = new byte[count];
            for (int i = 0; i < count; i++) { bytes[i] = (byte)r.Read(8); }
            return Utf8.GetString(bytes);
        }

        public static void WritePosition(BitWriter w, in Quantizer q, Vec2 p)
        {
            w.Write(q.Position(p.X), 16);
            w.Write(q.Position(p.Z), 16);
        }

        public static Vec2 ReadPosition(ref BitReader r, in Quantizer q)
        {
            float x = q.Position((ushort)r.Read(16));
            float z = q.Position((ushort)r.Read(16));
            return new Vec2(x, z);
        }

        // Commands -----------------------------------------------------------------------------

        public static void WriteCommand(BitWriter w, in Command c)
        {
            w.Write((uint)c.Type, 5);
            w.WriteBool(c.Queued);
            bool forUnits = c.Type >= CommandType.Move && c.Type <= CommandType.OpenWormhole;
            if (forUnits)
            {
                w.WriteVar((uint)c.UnitCount);
                for (int i = 0; i < c.UnitCount; i++) { w.Write(c.Units[i].Value, 32); }
                w.Write(c.Target.Value, 32);
            }
            else
            {
                w.WriteSignedVar(c.BaseIndex);
                w.WriteSignedVar(c.Slot);
                w.WriteSignedVar(c.ItemType);
            }
            WriteFloat(w, c.Position.X);
            WriteFloat(w, c.Position.Z);
            if (!forUnits) { return; }
            w.WriteVar((uint)c.PathCount);
            for (int i = 0; i < c.PathCount; i++) { WriteFloat(w, c.Path[i].X); WriteFloat(w, c.Path[i].Z); }
        }

        /// <summary>Checks only the format. World.Submit checks whether the command makes sense and is allowed.</summary>
        public static bool TryReadCommand(ref BitReader r, int maxUnits, out Command c)
        {
            c = new Command { Type = (CommandType)r.Read(5), Queued = r.ReadBool() };
            bool forUnits = c.Type >= CommandType.Move && c.Type <= CommandType.OpenWormhole;
            if (forUnits)
            {
                uint count = r.ReadVar();
                // Check before allocating: the count is whatever the client claims
                if (r.Failed || count > maxUnits || count * 32L > r.BitsLeft) { return false; }
                c.Units = new EntityId[count];
                c.UnitCount = (int)count;
                for (int i = 0; i < c.UnitCount; i++) { c.Units[i] = new EntityId(r.Read(32)); }
                c.Target = new EntityId(r.Read(32));
            }
            else
            {
                c.BaseIndex = r.ReadSignedVar();
                c.Slot = r.ReadSignedVar();
                c.ItemType = r.ReadSignedVar();
            }
            c.Position = new Vec2(ReadFloat(ref r), ReadFloat(ref r));
            if (!forUnits) { return !r.Failed; }
            uint points = r.ReadVar();
            if (r.Failed || points > World.MaxPathPoints || points * 64L > r.BitsLeft) { return false; }
            if (points > 0) { c.Path = new Vec2[points]; }
            c.PathCount = (int)points;
            for (int i = 0; i < c.PathCount; i++) { c.Path[i] = new Vec2(ReadFloat(ref r), ReadFloat(ref r)); }
            return !r.Failed;
        }

        // Events -------------------------------------------------------------------------------

        public static void WriteEvent(BitWriter w, in Quantizer q, in SimEvent e)
        {
            w.Write((uint)e.Type, 5);
            w.Write((uint)e.Reason, 5);
            w.WriteVar(e.Faction);
            w.WriteVar(e.OtherFaction);
            w.WriteSignedVar(e.Item);
            w.WriteBool(!e.Source.IsNone);
            if (!e.Source.IsNone) { w.Write(e.Source.Value, 32); }
            w.WriteBool(!e.Target.IsNone);
            if (!e.Target.IsNone) { w.Write(e.Target.Value, 32); }
            WritePosition(w, q, e.Position);
            bool aimed = IsAimed(e.Type);
            if (aimed) { WritePosition(w, q, e.TargetPosition); }
            w.WriteVar((uint)Math.Max(0, Math.Min(1 << 20, (int)Math.Round(e.Value))));
        }

        public static SimEvent ReadEvent(ref BitReader r, in Quantizer q)
        {
            var e = new SimEvent
            {
                Type = (SimEventType)r.Read(5),
                Reason = (RejectReason)r.Read(5),
                Faction = (ushort)r.ReadVar(),
                OtherFaction = (ushort)r.ReadVar(),
                Item = r.ReadSignedVar()
            };
            if (r.ReadBool()) { e.Source = new EntityId(r.Read(32)); }
            if (r.ReadBool()) { e.Target = new EntityId(r.Read(32)); }
            e.Position = ReadPosition(ref r, q);
            if (IsAimed(e.Type)) { e.TargetPosition = ReadPosition(ref r, q); }
            e.Value = r.ReadVar();
            return e;
        }

        /// <summary>Only matters at the moment it happens, so it is not worth resending.</summary>
        public static bool IsEffect(SimEventType type) =>
            type == SimEventType.ShotFired || type == SimEventType.Hit || type == SimEventType.Explosion || type == SimEventType.Repairing;

        private static bool IsAimed(SimEventType type) => 
            type == SimEventType.ShotFired || type == SimEventType.Repairing || type == SimEventType.WormholeOpened || type == SimEventType.UnitWarped;

        // Economy ------------------------------------------------------------------------------

        public static void WriteFaction(BitWriter w, in FactionInfo f)
        {
            w.WriteVar((uint)f.Id);
            w.Write((uint)f.State, 2);
            w.Write((uint)f.Controller, 2);
            WriteFloat(w, f.Metal);
            WriteFloat(w, f.Energy);
            WriteFloat(w, f.MetalPerSecond);
            WriteFloat(w, f.EnergyPerSecond);
            // Few ever have a void base
            bool hasVoid = f.VoidStorage > 0 || f.Void > 0f;
            w.WriteBool(hasVoid);
            if (hasVoid)
            {
                WriteFloat(w, f.Void);
                WriteFloat(w, f.VoidPerSecond);
                w.WriteSignedVar(f.VoidStorage);
                WriteFloat(w, f.WormholePrice);
            }
            w.WriteSignedVar(f.MetalStorage);
            w.WriteSignedVar(f.EnergyStorage);
            w.WriteSignedVar(f.Population);
            w.WriteSignedVar(f.PopulationQueued);
            w.WriteSignedVar(f.PopulationCap);
            w.WriteSignedVar(f.BaseCount);
            w.WriteSignedVar(f.UnitCount);
            w.WriteSignedVar(f.ConquerorCount);
            FactionStats s = f.Stats;
            w.WriteSignedVar(s.UnitsBuilt);
            w.WriteSignedVar(s.UnitsLost);
            w.WriteSignedVar(s.UnitsKilled);
            w.WriteSignedVar(s.TurretsBuilt);
            w.WriteSignedVar(s.TurretsLost);
            w.WriteSignedVar(s.TurretsDestroyed);
            w.WriteSignedVar(s.BasesCaptured);
            w.WriteSignedVar(s.BasesLost);
            WriteFloat(w, s.DamageDealt);
            WriteFloat(w, s.DamageTaken);
            WriteFloat(w, s.DamageRepaired);
            WriteFloat(w, s.MetalEarned);
            WriteFloat(w, s.EnergyEarned);
            w.WriteSignedVar((int)MathF.Round(s.MetalSpent));
            w.WriteSignedVar((int)MathF.Round(s.EnergySpent));
        }

        public static FactionInfo ReadFaction(ref BitReader r)
        {
            var f = new FactionInfo
            {
                Id = (int)r.ReadVar(),
                State = (FactionState)r.Read(2),
                Controller = (FactionController)r.Read(2),
                Metal = ReadFloat(ref r),
                Energy = ReadFloat(ref r),
                MetalPerSecond = ReadFloat(ref r),
                EnergyPerSecond = ReadFloat(ref r)
            };
            if (r.ReadBool())
            {
                f.Void = ReadFloat(ref r);
                f.VoidPerSecond = ReadFloat(ref r);
                f.VoidStorage = r.ReadSignedVar();
                f.WormholePrice = ReadFloat(ref r);
            }
            f.MetalStorage = r.ReadSignedVar();
            f.EnergyStorage = r.ReadSignedVar();
            f.Population = r.ReadSignedVar();
            f.PopulationQueued = r.ReadSignedVar();
            f.PopulationCap = r.ReadSignedVar();
            f.BaseCount = r.ReadSignedVar();
            f.UnitCount = r.ReadSignedVar();
            f.ConquerorCount = r.ReadSignedVar();
            f.Stats = new FactionStats
            {
                UnitsBuilt = r.ReadSignedVar(),
                UnitsLost = r.ReadSignedVar(),
                UnitsKilled = r.ReadSignedVar(),
                TurretsBuilt = r.ReadSignedVar(),
                TurretsLost = r.ReadSignedVar(),
                TurretsDestroyed = r.ReadSignedVar(),
                BasesCaptured = r.ReadSignedVar(),
                BasesLost = r.ReadSignedVar(),
                DamageDealt = ReadFloat(ref r),
                DamageTaken = ReadFloat(ref r),
                DamageRepaired = ReadFloat(ref r),
                MetalEarned = ReadFloat(ref r),
                EnergyEarned = ReadFloat(ref r),
                MetalSpent = r.ReadSignedVar(),
                EnergySpent = r.ReadSignedVar()
            };
            return f;
        }
    }
}
