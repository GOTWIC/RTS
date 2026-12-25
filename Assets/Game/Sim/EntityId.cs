using System;

namespace Rts.Sim
{
    public enum EntityKind : byte
    {
        Unit = 0,
        Base = 1,
        Turret = 2,
        Projectile = 3
    }

    /// <summary>
    /// Stable handle to something in the world. Packs a 16-bit slot index, a 14-bit generation and a 2-bit kind
    /// into one uint, so it can be sent over the network as is. The generation changes when a slot is reused,
    /// so a stale id never resolves to a newer entity. <c>default</c> is <see cref="None"/>.
    /// </summary>
    public readonly struct EntityId : IEquatable<EntityId>
    {
        internal const int MaxIndex = 0xFFFF;
        internal const int MaxGeneration = 0x3FFF;

        public readonly uint Value;

        public EntityId(uint value)
        {
            Value = value;
        }

        internal EntityId(EntityKind kind, int index, int generation)
        {
            Value = (uint)index | ((uint)generation << 16) | ((uint)kind << 30);
        }

        public static EntityId None => default;

        /// <summary>Bases never die, so their id follows from their index.</summary>
        public static EntityId ForBase(int baseIndex) =>
            baseIndex < 0 || baseIndex > MaxIndex ? None : new EntityId(EntityKind.Base, baseIndex, 1);

        public int Index => (int)(Value & 0xFFFF);
        public int Generation => (int)((Value >> 16) & 0x3FFF);
        public EntityKind Kind => (EntityKind)(Value >> 30);

        // Generation 0 is never handed out, so every id with it (not only default) counts as none.
        public bool IsNone => Generation == 0;

        internal static ushort NextGeneration(ushort generation) =>
            generation >= MaxGeneration ? (ushort)1 : (ushort)(generation + 1);

        public bool Equals(EntityId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is EntityId other && Value == other.Value;
        public override int GetHashCode() => (int)Value;
        public static bool operator ==(EntityId a, EntityId b) => a.Value == b.Value;
        public static bool operator !=(EntityId a, EntityId b) => a.Value != b.Value;
        public override string ToString() => IsNone ? "None" : $"{Kind}#{Index}:{Generation}";
    }
}
