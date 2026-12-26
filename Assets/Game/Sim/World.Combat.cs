using System;

namespace Rts.Sim
{
    // Target scoring, turrets, shots, damage and projectiles.
    public sealed partial class World
    {
        // Turrets are worth shooting, but not while something that can chase you is just as close.
        private const float TurretPriority = 0.8f;
        private const float BuildingTurretPriority = 0.4f;
        private const float OutOfArcPriority = 0.45f;
        private const float DisabledPriority = 0.6f; // For weapons that disable: better to stop another ship as well

        // ------------------------------------------------------------------ Resolving ids

        /// <summary>Slot of a unit that is alive and not about to be removed, or -1.</summary>
        private int ResolveUnit(EntityId id)
        {
            int i = _units.Resolve(id);
            return i >= 0 && _uHp[i] > 0f ? i : -1;
        }

        /// <summary>Index of a standing turret (built or being built), or -1.</summary>
        private int ResolveTurret(EntityId id)
        {
            if (id.Kind != EntityKind.Turret) return -1;
            int t = id.Index;
            return t < _baseCount * TurretSlots && _tState[t] != (byte)TurretState.Empty &&
                   _tGeneration[t] == id.Generation && _tHp[t] > 0f ? t : -1;
        }

        /// <summary>Index of a home station that still has hit points, or -1.</summary>
        private int ResolveHull(EntityId id) =>
            id.Kind == EntityKind.Base && IsBaseIndex(id.Index) && HasHull(id.Index) ? id.Index : -1;

        private EntityId TurretId(int t) => new EntityId(EntityKind.Turret, t, _tGeneration[t]);

        private int NearestTurret(int b, Vec2 from)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            if (IsUntouchable(b)) return -1;
            for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
            {
                if (_tState[t] == (byte)TurretState.Empty || _tHp[t] <= 0f) continue;
                float distance = Vec2.DistanceSquared(_tPos[t], from);
                // Working turrets first, wherever they stand on the ring.
                if (_tState[t] == (byte)TurretState.Building) distance += 1e8f;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = t;
            }
            return best;
        }

        private bool GetTargetPosition(EntityId id, out Vec2 position, out float radius)
        {
            int i = ResolveUnit(id);
            if (i >= 0)
            {
                position = _uPos[i];
                radius = _unitRadius[_uType[i]];
                return true;
            }
            int b = ResolveHull(id);
            if (b >= 0)
            {
                position = _bPos[b];
                radius = HullRadius(b);
                return true;
            }
            int t = ResolveTurret(id);
            position = t >= 0 ? _tPos[t] : default;
            radius = _data.TurretRadius;
            return t >= 0;
        }

        private int FactionOf(EntityId id)
        {
            int i = ResolveUnit(id);
            if (i >= 0) return _uFaction[i];
            int b = ResolveHull(id);
            if (b >= 0) return _bOwner[b];
            int t = ResolveTurret(id);
            return t >= 0 ? _bOwner[t / TurretSlots] : -1;
        }

        /// <summary>True if the id is a living enemy unit, turret or home station that the faction can see right now.</summary>
        private bool IsHostileVisible(int faction, EntityId id, out Vec2 position, out float radius)
        {
            position = default;
            radius = 0f;
            if (id.IsNone) return false;
            int owner = FactionOf(id);
            if (owner < 0 || AreAllied(faction, owner)) return false;
            if (id.Kind == EntityKind.Turret && IsUntouchable(id.Index / TurretSlots)) return false;
            if (id.Kind == EntityKind.Base && IsUntouchable(id.Index)) return false;
            GetTargetPosition(id, out position, out radius);
            if (id.Kind == EntityKind.Unit && IsCloaked(id.Index)) return false;
            return IsVisible(faction, position);
        }

        // ------------------------------------------------------------------ Choosing targets

