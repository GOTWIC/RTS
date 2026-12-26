using System;

namespace Rts.Sim
{
    public sealed class MapSettings
    {
        public int BaseCount = 150;
        /// <summary>Smallest distance between base centres. Lowered step by step if the bases do not fit.</summary>
        public float MinBaseSpacing = 608f;
        /// <summary>Distance bases keep from the map edge.</summary>
        public float EdgeMargin = 220f;
        public int AsteroidFields = 70;
        public int AsteroidsPerField = 9;
        public float FieldRadius = 110f;
        public float MinAsteroidRadius = 8f;
        public float MaxAsteroidRadius = 26f;
        /// <summary>Share of neutral bases with the highest tier, and with the tiers in between.</summary>
        public float TopTierShare = 0.1f;
        public float MiddleTierShare = 0.25f;
    }

    /// <summary>
    /// Builds random but fair maps: bases are spread evenly, start bases are as far apart as possible and all tier 1,
    /// and richer neutral bases lie further from every start.
    /// </summary>
    public static class MapGenerator
    {
        /// <summary>Half the side of a map with this many bases, for the default spacing between them.</summary>
        public static float HalfSizeFor(int bases) => MathF.Max(1575f, 5400f * MathF.Sqrt(bases / 150f));

        /// <summary>So many for each player at least: they keep the homes apart, and the map grows with them.</summary>
        public const int BasesPerPlayer = 8;

        public static int BasesFor(int bases, int players) => Math.Max(bases, players * BasesPerPlayer);

        /// <summary>
        /// Same arguments, same map. Makes more bases than asked for if there are more factions than bases. Throws
        /// <see cref="ArgumentException"/> when the bases cannot fit on the map at all.
        /// </summary>
        public static MapDefinition Generate(MapSettings settings, float mapHalfSize, int factionCount, GameData data, ulong seed)
        {
            GameData.Require(settings != null && data != null, "map settings and data are needed");
            GameData.Require(settings.BaseCount >= 0 && settings.AsteroidFields >= 0 && settings.AsteroidsPerField >= 0,
                "map counts must not be negative");
            GameData.Require(settings.MinAsteroidRadius > 0f && settings.MaxAsteroidRadius >= settings.MinAsteroidRadius,
                "asteroid radii are out of order");
            var random = new SimRandom(seed, 77);
            int count = Math.Max(settings.BaseCount, factionCount);
            Vec2[] positions = PlaceBases(settings, mapHalfSize, count, data, ref random);
            int[] starts = ChooseStarts(positions, factionCount, mapHalfSize);

            var bases = new BaseSpawn[count];
            for (int b = 0; b < count; b++) bases[b] = new BaseSpawn(positions[b]);
            // Which faction gets which start is random, so low ids have no advantage.
            for (int f = starts.Length - 1; f > 0; f--)
            {
                int other = random.NextInt(f + 1);
                (starts[f], starts[other]) = (starts[other], starts[f]);
            }
            for (int f = 0; f < starts.Length; f++) bases[starts[f]].Faction = f + 1;
            AssignTiers(settings, bases, starts, data.BaseTiers.Length);
            AssignKinds(bases, starts, data, ref random);

            return new MapDefinition { Bases = bases, Asteroids = PlaceAsteroids(settings, mapHalfSize, bases, data, ref random) };
        }

        // Each base takes the most open of several random valid spots, which spreads them evenly.
        private static Vec2[] PlaceBases(MapSettings settings, float half, int count, GameData data, ref SimRandom random)
        {
            float limit = MathF.Max(half - settings.EdgeMargin, half * 0.5f);
            float smallest = data.CaptureRadius * 2f; // Capture zones must never overlap
            float spacing = MathF.Max(settings.MinBaseSpacing, smallest);
            while (true)
            {
                var positions = new Vec2[count];
                int placed = 0;
                for (; placed < count; placed++)
                {
                    float best = spacing * spacing;
                    bool found = false;
                    for (int tries = 0, valid = 0; tries < 600 && valid < 6; tries++)
                    {
                        var candidate = new Vec2(random.Range(-limit, limit), random.Range(-limit, limit));
                        float nearest = float.MaxValue;
                        for (int k = 0; k < placed; k++)
                            nearest = MathF.Min(nearest, Vec2.DistanceSquared(candidate, positions[k]));
                        if (nearest < best) continue;
                        best = nearest;
                        positions[placed] = candidate;
                        found = true;
                        valid++;
                    }
                    if (!found) break;
                }
                if (placed == count) return positions;
                GameData.Require(spacing > smallest, "the map is too small for its number of bases");
                spacing = MathF.Max(spacing * 0.93f, smallest);
            }
        }

