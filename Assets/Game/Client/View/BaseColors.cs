using Rts.Session;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// The colour of a base tells whose it is to the one who plays: green for the own ones, blue for the clan, red for
    /// enemies. Home bases have a double ring. Ships keep the colour of their player.
    /// </summary>
    public static class BaseColors
    {
        public static readonly Color Own = new Color(0.22f, 0.88f, 0.36f), Clan = new Color(0.18f, 0.5f, 1f), Enemy = new Color(1f, 0.2f, 0.16f);

        /// <param name="player">The colour of its owner, for neutral bases and for those who only watch.</param>
        public static Color Of(ClientGame game, in BaseInfo info, Color player) => Of(game, info.Owner, player);

        public static Color Of(ClientGame game, int owner, Color player)
        {
            if (owner == 0 || game.Faction == 0) { return player; }
            return owner == game.Faction ? Own : game.AreAllied(owner, game.Faction) ? Clan : Enemy;
        }

        /// <summary>The ring around a base in the fog of war. Only its kind is known.</summary>
        public static void HiddenRing(MapMarkers markers, BaseKind kind, Vector3 place, float radius, float thick, bool hovered)
        {
            Color color = kind == BaseKind.Standard ? new Color(0.6f, 0.66f, 0.72f) : Color.Lerp(BaseLayout.ColorOf(kind), new Color(0.5f, 0.55f, 0.6f), 0.35f);
            color.a = hovered ? 0.75f : kind == BaseKind.Standard ? 0.35f : 0.5f;
            markers.Ring(place, radius, thick, color);
        }

        /// <summary>The ring around a base, two of them around a home base.</summary>
        public static void Rings(MapMarkers markers, in BaseInfo info, Vector3 place, float radius, float thick, Color team, float alpha)
        {
            markers.Ring(place, radius, thick, new Color(team.r, team.g, team.b, info.IsHome ? 0.95f : alpha));
            if (info.IsHome) { markers.Ring(place, radius + 3f + thick * 2f, thick, new Color(team.r, team.g, team.b, 0.95f)); }
        }
    }
}
