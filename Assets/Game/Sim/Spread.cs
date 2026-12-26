using System;

namespace Rts.Sim
{
    /// <summary>Even places along a path that a player drew.</summary>
    public static class Spread
    {
        /// <summary>
        /// The first place is the start of the path and the last one its end, with the same distance along the path
        /// between all of them. A single place is at the end.
        /// </summary>
        public static void Along(ReadOnlySpan<Vec2> path, Span<Vec2> places)
        {
            float length = 0f;
            for (int k = 1; k < path.Length; k++) length += Vec2.Distance(path[k - 1], path[k]);
            int segment = 1;
            float before = 0f;
            for (int n = 0; n < places.Length; n++)
            {
                float along = places.Length == 1 ? length : length * n / (places.Length - 1);
                while (segment < path.Length - 1 && before + Vec2.Distance(path[segment - 1], path[segment]) < along)
                {
                    before += Vec2.Distance(path[segment - 1], path[segment]);
                    segment++;
                }
                Vec2 from = path[segment - 1], step = path[segment] - from;
                float size = step.Length;
                places[n] = size > 1e-4f ? from + step * SimMath.Clamp((along - before) / size, 0f, 1f) : from;
            }
        }
    }
}
