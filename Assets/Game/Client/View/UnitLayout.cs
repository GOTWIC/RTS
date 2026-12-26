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
                case UnitType.Scout: return 3.5f + spread * 3.5f;
                case UnitType.Fighter:
                case UnitType.VoidFighter: return 2.5f + spread * 2.5f;
                // Craft fly over the large hulls that they start from and attack
                case UnitType.Interceptor: return 9f + spread * 5f;
                case UnitType.HeavyFighter: return 8f + spread * 3f;
                default: return 1f + spread * 1.2f;
            }
        }

        /// <summary>Engine flame: number of nozzles and their width, in world units.</summary>
        public static void Engines(int type, out int nozzles, out float spacing, out float width)
        {
            switch ((UnitType)type)
            {
                case UnitType.Scout: nozzles = 1; spacing = 0f; width = 0.4f; break;
                case UnitType.Fighter: nozzles = 2; spacing = 0.8f; width = 0.4f; break;
                case UnitType.Frigate: nozzles = 3; spacing = 1.2f; width = 0.6f; break;
                case UnitType.Artillery: nozzles = 2; spacing = 1.4f; width = 0.55f; break;
                case UnitType.Conqueror: nozzles = 2; spacing = 2f; width = 0.7f; break;
                case UnitType.Dreadnought:
                case UnitType.SuperDreadnought: nozzles = 4; spacing = 4f; width = 1.9f; break;
                case UnitType.Carrier:
                case UnitType.HeavyCarrier: nozzles = 4; spacing = 4.5f; width = 1.8f; break;
                case UnitType.VoidDestroyer: nozzles = 3; spacing = 1.6f; width = 0.75f; break;
                case UnitType.HeavyFighter: nozzles = 2; spacing = 1.2f; width = 0.5f; break;
                case UnitType.Interceptor: nozzles = 1; spacing = 0f; width = 0.32f; break;
                default: nozzles = 2; spacing = 1.2f; width = 0.45f; break;
            }
        }

        /// <summary>Built with void technology: glows violet instead of blue.</summary>
        public static bool IsVoid(int type) =>
            (UnitType)type == UnitType.Wormhole || (UnitType)type == UnitType.VoidFighter || (UnitType)type == UnitType.VoidArtillery || (UnitType)type == UnitType.VoidDestroyer;

        /// <summary>Draws the flames of all engines of a ship.</summary>
        public static void Flames(Particles particles, Model model, int type, Vector3 position, Quaternion rotation, float speed, float seed, float scale = 1f)
        {
            if (model == null || model.Engines.Length == 0) { return; }
            Engines(type, out int nozzles, out float spacing, out float width);
            // Our own models know where every nozzle is; for the others the row of nozzles is a guess
            bool exact = model.Engines.Length > 1;
            if (exact) { nozzles = model.Engines.Length; }
            width *= scale;
            Vector3 back = rotation * Vector3.back;
            float length = width * Mathf.Lerp(1.4f, 5.5f, speed);
            Color color = IsVoid(type) ? new Color(0.5f, 0.2f, 1f) : new Color(0.3f, 0.55f, 1f);
            color.a = Mathf.Lerp(0.35f, 1.3f, speed);
            for (int n = 0; n < nozzles; n++)
            {
                Vector3 nozzle = exact ? model.Engines[n] : model.Engines[0] + Vector3.right * ((n - (nozzles - 1) * 0.5f) * spacing);
                particles.AddNow(EffectKind.Exhaust, position + rotation * nozzle * scale + back * (length - 0.15f * scale), -back, new Vector2(width, length), color, 0f, seed);
            }
        }
    }
}
