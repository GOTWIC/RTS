using System;

namespace Rts.Sim
{
    // What each unit wants to do this tick: carries out orders, picks targets, fires, and sets a movement goal.
    public sealed partial class World
    {
        private const float ArriveTolerance = 0.5f;
        private const int AcquireMask = 7; // Units without a target look for one every 8 ticks
        private const int ReconsiderMask = 31; // Units with a target look for a better one every 32 ticks
        private const int StuckMask = 63;

        private void UpdateUnits()
        {
            byte[] alive = _units.Alive;
            int high = _units.High;
            for (int i = 0; i < high; i++)
            {
                if (alive[i] == 0) continue;
                _goals[i].Active = false;
                _look[i] = default;
                if (IsDisabled(i)) continue;
                ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
                if (stats.IsCraft)
                {
                    DoCraft(i, stats);
                    continue;
                }
                if (stats.HasSecondary) FireSecondary(i, stats);
                switch (_uOrder[i].Type)
                {
                    case OrderType.Idle: DoIdle(i, stats); break;
                    case OrderType.Move: DoMove(i, stats); break;
                    case OrderType.AttackMove: DoAttackMove(i, stats); break;
                    case OrderType.Patrol: DoAttackMove(i, stats); break;
                    case OrderType.Attack: DoAttack(i, stats); break;
                    case OrderType.HoldPosition: DoHold(i, stats); break;
                    case OrderType.Capture: DoCapture(i); break;
                    case OrderType.Follow: DoFollow(i, stats); break;
                    case OrderType.Enter: DoEnter(i, stats); break;
                }
            }
        }

        // ------------------------------------------------------------------ Orders

        private void DoIdle(int i, in UnitRuntime stats)
        {
            // A lured unit may turn on enemies again once it is well on its way back.
            float fromGuard = Vec2.DistanceSquared(_uPos[i], _uGuard[i]);
            float leash = _data.LeashDistance;
            if (_uEngage[i] == EngageActive && fromGuard > leash * leash) _uEngage[i] = EngageReturning;
            bool chase = _uEngage[i] != EngageReturning || fromGuard < leash * leash * 0.25f;

            if (Engage(i, stats, chase) && chase)
            {
                if (_goals[i].Active) _uEngage[i] = EngageActive;
                return;
            }
            if (_uEngage[i] == EngageFree)
            {
                _uGuard[i] = _uPos[i];
                return;
            }
            _uEngage[i] = EngageReturning;
            if (GoTo(i, stats, _uGuard[i], stats.Speed)) _uEngage[i] = EngageFree;
        }

        private void DoMove(int i, in UnitRuntime stats)
        {
            Engage(i, stats, false);
            if (FollowFormation(i, stats)) return;
            if (GoTo(i, stats, _uOrder[i].Position, _uOrder[i].SpeedCap)) FinishOrder(i);
        }

        // Also handles Patrol, which is an attack-move that turns around at each end.
        private void DoAttackMove(int i, in UnitRuntime stats)
        {
            if (_uEngage[i] == EngageActive)
            {
                float leash = _data.LeashDistance;
                if (Vec2.DistanceSquared(_uPos[i], _uGuard[i]) > leash * leash)
                {
                    _uEngage[i] = EngageReturning;
                    _uTarget[i] = EntityId.None;
                }
            }
            // After being lured too far, march on and only shoot in passing until nothing is near any more.
            else if (_uEngage[i] == EngageReturning && ((_tick + i) & AcquireMask) == 0 &&
                     Acquire(i, stats, stats.AcquireRange).IsNone)
            {
                _uEngage[i] = EngageFree;
            }

            bool chase = _uEngage[i] != EngageReturning;
            if (Engage(i, stats, chase) && chase)
            {
                if (_uEngage[i] == EngageFree)
                {
                    _uEngage[i] = EngageActive;
                    _uGuard[i] = _uPos[i];
                }
                return;
            }
            if (_uEngage[i] == EngageActive) _uEngage[i] = EngageFree;

            if (FollowFormation(i, stats)) return;
            ref Order order = ref _uOrder[i];
            if (!GoTo(i, stats, order.Position, order.SpeedCap)) return;
            if (order.Type == OrderType.AttackMove || _uQueueCount[i] > 0)
            {
                FinishOrder(i);
                return;
            }
            Vec2 origin = order.Origin;
            order.Origin = order.Position;
            order.Position = origin;
        }

