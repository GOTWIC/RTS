using System;
using System.IO;

namespace Rts.Sim
{
    // Saving, loading and hashing. All three run SyncState, so whatever is saved is also hashed.
    public sealed partial class World
    {
        private const uint SaveMagic = 0x53545252; // "RRTS"
        private const int SaveVersion = 6;
        private const int OldestSaveVersion = 4; // 4 has no blocked turret slots, 5 no hit points of home stations
        private const int HeaderSize = 4 + 4 + 8 + 8; // Magic, version, payload length, checksum

        private StateStream _hashStream;

        /// <summary>The whole world as bytes. Call between ticks.</summary>
        public byte[] Save()
        {
            StateStream s = WriteSave();
            var data = new byte[s.Position];
            Buffer.BlockCopy(s.Buffer, 0, data, 0, data.Length);
            return data;
        }

        /// <summary>Writes the same bytes as <see cref="Save()"/> to a stream.</summary>
        public void Save(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            StateStream s = WriteSave();
            stream.Write(s.Buffer, 0, s.Position);
        }

        /// <summary>
        /// Rebuilds a world from <see cref="Save()"/>. Returns false with a reason for data that is damaged or does
        /// not fit the config. The config must be valid (it throws otherwise); its Map, Seed and FactionCount are
        /// ignored, balance values may have changed since.
        /// </summary>
        public static bool TryLoad(byte[] data, WorldConfig config, out World world, out LoadError error)
        {
            world = null;
            var loaded = new World(config, false);
            if (data == null || data.Length < HeaderSize)
            {
                error = LoadError.BadHeader;
                return false;
            }
            try
            {
                StateStream header = StateStream.Reader(data, 0, HeaderSize);
                uint magic = 0;
                int version = 0;
                long length = 0;
                ulong checksum = 0;
                header.Sync(ref magic);
                header.Sync(ref version);
                header.Sync(ref length);
                header.Sync(ref checksum);
                if (magic != SaveMagic) throw new StateFormatException(LoadError.BadHeader);
                if (version < OldestSaveVersion || version > SaveVersion) throw new StateFormatException(LoadError.UnsupportedVersion);
                if (length > data.Length - HeaderSize) throw new StateFormatException(LoadError.Truncated);
                if (length != data.Length - HeaderSize) throw new StateFormatException(LoadError.InvalidData);
                if (StateStream.Hash(new ReadOnlySpan<byte>(data, HeaderSize, (int)length)) != checksum)
                    throw new StateFormatException(LoadError.ChecksumMismatch);

                StateStream s = StateStream.Reader(data, HeaderSize, data.Length);
                s.Version = version;
                loaded.SyncCompatibility(s);
                loaded.SyncState(s);
                s.Check(s.AtEnd);
                loaded.RebuildDerived();
            }
            catch (StateFormatException e)
            {
                error = e.Error;
                return false;
            }
            world = loaded;
            error = LoadError.None;
            return true;
        }

        /// <summary>Hash of the complete state. Equal hashes mean that two worlds will continue identically.</summary>
        public ulong ComputeStateHash()
        {
            if (_hashStream == null) _hashStream = StateStream.Writer(1 << 16);
            _hashStream.Version = SaveVersion;
            _hashStream.Rewind();
            SyncState(_hashStream);
            return StateStream.Hash(new ReadOnlySpan<byte>(_hashStream.Buffer, 0, _hashStream.Position));
        }

        /// <param name="version">An older layout, to test that it can still be read.</param>
        internal StateStream WriteSave(int version = SaveVersion)
        {
            StateStream s = StateStream.Writer(1 << 18);
            s.Version = version;
            uint magic = SaveMagic;
            long length = 0;
            ulong checksum = 0;
            s.Sync(ref magic);
            s.Sync(ref version);
            s.Sync(ref length);
            s.Sync(ref checksum);
            SyncCompatibility(s);
            SyncState(s);

            int end = s.Position;
            length = end - HeaderSize;
            checksum = StateStream.Hash(new ReadOnlySpan<byte>(s.Buffer, HeaderSize, (int)length));
            s.Position = 8;
            s.Sync(ref length);
            s.Sync(ref checksum);
            s.Position = end;
            return s;
        }

