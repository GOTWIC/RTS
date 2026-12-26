using System;

namespace Rts.Protocol
{
    /// <summary>One entity as sent over the network. All fields are already quantized, so both sides hold identical values.</summary>
    public struct EntityState : IEquatable<EntityState>
    {
        public uint Id;
        public byte Kind;
        public ushort Owner;
        public ushort X;
        public ushort Z;
        public byte Heading;
        public byte Hp;
        public byte Flags;
        /// <summary>What only some kinds have, such as the state of a shield.</summary>
        public byte Extra;

        public bool Equals(EntityState o) =>
            Id == o.Id && Kind == o.Kind && Owner == o.Owner && X == o.X && Z == o.Z &&
            Heading == o.Heading && Hp == o.Hp && Flags == o.Flags && Extra == o.Extra;

        public override bool Equals(object obj) => obj is EntityState other && Equals(other);
        public override int GetHashCode() => (int)Id;
    }

    /// <summary>Converts between world values and their network form.</summary>
    public readonly struct Quantizer
    {
        private const float Tau = 6.28318530718f;
        private readonly float halfSize;

        /// <param name="mapHalfSize">Half the map's side. Positions keep a precision of size / 65535.</param>
        public Quantizer(float mapHalfSize) { halfSize = mapHalfSize; }

        public ushort Position(float value) => (ushort)Math.Round(Clamp01((value + halfSize) / (2f * halfSize)) * 65535f);
        public float Position(ushort value) => value / 65535f * 2f * halfSize - halfSize;

        public static byte Angle(float radians)
        {
            float turns = radians / Tau;
            return (byte)((int)Math.Round((turns - (float)Math.Floor(turns)) * 256f) & 255);
        }

        public static float Angle(byte value) => value / 256f * Tau;

        /// <summary>Anything alive stays above zero, so a client never shows a living unit as dead.</summary>
        public static byte Fraction(float value)
        {
            float clamped = Clamp01(value);
            return clamped <= 0f ? (byte)0 : (byte)Math.Max(1, (int)Math.Round(clamped * 255f));
        }

        public static float Fraction(byte value) => value / 255f;

        // NaN fails both comparisons and becomes 0
        private static float Clamp01(float value) => value >= 1f ? 1f : value > 0f ? value : 0f;
    }
}