        /// <summary>
        /// Best visible enemy in range. The score rewards damage bonuses, low hit points and closeness, so units
        /// prefer what they counter without running past everything else. With a facing and the cosine of half a fire
        /// arc, targets in the arc come first: a ship that need not turn keeps firing.
        /// </summary>
        private EntityId AcquireEnemy(int faction, Vec2 center, float range, float minRange, int weaponIndex,
            Vec2 facing = default, float arcCos = -2f)
        {
            int damageRow = _weapons[weaponIndex].DamageRow, smallest = _weapons[weaponIndex].SmallestTarget;
            bool disables = _weapons[weaponIndex].DisableTicks > 0;
            float best = 0f;
            int bestUnit = -1;
            float inverseRange2 = 1f / (range * range);
            float min2 = minRange * minRange;

            SpatialGrid grid = _grid;
            int[] start = grid.Start, items = grid.Items, cellFaction = grid.CellFaction;
            Vec2[] positions = grid.Positions;
            ushort[] factions = grid.Factions;
            float[] radii = grid.Radii;
            float search = range + _largestUnitRadius;
            int x0 = grid.CellCoordinate(center.X - search), x1 = grid.CellCoordinate(center.X + search);
            int z0 = grid.CellCoordinate(center.Z - search), z1 = grid.CellCoordinate(center.Z + search);

            for (int z = z0; z <= z1; z++)
            {
                for (int cell = z * grid.Width + x0; cell <= z * grid.Width + x1; cell++)
                {
                    int only = cellFaction[cell];
                    if (only == SpatialGrid.EmptyCell || (only >= 0 && AreAllied(faction, only))) continue;
                    int to = start[cell + 1];
                    for (int k = start[cell]; k < to; k++)
                    {
                        float dx = positions[k].X - center.X, dz = positions[k].Z - center.Z;
                        float d2 = dx * dx + dz * dz;
                        float reach = range + radii[k];
                        if (d2 > reach * reach) continue;
                        if (AreAllied(faction, factions[k])) continue;
                        if (min2 > 0f)
                        {
                            float near = minRange + radii[k];
                            if (d2 < near * near) continue;
                        }
                        int j = items[k];
                        float hp = _uHp[j];
                        if (hp <= 0f) continue;
                        ref readonly UnitRuntime stats = ref _unitStats[_uType[j]];
                        if (stats.Size < smallest || IsCloaked(j)) continue;
                        float score = _damageTable[damageRow + stats.Armour] * stats.Priority *
                                      (1.5f - 0.5f * hp / stats.MaxHp) / (0.3f + d2 * inverseRange2);
                        if (arcCos > -1f && !InArc(dx * facing.X + dz * facing.Z, d2, arcCos)) score *= OutOfArcPriority;
                        if (disables && IsDisabled(j)) score *= DisabledPriority;
                        if (score <= best || !IsVisible(faction, positions[k])) continue;
                        best = score;
                        bestUnit = j;
                    }
                }
            }

            int bestTurret = -1;
            int baseCell = _baseGrid.CellOf(center);
            for (int n = _baseGrid.Start[baseCell]; n < _baseGrid.Start[baseCell + 1]; n++)
            {
                int b = _baseGrid.Items[n];
                if (AreAllied(faction, _bOwner[b]) || IsUntouchable(b)) continue;
                for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
                {
                    if (_tState[t] == (byte)TurretState.Empty || _tHp[t] <= 0f) continue;
                    float d2 = Vec2.DistanceSquared(_tPos[t], center);
                    float reach = range + _data.TurretRadius, near = minRange + _data.TurretRadius;
                    if (d2 > reach * reach || (min2 > 0f && d2 < near * near)) continue;
                    ref readonly TurretRuntime stats = ref _turretStats[_tType[t]];
                    float priority = _tState[t] == (byte)TurretState.Active ? TurretPriority : BuildingTurretPriority;
                    float score = _damageTable[damageRow + stats.Armour] * priority *
                                  (1.5f - 0.5f * _tHp[t] / stats.MaxHp) / (0.3f + d2 * inverseRange2);
                    if (arcCos > -1f && !InArc(Vec2.Dot(_tPos[t] - center, facing), d2, arcCos)) score *= OutOfArcPriority;
                    if (score <= best || !IsVisible(faction, _tPos[t])) continue;
                    best = score;
                    bestTurret = t;
                }
            }
            if (bestTurret >= 0) return TurretId(bestTurret);
            return bestUnit >= 0 ? _units.IdOf(bestUnit) : EntityId.None;
        }

        /// <summary>
        /// The nearest enemy home station in range. Nobody goes for one by itself while it passes: it takes an army
        /// minutes. So only ships that have nothing else to do ask for it.
        /// </summary>
        private EntityId AcquireHull(int faction, Vec2 center, float range)
        {
            int cell = _baseGrid.CellOf(center), best = -1;
            float nearest = range;
            for (int n = _baseGrid.Start[cell]; n < _baseGrid.Start[cell + 1]; n++)
            {
                int b = _baseGrid.Items[n];
                float distance = Vec2.Distance(_bPos[b], center) - HullRadius(b);
                if (distance > nearest || !IsHostileVisible(faction, EntityId.ForBase(b), out _, out _)) continue;
                nearest = distance;
                best = b;
            }
            return best >= 0 ? EntityId.ForBase(best) : EntityId.None;
        }

