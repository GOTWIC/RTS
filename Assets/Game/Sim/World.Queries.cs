using System;

namespace Rts.Sim
{
    // Read access for networking, AI and UI. Everything with a viewer goes through CanSee or IsVisible.
    public sealed partial class World
    {
        // Own and allied things are always in sight, even in the few ticks before the fog catches up with them.
        private bool CanSee(int viewer, int owner, Vec2 position)
        {
            if (viewer == ServerView) return true;
            return IsFactionId(viewer) && (AreAllied(viewer, owner) || IsVisible(viewer, position));
        }

        private static bool OwnsOrServer(int viewer, int owner) => viewer == ServerView || viewer == owner;

        // ------------------------------------------------------------------ Units

        /// <summary>False if the unit is dead or hidden from the viewer; it does not say which.</summary>
        public bool TryGetUnit(int viewer, EntityId id, out UnitInfo info)
        {
            info = default;
            int i = _units.Resolve(id);
            if (i < 0 || !CanSeeUnit(viewer, i)) return false;
            int type = _uType[i];
            info.Id = id;
            info.Type = (UnitType)type;
            info.Faction = _uFaction[i];
            info.Position = _uPos[i];
            info.Facing = _uFacing[i];
            info.Velocity = _uFacing[i] * _uSpeed[i];
            info.Hp = _uHp[i];
            ref readonly UnitRuntime stats = ref _unitStats[type];
            info.MaxHp = stats.MaxHp;
            info.IsDisabled = IsDisabled(i);
            info.IsCloaked = IsCloaked(i);
            if (stats.ShieldHp > 0f && !info.IsDisabled) info.ShieldShare = _uShield[i] / stats.ShieldHp;
            info.CraftAboard = _uAboard[i];
            info.CraftAway = _uAway[i];
            if (stats.OpensWormholes)
            {
                float cooldown = MathF.Max(1f, _data.WormholeCooldown * _config.TickRate);
                info.Readiness = SimMath.Clamp(1f - (_uReadyAt[i] - _tick) / cooldown, 0f, 1f);
            }
            if (!OwnsOrServer(viewer, _uFaction[i])) return true;
            info.HasOrders = true;
            info.Order = _uOrder[i].Type;
            info.OrderPosition = _uOrder[i].Position;
            info.OrderTarget = _uOrder[i].Target;
            info.QueuedOrders = _uQueueCount[i];
            info.Target = _uTarget[i];
            return true;
        }

        /// <summary>Visible units whose centre is inside the circle. Returns how many ids were written.</summary>
        public int QueryUnits(int viewer, Vec2 center, float radius, Span<EntityId> results, QueryFilter filter = QueryFilter.All)
        {
            if (!center.IsFinite || !(radius >= 0f)) return 0;
            var offset = new Vec2(radius, radius);
            return QueryUnits(viewer, new Rect2(center - offset, center + offset), center, radius * radius, results, filter);
        }

        /// <summary>Visible units whose centre is inside the rectangle. Returns how many ids were written.</summary>
        public int QueryUnits(int viewer, in Rect2 area, Span<EntityId> results, QueryFilter filter = QueryFilter.All)
        {
            if (!area.Min.IsFinite || !area.Max.IsFinite) return 0;
            return QueryUnits(viewer, area, default, float.PositiveInfinity, results, filter);
        }

        private int QueryUnits(int viewer, in Rect2 area, Vec2 center, float radius2, Span<EntityId> results, QueryFilter filter)
        {
            if (viewer != ServerView && !IsFactionId(viewer)) return 0;
            EnsureGrid();
            SpatialGrid grid = _grid;
            int x0 = grid.CellCoordinate(area.Min.X), x1 = grid.CellCoordinate(area.Max.X);
            int z0 = grid.CellCoordinate(area.Min.Z), z1 = grid.CellCoordinate(area.Max.Z);
            int count = 0;
            for (int z = z0; z <= z1 && x0 <= x1; z++)
            {
                int from = grid.Start[z * grid.Width + x0], to = grid.Start[z * grid.Width + x1 + 1];
                for (int k = from; k < to; k++)
                {
                    Vec2 p = grid.Positions[k];
                    if (!area.Contains(p) || !(Vec2.DistanceSquared(p, center) <= radius2)) continue;
                    int owner = grid.Factions[k];
                    if (!Passes(filter, viewer, owner) || !CanSee(viewer, owner, p) || !CanSeeUnit(viewer, grid.Items[k])) continue;
                    if (count == results.Length) return count;
                    results[count++] = _units.IdOf(grid.Items[k]);
                }
            }
            return count;
        }

        private bool Passes(QueryFilter filter, int viewer, int owner)
        {
            if (viewer == ServerView || filter == QueryFilter.All) return true;
            if (filter == QueryFilter.Own) return viewer == owner;
            return AreAllied(viewer, owner) == (filter == QueryFilter.Allied);
        }