        // Settings that decide what the saved numbers mean. Limits such as MaxUnits may grow between save and load.
        private void SyncCompatibility(StateStream s)
        {
            SameOrFail(s, _config.TickRate);
            SameOrFail(s, _half);
            SameOrFail(s, _fogWidth);
            SameOrFail(s, _factionCapacity);
            SameOrFail(s, _config.VisionInterval);
            SameOrFail(s, _config.MaxQueuedOrders);
            SameOrFail(s, _data.Units.Length);
            SameOrFail(s, _data.Turrets.Length);
            SameOrFail(s, _data.BaseTiers.Length);
            SameOrFail(s, BaseKindCount);
        }

        private static void SameOrFail<T>(StateStream s, T expected) where T : unmanaged, IEquatable<T>
        {
            T value = expected;
            s.Sync(ref value);
            if (!value.Equals(expected)) throw new StateFormatException(LoadError.IncompatibleConfig);
        }

        private void SyncState(StateStream s)
        {
            s.Sync(ref _tick);
            s.Check(_tick >= 0);
            s.Sync(ref _random.State);
            s.Sync(ref _random.Increment);
            SyncMatch(s);
            SyncBases(s);
            SyncUnits(s);
            SyncProjectiles(s);
            SyncWormholes(s);
            SyncVision(s);
        }

        private void SyncMatch(StateStream s)
        {
            SyncBool(s, ref _matchOver);
            SyncBool(s, ref _hadOpponents);
            s.SyncRange(ref _winner, 0, _factionCapacity);
            s.Sync(ref _winnerAlliance);
            s.Sync(ref _dominationSide);
            s.Sync(ref _dominationTicks);
            int factions = _factionCapacity + 1;
            s.Sync(_fState, factions);
            s.Sync(_fController, factions);
            s.Sync(_fAlliance, factions);
            s.Sync(_fMetal, factions);
            s.Sync(_fEnergy, factions);
            s.Sync(_fVoid, factions);
            s.Sync(_fStats, factions);
            for (int f = 0; f < factions; f++)
            {
                s.Check(_fState[f] <= (byte)FactionState.Eliminated && _fController[f] <= (byte)FactionController.Ai);
                s.Check(_fAlliance[f] >= 0 && IsAmount(_fMetal[f]) && IsAmount(_fEnergy[f]) && IsAmount(_fVoid[f]));
            }
            s.Check(_fAlliance[Neutral] == 0);
        }

