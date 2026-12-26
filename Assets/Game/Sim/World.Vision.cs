using System;

namespace Rts.Sim
{
    // Fog of war. One bit per cell and faction, so stamping a circle is a few OR operations per row.
    public sealed partial class World
    {
        private const ushort UnknownOwner = 0xFFFF;

        private int _fogWidth;
        private float _fogCell;
        private float _fogInverse;
        private int _fogRowWords;
        private int _fogWords; // Per faction
        private ulong[] _fogOwn; // Seen by the faction's own units and bases
        private ulong[] _fogVisible; // Own and allies
        private ulong[] _fogExplored;
        // What each faction last saw of each base, [faction * bases + base]
        private ushort[] _knownOwner;
        private byte[] _knownTier;
        private uint[] _knownLevels;

        public int FogWidth => _fogWidth;
        public float FogCellSize => _fogCell;

        private void AllocateVision()
        {
            _fogCell = MathF.Max(_config.VisionCellSize, _half * 2f / 1024f);
            _fogInverse = 1f / _fogCell;
            _fogWidth = Math.Max(1, (int)MathF.Ceiling(_half * 2f * _fogInverse));
            _fogRowWords = (_fogWidth + 63) / 64;
            _fogWords = _fogRowWords * _fogWidth;
            int total = _fogWords * (_factionCapacity + 1);
            _fogOwn = new ulong[total];
            _fogVisible = new ulong[total];
            _fogExplored = new ulong[total];
        }

        // ------------------------------------------------------------------ Asking

        /// <summary>True if the viewer or an ally of it sees this place right now.</summary>
        public bool IsVisible(int viewer, Vec2 position) => viewer == ServerView || HasFogBit(_fogVisible, viewer, position);

        /// <summary>True if the viewer sees this place now or has seen it before.</summary>
        public bool IsExplored(int viewer, Vec2 position) => viewer == ServerView || HasFogBit(_fogExplored, viewer, position);

        public FogState GetFog(int viewer, Vec2 position) =>
            IsVisible(viewer, position) ? FogState.Visible
            : IsExplored(viewer, position) ? FogState.Explored : FogState.Unexplored;

        /// <summary>
        /// Writes a <see cref="FogState"/> per cell, row by row from (-half, -half). Returns the number of cells, or
        /// 0 if the buffer is too small or the viewer unknown.
        /// </summary>
        public int CopyFog(int viewer, Span<byte> results)
        {
            int cells = _fogWidth * _fogWidth;
            if (results.Length < cells || (viewer != ServerView && !IsFactionId(viewer))) return 0;
            for (int z = 0, at = 0; z < _fogWidth; z++)
            {
                for (int x = 0; x < _fogWidth; x++, at++)
                {
                    if (viewer == ServerView)
                    {
                        results[at] = (byte)FogState.Visible;
                        continue;
                    }
                    int word = viewer * _fogWords + z * _fogRowWords + (x >> 6);
                    ulong bit = 1UL << (x & 63);
                    results[at] = (byte)((_fogVisible[word] & bit) != 0 ? FogState.Visible
                        : (_fogExplored[word] & bit) != 0 ? FogState.Explored : FogState.Unexplored);
                }
            }
            return cells;
        }

        private bool HasFogBit(ulong[] bits, int viewer, Vec2 position)
        {
            // Written so that NaN fails too.
            if ((uint)viewer > (uint)_factionCapacity ||
                !(position.X >= -_half && position.X <= _half && position.Z >= -_half && position.Z <= _half)) return false;
            int x = FogCoordinate(position.X), z = FogCoordinate(position.Z);
            return (bits[viewer * _fogWords + z * _fogRowWords + (x >> 6)] >> (x & 63) & 1UL) != 0;
        }

        private int FogCoordinate(float v)
        {
            // Compared before the conversion: what an int can't hold turns into something else on every runtime
            float c = (v + _half) * _fogInverse;
            return !(c > 0f) ? 0 : c >= _fogWidth ? _fogWidth - 1 : (int)c;
        }

        // ------------------------------------------------------------------ Updating

        private void UpdateVision() => RefreshVision(_tick % _config.VisionInterval);

        private void RefreshAllVision() => RefreshVision(-1);

