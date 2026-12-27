using System;

namespace Rts.Sim
{
    // Bases: map setup, turrets, upgrades, production and capture.
    public sealed partial class World
    {
        private const float NewTurretHpShare = 0.1f;
        private const float OrdinaryRadius = 3.5f; // Of all but the very large ships
        private const float ProgressSlack = 1e-3f; // Absorbs rounding when ticks add up to a duration

        // ------------------------------------------------------------------ Setup

        private void AllocateBases(int count)
        {
            _baseCount = count;
            _bPos = new Vec2[count];
            _bSpawnDirection = new Vec2[count];
            _bOwner = new ushort[count];
            _bTier = new int[count];
            _bKind = new byte[count];
            _bUpgrade = new float[count];
            _bHasRally = new byte[count];
            _bRally = new Vec2[count];
            _bRallyCount = new int[count];
            _bCapturer = new ushort[count];
            _bCapture = new float[count];
            _bContested = new byte[count];
            _bQueue = new byte[count * QueueTypes];
            _bQueueAmount = new int[count * QueueTypes];
            _bQueueCount = new int[count];
            _bBuilding = new byte[count];
            _bProduction = new float[count];
            _bActiveTurrets = new int[count];

            _bHome = new byte[count];
            _bProtectedUntil = new int[count];
            _bShield = new float[count];
            _bShieldDownUntil = new int[count];
            _bShieldHit = new int[count];
            _bHull = new float[count];
            _bHullHit = new int[count];
            _sLevel = new byte[count * StructureCount];
            _sUpgrade = new float[count * StructureCount];
            for (int s = 0; s < _sLevel.Length; s++)
            {
                _sLevel[s] = (byte)FirstLevel(s % StructureCount);
                _sUpgrade[s] = -1f;
            }

            int turrets = count * TurretSlots;
            _tState = new byte[turrets];
            _tType = new byte[turrets];
            _tGeneration = new ushort[turrets];
            _tPos = new Vec2[turrets];
            _tFacing = new Vec2[turrets];
            _tHp = new float[turrets];
            _tProgress = new float[turrets];
            _tBlockedUntil = new int[turrets];
            _tTarget = new EntityId[turrets];
            _tNextFire = new int[turrets];
            _dyingTurrets = new int[turrets];
            _dyingTurretsBy = new ushort[turrets];
            for (int t = 0; t < turrets; t++) _tGeneration[t] = 1;
            for (int b = 0; b < count; b++) _bUpgrade[b] = -1f;

            _knownOwner = new ushort[(_factionCapacity + 1) * count];
            _knownTier = new byte[(_factionCapacity + 1) * count];
            _knownLevels = new uint[(_factionCapacity + 1) * count];
            for (int k = 0; k < _knownOwner.Length; k++) _knownOwner[k] = UnknownOwner;
        }

        private void LoadMap(MapDefinition map)
        {
            GameData.Require(map.Bases != null && map.Asteroids != null, "the map is incomplete");
            GameData.Require(map.Bases.Length * TurretSlots <= EntityId.MaxIndex, "the map has too many bases");
            AllocateBases(map.Bases.Length);
            for (int b = 0; b < _baseCount; b++)
            {
                BaseSpawn spawn = map.Bases[b];
                GameData.Require(IsInsideMap(spawn.Position), "a base is outside the map");
                GameData.Require(spawn.Tier >= 1 && spawn.Tier <= _data.BaseTiers.Length, "a base has an unknown tier");
                GameData.Require(spawn.Faction >= 0 && spawn.Faction <= _config.FactionCount, "a base has an unknown faction");
                GameData.Require((int)spawn.Kind < BaseKindCount, "a base is of an unknown kind");
                _bPos[b] = spawn.Position;
                _bKind[b] = (byte)spawn.Kind;
                _bTier[b] = spawn.Tier - 1;
                BaseTierDef tier = _data.BaseTiers[_bTier[b]];
                for (int s = 0; s < StructureCount; s++)
                {
                    if (FirstLevel(s) == 0) continue;
                    int level = s == (int)StructureType.Shield ? tier.NeutralShieldLevel : tier.NeutralStructureLevel;
                    _sLevel[b * StructureCount + s] = (byte)Math.Min(level, _data.Structures[s].Levels.Length);
                }
                RestoreShield(b);
            }
            _asteroidPos = new Vec2[map.Asteroids.Length];
            _asteroidRadius = new float[map.Asteroids.Length];
            for (int a = 0; a < _asteroidPos.Length; a++)
            {
                GameData.Require(IsInsideMap(map.Asteroids[a].Position), "an asteroid is outside the map");
                GameData.Require(map.Asteroids[a].Radius > 0f && map.Asteroids[a].Radius < _half, "an asteroid has a bad radius");
                _asteroidPos[a] = map.Asteroids[a].Position;
                _asteroidRadius[a] = map.Asteroids[a].Radius;
            }
        }