        private void DoHold(int i, in UnitRuntime stats)
        {
            if (_uQueueCount[i] > 0)
            {
                FinishOrder(i);
                return;
            }
            Engage(i, stats, false);
        }

        private void DoAttack(int i, in UnitRuntime stats)
        {
            ref Order order = ref _uOrder[i];
            int faction = _uFaction[i];
            EntityId target = order.Target;

            if (target.Kind == EntityKind.Base)
            {
                int b = target.Index;
                if (AreAllied(faction, _bOwner[b]) && IsVisible(faction, _bPos[b]))
                {
                    FinishOrder(i);
                    return;
                }
                target = EntityId.None;
                int t = ResolveTurret(_uTarget[i]);
                if (t < 0 || t / TurretSlots != b) t = NearestTurret(b, _uPos[i]);
                // The nearest turret comes into sight before the middle of the base does
                if (IsVisible(faction, _bPos[b]) || t >= 0 && IsVisible(faction, _tPos[t]))
                {
                    // Behind its turrets a home station has hit points of its own
                    if (t < 0 && (!HasHull(b) || IsUntouchable(b)))
                    {
                        FinishOrder(i);
                        return;
                    }
                    target = t >= 0 ? TurretId(t) : order.Target;
                }
            }

            if (!IsHostileVisible(faction, target, out Vec2 position, out float radius))
            {
                _uTarget[i] = EntityId.None;
                // The target is dead or hidden. The unit must not know which, so it looks where it last saw it.
                bool isBase = order.Target.Kind == EntityKind.Base;
                if (!isBase && IsVisible(faction, order.Position)) FinishOrder(i);
                else if (GoTo(i, stats, order.Position, stats.Speed, isBase ? _obstacleRadius[order.Target.Index] + stats.Radius + 6f : 0f)) FinishOrder(i);
                return;
            }

            if (order.Target.Kind != EntityKind.Base) order.Position = position;
            _uTarget[i] = target;
            float distance = Vec2.Distance(position, _uPos[i]) - radius;
            if (distance < stats.MinRange)
            {
                Vec2 away = (_uPos[i] - position).NormalizedOr(-_uFacing[i]);
                SetGoal(i, position + away * (stats.MinRange + radius + 15f), 0f, stats.Speed, true);
            }
            else if (distance <= stats.EngageRange)
            {
                TurnToFire(i, position);
                TryFire(i, stats, target, position);
            }
            else
            {
                SetGoal(i, position, stats.EngageRange * 0.92f + radius, stats.Speed, true);
            }
        }

        private void DoCapture(int i)
        {
            ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
            ref Order order = ref _uOrder[i];
            int b = order.Target.Index;
            if (AreAllied(_uFaction[i], _bOwner[b]))
            {
                FinishOrder(i);
                return;
            }
            // Waits at its spot, and only moves back when it was pushed well away from it.
            if (_uEngage[i] == EngageFree && Vec2.DistanceSquared(_uPos[i], order.Position) < 16f) return;
            _uEngage[i] = EngageActive;
            if (GoTo(i, stats, order.Position, order.SpeedCap)) _uEngage[i] = EngageFree;
        }