        private void SyncBases(StateStream s)
        {
            int count = _baseCount;
            s.SyncRange(ref count, 0, EntityId.MaxIndex / TurretSlots);
            if (!s.IsWriting) AllocateBases(count);
            s.Sync(_bPos, count);
            s.Sync(_bOwner, count);
            s.Sync(_bTier, count);
            s.Sync(_bKind, count);
            s.Sync(_bUpgrade, count);
            s.Sync(_bHasRally, count);
            s.Sync(_bRally, count);
            s.Sync(_bRallyCount, count);
            s.Sync(_bCapturer, count);
            s.Sync(_bCapture, count);
            s.Sync(_bContested, count);
            s.Sync(_bQueue, count * QueueTypes);
            s.Sync(_bQueueAmount, count * QueueTypes);
            s.Sync(_bQueueCount, count);
            s.Sync(_bBuilding, count);
            s.Sync(_bProduction, count);
            s.Sync(_bHome, count);
            s.Sync(_bProtectedUntil, count);
            s.Sync(_bShield, count);
            s.Sync(_bShieldDownUntil, count);
            s.Sync(_bShieldHit, count);
            if (s.Version >= 6)
            {
                s.Sync(_bHull, count);
                s.Sync(_bHullHit, count);
            }
            s.Sync(_sLevel, count * StructureCount);
            s.Sync(_sUpgrade, count * StructureCount);
            for (int k = 0; k < count * StructureCount && !s.IsWriting; k++)
            {
                int top = _data.Structures[k % StructureCount].Levels.Length;
                s.Check(_sLevel[k] >= FirstLevel(k % StructureCount) && SimMath.IsFinite(_sUpgrade[k]));
                // Balance changes may have removed the highest levels.
                _sLevel[k] = (byte)Math.Min(_sLevel[k], top);
                if (_sLevel[k] == top) _sUpgrade[k] = -1f;
            }
            for (int b = 0; b < count && !s.IsWriting; b++)
            {
                s.Check(IsInsideMap(_bPos[b]) && IsInsideMap(_bRally[b]) && _bRallyCount[b] >= 0);
                s.Check(_bHome[b] <= 1 && _bProtectedUntil[b] >= 0 && _bShieldDownUntil[b] >= 0 && _bShieldHit[b] >= 0 && IsAmount(_bShield[b]));
                _bShield[b] = MathF.Min(_bShield[b], LevelOf(b, StructureType.Shield).ShieldHp);
                s.Check(IsAmount(_bHull[b]) && _bHullHit[b] >= 0);
                _bHull[b] = _bHome[b] == 0 ? 0f : s.Version < 6 ? _data.HomeBaseHp : MathF.Min(_bHull[b], _data.HomeBaseHp);
                s.Check(_bKind[b] < BaseKindCount);
                s.Check(_bOwner[b] <= _factionCapacity && _bCapturer[b] <= _factionCapacity);
                s.Check(_bOwner[b] == Neutral || IsAliveFaction(_bOwner[b]));
                s.Check(_bTier[b] >= 0 && _bTier[b] < _data.BaseTiers.Length && _bQueueCount[b] >= 0 && _bQueueCount[b] <= QueueTypes);
                s.Check(_bBuilding[b] == 0 || _bBuilding[b] == 1 && _bQueueCount[b] > 0);
                for (int k = 0; k < _bQueueCount[b]; k++)
                    s.Check(_bQueueAmount[b * QueueTypes + k] >= 1 && _bQueueAmount[b * QueueTypes + k] <= MaxQueued);
                s.Check(SimMath.IsFinite(_bUpgrade[b]) && (_bUpgrade[b] < 0f || _bTier[b] < _data.BaseTiers.Length - 1));
                s.Check(SimMath.IsFinite(_bProduction[b]) && _bProduction[b] >= 0f && _bCapture[b] >= 0f && _bCapture[b] <= 1f);
            }
            for (int k = 0; k < count * QueueTypes; k++) s.Check(_bQueue[k] < _data.Units.Length);

            int turrets = count * TurretSlots;
            s.Sync(_tState, turrets);
            s.Sync(_tType, turrets);
            s.Sync(_tGeneration, turrets);
            s.Sync(_tFacing, turrets);
            s.Sync(_tHp, turrets);
            s.Sync(_tProgress, turrets);
            if (s.Version >= 5) s.Sync(_tBlockedUntil, turrets);
            s.Sync(_tTarget, turrets);
            s.Sync(_tNextFire, turrets);
            for (int t = 0; t < turrets && !s.IsWriting; t++)
            {
                s.Check(_tState[t] <= (byte)TurretState.Active && _tType[t] < _data.Turrets.Length);
                s.Check(_tGeneration[t] >= 1 && _tGeneration[t] <= EntityId.MaxGeneration);
                s.Check(IsAmount(_tHp[t]) && IsAmount(_tProgress[t]) && IsDirection(_tFacing[t], _tState[t] == 0));
                s.Check(_tState[t] == (byte)TurretState.Empty || _tHp[t] > 0f);
                s.Check(_tBlockedUntil[t] >= 0);
            }

            int asteroids = _asteroidPos.Length;
            s.SyncRange(ref asteroids, 0, 1 << 20);
            if (!s.IsWriting)
            {
                // Sizes come from the file: check that the data is there before allocating for it.
                s.Check(asteroids * 12L <= s.Remaining);
                _asteroidPos = new Vec2[asteroids];
                _asteroidRadius = new float[asteroids];
            }
            s.Sync(_asteroidPos, asteroids);
            s.Sync(_asteroidRadius, asteroids);
            for (int a = 0; a < asteroids; a++)
                s.Check(IsInsideMap(_asteroidPos[a]) && _asteroidRadius[a] > 0f && _asteroidRadius[a] < _half);
        }

