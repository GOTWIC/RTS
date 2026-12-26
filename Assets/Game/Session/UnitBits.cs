using System;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>How the small state of a unit is packed into the two spare bytes of a snapshot entry.</summary>
    public static class UnitBits
    {
        private const byte OrderMask = 15, TargetBit = 16, DisabledBit = 32, CloakedBit = 64;

        /// <summary>The order and the target are only there for the owner, whose interface shows them.</summary>
        internal static byte Flags(in UnitInfo u) =>
            (byte)((u.HasOrders ? (int)u.Order | (u.Target.IsNone ? 0 : TargetBit) : 0) | (u.IsDisabled ? DisabledBit : 0) | (u.IsCloaked ? CloakedBit : 0));

        internal static byte Extra(UnitDef def, in UnitInfo u)
        {
            if (def.Hangar != null) { return (byte)(Math.Min(15, u.CraftAboard) | Math.Min(15, u.CraftAboard + u.CraftAway) << 4); }
            if (def.Shield != null) { return Quantizer.Fraction(u.ShieldShare); }
            return def.OpensWormholes ? Quantizer.Fraction(u.Readiness) : (byte)0;
        }

        public static OrderType OrderOf(byte flags) => (OrderType)(flags & OrderMask);
        public static bool HasTarget(byte flags) => (flags & TargetBit) != 0;
        public static bool IsDisabled(byte flags) => (flags & DisabledBit) != 0;
        public static bool IsCloaked(byte flags) => (flags & CloakedBit) != 0;

        public static int CraftAboard(byte extra) => extra & 15;
        /// <summary>In the hangar and outside.</summary>
        public static int CraftTotal(byte extra) => extra >> 4;
        /// <summary>Of a shield ship: what is left of the shield, 0 while it is broken.</summary>
        public static float Shield(byte extra) => Quantizer.Fraction(extra);
        /// <summary>Of a wormhole ship: 1 when it can open the next one.</summary>
        public static float Readiness(byte extra) => Quantizer.Fraction(extra);
    }
}