        // Whether a point lies in a cone, from its distance squared and its length along the cone's axis.
        private static bool InArc(float along, float distance2, float arcCos) => arcCos >= 0f
            ? along > 0f && along * along >= arcCos * arcCos * distance2
            : along > 0f || along * along <= arcCos * arcCos * distance2;

        // Slots of living units around a point, in _scratch. withRadius counts units whose edge reaches in.
        private int CollectUnits(Vec2 center, float range, bool withRadius)
        {
            SpatialGrid grid = _grid;
            float search = withRadius ? range + _largestUnitRadius : range;
            int x0 = grid.CellCoordinate(center.X - search), x1 = grid.CellCoordinate(center.X + search);
            int z0 = grid.CellCoordinate(center.Z - search), z1 = grid.CellCoordinate(center.Z + search);
            int count = 0;
            for (int z = z0; z <= z1; z++)
            {
                int from = grid.Start[z * grid.Width + x0], to = grid.Start[z * grid.Width + x1 + 1];
                for (int k = from; k < to; k++)
                {
                    float reach = withRadius ? range + grid.Radii[k] : range;
                    if (Vec2.DistanceSquared(grid.Positions[k], center) > reach * reach) continue;
                    int j = grid.Items[k];
                    if (_units.Alive[j] != 0 && _uHp[j] > 0f) _scratch[count++] = j;
                }
            }
            return count;
        }

        // ------------------------------------------------------------------ Turrets

        private void UpdateTurrets()
        {
            int count = _baseCount * TurretSlots;
            for (int t = 0; t < count; t++)
            {
                // A turret that was shot down this tick still gets its last shot, like units do.
                if (_tState[t] != (byte)TurretState.Active) continue;
                ref readonly TurretRuntime stats = ref _turretStats[_tType[t]];
                ref readonly WeaponRuntime weapon = ref _weapons[stats.Weapon];
                int faction = _bOwner[t / TurretSlots];
                EntityId target = _tTarget[t];
                bool lost = false;

                if (!target.IsNone)
                {
                    bool usable = IsHostileVisible(faction, target, out Vec2 p, out float r);
                    float distance = Vec2.Distance(p, _tPos[t]) - r;
                    if (!usable || distance > weapon.Range || distance < weapon.MinRange)
                    {
                        target = EntityId.None;
                        lost = true;
                    }
                }
                int phase = _tick + t;
                if (target.IsNone ? lost || (phase & 3) == 0 : (phase & ReconsiderMask) == 0)
                {
                    EntityId found = AcquireEnemy(faction, _tPos[t], weapon.Range, weapon.MinRange, stats.Weapon);
                    if (!found.IsNone) target = found;
                }
                _tTarget[t] = target;
                if (target.IsNone) continue;

                GetTargetPosition(target, out Vec2 position, out _);
                Vec2 direction = (position - _tPos[t]).NormalizedOr(_tFacing[t]);
                _tFacing[t] = TurnTowards(_tFacing[t], direction, stats.TurnCos, stats.TurnSin);
                if (_tick < _tNextFire[t] || Vec2.Dot(_tFacing[t], direction) < weapon.ArcCos) continue;
                if (Fire(stats.Weapon, faction, TurretId(t), _tPos[t] + direction * _data.TurretRadius, target, position))
                    _tNextFire[t] = _tick + weapon.CooldownTicks;
            }
        }

        // ------------------------------------------------------------------ Shots and damage