        // Recomputes the factions whose turn it is (faction % interval == slice), or everybody with -1.
        private void RefreshVision(int slice)
        {
            int interval = _config.VisionInterval;
            for (int f = 0; f <= _factionCapacity; f++)
                if (slice < 0 || f % interval == slice) Array.Clear(_fogOwn, f * _fogWords, _fogWords);

            byte[] alive = _units.Alive;
            for (int i = 0; i < _units.High; i++)
            {
                if (alive[i] == 0) continue;
                int f = _uFaction[i];
                if (slice < 0 || f % interval == slice) Stamp(_fogOwn, f, _uPos[i], _unitStats[_uType[i]].Vision);
            }
            for (int b = 0; b < _baseCount; b++)
            {
                int f = _bOwner[b];
                if (slice < 0 || f % interval == slice) Stamp(_fogOwn, f, _bPos[b], VisionOf(b));
            }

            for (int f = 0; f <= _factionCapacity; f++)
            {
                if ((slice >= 0 && f % interval != slice) || _fState[f] == (byte)FactionState.Unused) continue;
                Array.Copy(_fogOwn, f * _fogWords, _fogVisible, f * _fogWords, _fogWords);
                if (_fAlliance[f] != 0)
                {
                    for (int g = 1; g <= _factionCapacity; g++)
                    {
                        if (g == f || !AreAllied(f, g)) continue;
                        for (int w = 0; w < _fogWords; w++) _fogVisible[f * _fogWords + w] |= _fogOwn[g * _fogWords + w];
                    }
                }
                ApplyJammers(f);
                for (int w = f * _fogWords; w < (f + 1) * _fogWords; w++) _fogExplored[w] |= _fogVisible[w];
                for (int b = 0; b < _baseCount; b++)
                    if (IsVisible(f, _bPos[b])) RememberBase(f, b);
            }
        }

        private void Stamp(ulong[] bits, int faction, Vec2 center, float radius, bool clear = false)
        {
            // A cell counts when its centre is in range. The extra half cell makes up for units that stand in the near
            // half of a cell, so that hardly anything within the stated vision range stays hidden.
            radius += _fogCell * 0.5f;
            int row0 = FogCoordinate(center.Z - radius), row1 = FogCoordinate(center.Z + radius);
            int origin = faction * _fogWords;
            for (int z = row0; z <= row1; z++)
            {
                float dz = (z + 0.5f) * _fogCell - _half - center.Z;
                float left = radius * radius - dz * dz;
                if (left <= 0f) continue;
                float half = MathF.Sqrt(left);
                int x0 = (int)MathF.Ceiling((center.X - half + _half) * _fogInverse - 0.5f);
                int x1 = (int)MathF.Floor((center.X + half + _half) * _fogInverse - 0.5f);
                x0 = Math.Max(x0, 0);
                x1 = Math.Min(x1, _fogWidth - 1);
                if (x0 > x1) continue;

                int row = origin + z * _fogRowWords;
                int word0 = x0 >> 6, word1 = x1 >> 6;
                ulong first = ulong.MaxValue << (x0 & 63), last = ulong.MaxValue >> (63 - (x1 & 63));
                if (word0 == word1)
                {
                    if (clear) bits[row + word0] &= ~(first & last);
                    else bits[row + word0] |= first & last;
                    continue;
                }
                if (clear)
                {
                    bits[row + word0] &= ~first;
                    for (int w = word0 + 1; w < word1; w++) bits[row + w] = 0;
                    bits[row + word1] &= ~last;
                    continue;
                }
                bits[row + word0] |= first;
                for (int w = word0 + 1; w < word1; w++) bits[row + w] = ulong.MaxValue;
                bits[row + word1] |= last;
            }
            if (clear) return;
            // Nobody is blind to the cell they are in, however small their vision is.
            int x = FogCoordinate(center.X);
            bits[origin + FogCoordinate(center.Z) * _fogRowWords + (x >> 6)] |= 1UL << (x & 63);
        }

        // A base changed hands between two refreshes: the new owner must not wait for its turn to see it.
        private void StampBaseVision(int b)
        {
            float radius = VisionOf(b);
            for (int f = 0; f <= _factionCapacity; f++)
            {
                if (!AreAllied(f, _bOwner[b]) || _fState[f] == (byte)FactionState.Unused) continue;
                Stamp(_fogVisible, f, _bPos[b], radius);
                Stamp(_fogExplored, f, _bPos[b], radius);
                RememberBase(f, b);
            }
        }

        private float VisionOf(int b) => _data.VisionOf(_bTier[b] + 1, _sLevel[b * StructureCount + (int)StructureType.Radar]);

        private uint PackedLevels(int b)
        {
            uint levels = 0;
            for (int s = 0; s < StructureCount; s++) levels |= (uint)_sLevel[b * StructureCount + s] << s * BaseInfo.LevelBits;
            return levels;
        }

        private void RememberBase(int faction, int b)
        {
            _knownOwner[faction * _baseCount + b] = _bOwner[b];
            _knownTier[faction * _baseCount + b] = (byte)_bTier[b];
            _knownLevels[faction * _baseCount + b] = PackedLevels(b);
        }

        // For a faction id that is used again.
        private void ForgetVision(int faction)
        {
            Array.Clear(_fogOwn, faction * _fogWords, _fogWords);
            Array.Clear(_fogVisible, faction * _fogWords, _fogWords);
            Array.Clear(_fogExplored, faction * _fogWords, _fogWords);
            for (int b = 0; b < _baseCount; b++) _knownOwner[faction * _baseCount + b] = UnknownOwner;
        }
    }
}
