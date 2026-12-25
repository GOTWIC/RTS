using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>The simulation is flat. A little height per unit keeps fleets from looking like cut-outs on a table.</summary>
    public static class UnitLayout
    {
        public static float Height(int type, uint id)
        {
            float spread = (id * 2654435761u >> 16 & 255) / 255f - 0.5f;
            switch ((UnitType)type)
            {
                case UnitType.Scout: return 5f + spread * 5f;
                case UnitType.Fighter: return 3.5f + spread * 4f;
                default: return spread * 2f;
            }
        }

        /// <summary>Engine flame: number of nozzles and their width, in world units.</summary>
        public static void Engines(int type, out int nozzles, out float spacing, out float width)
        {
            switch ((UnitType)type)
            {
                case UnitType.Scout: nozzles = 1; spacing = 0f; width = 0.75f; break;
                case UnitType.Fighter: nozzles = 2; spacing = 1.6f; width = 0.75f; break;
                case UnitType.Frigate: nozzles = 3; spacing = 2.4f; width = 1.15f; break;
                case UnitType.Artillery: nozzles = 2; spacing = 2.8f; width = 1.1f; break;
                case UnitType.Conqueror: nozzles = 2; spacing = 4f; width = 1.4f; break;
                default: nozzles = 2; spacing = 2.4f; width = 0.9f; break;
            }
        }
    }
}