        // Farthest-point selection, then improvement: the start that is closest to another one moves to a better
        // base as long as that helps.
        private static int[] ChooseStarts(Vec2[] positions, int count, float half)
        {
            var starts = new int[count];
            if (count == 0) return starts;
            var used = new bool[positions.Length];

            // Begin in a corner, where the farthest-point rule would end up anyway.
            float bestCorner = float.MaxValue;
            for (int b = 0; b < positions.Length; b++)
            {
                float distance = Vec2.DistanceSquared(positions[b], new Vec2(-half, -half));
                if (distance >= bestCorner) continue;
                bestCorner = distance;
                starts[0] = b;
            }
            used[starts[0]] = true;
            for (int f = 1; f < count; f++)
            {
                starts[f] = MostRemote(positions, used, starts, f, -1, out _);
                used[starts[f]] = true;
            }

            for (int round = 0; round < count * 4 && count > 1; round++)
            {
                int worst = 0;
                float worstDistance = float.MaxValue;
                for (int f = 0; f < count; f++)
                {
                    float distance = NearestStart(positions, positions[starts[f]], starts, count, f);
                    if (distance >= worstDistance) continue;
                    worstDistance = distance;
                    worst = f;
                }
                int better = MostRemote(positions, used, starts, count, worst, out float betterDistance);
                if (better < 0 || betterDistance <= worstDistance) break;
                used[starts[worst]] = false;
                used[better] = true;
                starts[worst] = better;
            }
            return starts;
        }

        private static int MostRemote(Vec2[] positions, bool[] used, int[] starts, int count, int ignore, out float distance)
        {
            int best = -1;
            distance = -1f;
            for (int b = 0; b < positions.Length; b++)
            {
                if (used[b]) continue;
                float nearest = NearestStart(positions, positions[b], starts, count, ignore);
                if (nearest <= distance) continue;
                distance = nearest;
                best = b;
            }
            return best;
        }

        private static float NearestStart(Vec2[] positions, Vec2 from, int[] starts, int count, int ignore)
        {
            float nearest = float.MaxValue;
            for (int f = 0; f < count; f++)
                if (f != ignore) nearest = MathF.Min(nearest, Vec2.DistanceSquared(from, positions[starts[f]]));
            return nearest;
        }

        private static void AssignTiers(MapSettings settings, BaseSpawn[] bases, int[] starts, int tierCount)
        {
            int neutral = bases.Length - starts.Length;
            if (neutral <= 0 || tierCount <= 1) return;
            var order = new int[neutral];
            var keys = new float[neutral];
            for (int b = 0, k = 0; b < bases.Length; b++)
            {
                if (bases[b].Faction != 0) continue;
                float nearest = float.MaxValue;
                foreach (int start in starts)
                    nearest = MathF.Min(nearest, Vec2.DistanceSquared(bases[b].Position, bases[start].Position));
                // Without any faction, the centre of the map is the richest place.
                keys[k] = starts.Length > 0 ? -nearest : bases[b].Position.LengthSquared;
                order[k++] = b;
            }
            Array.Sort(keys, order);
            int top = (int)MathF.Round(neutral * SimMath.Clamp(settings.TopTierShare, 0f, 1f));
            int middle = (int)MathF.Round(neutral * SimMath.Clamp(settings.MiddleTierShare, 0f, 1f));
            for (int k = 0; k < neutral; k++)
            {
                int tier = k < top ? tierCount : k < top + middle ? Math.Max(1, tierCount - 1) : 1;
                bases[order[k]].Tier = tier;
            }
        }