        /// <summary>All units of a faction in slot order. Not filtered by vision: for its owner and the server.</summary>
        public int GetFactionUnits(int faction, Span<EntityId> results)
        {
            int count = 0;
            for (int i = 0; i < _units.High; i++)
            {
                if (_uFaction[i] != faction || _units.Alive[i] == 0) continue;
                if (count == results.Length) return count;
                results[count++] = _units.IdOf(i);
            }
            return count;
        }

        // ------------------------------------------------------------------ Projectiles

        public bool TryGetProjectile(int viewer, EntityId id, out ProjectileInfo info)
        {
            info = default;
            int p = _projectiles.Resolve(id);
            if (p < 0 || !CanSeeProjectile(viewer, p)) return false;
            ref readonly WeaponRuntime weapon = ref _weapons[_pWeapon[p]];
            info.Id = id;
            info.Kind = weapon.Kind;
            info.Weapon = _pWeapon[p];
            info.Faction = _pFaction[p];
            info.Position = _pPos[p];
            info.Velocity = _pVelocity[p];
            info.HasTargetPosition = OwnsOrServer(viewer, _pFaction[p]) || IsVisible(viewer, _pTargetPos[p]);
            if (info.HasTargetPosition) info.TargetPosition = _pTargetPos[p];
            if (weapon.Kind == ProjectileKind.Ballistic)
                info.Progress = SimMath.Clamp((float)(_tick - _pStart[p]) / (_pEnd[p] - _pStart[p]), 0f, 1f);
            return true;
        }

        // Shots are not eyes: even their own side only sees them where it has vision.
        private bool CanSeeProjectile(int viewer, int p) => IsVisible(viewer, _pPos[p]);

        /// <summary>Visible projectiles inside the circle. Returns how many ids were written.</summary>
        public int QueryProjectiles(int viewer, Vec2 center, float radius, Span<EntityId> results)
        {
            if (!center.IsFinite || !(radius >= 0f)) return 0;
            var offset = new Vec2(radius, radius);
            return QueryProjectiles(viewer, new Rect2(center - offset, center + offset), center, radius * radius, results);
        }

        /// <summary>Visible projectiles inside the rectangle. Returns how many ids were written.</summary>
        public int QueryProjectiles(int viewer, in Rect2 area, Span<EntityId> results)
        {
            if (!area.Min.IsFinite || !area.Max.IsFinite) return 0;
            return QueryProjectiles(viewer, area, default, float.PositiveInfinity, results);
        }

        private int QueryProjectiles(int viewer, in Rect2 area, Vec2 center, float radius2, Span<EntityId> results)
        {
            if (viewer != ServerView && !IsFactionId(viewer)) return 0;
            // Only queries need this grid, so it is built on the first one after a tick.
            if (_projectileGridDirty)
            {
                _projectileGrid.Build(_projectiles.Alive, _pPos, _pFaction, _pWeapon, _noRadius, _projectiles.High);
                _projectileGridDirty = false;
            }
            SpatialGrid grid = _projectileGrid;
            int x0 = grid.CellCoordinate(area.Min.X), x1 = grid.CellCoordinate(area.Max.X);
            int z0 = grid.CellCoordinate(area.Min.Z), z1 = grid.CellCoordinate(area.Max.Z);
            int count = 0;
            for (int z = z0; z <= z1 && x0 <= x1; z++)
            {
                int from = grid.Start[z * grid.Width + x0], to = grid.Start[z * grid.Width + x1 + 1];
                for (int k = from; k < to; k++)
                {
                    Vec2 p = grid.Positions[k];
                    if (!area.Contains(p) || !(Vec2.DistanceSquared(p, center) <= radius2)) continue;
                    if (!CanSeeProjectile(viewer, grid.Items[k])) continue;
                    if (count == results.Length) return count;
                    results[count++] = _projectiles.IdOf(grid.Items[k]);
                }
            }
            return count;
        }

        // ------------------------------------------------------------------ Bases