        private void DoFollow(int i, in UnitRuntime stats)
        {
            EntityId target = _uOrder[i].Target;
            int faction = _uFaction[i];
            Vec2 position;
            float stop;
            if (target.Kind == EntityKind.Base)
            {
                int b = target.Index;
                if (!AreAllied(faction, _bOwner[b]))
                {
                    FinishOrder(i);
                    return;
                }
                position = _bPos[b];
                stop = _obstacleRadius[b] + stats.Radius + 12f;
            }
            else
            {
                int j = ResolveUnit(target);
                if (j < 0 || !AreAllied(faction, _uFaction[j]))
                {
                    FinishOrder(i);
                    return;
                }
                position = _uPos[j];
                stop = stats.Radius + _unitRadius[_uType[j]] + 12f;
                if (stats.CanRepair && _uHp[j] < _unitStats[_uType[j]].MaxHp) _uTarget[i] = target;
            }
            Engage(i, stats, false);

            float distance = Vec2.Distance(position, _uPos[i]);
            if (_uEngage[i] != EngageActive && distance <= stop + 10f) return;
            _uEngage[i] = distance <= stop + 1f ? EngageFree : EngageActive;
            if (_uEngage[i] == EngageActive) SetGoal(i, position, stop, stats.Speed, true);
        }

        private void FinishOrder(int i)
        {
            if (_uQueueCount[i] == 0)
            {
                StartOrder(i, default);
                return;
            }
            int first = i * _config.MaxQueuedOrders;
            Order next = _uQueue[first];
            _uQueueCount[i]--;
            Array.Copy(_uQueue, first + 1, _uQueue, first, _uQueueCount[i]);
            StartOrder(i, next);
        }

        private void StartOrder(int i, in Order order)
        {
            _uOrder[i] = order;
            _uEngage[i] = EngageFree;
            _uGuard[i] = _uPos[i];
            _uStuckFrom[i] = _uPos[i];
            _uStuckStrikes[i] = 0;
            _uDetour[i] = 0;
            if (order.Type == OrderType.Attack || order.Type == OrderType.Capture) _uTarget[i] = EntityId.None;
        }

        // ------------------------------------------------------------------ Movement goals

        private void SetGoal(int i, Vec2 position, float stopDistance, float speed, bool brake)
        {
            ref Goal goal = ref _goals[i];
            goal.Position = position;
            goal.StopDistance = stopDistance;
            goal.Speed = speed;
            goal.Brake = brake;
            goal.Active = true;
        }

        /// <summary>Heads for a point. True once there, or once it is clear that the unit cannot get closer.</summary>
        private bool GoTo(int i, in UnitRuntime stats, Vec2 position, float speed, float stopDistance = 0f)
        {
            bool passThrough = _uQueueCount[i] > 0;
            float tolerance = stopDistance + (passThrough ? stats.Radius * 2f + _uSpeed[i] * 0.25f : ArriveTolerance);
            if (Vec2.DistanceSquared(_uPos[i], position) <= tolerance * tolerance) return true;

            if (((_tick + i) & StuckMask) == 0)
            {
                float expected = MathF.Min(speed * (StuckMask + 1) * _dt * 0.1f, 5f);
                bool moved = Vec2.DistanceSquared(_uPos[i], _uStuckFrom[i]) > expected * expected;
                _uStuckFrom[i] = _uPos[i];
                if (moved)
                {
                    _uStuckStrikes[i] = 0;
                }
                else
                {
                    if (++_uStuckStrikes[i] >= 4) return true;
                    // Perhaps the other way around is open.
                    _uDetour[i] = (sbyte)(_uDetour[i] >= 0 ? -sbyte.MaxValue : sbyte.MaxValue);
                }
            }
            SetGoal(i, position, stopDistance, speed, !passThrough);
            return false;
        }

        // ------------------------------------------------------------------ Targets