        private void SyncUnits(StateStream s)
        {
            _units.Sync(s);
            int high = _units.High;
            s.Sync(_uType, high);
            s.Sync(_uFaction, high);
            s.Sync(_uPos, high);
            s.Sync(_uFacing, high);
            s.Sync(_uSpeed, high);
            s.Sync(_uHp, high);
            s.Sync(_uNextFire, high);
            s.Sync(_uTarget, high);
            s.Sync(_uOrder, high);
            SyncFormations(s, high);
            s.Sync(_uQueueCount, high);
            s.Sync(_uGuard, high);
            s.Sync(_uEngage, high);
            s.Sync(_uStuckFrom, high);
            s.Sync(_uStuckStrikes, high);
            s.Sync(_uDetour, high);
            s.Sync(_uDisabledUntil, high);
            s.Sync(_uVisibleUntil, high);
            s.Sync(_uShield, high);
            s.Sync(_uShieldDownUntil, high);
            s.Sync(_uShieldHit, high);
            s.Sync(_uCarrier, high);
            s.Sync(_uAboard, high);
            s.Sync(_uAway, high);
            s.Sync(_uHangarWork, high);
            s.Sync(_uTarget2, high);
            s.Sync(_uNextFire2, high);
            s.Sync(_uReadyAt, high);
            for (int i = 0; i < high; i++)
            {
                s.Check(_uQueueCount[i] <= _config.MaxQueuedOrders);
                int first = i * _config.MaxQueuedOrders;
                if (_uQueueCount[i] > 0) s.Sync(new Span<Order>(_uQueue, first, _uQueueCount[i]));
                if (s.IsWriting) continue;
                s.Check(_uType[i] < _data.Units.Length && _uFaction[i] <= _factionCapacity);
                if (_units.Alive[i] == 0) continue;
                s.Check(_uFaction[i] == Neutral || IsAliveFaction(_uFaction[i]));
                s.Check(IsInsideMap(_uPos[i]) && IsInsideMap(_uGuard[i]) && _uStuckFrom[i].IsFinite && IsDirection(_uFacing[i], false));
                s.Check(IsAmount(_uSpeed[i]) && IsAmount(_uHp[i]) && _uHp[i] > 0f && _uEngage[i] <= EngageReturning && _uDetour[i] != sbyte.MinValue);
                s.Check(_uDisabledUntil[i] >= 0 && _uVisibleUntil[i] >= 0 && _uShieldDownUntil[i] >= 0 && _uShieldHit[i] >= 0 && _uReadyAt[i] >= 0);
                s.Check(IsAmount(_uShield[i]) && IsAmount(_uHangarWork[i]) && _uAboard[i] <= 15 && _uAway[i] <= 15);
                CheckOrder(s, _uOrder[i]);
                for (int k = 0; k < _uQueueCount[i]; k++) CheckOrder(s, _uQueue[first + k]);
            }
        }

        private void CheckOrder(StateStream s, in Order order)
        {
            s.Check(order.Type >= OrderType.Idle && order.Type <= OrderType.Enter);
            s.Check(IsInsideMap(order.Position) && IsInsideMap(order.Origin) && IsAmount(order.SpeedCap));
            // Orders index bases directly, unlike other targets, which are looked up safely every time.
            if (order.Target.Kind == EntityKind.Base || order.Type == OrderType.Capture)
                s.Check(order.Target.Kind == EntityKind.Base && IsBaseIndex(order.Target.Index));
        }

