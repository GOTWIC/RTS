using System;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>All a player knows about one base, including its turrets and (for the owner) its queue.</summary>
    public sealed class BaseView
    {
        public const int QueueSlots = 5;

        public BaseInfo Info;
        public readonly TurretInfo[] Turrets = new TurretInfo[World.TurretSlots];
        public readonly UnitType[] Queue = new UnitType[QueueSlots];

        public bool IsOwnedBy(int faction) => Info.IsExplored && faction != 0 && Info.Owner == faction;

        public void Write(BitWriter w, in Quantizer q)
        {
            w.WriteVar((uint)Info.Index);
            w.WriteBool(Info.IsExplored);
            if (!Info.IsExplored) { return; }
            w.WriteBool(Info.IsVisible);
            w.WriteVar((uint)Info.Owner);
            w.Write((uint)Info.Tier, 4);

            if (Info.IsVisible)
            {
                w.WriteBool(Info.IsConquerable);
                w.WriteBool(Info.IsContested);
                w.WriteVar((uint)Info.CapturingFaction);
                w.Write(Quantizer.Fraction(Info.CaptureProgress), 8);
                for (int i = 0; i < Turrets.Length; i++)
                {
                    ref TurretInfo t = ref Turrets[i];
                    w.Write((uint)t.State, 2);
                    if (t.State == TurretState.Empty) { continue; }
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
            int queued = Math.Min(Info.QueueLength, QueueSlots);
            w.Write((uint)queued, 3);
            for (int i = 0; i < queued; i++) { w.Write((uint)Queue[i], 6); }
            if (queued > 0) { w.Write(Quantizer.Fraction(Info.ProductionProgress), 8); }
        }

        /// <summary>Reads into the entry of the array that the message names. Position is fixed and kept.</summary>
        public static bool TryRead(ref BitReader r, in Quantizer q, BaseView[] bases, out int index)
        {
            index = (int)r.ReadVar();
            if (r.Failed || index < 0 || index >= bases.Length) { return false; }
            BaseView view = bases[index];
            var info = new BaseInfo
            {
                Index = index, Id = EntityId.ForBase(index), Position = view.Info.Position, IsExplored = r.ReadBool()
            };

            Array.Clear(view.Turrets, 0, view.Turrets.Length);
            if (info.IsExplored)
            {
                info.IsVisible = r.ReadBool();
                info.Owner = (int)r.ReadVar();
                info.Tier = (int)r.Read(4);
                if (info.IsVisible)
                {
                    info.IsConquerable = r.ReadBool();
                    info.IsContested = r.ReadBool();
                    info.CapturingFaction = (int)r.ReadVar();
                    info.CaptureProgress = Quantizer.Fraction((byte)r.Read(8));
                    for (int i = 0; i < view.Turrets.Length; i++)
                    {
                        var state = (TurretState)r.Read(2);
                        if (state == TurretState.Empty) { continue; }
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
                    info.QueueLength = (int)r.Read(3);
                    if (info.QueueLength > QueueSlots) { return false; }
                    for (int i = 0; i < info.QueueLength; i++) { view.Queue[i] = (UnitType)r.Read(6); }
                    if (info.QueueLength > 0) { info.ProductionProgress = Quantizer.Fraction((byte)r.Read(8)); }
                }
            }
            view.Info = info;
            return !r.Failed;
        }

        private static void WirePosition(BitWriter w, in Quantizer q, Vec2 p) => Wire.WritePosition(w, q, p);
    }
}