        /// <summary>
        /// Keeps a target and acts on it: shoots or repairs in range, and goes after it if allowed to chase.
        /// Returns true if there is a target.
        /// </summary>
        private bool Engage(int i, in UnitRuntime stats, bool chase)
        {
            if (stats.EngageRange <= 0f) return false;
            if (HoldsFire(i, stats))
            {
                _uTarget[i] = EntityId.None;
                return false;
            }
            float searchRange = chase ? stats.AcquireRange : stats.EngageRange;
            EntityId target = _uTarget[i];
            Vec2 position = default;
            float radius = 0f, distance = 0f;
            bool lost = false;

            if (!target.IsNone)
            {
                bool usable = stats.HasWeapon || stats.HangarSize > 0
                    ? IsHostileVisible(_uFaction[i], target, out position, out radius)
                    : NeedsRepair(_uFaction[i], target, out position, out radius);
                distance = Vec2.Distance(position, _uPos[i]) - radius;
                if (!usable || distance < stats.MinRange || distance > (chase ? searchRange * 1.15f : searchRange))
                {
                    target = EntityId.None;
                    lost = true;
                }
            }

            int phase = _tick + i;
            if (target.IsNone ? lost || (phase & AcquireMask) == 0 : (phase & ReconsiderMask) == 0)
            {
                EntityId found = Acquire(i, stats, searchRange);
                if (!found.IsNone && found != target)
                {
                    target = found;
                    GetTargetPosition(target, out position, out radius);
                    distance = Vec2.Distance(position, _uPos[i]) - radius;
                }
            }
            _uTarget[i] = target;
            if (target.IsNone) return false;

            if (distance <= stats.EngageRange)
            {
                TurnToFire(i, position);
                if (stats.HasWeapon) TryFire(i, stats, target, position);
                else if (stats.CanRepair) Repair(i, stats, target, position);
            }
            else if (chase)
            {
                SetGoal(i, position, stats.EngageRange * 0.92f + radius, stats.Speed, true);
            }
            return true;
        }

        /// <summary>
        /// Ships only turn when the target is outside their fire arc, and no further than it takes. Repairers have no
        /// arc.
        /// </summary>
        private void TurnToFire(int i, Vec2 position)
        {
            ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
            if (!stats.HasWeapon) return;
            float arcCos = _weapons[_uType[i]].ArcCos;
            if (arcCos <= -1f) return;
            Vec2 offset = position - _uPos[i];
            if (InArc(Vec2.Dot(offset, _uFacing[i]), offset.LengthSquared, arcCos)) return;
            _look[i] = offset;
        }

        private EntityId Acquire(int i, in UnitRuntime stats, float range)
        {
            EntityId found = AcquireLiving(i, stats, range);
            if (!found.IsNone || !stats.HasWeapon && stats.HangarSize <= 0) return found;
            OrderType order = _uOrder[i].Type;
            return order == OrderType.Idle || order == OrderType.HoldPosition ? AcquireHull(_uFaction[i], _uPos[i], range) : EntityId.None;
        }

        private EntityId AcquireLiving(int i, in UnitRuntime stats, float range)
        {
            if (stats.HasWeapon)
                return AcquireEnemy(_uFaction[i], _uPos[i], range, stats.MinRange, _uType[i], _uFacing[i], _weapons[_uType[i]].ArcCos);
            // A carrier looks for what its craft are good at
            if (stats.HangarSize > 0)
                return AcquireEnemy(_uFaction[i], _uPos[i], range, 0f, (int)_data.Units[_uType[i]].Hangar.Craft);
            return stats.CanRepair ? AcquireRepair(i, range) : EntityId.None;
        }

        // Each repairer has its own taste, so that a group spreads over several patients instead of all
        // treating the same one. Always the same for a pair, so nobody changes its mind for no reason.
        private static float RepairTaste(int self, int other)
        {
            uint h = (uint)self * 2654435761u ^ (uint)other * 2246822519u;
            h = (h ^ h >> 15) * 3266489917u;
            return 0.4f + 0.6f * ((h ^ h >> 13) & 1023) / 1023f;
        }