        private void SyncProjectiles(StateStream s)
        {
            _projectiles.Sync(s);
            int high = _projectiles.High;
            s.Sync(_pPos, high);
            s.Sync(_pVelocity, high);
            s.Sync(_pTargetPos, high);
            s.Sync(_pTarget, high);
            s.Sync(_pSource, high);
            s.Sync(_pFaction, high);
            s.Sync(_pWeapon, high);
            s.Sync(_pStart, high);
            s.Sync(_pEnd, high);
            for (int p = 0; p < high && !s.IsWriting; p++)
            {
                s.Check(_pFaction[p] <= _factionCapacity && _pWeapon[p] < _weapons.Length);
                if (_projectiles.Alive[p] == 0) continue;
                s.Check(_pPos[p].IsFinite && _pVelocity[p].IsFinite && _pTargetPos[p].IsFinite && _pEnd[p] > _pStart[p]);
                s.Check(GetWeapon(_pWeapon[p]) != null);
            }
        }

        private void SyncWormholes(StateStream s)
        {
            s.Sync(_wEnd, MaxWormholes);
            s.Sync(_wFaction, MaxWormholes);
            s.Sync(_wNear, MaxWormholes);
            s.Sync(_wFar, MaxWormholes);
            s.Sync(_wPassed, MaxWormholes);
            for (int w = 0; w < MaxWormholes && !s.IsWriting; w++)
                s.Check(_wEnd[w] >= 0 && _wPassed[w] >= 0 && _wFaction[w] <= _factionCapacity && IsInsideMap(_wNear[w]) && IsInsideMap(_wFar[w]));
        }

        private void SyncVision(StateStream s)
        {
            for (int f = 0; f <= _factionCapacity; f++)
            {
                if (_fState[f] == (byte)FactionState.Unused) continue;
                s.Sync(new Span<ulong>(_fogOwn, f * _fogWords, _fogWords));
                s.Sync(new Span<ulong>(_fogVisible, f * _fogWords, _fogWords));
                s.Sync(new Span<ulong>(_fogExplored, f * _fogWords, _fogWords));
                s.Sync(new Span<ushort>(_knownOwner, f * _baseCount, _baseCount));
                s.Sync(new Span<byte>(_knownTier, f * _baseCount, _baseCount));
                s.Sync(new Span<uint>(_knownLevels, f * _baseCount, _baseCount));
            }
        }

        // Everything that follows from the saved state.
        private void RebuildDerived()
        {
            BuildStaticGrids();
            for (int t = 0; t < _baseCount * TurretSlots; t++)
                if (_tState[t] == (byte)TurretState.Active) _bActiveTurrets[t / TurretSlots]++;
            for (int f = 0; f <= _factionCapacity; f++) RecomputeTotals(f);
            Array.Clear(_uAway, 0, _units.High);
            for (int i = 0; i < _units.High; i++)
            {
                int carrier = _units.Alive[i] != 0 && _unitStats[_uType[i]].IsCraft ? _units.Resolve(_uCarrier[i]) : -1;
                if (carrier >= 0 && _uAway[carrier] < 15) _uAway[carrier]++;
            }
            for (int i = 0; i < _units.High; i++)
            {
                if (_units.Alive[i] == 0) continue;
                ref FactionTotals totals = ref _fTotals[_uFaction[i]];
                ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
                // Balance changes may have lowered the maximum.
                _uHp[i] = MathF.Min(_uHp[i], stats.MaxHp);
                _uShield[i] = MathF.Min(_uShield[i], stats.ShieldHp);
                _uAboard[i] = (byte)Math.Min(_uAboard[i], stats.HangarSize);
                totals.Units++;
                totals.Population += stats.Population;
                if (stats.CanCapture) totals.Conquerors++;
            }
            EnsureGrid();
        }

        private static void SyncBool(StateStream s, ref bool value)
        {
            byte raw = (byte)(value ? 1 : 0);
            s.Sync(ref raw);
            s.Check(raw <= 1);
            value = raw != 0;
        }

        private static bool IsAmount(double v) => v >= 0 && v < 1e12;

        private static bool IsDirection(Vec2 v, bool mayBeZero)
        {
            float length2 = v.LengthSquared;
            return length2 > 0.98f && length2 < 1.02f || (mayBeZero && length2 == 0f);
        }
    }
}
