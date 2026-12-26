using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>What the kinds of bases look like on the map.</summary>
    public static class BaseLayout
    {
        /// <summary>The way in which new ships leave.</summary>
        public static readonly Vector3 Exit = new Vector3(World.PadDirection.X, 0f, World.PadDirection.Z);
        public static readonly Quaternion ExitFacing = Quaternion.LookRotation(Exit);

        /// <summary>Where ships are built, seen from the middle of the base.</summary>
        public static Vector3 Pad(GameData data, BaseKind kind) => data.BaseKinds[(int)kind].HangarInside ? Vector3.zero : Exit * data.RingOf(kind);

        /// <summary>Half the extent of its shield along each axis.</summary>
        public static Vector3 Bubble(GameData data, BaseKind kind)
        {
            float radius = data.RadiusOf(kind) + 5f;
            return new Vector3(radius, radius * 0.62f, radius);
        }

        /// <summary>The same for the shield of a ship.</summary>
        public static Vector3 Bubble(ShipShieldDef shield) => new Vector3(shield.Radius, shield.Radius * 0.62f, shield.Radius);

        /// <summary>Marks special bases on the map, whoever owns them.</summary>
        public static Color ColorOf(BaseKind kind)
        {
            switch (kind)
            {
                case BaseKind.Capital: return new Color(1f, 0.72f, 0.28f);
                case BaseKind.Void: return new Color(0.62f, 0.36f, 1f);
                case BaseKind.Support: return new Color(0.4f, 0.95f, 0.75f);
                default: return new Color(0.6f, 0.65f, 0.75f);
            }
        }
    }
}