        // A badly damaged ally in range. Turrets count too, but units come first.
        private EntityId AcquireRepair(int self, float range)
        {
            int faction = _uFaction[self];
            Vec2 center = _uPos[self];
            float best = 0f;
            EntityId bestId = EntityId.None;
            int found = CollectUnits(center, range, true);
            for (int k = 0; k < found; k++)
            {
                int j = _scratch[k];
                if (j == self || !AreAllied(faction, _uFaction[j])) continue;
                float score = (1f - _uHp[j] / _unitStats[_uType[j]].MaxHp) * RepairTaste(self, j);
                if (score <= best) continue;
                best = score;
                bestId = _units.IdOf(j);
            }
            if (!bestId.IsNone) return bestId;

            int cell = _baseGrid.CellOf(center);
            for (int k = _baseGrid.Start[cell]; k < _baseGrid.Start[cell + 1]; k++)
            {
                int b = _baseGrid.Items[k];
                if (!AreAllied(faction, _bOwner[b])) continue;
                for (int t = b * TurretSlots; t < (b + 1) * TurretSlots; t++)
                {
                    if (_tState[t] != (byte)TurretState.Active || _tHp[t] <= 0f) continue;
                    float reach = range + _data.TurretRadius;
                    if (Vec2.DistanceSquared(_tPos[t], center) > reach * reach) continue;
                    float score = (1f - _tHp[t] / _turretStats[_tType[t]].MaxHp) * RepairTaste(self, t);
                    if (score <= best) continue;
                    best = score;
                    bestId = TurretId(t);
                }
            }
            return bestId;
        }

        private bool NeedsRepair(int faction, EntityId target, out Vec2 position, out float radius)
        {
            position = default;
            radius = 0f;
            int j = ResolveUnit(target);
            if (j >= 0)
            {
                position = _uPos[j];
                radius = _unitRadius[_uType[j]];
                return AreAllied(faction, _uFaction[j]) && _uHp[j] < _unitStats[_uType[j]].MaxHp;
            }
            int t = ResolveTurret(target);
            if (t < 0) return false;
            position = _tPos[t];
            radius = _data.TurretRadius;
            return _tState[t] == (byte)TurretState.Active && AreAllied(faction, _bOwner[t / TurretSlots]) &&
                   _tHp[t] < _turretStats[_tType[t]].MaxHp;
        }

        /// <summary>Ticks between two <see cref="SimEventType.Repairing"/> events of one unit.</summary>
        public const int RepairEventTicks = 8;

        private void Repair(int i, in UnitRuntime stats, EntityId target, Vec2 targetPosition)
        {
            EntityId self = _units.IdOf(i);
            if ((_tick + self.Index) % RepairEventTicks == 0)
            {
                Emit(new SimEvent
                {
                    Type = SimEventType.Repairing, Faction = (ushort)_uFaction[i], Source = self, Target = target, Position = _uPos[i], TargetPosition = targetPosition
                });
            }
            int j = ResolveUnit(target);
            if (j >= 0)
            {
                float amount = MathF.Min(stats.RepairPerTick, _unitStats[_uType[j]].MaxHp - _uHp[j]);
                _uHp[j] += amount;
                _fStats[_uFaction[i]].DamageRepaired += amount;
                return;
            }
            int t = ResolveTurret(target);
            if (t < 0) return;
            float turretAmount = MathF.Min(stats.RepairPerTick, _turretStats[_tType[t]].MaxHp - _tHp[t]);
            _tHp[t] += turretAmount;
            _fStats[_uFaction[i]].DamageRepaired += turretAmount;
        }

        private void TryFire(int i, in UnitRuntime stats, EntityId target, Vec2 targetPosition)
        {
            if (!stats.HasWeapon || _tick < _uNextFire[i]) return;
            int weapon = _uType[i];
            Vec2 toTarget = (targetPosition - _uPos[i]).NormalizedOr(_uFacing[i]);
            if (Vec2.Dot(toTarget, _uFacing[i]) < _weapons[weapon].ArcCos) return;
            float voidCost = _weapons[weapon].VoidCost;
            if (voidCost > 0f && _fVoid[_uFaction[i]] < voidCost) return;
            Vec2 muzzle = _uPos[i] + toTarget * stats.Radius;
            if (!Fire(weapon, _uFaction[i], _units.IdOf(i), muzzle, target, targetPosition)) return;
            _uNextFire[i] = _tick + _weapons[weapon].CooldownTicks;
            _fVoid[_uFaction[i]] -= voidCost;
            if (stats.CloakTicks > 0) _uVisibleUntil[i] = _tick + stats.CloakTicks;
        }
    }
}