        /// <summary>
        /// What the viewer knows about a base. False only for an index that does not exist. Positions are public
        /// (the map is); see <see cref="BaseInfo"/> for what else is filled in.
        /// </summary>
        public bool TryGetBase(int viewer, int baseIndex, out BaseInfo info)
        {
            info = default;
            if (!IsBaseIndex(baseIndex)) return false;
            int b = baseIndex, owner = _bOwner[b];
            info.Index = b;
            info.Id = EntityId.ForBase(b);
            info.Position = _bPos[b];
            info.Kind = (BaseKind)_bKind[b];
            if (viewer != ServerView && !IsFactionId(viewer)) return true;

            info.IsVisible = CanSee(viewer, owner, _bPos[b]);
            if (!info.IsVisible)
            {
                int known = viewer * _baseCount + b;
                if (_knownOwner[known] == UnknownOwner) return true;
                info.IsExplored = true;
                info.Owner = _knownOwner[known];
                info.Tier = _knownTier[known] + 1;
                info.Levels = _knownLevels[known];
                info.IsHome = info.Owner == owner && IsHome(b);
                info.IsSafe = info.IsHome && _data.SafeHomeBases;
                return true;
            }
            info.IsExplored = true;
            info.Owner = owner;
            info.Tier = _bTier[b] + 1;
            info.Levels = PackedLevels(b);
            info.IsHome = IsHome(b);
            info.IsSafe = IsSafeHome(b);
            info.HullHp = HasHull(b) ? _bHull[b] : 0f;
            info.ProtectedUntil = _tick < _bProtectedUntil[b] ? _bProtectedUntil[b] : 0;
            info.ShieldHp = _bShield[b];
            info.ShieldDownUntil = IsShieldDown(b) ? _bShieldDownUntil[b] : 0;
            info.IsConquerable = IsConquerable(b);
            info.CapturingFaction = _bCapturer[b];
            info.CaptureProgress = MathF.Min(1f, _bCapture[b]);
            info.IsContested = _bContested[b] != 0;
            info.TurretCount = _bActiveTurrets[b];
            info.IsBuilding = _bBuilding[b] != 0;
            if (info.IsBuilding)
            {
                info.Building = (UnitType)_bQueue[b * QueueTypes];
                info.ProductionProgress = Share(_bProduction[b], _data.Units[(int)info.Building].BuildTime);
            }
            if (!OwnsOrServer(viewer, owner)) return true;

            info.HasPrivateInfo = true;
            info.HasRally = _bHasRally[b] != 0;
            info.RallyPoint = _bRally[b];
            info.SpawnPoint = SpawnPointOf(b);
            info.IsUpgrading = _bUpgrade[b] >= 0f;
            if (info.IsUpgrading) info.UpgradeProgress = Share(_bUpgrade[b], _data.BaseTiers[_bTier[b]].UpgradeTime);
            for (int s = 0; s < StructureCount; s++)
            {
                float done = _sUpgrade[b * StructureCount + s];
                if (done < 0f) continue;
                info.StructuresUpgrading |= (byte)(1 << s);
                info.StructureProgress[(StructureType)s] = Share(done, LevelOf(b, (StructureType)s).UpgradeTime);
            }
            info.QueueTypes = _bQueueCount[b];
            for (int k = 0; k < _bQueueCount[b]; k++) info.QueueLength += _bQueueAmount[b * QueueTypes + k];
            return true;
        }

        private static float Share(float done, float total) => total <= 0f ? 1f : SimMath.Clamp(done / total, 0f, 1f);

        public Vec2 GetTurretPosition(int baseIndex, int slot) =>
            IsBaseIndex(baseIndex) && slot >= 0 && slot < TurretSlots ? _tPos[baseIndex * TurretSlots + slot] : default;

        /// <summary>False if the slot is empty (only <see cref="TurretInfo.BlockedUntil"/> is set then) or the turret is hidden from the viewer.</summary>
        public bool TryGetTurret(int viewer, int baseIndex, int slot, out TurretInfo info)
        {
            info = default;
            if (!IsBaseIndex(baseIndex) || slot < 0 || slot >= TurretSlots) return false;
            int t = baseIndex * TurretSlots + slot;
            if (_tState[t] == (byte)TurretState.Empty)
            {
                if ((viewer == ServerView || viewer == _bOwner[baseIndex]) && _tick < _tBlockedUntil[t]) info.BlockedUntil = _tBlockedUntil[t];
                return false;
            }
            if (!CanSee(viewer, _bOwner[baseIndex], _tPos[t])) return false;
            info.Id = TurretId(t);
            info.Type = (TurretType)_tType[t];
            info.State = (TurretState)_tState[t];
            info.Position = _tPos[t];
            info.Facing = _tFacing[t];
            info.Hp = _tHp[t];
            info.MaxHp = _turretStats[_tType[t]].MaxHp;
            info.Progress = info.State == TurretState.Active ? 1f : Share(_tProgress[t], _data.Turrets[_tType[t]].BuildTime);
            return true;
        }

        public bool TryGetTurret(int viewer, EntityId id, out TurretInfo info)
        {
            int t = ResolveTurret(id);
            if (t >= 0) return TryGetTurret(viewer, t / TurretSlots, t % TurretSlots, out info);
            info = default;
            return false;
        }

