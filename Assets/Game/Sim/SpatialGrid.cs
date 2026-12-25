using System;

namespace Rts.Sim
{
    /// <summary>
    /// Uniform grid over moving things, rebuilt from scratch with a counting sort. Positions, factions and radii are
    /// copied in cell order, so neighbour loops read memory front to back and never touch the slot arrays for
    /// candidates that are out of range. Entries within a cell are in slot order, which keeps results deterministic.
    /// </summary>
    internal sealed class SpatialGrid
    {
        public const int EmptyCell = -1;
        public const int MixedCell = -2;

        public readonly int Width;
        public readonly int[] Start;
        /// <summary>The only faction in a cell, <see cref="EmptyCell"/> or <see cref="MixedCell"/>.</summary>
        public readonly int[] CellFaction;
        public readonly int[] Items;
        public readonly Vec2[] Positions;
        public readonly ushort[] Factions;
        public readonly float[] Radii;
        public int Count { get; private set; }

        private readonly float _half;
        private readonly float _inverseCell;
        private readonly int[] _cellOf;

        public SpatialGrid(float mapHalfSize, float cellSize, int capacity)
        {
            // Very large maps get larger cells rather than an unbounded table.
            cellSize = MathF.Max(cellSize, mapHalfSize * 2f / 512f);
            _half = mapHalfSize;
            _inverseCell = 1f / cellSize;
            Width = Math.Max(1, (int)MathF.Ceiling(mapHalfSize * 2f * _inverseCell));
            Start = new int[Width * Width + 1];
            CellFaction = new int[Width * Width];
            Items = new int[capacity];
            Positions = new Vec2[capacity];
            Factions = new ushort[capacity];
            Radii = new float[capacity];
            _cellOf = new int[capacity];
        }

        /// <summary>Column or row of a coordinate, clamped to the grid.</summary>
        public int CellCoordinate(float v)
        {
            // Compared before the conversion: what an int can't hold turns into something else on every runtime
            float c = (v + _half) * _inverseCell;
            return !(c > 0f) ? 0 : c >= Width ? Width - 1 : (int)c;
        }

        public void Build(byte[] alive, Vec2[] positions, ushort[] factions, byte[] types, float[] radiusByType, int high)
        {
            int[] start = Start;
            Array.Clear(start, 0, start.Length);
            int count = 0;
            for (int i = 0; i < high; i++)
            {
                if (alive[i] == 0) continue;
                Vec2 p = positions[i];
                int cell = CellCoordinate(p.Z) * Width + CellCoordinate(p.X);
                _cellOf[i] = cell;
                start[cell + 1]++;
                count++;
            }
            for (int c = 1; c < start.Length; c++) start[c] += start[c - 1];

            // start[c] is used as the write cursor of cell c, which leaves it holding the start of c + 1.
            for (int i = 0; i < high; i++)
            {
                if (alive[i] == 0) continue;
                int at = start[_cellOf[i]]++;
                Items[at] = i;
                Positions[at] = positions[i];
                Factions[at] = factions[i];
                Radii[at] = radiusByType[types[i]];
            }
            for (int c = start.Length - 1; c > 0; c--) start[c] = start[c - 1];
            start[0] = 0;

            for (int c = 0; c < CellFaction.Length; c++)
            {
                int from = start[c], to = start[c + 1];
                if (from == to)
                {
                    CellFaction[c] = EmptyCell;
                    continue;
                }
                int faction = Factions[from];
                for (int k = from + 1; k < to; k++)
                {
                    if (Factions[k] != faction)
                    {
                        faction = MixedCell;
                        break;
                    }
                }
                CellFaction[c] = faction;
            }
            Count = count;
        }
    }

    /// <summary>
    /// Fixed circles (bases, asteroids) listed per cell. A circle is in the list of every cell that comes within
    /// <c>reach</c> of its edge, so one cell lookup finds everything within that distance of a point.
    /// </summary>
    internal sealed class StaticCircleGrid
    {
        public readonly int[] Items;
        public readonly int[] Start;
        private readonly float _half;
        private readonly float _inverseCell;
        private readonly int _width;

        public StaticCircleGrid(float mapHalfSize, float cellSize, Vec2[] centers, float[] radii, int count, float reach)
        {
            cellSize = MathF.Max(cellSize, mapHalfSize * 2f / 512f);
            _half = mapHalfSize;
            _inverseCell = 1f / cellSize;
            _width = Math.Max(1, (int)MathF.Ceiling(mapHalfSize * 2f * _inverseCell));
            Start = new int[_width * _width + 1];

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    float r = radii[i] + reach;
                    int x0 = Coordinate(centers[i].X - r), x1 = Coordinate(centers[i].X + r);
                    int z0 = Coordinate(centers[i].Z - r), z1 = Coordinate(centers[i].Z + r);
                    for (int z = z0; z <= z1; z++)
                    {
                        for (int x = x0; x <= x1; x++)
                        {
                            if (!Touches(x, z, cellSize, centers[i], r)) continue;
                            if (pass == 0) Start[z * _width + x + 1]++;
                            else Items[Start[z * _width + x]++] = i;
                        }
                    }
                }
                if (pass == 0)
                {
                    for (int c = 1; c < Start.Length; c++) Start[c] += Start[c - 1];
                    Items = new int[Start[Start.Length - 1]];
                }
                else
                {
                    for (int c = Start.Length - 1; c > 0; c--) Start[c] = Start[c - 1];
                    Start[0] = 0;
                }
            }
        }

        public int CellOf(Vec2 p) => Coordinate(p.Z) * _width + Coordinate(p.X);

        private int Coordinate(float v)
        {
            // Compared before the conversion: what an int can't hold turns into something else on every runtime
            float c = (v + _half) * _inverseCell;
            return !(c > 0f) ? 0 : c >= _width ? _width - 1 : (int)c;
        }

        private bool Touches(int x, int z, float cellSize, Vec2 center, float r)
        {
            float minX = x * cellSize - _half, minZ = z * cellSize - _half;
            float dx = center.X - SimMath.Clamp(center.X, minX, minX + cellSize);
            float dz = center.Z - SimMath.Clamp(center.Z, minZ, minZ + cellSize);
            return dx * dx + dz * dz <= r * r;
        }
    }
}