        // False if the shot could not be made because the projectile pool is full. The shooter tries again next tick.
        private bool Fire(int weaponIndex, int faction, EntityId source, Vec2 muzzle, EntityId target, Vec2 targetPosition)
        {
            ref readonly WeaponRuntime weapon = ref _weapons[weaponIndex];
            Vec2 aim = targetPosition;
            if (weapon.Kind != ProjectileKind.Instant)
            {
                int p = _projectiles.Allocate();
                if (p < 0) return false;
                if (weapon.Kind == ProjectileKind.Ballistic)
                {
                    // Lead the target, but never by so much that the shot flies far out of range.
                    int j = ResolveUnit(target);
                    if (j >= 0)
                    {
                        float flight = Vec2.Distance(targetPosition, muzzle) / weapon.Speed;
                        aim += _uFacing[j] * (_uSpeed[j] * flight);
                    }
                    if (weapon.Scatter > 0f) aim += _random.InCircle(weapon.Scatter);
                    Vec2 offset = aim - muzzle;
                    float length = offset.Length, limit = weapon.Range * 1.15f;
                    if (length > limit) aim = muzzle + offset * (limit / length);
                }
                Vec2 toAim = aim - muzzle;
                float distance = toAim.Length;
                Vec2 direction = toAim.NormalizedOr(new Vec2(0f, 1f));
                int ticks = Math.Max(1, (int)MathF.Ceiling(distance / (weapon.Speed * _dt)));
                _pPos[p] = muzzle;
                _pTarget[p] = weapon.Kind == ProjectileKind.Homing ? target : EntityId.None;
                _pTargetPos[p] = aim;
                _pSource[p] = source;
                _pFaction[p] = (ushort)faction;
                _pWeapon[p] = (byte)weaponIndex;
                _pStart[p] = _tick;
                if (weapon.Kind == ProjectileKind.Ballistic)
                {
                    _pVelocity[p] = toAim * (1f / (ticks * _dt));
                    _pEnd[p] = _tick + ticks;
                }
                else
                {
                    _pVelocity[p] = direction * weapon.Speed;
                    // Long enough to catch a fleeing target, short enough that nothing circles forever.
                    _pEnd[p] = _tick + ticks * 3 + _config.TickRate;
                }
            }

            Emit(new SimEvent
            {
                Type = SimEventType.ShotFired, Faction = (ushort)faction, Source = source, Target = target,
                Position = muzzle, TargetPosition = aim, Item = weaponIndex
            });
            if (weapon.Kind == ProjectileKind.Instant) Detonate(weaponIndex, faction, source, targetPosition, target);
            return true;
        }

        /// <summary>Full damage to the direct target, and splash to other enemies around the point.</summary>
        private void Detonate(int weaponIndex, int faction, EntityId source, Vec2 point, EntityId direct)
        {
            ref readonly WeaponRuntime weapon = ref _weapons[weaponIndex];
            int directUnit = ResolveUnit(direct), directTurret = ResolveTurret(direct), directHull = ResolveHull(direct);
            if (directUnit >= 0) DamageUnit(directUnit, weapon.Damage, weapon, faction, source);
            if (directTurret >= 0) DamageTurret(directTurret, weapon.Damage, weapon, faction, source);
            if (directHull >= 0) DamageHull(directHull, weapon.Damage, weapon, faction, source);
            if (weapon.Splash <= 0f) return;

            Emit(new SimEvent
            {
                Type = SimEventType.Explosion, Faction = (ushort)faction, Source = source, Position = point,
                Value = weapon.Splash, Item = weaponIndex
            });
            int found = CollectUnits(point, weapon.Splash, true);
            for (int k = 0; k < found; k++)
            {
                int j = _scratch[k];
                if (j == directUnit) continue;
                float edge = Vec2.Distance(_uPos[j], point) - _unitRadius[_uType[j]];
                DamageUnit(j, weapon.Damage * SplashShare(edge, weapon.Splash), weapon, faction, source);
            }
            int cell = _baseGrid.CellOf(point);
            for (int n = _baseGrid.Start[cell]; n < _baseGrid.Start[cell + 1]; n++)
            {
                int b = _baseGrid.Items[n];
                if (AreAllied(faction, _bOwner[b])) continue;
                float beyond = Vec2.Distance(_bPos[b], point) - HullRadius(b);
                if (b != directHull && beyond <= weapon.Splash) DamageHull(b, weapon.Damage * SplashShare(beyond, weapon.Splash), weapon, faction, source);
                for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
                {
                    if (t == directTurret || _tState[t] == (byte)TurretState.Empty) continue;
                    float edge = Vec2.Distance(_tPos[t], point) - _data.TurretRadius;
                    if (edge > weapon.Splash) continue;
                    DamageTurret(t, weapon.Damage * SplashShare(edge, weapon.Splash), weapon, faction, source);
                }
            }
        }

        private static float SplashShare(float distance, float radius) =>
            1f - 0.5f * SimMath.Clamp(distance / radius, 0f, 1f);