        // Everything that follows from base and asteroid positions. Also runs after a load.
        private void BuildStaticGrids()
        {
            int count = _baseCount + _asteroidPos.Length;
            _obstaclePos = new Vec2[count];
            _obstacleRadius = new float[count];
            for (int b = 0; b < _baseCount; b++)
            {
                _obstaclePos[b] = _bPos[b];
                _obstacleRadius[b] = _data.RadiusOf((BaseKind)_bKind[b]);
                _bSpawnDirection[b] = PadDirection;
                for (int s = 0; s < TurretSlots; s++)
                    _tPos[b * TurretSlots + s] = _bPos[b] + _turretDirections[s] * _data.RingOf((BaseKind)_bKind[b]);
            }
            Array.Copy(_asteroidPos, 0, _obstaclePos, _baseCount, _asteroidPos.Length);
            Array.Copy(_asteroidRadius, 0, _obstacleRadius, _baseCount, _asteroidPos.Length);

            _obstacleGrid = new StaticCircleGrid(_half, 50f, _obstaclePos, _obstacleRadius, count,
                ObstacleLookahead + ObstacleMargin + _largestUnitRadius);
            _baseGrid = new StaticCircleGrid(_half, 50f, _bPos, _obstacleRadius, _baseCount, _baseGridReach);
        }

        private bool IsInsideMap(Vec2 p) =>
            p.IsFinite && MathF.Abs(p.X) <= _half && MathF.Abs(p.Z) <= _half;

        // The larger the ship, the further out it appears.
        private Vec2 SpawnPointOf(int b, float unitRadius = 0f) =>
            _bPos[b] + _bSpawnDirection[b] * (_obstacleRadius[b] + MathF.Max(OrdinaryRadius, unitRadius) + 6f);

        // ------------------------------------------------------------------ Turrets

        private void PlaceTurret(int t, int type, bool finished)
        {
            float maxHp = _turretStats[type].MaxHp;
            _tType[t] = (byte)type;
            _tState[t] = (byte)(finished ? TurretState.Active : TurretState.Building);
            _tHp[t] = finished ? maxHp : maxHp * NewTurretHpShare;
            _tProgress[t] = 0f;
            _tBlockedUntil[t] = 0;
            _tFacing[t] = _turretDirections[t % TurretSlots];
            _tTarget[t] = EntityId.None;
            _tNextFire[t] = _tick;
            if (finished) _bActiveTurrets[t / TurretSlots]++;
        }

        private void ClearTurret(int t)
        {
            if (_tState[t] == (byte)TurretState.Empty) return;
            if (_tState[t] == (byte)TurretState.Active) _bActiveTurrets[t / TurretSlots]--;
            _tState[t] = (byte)TurretState.Empty;
            _tHp[t] = 0f;
            _tTarget[t] = EntityId.None;
            _tGeneration[t] = EntityId.NextGeneration(_tGeneration[t]);
        }

        private void DestroyTurret(int t, int killer)
        {
            int b = t / TurretSlots, owner = _bOwner[b];
            bool wasActive = _tState[t] == (byte)TurretState.Active;
            Emit(new SimEvent
            {
                Type = SimEventType.TurretDestroyed, Faction = (ushort)owner, OtherFaction = (ushort)killer,
                Source = TurretId(t), Position = _tPos[t], Item = _tType[t]
            });
            _fStats[owner].TurretsLost++;
            _fStats[killer].TurretsDestroyed++;
            ClearTurret(t);
            _tBlockedUntil[t] = _tick + (int)MathF.Round(_data.TurretRebuildDelay * _config.TickRate);
            if (wasActive && IsConquerable(b)) EmitConquerable(b, killer);
        }