        /// <summary>What the base builds next: types with their numbers, the one in production first. Nothing unless the viewer owns the base.</summary>
        public int GetProductionQueue(int viewer, int baseIndex, Span<QueueEntry> results)
        {
            if (!IsBaseIndex(baseIndex) || !OwnsOrServer(viewer, _bOwner[baseIndex])) return 0;
            int count = Math.Min(_bQueueCount[baseIndex], results.Length);
            for (int k = 0; k < count; k++) results[k] = new QueueEntry((UnitType)_bQueue[baseIndex * QueueTypes + k], _bQueueAmount[baseIndex * QueueTypes + k]);
            return count;
        }

        // ------------------------------------------------------------------ Factions

        /// <summary>Everything about a faction. Not filtered: send it only to that faction.</summary>
        public bool TryGetFaction(int faction, out FactionInfo info)
        {
            info = default;
            if (!IsFactionId(faction)) return false;
            ref readonly FactionTotals totals = ref _fTotals[faction];
            info.Id = faction;
            info.State = (FactionState)_fState[faction];
            info.Controller = (FactionController)_fController[faction];
            info.Alliance = _fAlliance[faction];
            info.Metal = (float)_fMetal[faction];
            info.Energy = (float)_fEnergy[faction];
            info.Void = (float)_fVoid[faction];
            info.VoidPerSecond = totals.VoidPerSecond;
            info.VoidStorage = totals.VoidStorage;
            info.WormholePrice = WormholePrice(faction);
            info.MetalPerSecond = totals.MetalPerSecond;
            info.EnergyPerSecond = totals.EnergyPerSecond;
            info.MetalStorage = totals.MetalStorage;
            info.EnergyStorage = totals.EnergyStorage;
            info.Population = totals.Population;
            info.PopulationQueued = totals.PopulationQueued;
            info.PopulationCap = totals.PopulationCap;
            info.BaseCount = totals.Bases;
            info.UnitCount = totals.Units;
            info.ConquerorCount = totals.Conquerors;
            info.Stats = _fStats[faction];
            return true;
        }

        // ------------------------------------------------------------------ Events

        /// <summary>
        /// Decides whether a viewer may learn of an event. If so, blanks what it must not see: ids and positions of
        /// hidden shooters and targets. A victim does learn which faction hit it.
        /// </summary>
        public bool FilterEvent(int viewer, ref SimEvent e)
        {
            if (viewer == ServerView) return true;
            if (!IsFactionId(viewer)) return false;
            switch (e.Type)
            {
                case SimEventType.FactionJoined:
                case SimEventType.FactionEliminated:
                case SimEventType.AllianceChanged:
                case SimEventType.MatchEnded:
                    return true;
                case SimEventType.OrderRejected:
                case SimEventType.ProductionComplete:
                case SimEventType.UnitJoined:
                    return viewer == e.Faction;
                case SimEventType.BaseCaptured:
                    return CanSee(viewer, e.Faction, e.Position) || AreAllied(viewer, e.OtherFaction);
                case SimEventType.WormholeOpened:
                case SimEventType.UnitWarped:
                {
                    // Whoever sees only one end does not learn where the other one is.
                    bool near = CanSee(viewer, e.Faction, e.Position), far = CanSee(viewer, e.Faction, e.TargetPosition);
                    if (!near) e.Position = e.TargetPosition;
                    if (!far) e.TargetPosition = e.Position;
                    return near || far;
                }
                case SimEventType.UnitSpawned:
                    return CanSee(viewer, e.Faction, e.Position) && !IsHiddenByCloak(viewer, e.Source);
                case SimEventType.ShotFired:
                case SimEventType.Repairing:
                    if (!CanSee(viewer, e.Faction, e.Position)) return false;
                    if (!AreAllied(viewer, e.Faction) && (!IsVisible(viewer, e.TargetPosition) || IsHiddenByCloak(viewer, e.Target)))
                    {
                        e.Target = EntityId.None;
                        e.TargetPosition = e.Position;
                    }
                    return true;
                case SimEventType.Hit:
                case SimEventType.Explosion:
                    if (!CanSee(viewer, e.Faction, e.Position)) return false;
                    if (IsHiddenByCloak(viewer, e.Target)) return false;
                    if (!IsShooterVisible(viewer, e)) e.Source = EntityId.None;
                    return true;
                default:
                    return CanSee(viewer, e.Faction, e.Position);
            }
        }

        private bool IsHiddenByCloak(int viewer, EntityId id)
        {
            int i = _units.Resolve(id);
            return i >= 0 && IsCloaked(i) && !AreAllied(viewer, _uFaction[i]);
        }

        private bool IsShooterVisible(int viewer, in SimEvent e)
        {
            if (AreAllied(viewer, e.Type == SimEventType.Hit ? e.OtherFaction : e.Faction)) return true;
            int i = _units.Resolve(e.Source);
            if (i >= 0) return CanSeeUnit(viewer, i);
            int t = ResolveTurret(e.Source);
            return t >= 0 && IsVisible(viewer, _tPos[t]);
        }
    }
}
