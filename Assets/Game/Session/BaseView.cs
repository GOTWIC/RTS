using System;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>All a player knows about one base, including its turrets and (for the owner) its queue.</summary>
    public sealed class BaseView
    {
        public BaseInfo Info;
        public readonly TurretInfo[] Turrets = new TurretInfo[World.TurretSlots];
        /// <summary>What it builds next, <see cref="BaseInfo.QueueTypes"/> entries.</summary>
        public readonly QueueEntry[] Queue = new QueueEntry[World.QueueTypes];

        public bool IsOwnedBy(int faction) => Info.IsExplored && faction != 0 && Info.Owner == faction;

        /// <summary>Ships of a type that wait or are being built here.</summary>
        public int Queued(UnitType type)
        {
            for (int i = 0; i < Info.QueueTypes; i++) { if (Queue[i].Type == type) { return Queue[i].Count; } }
            return 0;
        }

        public void Write(BitWriter w, in Quantizer q)
        {
            w.WriteVar((uint)Info.Index);
            w.WriteBool(Info.IsExplored);
            if (!Info.IsExplored) { return; }
            w.WriteBool(Info.IsVisible);
            w.WriteVar((uint)Info.Owner);
            w.Write((uint)Info.Tier, 4);
            w.WriteBool(Info.IsHome);
            if (Info.IsHome) { w.WriteBool(Info.IsSafe); }
            w.Write(Info.Levels, World.StructureCount * BaseInfo.LevelBits);

            if (Info.IsVisible)
            {
                w.WriteBool(Info.IsConquerable);
                w.WriteBool(Info.IsContested);
                w.WriteVar((uint)Info.CapturingFaction);
                w.Write(Quantizer.Fraction(Info.CaptureProgress), 8);
                // Times as the tick they end at: a countdown would make the base change every tick
                WriteTime(w, Info.ProtectedUntil);
                WriteTime(w, Info.ShieldDownUntil);
                w.WriteVar((uint)MathF.Ceiling(MathF.Max(0, Info.ShieldHp)));
                if (Info.IsHome) { w.WriteVar((uint)MathF.Ceiling(MathF.Max(0, Info.HullHp))); }
                w.WriteBool(Info.IsBuilding);
                if (Info.IsBuilding)
                {
                    w.Write((uint)Info.Building, 6);
                    w.Write(Quantizer.Fraction(Info.ProductionProgress), 8);
                }
                for (int i = 0; i < Turrets.Length; i++)
                {
                    ref TurretInfo t = ref Turrets[i];
                    w.Write((uint)t.State, 2);
                    if (t.State == TurretState.Empty) { WriteTime(w, t.BlockedUntil); continue; }
                    w.Write(t.Id.Value, 32);
                    w.Write((uint)t.Type, 6);
                    WirePosition(w, q, t.Position);
                    w.Write(Quantizer.Angle(MathF.Atan2(t.Facing.X, t.Facing.Z)), 8);
                    w.WriteVar((uint)MathF.Ceiling(MathF.Max(0, t.Hp)));
                    w.WriteVar((uint)MathF.Ceiling(MathF.Max(0, t.MaxHp)));
                    w.Write(Quantizer.Fraction(t.Progress), 8);
                }
            }

            w.WriteBool(Info.HasPrivateInfo);
            if (!Info.HasPrivateInfo) { return; }
            w.WriteBool(Info.HasRally);
            if (Info.HasRally) { WirePosition(w, q, Info.RallyPoint); }
            WirePosition(w, q, Info.SpawnPoint);
            w.WriteBool(Info.IsUpgrading);
            if (Info.IsUpgrading) { w.Write(Quantizer.Fraction(Info.UpgradeProgress), 8); }
            w.Write(Info.StructuresUpgrading, World.StructureCount);
            for (int i = 0; i < World.StructureCount; i++)
            {
                if (Info.IsUpgradingStructure((StructureType)i)) { w.Write(Quantizer.Fraction(Info.StructureProgress[(StructureType)i]), 8); }
            }
            w.WriteVar((uint)Info.QueueTypes);
            for (int i = 0; i < Info.QueueTypes; i++)
            {
                w.Write((uint)Queue[i].Type, 6);
                w.WriteVar((uint)Queue[i].Count);
            }
        }

        private static void WriteTime(BitWriter w, int tick)
        {
            w.WriteBool(tick > 0);
            if (tick > 0) { w.WriteVar((uint)tick); }
        }

        private static int ReadTime(ref BitReader r) => r.ReadBool() ? (int)Math.Min(r.ReadVar(), int.MaxValue) : 0;

        /// <summary>Reads into the entry of the array that the message names. Position and kind are fixed and kept.</summary>
        public static bool TryRead(ref BitReader r, in Quantizer q, BaseView[] bases, out int index)
        {
            index = (int)r.ReadVar();
            if (r.Failed || index < 0 || index >= bases.Length) { return false; }
            BaseView view = bases[index];
            var info = new BaseInfo
            {
                Index = index, Id = EntityId.ForBase(index), Position = view.Info.Position, Kind = view.Info.Kind, IsExplored = r.ReadBool()
            };

            Array.Clear(view.Turrets, 0, view.Turrets.Length);
            if (info.IsExplored)
            {
                info.IsVisible = r.ReadBool();
                info.Owner = (int)r.ReadVar();
                info.Tier = (int)r.Read(4);
                info.IsHome = r.ReadBool();
                info.IsSafe = info.IsHome && r.ReadBool();
                info.Levels = r.Read(World.StructureCount * BaseInfo.LevelBits);
                if (info.IsVisible)
                {
                    info.IsConquerable = r.ReadBool();
                    info.IsContested = r.ReadBool();
                    info.CapturingFaction = (int)r.ReadVar();
                    info.CaptureProgress = Quantizer.Fraction((byte)r.Read(8));
                    info.ProtectedUntil = ReadTime(ref r);
                    info.ShieldDownUntil = ReadTime(ref r);
                    info.ShieldHp = r.ReadVar();
                    if (info.IsHome) { info.HullHp = r.ReadVar(); }
                    info.IsBuilding = r.ReadBool();
                    if (info.IsBuilding)
                    {
                        info.Building = (UnitType)r.Read(6);
                        info.ProductionProgress = Quantizer.Fraction((byte)r.Read(8));
                    }
                    for (int i = 0; i < view.Turrets.Length; i++)
                    {
                        var state = (TurretState)r.Read(2);
                        if (state == TurretState.Empty) { view.Turrets[i] = new TurretInfo { BlockedUntil = ReadTime(ref r) }; continue; }
                        var t = new TurretInfo
                        {
                            State = state,
                            Id = new EntityId(r.Read(32)),
                            Type = (TurretType)r.Read(6),
                            Position = Wire.ReadPosition(ref r, q)
                        };
                        float yaw = Quantizer.Angle((byte)r.Read(8));
                        t.Facing = new Vec2(MathF.Sin(yaw), MathF.Cos(yaw));
                        t.Hp = r.ReadVar();
                        t.MaxHp = r.ReadVar();
                        t.Progress = Quantizer.Fraction((byte)r.Read(8));
                        view.Turrets[i] = t;
                        info.TurretCount++;
                    }
                }

                info.HasPrivateInfo = r.ReadBool();
                if (info.HasPrivateInfo)
                {
                    info.HasRally = r.ReadBool();
                    if (info.HasRally) { info.RallyPoint = Wire.ReadPosition(ref r, q); }
                    info.SpawnPoint = Wire.ReadPosition(ref r, q);
                    info.IsUpgrading = r.ReadBool();
                    if (info.IsUpgrading) { info.UpgradeProgress = Quantizer.Fraction((byte)r.Read(8)); }
                    info.StructuresUpgrading = (byte)r.Read(World.StructureCount);
                    for (int i = 0; i < World.StructureCount; i++)
                    {
                        if (info.IsUpgradingStructure((StructureType)i)) { info.StructureProgress[(StructureType)i] = Quantizer.Fraction((byte)r.Read(8)); }
                    }
                    uint types = r.ReadVar();
                    if (types > World.QueueTypes) { return false; }
                    info.QueueTypes = (int)types;
                    for (int i = 0; i < info.QueueTypes; i++)
                    {
                        view.Queue[i] = new QueueEntry((UnitType)r.Read(6), (int)Math.Min(r.ReadVar(), World.MaxQueued));
                        info.QueueLength += view.Queue[i].Count;
                    }
                }
            }
            view.Info = info;
            return !r.Failed;
        }

        private static void WirePosition(BitWriter w, in Quantizer q, Vec2 p) => Wire.WritePosition(w, q, p);
    }
}