        private void EmitConquerable(int b, int attacker) => Emit(new SimEvent
        {
            Type = SimEventType.BaseConquerable, Faction = _bOwner[b], OtherFaction = (ushort)attacker,
            Source = EntityId.ForBase(b), Position = _bPos[b]
        });

        // ------------------------------------------------------------------ Tick

        private void UpdateBases()
        {
            for (int b = 0; b < _baseCount; b++)
            {
                float work = LevelOf(b, StructureType.Shipyard).BuildSpeed * _dt;
                for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
                {
                    if (_tState[t] == (byte)TurretState.Building) UpdateConstruction(b, t, work);
                    else if (_tState[t] == (byte)TurretState.Active && _tHp[t] > 0f)
                    {
                        float maxHp = _turretStats[_tType[t]].MaxHp;
                        _tHp[t] = MathF.Min(maxHp, _tHp[t] + maxHp * _data.TurretRepairShare * _dt);
                    }
                }
                if (_bUpgrade[b] >= 0f) UpdateUpgrade(b);
                for (int s = 0; s < StructureCount; s++)
                    if (_sUpgrade[b * StructureCount + s] >= 0f) UpdateStructure(b, s);
                UpdateShield(b);
                UpdateHull(b);
            }
            // Another base is served first every tick, so none starves when money is short
            for (int k = 0; k < _baseCount; k++)
            {
                int b = (k + _tick) % _baseCount;
                if (_bQueueCount[b] > 0) UpdateProduction(b, LevelOf(b, StructureType.Shipyard).BuildSpeed * _dt);
            }
        }

        private void UpdateConstruction(int b, int t, float work)
        {
            int type = _tType[t];
            float buildTime = _data.Turrets[type].BuildTime, maxHp = _turretStats[type].MaxHp;
            _tProgress[t] += work;
            // Damage taken while building stays: hit points only grow by the share that was just built.
            _tHp[t] = MathF.Min(maxHp, _tHp[t] + maxHp * (1f - NewTurretHpShare) * work / MathF.Max(buildTime, work));
            if (_tProgress[t] < buildTime - ProgressSlack) return;
            _tState[t] = (byte)TurretState.Active;
            _bActiveTurrets[b]++;
            _fStats[_bOwner[b]].TurretsBuilt++;
            EmitTurretBuilt(t);
        }

        private void EmitTurretBuilt(int t) => Emit(new SimEvent
        {
            Type = SimEventType.TurretBuilt, Faction = _bOwner[t / TurretSlots], Source = TurretId(t),
            Position = _tPos[t], Item = _tType[t]
        });

        private void UpdateUpgrade(int b)
        {
            _bUpgrade[b] += _dt;
            if (_bUpgrade[b] < _data.BaseTiers[_bTier[b]].UpgradeTime - ProgressSlack) return;
            _bUpgrade[b] = -1f;
            _bTier[b]++;
            RecomputeTotals(_bOwner[b]);
            Emit(new SimEvent
            {
                Type = SimEventType.BaseUpgraded, Faction = _bOwner[b], Source = EntityId.ForBase(b),
                Position = _bPos[b], Item = _bTier[b] + 1
            });
        }

        // ------------------------------------------------------------------ Structures

        private StructureLevelDef LevelOf(int b, StructureType type) =>
            _data.Level(type, _sLevel[b * StructureCount + (int)type]);

        // 0 for what has to be built first.
        private int FirstLevel(int structure) => _data.Structures[structure].Unbuilt != null ? 0 : 1;

