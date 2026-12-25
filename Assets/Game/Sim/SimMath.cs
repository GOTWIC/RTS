using System;

namespace Rts.Sim
{
    /// <summary>A point or direction on the flat map plane. Maps to Unity's (x, 0, z).</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public readonly float X;
        public readonly float Z;

        public Vec2(float x, float z)
        {
            X = x;
            Z = z;
        }

        public static Vec2 Zero => default;

        public float LengthSquared => X * X + Z * Z;
        public float Length => MathF.Sqrt(X * X + Z * Z);

        /// <summary>False if either component is NaN or infinite.</summary>
        public bool IsFinite => SimMath.IsFinite(X) && SimMath.IsFinite(Z);

        /// <summary>Unit-length copy, or <paramref name="fallback"/> when the vector is (nearly) zero.</summary>
        public Vec2 NormalizedOr(Vec2 fallback)
        {
            float lengthSquared = X * X + Z * Z;
            if (lengthSquared < 1e-10f) return fallback;
            float inverse = 1f / MathF.Sqrt(lengthSquared);
            return new Vec2(X * inverse, Z * inverse);
        }

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;

        /// <summary>Positive when <paramref name="b"/> is counter-clockwise of <paramref name="a"/> (x right, z up).</summary>
        public static float Cross(Vec2 a, Vec2 b) => a.X * b.Z - a.Z * b.X;

        public static float DistanceSquared(Vec2 a, Vec2 b)
        {
            float x = a.X - b.X, z = a.Z - b.Z;
            return x * x + z * z;
        }

        public static float Distance(Vec2 a, Vec2 b) => MathF.Sqrt(DistanceSquared(a, b));

        /// <summary>Rotates counter-clockwise by the angle whose cosine and sine are given.</summary>
        public Vec2 Rotated(float cos, float sin) => new Vec2(X * cos - Z * sin, X * sin + Z * cos);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator -(Vec2 a) => new Vec2(-a.X, -a.Z);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Z * s);
        public static bool operator ==(Vec2 a, Vec2 b) => a.X == b.X && a.Z == b.Z;
        public static bool operator !=(Vec2 a, Vec2 b) => !(a == b);

        public bool Equals(Vec2 other) => this == other;
        public override bool Equals(object obj) => obj is Vec2 other && this == other;
        public override int GetHashCode() => unchecked(X.GetHashCode() * 397 ^ Z.GetHashCode());
        public override string ToString() => $"({X:0.##}, {Z:0.##})";
    }

    /// <summary>Axis-aligned rectangle, inclusive on all sides.</summary>
    public readonly struct Rect2
    {
        public readonly Vec2 Min;
        public readonly Vec2 Max;

        public Rect2(Vec2 min, Vec2 max)
        {
            Min = min;
            Max = max;
        }

        public bool Contains(Vec2 p) => p.X >= Min.X && p.X <= Max.X && p.Z >= Min.Z && p.Z <= Max.Z;
    }

    internal static class SimMath
    {
        public const float DegToRad = MathF.PI / 180f;

        // float.IsFinite compiles to a bit test, so this stays cheap in validation loops.
        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }

    /// <summary>PCG32. Small, fast, seedable, and its whole state is two numbers, so it saves and hashes easily.</summary>
    public struct SimRandom
    {
        internal ulong State;
        internal ulong Increment;

        public SimRandom(ulong seed, ulong stream = 1)
        {
            State = 0;
            Increment = (stream << 1) | 1;
            NextUInt();
            State = unchecked(State + seed);
            NextUInt();
        }

        public uint NextUInt()
        {
            unchecked
            {
                ulong old = State;
                State = old * 6364136223846793005UL + Increment;
                uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
                int rotation = (int)(old >> 59);
                return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
            }
        }

        /// <summary>Uniform in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Uniform in [0, exclusiveMax). Returns 0 when exclusiveMax is not positive.</summary>
        public int NextInt(int exclusiveMax) =>
            exclusiveMax <= 0 ? 0 : (int)(((ulong)NextUInt() * (ulong)exclusiveMax) >> 32);

        /// <summary>Uniform point inside a circle of the given radius.</summary>
        public Vec2 InCircle(float radius)
        {
            for (int i = 0; i < 16; i++)
            {
                float x = NextFloat() * 2f - 1f, z = NextFloat() * 2f - 1f;
                if (x * x + z * z <= 1f) return new Vec2(x * radius, z * radius);
            }
            return default;
        }
    }
}