        // Special bases by chance, and one of each kind for certain where there is room.
        private static void AssignKinds(BaseSpawn[] bases, int[] starts, GameData data, ref SimRandom random)
        {
            int neutral = bases.Length - starts.Length;
            if (neutral < data.BaseKinds.Length - 1) return;
            // Remote kinds keep out of the third of the neutral bases that is closest to a start.
            var closeness = new float[bases.Length];
            var sorted = new float[neutral];
            for (int b = 0, k = 0; b < bases.Length; b++)
            {
                closeness[b] = float.MaxValue;
                foreach (int start in starts)
                    closeness[b] = MathF.Min(closeness[b], Vec2.DistanceSquared(bases[b].Position, bases[start].Position));
                if (bases[b].Faction == 0) sorted[k++] = closeness[b];
            }
            Array.Sort(sorted);
            float remote = sorted[neutral / 3];

            for (int b = 0; b < bases.Length; b++)
            {
                if (bases[b].Faction != 0) continue;
                float roll = random.Range(0f, 1f);
                for (int k = 1; k < data.BaseKinds.Length; k++)
                {
                    // Fewer places for the same share of all bases
                    float chance = data.BaseKinds[k].MapShare * (data.BaseKinds[k].Remote ? 1.5f : 1f);
                    if (roll < chance)
                    {
                        if (Fits(b, k)) SetKind(b, k);
                        break;
                    }
                    roll -= chance;
                }
            }
            for (int k = 1; k < data.BaseKinds.Length; k++)
            {
                bool missing = data.BaseKinds[k].MapShare > 0f;
                foreach (BaseSpawn spawn in bases) missing &= spawn.Kind != (BaseKind)k;
                if (!missing) continue;
                int count = 0, pick = -1;
                for (int b = 0; b < bases.Length; b++)
                    if (Fits(b, k) && random.NextInt(++count) == 0) pick = b;
                if (pick >= 0) SetKind(pick, k);
            }

            bool Fits(int b, int k)
            {
                if (bases[b].Faction != 0 || bases[b].Kind != BaseKind.Standard) return false;
                if (data.BaseKinds[k].Remote && closeness[b] < remote) return false;
                float own = data.CaptureRadiusOf((BaseKind)k);
                for (int o = 0; o < bases.Length; o++)
                    if (o != b && Vec2.Distance(bases[b].Position, bases[o].Position) < own + data.CaptureRadiusOf(bases[o].Kind)) return false;
                return true;
            }

            void SetKind(int b, int k)
            {
                bases[b].Kind = (BaseKind)k;
                bases[b].Tier = Math.Max(bases[b].Tier, Math.Min(data.BaseKinds[k].LowestTier, data.BaseTiers.Length));
            }
        }

        private static Asteroid[] PlaceAsteroids(MapSettings settings, float half, BaseSpawn[] bases, GameData data, ref SimRandom random)
        {
            float largestUnit = 0f;
            foreach (UnitDef unit in data.Units) largestUnit = MathF.Max(largestUnit, unit.Radius);
            // Every gap is wide enough for the largest unit, so rocks can never wall anything in.
            float gap = largestUnit * 2f + 12f;
            float baseClearance = largestUnit * 2f + 12f;

            var asteroids = new Asteroid[settings.AsteroidFields * settings.AsteroidsPerField];
            int count = 0;
            for (int field = 0; field < settings.AsteroidFields; field++)
            {
                var center = new Vec2(random.Range(-half, half), random.Range(-half, half));
                for (int n = 0; n < settings.AsteroidsPerField; n++)
                {
                    for (int tries = 0; tries < 12; tries++)
                    {
                        float radius = random.Range(settings.MinAsteroidRadius, settings.MaxAsteroidRadius);
                        Vec2 position = center + random.InCircle(settings.FieldRadius);
                        float limit = half - radius - gap;
                        if (MathF.Abs(position.X) > limit || MathF.Abs(position.Z) > limit) continue;
                        bool free = true;
                        for (int b = 0; b < bases.Length && free; b++)
                            free = Vec2.Distance(position, bases[b].Position) >= data.CaptureRadiusOf(bases[b].Kind) + baseClearance + radius;
                        for (int a = 0; a < count && free; a++)
                            free = Vec2.Distance(position, asteroids[a].Position) >= gap + radius + asteroids[a].Radius;
                        if (!free) continue;
                        asteroids[count++] = new Asteroid(position, radius);
                        break;
                    }
                }
            }
            Array.Resize(ref asteroids, count);
            return asteroids;
        }
    }
}