        private void UpdateStructure(int b, int structure)
        {
            int s = b * StructureCount + structure;
            var type = (StructureType)structure;
            _sUpgrade[s] += _dt;
            if (_sUpgrade[s] < LevelOf(b, type).UpgradeTime - ProgressSlack) return;
            float before = LevelOf(b, type).ShieldHp;
            _sUpgrade[s] = -1f;
            _sLevel[s]++;
            // The new part of the shield comes charged, also when it was broken
            if (type == StructureType.Shield)
            {
                _bShieldDownUntil[b] = 0;
                _bShield[b] = MathF.Min(_bShield[b] + LevelOf(b, type).ShieldHp - before, LevelOf(b, type).ShieldHp);
            }
            if (type == StructureType.Radar) StampBaseVision(b);
            RecomputeTotals(_bOwner[b]);
            Emit(new SimEvent
            {
                Type = SimEventType.StructureUpgraded, Faction = _bOwner[b], Source = EntityId.ForBase(b),
                Position = _bPos[b], Item = structure, Value = _sLevel[s]
            });
        }

        /// <summary>Where a structure stands: on the ring, halfway between two turrets, or further out for the radar.</summary>
        public Vec2 GetStructurePosition(int baseIndex, StructureType type) =>
            IsBaseIndex(baseIndex) ? _bPos[baseIndex] + StructureOffset(type, _data.RingOf((BaseKind)_bKind[baseIndex])) : default;

        /// <summary>The same relative to the base. Its back faces the station.</summary>
        public static Vec2 StructureOffset(StructureType type, float ringRadius)
        {
            if (type == StructureType.Radar) return new Vec2(0f, ringRadius + 14f);
            float angle = MathF.PI * 2f * ((int)type + 0.5f) / TurretSlots;
            return new Vec2(MathF.Sin(angle), MathF.Cos(angle)) * ringRadius;
        }

        /// <summary>Direction from a base to the pad where its ships are built, and in which they leave.</summary>
        public static readonly Vec2 PadDirection = new Vec2(-0.5f, 0.8660254f);

        // ------------------------------------------------------------------ Shield and protection

        // Nothing can hurt this base's turrets: its owner started here, or has only just taken it.
        private bool IsUntouchable(int b) => IsSafeHome(b) || _tick < _bProtectedUntil[b];

        private bool IsSafeHome(int b) => _bHome[b] != 0 && _data.SafeHomeBases;

        // Safe or not, it stands out from the bases that change hands all the time.
        private bool IsHome(int b) => _bHome[b] != 0 && (_data.SafeHomeBases || _data.HomeBaseHp > 0f);

        private bool HasHull(int b) => _bHome[b] != 0 && !_data.SafeHomeBases && _bHull[b] > 0f;

        private bool IsConquerable(int b) => _bActiveTurrets[b] == 0 && !IsSafeHome(b) && !HasHull(b);

        private float HullRadius(int b) => _obstacleRadius[b] * 0.7f;

        private void MakeHome(int b)
        {
            _bHome[b] = 1;
            _bHull[b] = _data.HomeBaseHp;
            _bHullHit[b] = 0;
        }

        private void UpdateHull(int b)
        {
            if (_bHome[b] == 0 || _data.SafeHomeBases || _bHull[b] >= _data.HomeBaseHp || _bCapture[b] > 0f) return;
            float quiet = _bHull[b] > 0f ? _data.HomeBaseQuietTime : _data.HomeBaseDownTime;
            if (_tick - _bHullHit[b] < quiet * _config.TickRate) return;
            _bHull[b] = MathF.Min(_data.HomeBaseHp, _bHull[b] + _data.HomeBaseRepair * _dt);
        }

        private void RestoreShield(int b)
        {
            _bShield[b] = LevelOf(b, StructureType.Shield).ShieldHp;
            _bShieldDownUntil[b] = 0;
            _bShieldHit[b] = 0;
        }

        private bool IsShieldUpgrading(int b) => _sUpgrade[b * StructureCount + (int)StructureType.Shield] >= 0f;

        // A broken shield works and recharges while it is being upgraded. Its time runs on in case the upgrade is cancelled.
        private bool IsShieldDown(int b) => _bShieldDownUntil[b] != 0 && !IsShieldUpgrading(b);