        private void DamageUnit(int j, float damage, in WeaponRuntime weapon, int attacker, EntityId source)
        {
            int victim = _uFaction[j];
            if (_uHp[j] <= 0f || AreAllied(attacker, victim)) return;
            damage *= _damageTable[weapon.DamageRow + _unitStats[_uType[j]].Armour];
            float whole = damage;
            if (!weapon.IgnoresShields) damage = AbsorbWithCover(j, damage, attacker);
            float absorbed = whole - damage;
            if (weapon.DisableTicks > 0) Disable(j, weapon.DisableTicks);
            float dealt = MathF.Min(damage, _uHp[j]);
            _uHp[j] -= dealt;
            RecordHit(_units.IdOf(j), _uPos[j], victim, attacker, source, dealt, absorbed);
            if (_uHp[j] > 0f) return;
            _dying[_dyingCount] = j;
            _dyingBy[_dyingCount++] = (ushort)attacker;
        }

        private void DamageTurret(int t, float damage, in WeaponRuntime weapon, int attacker, EntityId source)
        {
            int b = t / TurretSlots, victim = _bOwner[b];
            if (_tHp[t] <= 0f || AreAllied(attacker, victim) || IsUntouchable(b)) return;
            damage *= _damageTable[weapon.DamageRow + _turretStats[_tType[t]].Armour];
            float whole = damage;
            if (!weapon.IgnoresShields) damage = AbsorbDamage(b, damage, attacker);
            float absorbed = whole - damage;
            float dealt = MathF.Min(damage, _tHp[t]);
            _tHp[t] -= dealt;
            RecordHit(TurretId(t), _tPos[t], victim, attacker, source, dealt, absorbed);
            if (_tHp[t] > 0f) return;
            _dyingTurrets[_dyingTurretCount] = t;
            _dyingTurretsBy[_dyingTurretCount++] = (ushort)attacker;
        }

        private void DamageHull(int b, float damage, in WeaponRuntime weapon, int attacker, EntityId source)
        {
            int victim = _bOwner[b];
            if (!HasHull(b) || AreAllied(attacker, victim) || IsUntouchable(b)) return;
            damage *= _damageTable[weapon.DamageRow + (int)ArmourClass.Structure];
            float whole = damage;
            if (!weapon.IgnoresShields) damage = AbsorbDamage(b, damage, attacker);
            float absorbed = whole - damage, dealt = MathF.Min(damage, _bHull[b]);
            _bHull[b] -= dealt;
            _bHullHit[b] = _tick;
            RecordHit(EntityId.ForBase(b), _bPos[b], victim, attacker, source, dealt, absorbed);
            if (IsConquerable(b)) EmitConquerable(b, attacker);
        }

        private void RecordHit(EntityId target, Vec2 position, int victim, int attacker, EntityId source, float dealt, float absorbed)
        {
            _fStats[attacker].DamageDealt += dealt;
            _fStats[victim].DamageTaken += dealt;
            Emit(new SimEvent
            {
                Type = SimEventType.Hit, Faction = (ushort)victim, OtherFaction = (ushort)attacker, Source = source,
                Target = target, Position = position, Value = dealt, Item = (int)MathF.Ceiling(absorbed)
            });
        }

        // ------------------------------------------------------------------ Projectiles

        private void UpdateProjectiles()
        {
            byte[] alive = _projectiles.Alive;
            int high = _projectiles.High;
            for (int p = 0; p < high; p++)
            {
                if (alive[p] == 0 || _pStart[p] == _tick) continue;
                int weaponIndex = _pWeapon[p];
                ref readonly WeaponRuntime weapon = ref _weapons[weaponIndex];

                if (weapon.Kind == ProjectileKind.Ballistic)
                {
                    _pPos[p] += _pVelocity[p] * _dt;
                    if (_tick < _pEnd[p]) continue;
                    if (weapon.Splash > 0f) Detonate(weaponIndex, _pFaction[p], _pSource[p], _pTargetPos[p], EntityId.None);
                    _projectiles.Free(p);
                    continue;
                }

                bool tracking = GetTargetPosition(_pTarget[p], out Vec2 position, out float radius);
                if (tracking) _pTargetPos[p] = position;
                else
                {
                    _pTarget[p] = EntityId.None;
                    radius = 0f;
                }
                Vec2 offset = _pTargetPos[p] - _pPos[p];
                float distance = offset.Length, step = weapon.Speed * _dt;
                if (distance <= step + radius)
                {
                    Detonate(weaponIndex, _pFaction[p], _pSource[p], _pTargetPos[p], _pTarget[p]);
                    _projectiles.Free(p);
                    continue;
                }
                if (_tick >= _pEnd[p])
                {
                    _projectiles.Free(p);
                    continue;
                }
                Vec2 direction = offset * (1f / distance);
                _pVelocity[p] = direction * weapon.Speed;
                _pPos[p] += direction * step;
            }
        }
    }
}