        private void UpdateShield(int b)
        {
            StructureLevelDef level = LevelOf(b, StructureType.Shield);
            if (_bShieldDownUntil[b] != 0 && (_tick >= _bShieldDownUntil[b] || !IsShieldUpgrading(b)))
            {
                if (_tick < _bShieldDownUntil[b]) return;
                _bShieldDownUntil[b] = 0;
                _bShield[b] = MathF.Max(_bShield[b], level.ShieldHp * _data.ShieldRestartShare);
                Emit(new SimEvent
                {
                    Type = SimEventType.ShieldUp, Faction = _bOwner[b], Source = EntityId.ForBase(b), Position = _bPos[b]
                });
                return;
            }
            if (_bShield[b] >= level.ShieldHp) return;
            bool quiet = _bShieldHit[b] == 0 || _tick - _bShieldHit[b] >= _data.ShieldQuietTime * _config.TickRate;
            _bShield[b] = MathF.Min(level.ShieldHp, _bShield[b] + level.ShieldRecharge * _dt * (quiet ? 1f : 0.5f));
        }

        /// <summary>Takes the shield's share of the damage. Returns what is left for the turret.</summary>
        private float AbsorbDamage(int b, float damage, int attacker)
        {
            float reduction = LevelOf(b, StructureType.Shield).ShieldReduction;
            if (IsShieldDown(b) || reduction <= 0f || _bShield[b] <= 0f) return damage;
            _bShieldHit[b] = _tick;
            float absorbed = MathF.Min(damage * reduction, _bShield[b]);
            _bShield[b] -= absorbed;
            if (_bShield[b] <= 0f)
            {
                _bShield[b] = 0f;
                _bShieldDownUntil[b] = Math.Max(1, _tick + (int)MathF.Round(_data.ShieldDownTime * _config.TickRate));
                if (IsShieldUpgrading(b)) return damage - absorbed;
                Emit(new SimEvent
                {
                    Type = SimEventType.ShieldDown, Faction = _bOwner[b], OtherFaction = (ushort)attacker,
                    Source = EntityId.ForBase(b), Position = _bPos[b]
                });
            }
            return damage - absorbed;
        }

        // ------------------------------------------------------------------ Production

        private void UpdateProduction(int b, float work)
        {
            if (_bBuilding[b] == 0 && !StartProduction(b)) return;
            int type = _bQueue[b * QueueTypes], owner = _bOwner[b];
            float buildTime = _data.Units[type].BuildTime;
            // A ship is paid for while it grows. Without money it grows slower, or waits.
            work = MathF.Min(work, buildTime - _bProduction[b]);
            if (work > 0f) _bProduction[b] = MathF.Min(_bProduction[b] + Pay(owner, _data.Units[type].Cost, work / buildTime) * buildTime, buildTime);
            if (_bProduction[b] < buildTime - ProgressSlack) return;

            Vec2 spawn = SpawnPointOf(b, _unitRadius[type]) + _random.InCircle(4f);
            int i = CreateUnit(type, owner, spawn, _bSpawnDirection[b]);
            if (i < 0) return; // The world is full; the finished unit waits
            _bBuilding[b] = 0;
            _bProduction[b] = 0f;
            RemoveFromQueue(b, 0, 1);
            _fStats[owner].UnitsBuilt++;
            Emit(new SimEvent
            {
                Type = SimEventType.ProductionComplete, Faction = (ushort)owner, Source = EntityId.ForBase(b),
                Target = _units.IdOf(i), Position = _uPos[i], Item = type
            });
            if (_bHasRally[b] == 0)
            {
                JoinNearestGroup(i);
                return;
            }

            // Spread arrivals over a spiral, so they do not all fight for one point.
            int n = _bRallyCount[b]++ % 24;
            float angle = n * 2.39996f, distance = MathF.Max(OrdinaryRadius, _unitRadius[type]) * 2f * MathF.Sqrt(n);
            Vec2 offset = new Vec2(MathF.Sin(angle), MathF.Cos(angle)) * distance;
            StartOrder(i, new Order
            {
                Type = OrderType.Move, Position = FreePoint(_bRally[b] + offset, _unitRadius[type]),
                SpeedCap = _unitStats[type].Speed
            });
        }

        // Puts the next ship on the pad once there is room for its crew.
        private bool StartProduction(int b)
        {
            int faction = _bOwner[b];
            ref readonly FactionTotals totals = ref _fTotals[faction];
            if (totals.Population + totals.PopulationQueued + _unitStats[_bQueue[b * QueueTypes]].Population > totals.PopulationCap) return false;
            _bBuilding[b] = 1;
            _bProduction[b] = 0f;
            RecomputeTotals(faction);
            return true;
        }

        private void RemoveFromQueue(int b, int position, int amount)
        {
            int first = b * QueueTypes;
            _bQueueAmount[first + position] -= amount;
            if (_bQueueAmount[first + position] <= 0)
            {
                for (int k = position; k < _bQueueCount[b] - 1; k++)
                {
                    _bQueue[first + k] = _bQueue[first + k + 1];
                    _bQueueAmount[first + k] = _bQueueAmount[first + k + 1];
                }
                _bQueueCount[b]--;
                _bQueue[first + _bQueueCount[b]] = 0;
                _bQueueAmount[first + _bQueueCount[b]] = 0;
            }
            RecomputeTotals(_bOwner[b]);
        }

        // ------------------------------------------------------------------ Capture

        private void UpdateCaptures()
        {
            for (int b = 0; b < _baseCount; b++)
            {
                if (IsConquerable(b))
                {
                    UpdateCapture(b);
                    continue;
                }
                _bCapture[b] = 0f;
                _bCapturer[b] = Neutral;
                _bContested[b] = 0;
            }
        }

        private void UpdateCapture(int b)
        {
            int owner = _bOwner[b];
            int found = CollectUnits(_bPos[b], _data.CaptureRadiusOf((BaseKind)_bKind[b]), false);

            // The faction that already made progress keeps its claim while it has a Conqueror here. Otherwise
            // the closest Conqueror counts. Slot order breaks ties.
            int conqueror = -1;
            bool hasClaim = false;
            float nearest = float.MaxValue;
            for (int k = 0; k < found; k++)
            {
                int i = _scratch[k];
                if (!IsCapturing(i, b) || AreAllied(owner, _uFaction[i])) continue;
                bool claim = _bCapture[b] > 0f && _uFaction[i] == _bCapturer[b];
                float distance = Vec2.DistanceSquared(_uPos[i], _bPos[b]);
                if (hasClaim && !claim) continue;
                if (claim == hasClaim && distance >= nearest) continue;
                hasClaim = claim;
                nearest = distance;
                conqueror = i;
            }

            bool contested = false;
            int faction = conqueror >= 0 ? _uFaction[conqueror] : Neutral;
            for (int k = 0; k < found && conqueror >= 0 && !contested; k++)
                contested = !AreAllied(faction, _uFaction[_scratch[k]]);
            _bContested[b] = (byte)(contested ? 1 : 0);

            float gain = _dt / _data.CaptureTime;
            bool foreignProgress = _bCapture[b] > 0f && _bCapturer[b] != faction;
            if (conqueror < 0 || contested || foreignProgress)
            {
                _bCapture[b] = MathF.Max(0f, _bCapture[b] - gain * _data.CaptureDecayRate);
                if (_bCapture[b] <= 0f) _bCapturer[b] = Neutral;
                return;
            }
            _bCapturer[b] = (ushort)faction;
            _bCapture[b] += gain;
            if (_bCapture[b] < 1f - ProgressSlack) return;

            RemoveUnit(conqueror, Neutral); // Used up, which is not a loss
            _fStats[faction].BasesCaptured++;
            _fStats[owner].BasesLost++;
            SetOwner(b, faction);
            for (int s = 0; s < TurretSlots; s++) ClearTurret(b * TurretSlots + s);
            PlaceTurret(b * TurretSlots, (int)_data.CaptureTurret, true);
            EmitTurretBuilt(b * TurretSlots);
            _bProtectedUntil[b] = _tick + (int)MathF.Round(_data.CaptureProtection * _config.TickRate);
            StampBaseVision(b);
            RememberBase(owner, b);
            Emit(new SimEvent
            {
                Type = SimEventType.BaseCaptured, Faction = (ushort)faction, OtherFaction = (ushort)owner,
                Source = EntityId.ForBase(b), Position = _bPos[b]
            });
        }

        // A Conqueror is used up by a capture, so one that is only passing through on other orders does not count.
        private bool IsCapturing(int i, int b)
        {
            if (!_unitStats[_uType[i]].CanCapture) return false;
            OrderType order = _uOrder[i].Type;
            return order == OrderType.Idle || order == OrderType.HoldPosition ||
                   (order == OrderType.Capture && _uOrder[i].Target.Index == b);
        }

        // Turrets stay as they are; the caller decides about them.
        private void SetOwner(int b, int owner)
        {
            int old = _bOwner[b];
            _bOwner[b] = (ushort)owner;
            _bUpgrade[b] = -1f;
            for (int s = b * StructureCount; s < (b + 1) * StructureCount; s++) _sUpgrade[s] = -1f;
            _bHome[b] = 0;
            _bHull[b] = 0f;
            _bHullHit[b] = 0;
            _bProtectedUntil[b] = 0;
            RestoreShield(b);
            _bHasRally[b] = 0;
            _bRally[b] = default;
            _bRallyCount[b] = 0;
            _bCapture[b] = 0f;
            _bCapturer[b] = Neutral;
            _bContested[b] = 0;
            _bQueueCount[b] = 0;
            _bProduction[b] = 0f;
            _bBuilding[b] = 0;
            Array.Clear(_bQueue, b * QueueTypes, QueueTypes);
            Array.Clear(_bQueueAmount, b * QueueTypes, QueueTypes);
            for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
            {
                _tTarget[t] = EntityId.None;
                _tBlockedUntil[t] = 0; // Only keeps the defender from replacing what was just shot down
            }
            RecomputeTotals(old);
            RecomputeTotals(owner);
        }

        // ------------------------------------------------------------------ Trusted server calls

        /// <summary>
        /// Server only: hands a base to a faction (0 for neutral) with its turrets. Clears its queue and capture progress.
        /// </summary>
        public bool SetBaseOwner(int baseIndex, int faction)
        {
            if (!IsBaseIndex(baseIndex) || !IsFactionId(faction)) return false;
            if (faction != Neutral && !IsAliveFaction(faction)) return false;
            SetOwner(baseIndex, faction);
            StampBaseVision(baseIndex);
            return true;
        }

        /// <summary>Server only: sets the level of a structure (1-based, 0 for none, clamped) and stops its upgrade.</summary>
        public bool SetStructureLevel(int baseIndex, StructureType type, int level)
        {
            if (!IsBaseIndex(baseIndex) || (int)type >= StructureCount) return false;
            int s = baseIndex * StructureCount + (int)type;
            _sLevel[s] = (byte)Math.Max(FirstLevel((int)type), Math.Min(level, _data.Structures[(int)type].Levels.Length));
            _sUpgrade[s] = -1f;
            if (type == StructureType.Shield) RestoreShield(baseIndex);
            RecomputeTotals(_bOwner[baseIndex]);
            return true;
        }

        /// <summary>Server only: puts a finished turret in an empty slot for free.</summary>
        public EntityId AddTurret(int baseIndex, int slot, TurretType type)
        {
            if (!IsBaseIndex(baseIndex) || slot < 0 || slot >= TurretSlots || (int)type >= _turretStats.Length)
                return EntityId.None;
            int t = baseIndex * TurretSlots + slot;
            if (_tState[t] != (byte)TurretState.Empty) return EntityId.None;
            PlaceTurret(t, (int)type, true);
            return TurretId(t);
        }

        /// <summary>Server only: removes a turret as if it had been shot down.</summary>
        /// <param name="usable">Something new can be built there at once.</param>
        public bool RemoveTurret(int baseIndex, int slot, bool usable = false)
        {
            if (!IsBaseIndex(baseIndex) || slot < 0 || slot >= TurretSlots) return false;
            int t = baseIndex * TurretSlots + slot;
            if (_tState[t] == (byte)TurretState.Empty) return false;
            DestroyTurret(t, Neutral);
            if (usable) _tBlockedUntil[t] = 0;
            return true;
        }

        private bool IsBaseIndex(int b) => b >= 0 && b < _baseCount;
    }
}
