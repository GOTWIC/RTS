using System;

namespace Rts.Sim
{
    // The only entry point for player and AI input. Nothing in a command is trusted.
    public sealed partial class World
    {
        private const float FormationSpacing = 2.2f; // Of two unit radii; wide enough that the shape shows and ships can turn

        private readonly int[] _commandUnits;
        private readonly float[] _commandKeys;
        private readonly int[] _commandStamp; // Marks units already in the list, to drop duplicates
        private int _commandStampValue;

        /// <summary>
        /// Checks a command and carries it out at once. <paramref name="factionId"/> must come from the connection,
        /// not from the message. Never throws. A rejection also raises an <see cref="SimEventType.OrderRejected"/> event.
        /// </summary>
        public RejectReason Submit(int factionId, in Command command)
        {
            if (factionId <= Neutral || factionId > _factionCapacity || _fState[factionId] == (byte)FactionState.Unused)
                return RejectReason.InvalidFaction;
            RejectReason reason =
                _fState[factionId] != (byte)FactionState.Alive ? RejectReason.FactionEliminated :
                _matchOver ? RejectReason.MatchOver :
                Apply(factionId, command);
            if (reason != RejectReason.None)
            {
                Emit(new SimEvent
                {
                    Type = SimEventType.OrderRejected, Reason = reason, Faction = (ushort)factionId,
                    Item = (int)command.Type
                });
            }
            return reason;
        }

        private RejectReason Apply(int faction, in Command command)
        {
            switch (command.Type)
            {
                case CommandType.Move:
                case CommandType.AttackMove:
                case CommandType.Patrol:
                case CommandType.Attack:
                case CommandType.Stop:
                case CommandType.HoldPosition:
                case CommandType.Capture:
                case CommandType.Follow:
                case CommandType.OpenWormhole:
                    return ApplyToUnits(faction, command);
                case CommandType.TrainUnit:
                case CommandType.CancelTraining:
                case CommandType.SetRally:
                case CommandType.ClearRally:
                case CommandType.BuildTurret:
                case CommandType.CancelTurret:
                case CommandType.UpgradeBase:
                case CommandType.CancelUpgrade:
                case CommandType.UpgradeStructure:
                case CommandType.CancelStructure:
                    return ApplyToBase(faction, command);
                default:
                    return RejectReason.UnknownCommand;
            }
        }

        // ------------------------------------------------------------------ Bases

        private RejectReason ApplyToBase(int faction, in Command command)
        {
            int b = command.BaseIndex;
            if (!IsBaseIndex(b)) return RejectReason.InvalidBase;
            if (_bOwner[b] != faction) return RejectReason.NotOwner;

            switch (command.Type)
            {
                case CommandType.TrainUnit: return Train(faction, b, command.ItemType, command.Slot);
                case CommandType.CancelTraining: return CancelTraining(faction, b, command.ItemType, command.Slot);
                case CommandType.SetRally:
                    if (!command.Position.IsFinite) return RejectReason.InvalidPosition;
                    _bHasRally[b] = 1;
                    _bRally[b] = ClampToMap(command.Position, _largestUnitRadius);
                    _bRallyCount[b] = 0;
                    return RejectReason.None;
                case CommandType.ClearRally:
                    _bHasRally[b] = 0;
                    _bRally[b] = default;
                    _bRallyCount[b] = 0;
                    return RejectReason.None;
                case CommandType.BuildTurret:
                {
                    if (command.Slot < 0 || command.Slot >= TurretSlots) return RejectReason.InvalidSlot;
                    if (command.ItemType < 0 || command.ItemType >= _turretStats.Length) return RejectReason.InvalidType;
                    int t = b * TurretSlots + command.Slot;
                    if (_tState[t] != (byte)TurretState.Empty) return RejectReason.SlotOccupied;
                    if (_tick < _tBlockedUntil[t]) return RejectReason.NotReady;
                    if (!TrySpend(faction, _data.Turrets[command.ItemType].Cost)) return RejectReason.InsufficientResources;
                    PlaceTurret(t, command.ItemType, false);
                    return RejectReason.None;
                }
                case CommandType.CancelTurret:
                {
                    if (command.Slot < 0 || command.Slot >= TurretSlots) return RejectReason.InvalidSlot;
                    int t = b * TurretSlots + command.Slot;
                    if (_tState[t] == (byte)TurretState.Empty) return RejectReason.SlotEmpty;
                    if (_tState[t] == (byte)TurretState.Active) return RejectReason.SlotOccupied;
                    Refund(faction, _data.Turrets[_tType[t]].Cost);
                    ClearTurret(t);
                    return RejectReason.None;
                }
                case CommandType.UpgradeBase:
                    if (_bTier[b] >= _data.BaseTiers.Length - 1) return RejectReason.MaxTier;
                    if (_bUpgrade[b] >= 0f) return RejectReason.AlreadyUpgrading;
                    if (!TrySpend(faction, _data.BaseTiers[_bTier[b]].UpgradeCost)) return RejectReason.InsufficientResources;
                    _bUpgrade[b] = 0f;
                    return RejectReason.None;
                case CommandType.UpgradeStructure:
                {
                    if (command.ItemType < 0 || command.ItemType >= StructureCount) return RejectReason.InvalidType;
                    var type = (StructureType)command.ItemType;
                    int s = b * StructureCount + command.ItemType;
                    if (_sLevel[s] >= _data.Structures[command.ItemType].Levels.Length) return RejectReason.MaxTier;
                    if (_sUpgrade[s] >= 0f) return RejectReason.AlreadyUpgrading;
                    if (_sLevel[s] >= _data.LevelLimit(type, _bTier[b] + 1)) return RejectReason.TierTooLow;
                    // A home base cannot be hurt, so a better shield would be money for nothing.
                    if (type == StructureType.Shield && IsSafeHome(b)) return RejectReason.HomeBase;
                    if (!TrySpend(faction, LevelOf(b, type).UpgradeCost)) return RejectReason.InsufficientResources;
                    _sUpgrade[s] = 0f;
                    return RejectReason.None;
                }
                case CommandType.CancelStructure:
                {
                    if (command.ItemType < 0 || command.ItemType >= StructureCount) return RejectReason.InvalidType;
                    int s = b * StructureCount + command.ItemType;
                    if (_sUpgrade[s] < 0f) return RejectReason.NotUpgrading;
                    Refund(faction, LevelOf(b, (StructureType)command.ItemType).UpgradeCost);
                    _sUpgrade[s] = -1f;
                    if (command.ItemType == (int)StructureType.Shield && _bShieldDownUntil[b] != 0) _bShield[b] = 0f;
                    return RejectReason.None;
                }
                default: // CancelUpgrade
                    if (_bUpgrade[b] < 0f) return RejectReason.NotUpgrading;
                    Refund(faction, _data.BaseTiers[_bTier[b]].UpgradeCost);
                    _bUpgrade[b] = -1f;
                    return RejectReason.None;
            }
        }

        private int QueuePlace(int b, int type)
        {
            for (int k = 0; k < _bQueueCount[b]; k++) if (_bQueue[b * QueueTypes + k] == type) return k;
            return -1;
        }

        // Ships are paid for while they are built, so any number of them can wait.
        private RejectReason Train(int faction, int b, int type, int amount)
        {
            if (type < 0 || type >= _unitStats.Length || _unitStats[type].IsCraft) return RejectReason.InvalidType;
            if (!_data.CanBuild((BaseKind)_bKind[b], (UnitType)type)) return RejectReason.WrongBase;
            if (amount < 1) return RejectReason.InvalidSlot;
            int place = QueuePlace(b, type);
            if (place < 0)
            {
                if (_bQueueCount[b] >= QueueTypes) return RejectReason.QueueFull;
                place = _bQueueCount[b]++;
                _bQueue[b * QueueTypes + place] = (byte)type;
            }
            int slot = b * QueueTypes + place;
            if (_bQueueAmount[slot] >= MaxQueued) return RejectReason.QueueFull;
            _bQueueAmount[slot] = amount >= MaxQueued ? MaxQueued : Math.Min(MaxQueued, _bQueueAmount[slot] + amount);
            if (_bBuilding[b] == 0) StartProduction(b);
            return RejectReason.None;
        }

        // The one on the pad goes last, and what was paid for it comes back.
        private RejectReason CancelTraining(int faction, int b, int type, int amount)
        {
            if (type < 0 || type >= _unitStats.Length) return RejectReason.InvalidType;
            if (amount < 1) return RejectReason.InvalidSlot;
            int place = QueuePlace(b, type);
            if (place < 0) return RejectReason.SlotEmpty;
            int waiting = _bQueueAmount[b * QueueTypes + place];
            if (place == 0 && _bBuilding[b] != 0 && amount >= waiting)
            {
                Refund(faction, _data.Units[type].Cost, _bProduction[b] / _data.Units[type].BuildTime);
                _bBuilding[b] = 0;
                _bProduction[b] = 0f;
            }
            RemoveFromQueue(b, place, Math.Min(amount, waiting));
            return RejectReason.None;
        }

        // ------------------------------------------------------------------ Units

        private RejectReason ApplyToUnits(int faction, in Command command)
        {
            if (command.Units == null || command.UnitCount <= 0 || command.UnitCount > command.Units.Length)
                return RejectReason.InvalidUnitList;
            if (command.UnitCount > _config.MaxUnitsPerCommand) return RejectReason.TooManyUnits;
            bool needsPosition = command.Type == CommandType.Move || command.Type == CommandType.AttackMove ||
                                 command.Type == CommandType.Patrol || command.Type == CommandType.OpenWormhole;
            if (needsPosition && !command.Position.IsFinite) return RejectReason.InvalidPosition;
            bool spread = command.PathCount > 0 && (command.Type == CommandType.Move || command.Type == CommandType.AttackMove || command.Type == CommandType.Patrol);
            if (spread)
            {
                if (command.Path == null || command.PathCount < 2 || command.PathCount > MaxPathPoints || command.PathCount > command.Path.Length) return RejectReason.InvalidPosition;
                for (int k = 0; k < command.PathCount; k++) if (!command.Path[k].IsFinite) return RejectReason.InvalidPosition;
            }

            int count = 0;
            if (_commandStampValue == int.MaxValue)
            {
                Array.Clear(_commandStamp, 0, _commandStamp.Length);
                _commandStampValue = 0;
            }
            _commandStampValue++;
            for (int k = 0; k < command.UnitCount; k++)
            {
                int i = ResolveUnit(command.Units[k]);
                if (i < 0 || _uFaction[i] != faction || _unitStats[_uType[i]].IsCraft || _commandStamp[i] == _commandStampValue) continue;
                _commandStamp[i] = _commandStampValue;
                _commandUnits[count++] = i;
            }
            if (count == 0) return RejectReason.NoValidUnits;
            if (command.Type == CommandType.OpenWormhole) return OpenWormhole(faction, count, command.Position);

            // Moving to the end of a wormhole means going through it.
            bool enters = false;
            Vec2 entrance = default;
            if (!spread && (command.Type == CommandType.Move || command.Type == CommandType.AttackMove))
            {
                int w = WormholeAt(command.Position, _data.WormholeRadius, out bool isNear);
                if (w >= 0) entrance = isNear ? _wNear[w] : _wFar[w];
                enters = w >= 0 && CanSee(faction, _wFaction[w], entrance);
                if (enters) count = KeepUnits(count, 3);
                if (count == 0) return RejectReason.WrongUnitType;
            }

            Vec2 targetPosition = default;
            if (command.Type == CommandType.Attack || command.Type == CommandType.Capture)
            {
                // Say why, but only to someone who sees the base and so knows already.
                int b = command.Target.Kind == EntityKind.Base ? command.Target.Index
                    : command.Target.Kind == EntityKind.Turret ? command.Target.Index / TurretSlots : -1;
                if (IsBaseIndex(b) && !AreAllied(faction, _bOwner[b]) && IsVisible(faction, _bPos[b]))
                {
                    if (IsSafeHome(b)) return RejectReason.HomeBase;
                    if (command.Type == CommandType.Attack && IsUntouchable(b)) return RejectReason.Protected;
                }
            }
            if (command.Type == CommandType.Attack)
            {
                if (!CanAttack(faction, command.Target, out targetPosition)) return RejectReason.InvalidTarget;
                count = KeepUnits(count, 0);
                if (count == 0) return RejectReason.WrongUnitType;
            }
            else if (command.Type == CommandType.Capture)
            {
                if (!IsKnownForeignBase(faction, command.Target)) return RejectReason.InvalidTarget;
                count = KeepUnits(count, 1);
                if (count == 0) return RejectReason.WrongUnitType;
            }
            else if (command.Type == CommandType.Follow)
            {
                if (!CanFollow(faction, command.Target)) return RejectReason.InvalidTarget;
                int target = ResolveUnit(command.Target);
                if (target >= 0) count = DropUnit(count, target);
                if (count == 0) return RejectReason.InvalidTarget;
            }

            if (command.Queued && command.Type != CommandType.Stop)
            {
                int before = count;
                count = KeepUnits(count, 2);
                if (count == 0 && before > 0) return RejectReason.OrderQueueFull;
            }

            for (int k = 0; k < count && enters; k++)
            {
                int i = _commandUnits[k];
                Give(i, new Order { Type = OrderType.Enter, Position = entrance, SpeedCap = _unitStats[_uType[i]].Speed }, command.Queued);
            }
            if (enters) return RejectReason.None;
            if (spread)
            {
                OrderAlong(command.Type == CommandType.Move ? OrderType.Move : command.Type == CommandType.Patrol ? OrderType.Patrol : OrderType.AttackMove,
                    count, command.Path.AsSpan(0, command.PathCount), command.Queued);
                return RejectReason.None;
            }

            switch (command.Type)
            {
                case CommandType.Move:
                    OrderFormation(OrderType.Move, count, command.Position, command.Queued);
                    break;
                case CommandType.AttackMove:
                    OrderFormation(OrderType.AttackMove, count, command.Position, command.Queued);
                    break;
                case CommandType.Patrol:
                    OrderFormation(OrderType.Patrol, count, command.Position, command.Queued);
                    break;
                case CommandType.Capture:
                    OrderCapture(count, command.Target, command.Queued);
                    break;
                default:
                    OrderType type = command.Type == CommandType.Attack ? OrderType.Attack
                        : command.Type == CommandType.Follow ? OrderType.Follow
                        : command.Type == CommandType.HoldPosition ? OrderType.HoldPosition
                        : OrderType.Idle;
                    for (int k = 0; k < count; k++)
                    {
                        int i = _commandUnits[k];
                        Give(i, new Order
                        {
                            Type = type,
                            Target = type == OrderType.Attack || type == OrderType.Follow ? command.Target : EntityId.None,
                            Position = targetPosition,
                            SpeedCap = _unitStats[_uType[i]].Speed
                        }, command.Queued && type != OrderType.Idle);
                        if (type == OrderType.Idle) _uTarget[i] = EntityId.None;
                    }
                    break;
            }
            return RejectReason.None;
        }

        private bool CanAttack(int faction, EntityId target, out Vec2 position)
        {
            position = default;
            if (target.Kind != EntityKind.Base) return IsHostileVisible(faction, target, out position, out _);
            if (!IsKnownForeignBase(faction, target)) return false;
            position = _bPos[target.Index];
            return true;
        }

        // Bases stay valid targets after they were seen once. An own or allied base is always in sight, so
        // refusing those tells the sender nothing new.
        private bool IsKnownForeignBase(int faction, EntityId target)
        {
            int b = target.Index;
            return target.Kind == EntityKind.Base && IsBaseIndex(b) && target == EntityId.ForBase(b) &&
                   !AreAllied(faction, _bOwner[b]) && IsExplored(faction, _bPos[b]);
        }

        private bool CanFollow(int faction, EntityId target)
        {
            if (target.Kind == EntityKind.Base)
                return IsBaseIndex(target.Index) && target == EntityId.ForBase(target.Index) &&
                       AreAllied(faction, _bOwner[target.Index]);
            int i = ResolveUnit(target);
            return i >= 0 && AreAllied(faction, _uFaction[i]);
        }

        // Filters _commandUnits in place. Rule 0: armed. 1: can capture. 2: has room for another queued order. 3: fits a wormhole.
        private int KeepUnits(int count, int rule)
        {
            int kept = 0;
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                bool keep = rule == 0 ? _unitStats[_uType[i]].HasWeapon || _unitStats[_uType[i]].HangarSize > 0
                    : rule == 3 ? _unitStats[_uType[i]].Size < (int)ShipSize.ExtraLarge
                    : rule == 1 ? _unitStats[_uType[i]].CanCapture
                    : _uOrder[i].Type == OrderType.Idle || _uQueueCount[i] < _config.MaxQueuedOrders;
                if (keep) _commandUnits[kept++] = i;
            }
            return kept;
        }

        private int DropUnit(int count, int unit)
        {
            int kept = 0;
            for (int k = 0; k < count; k++)
                if (_commandUnits[k] != unit) _commandUnits[kept++] = _commandUnits[k];
            return kept;
        }

        // The caller has made sure that a queued order fits.
        private void Give(int i, in Order order, bool queued)
        {
            if (queued && _uOrder[i].Type != OrderType.Idle)
            {
                _uQueue[i * _config.MaxQueuedOrders + _uQueueCount[i]++] = order;
                return;
            }
            _uQueueCount[i] = 0;
            StartOrder(i, order);
        }

        // Where the unit will be when it gets to a newly queued order.
        private Vec2 LastWaypoint(int i, bool queued)
        {
            if (!queued) return _uPos[i];
            for (int k = _uQueueCount[i] - 1; k >= -1; k--)
            {
                ref readonly Order order = ref (k < 0 ? ref _uOrder[i] : ref _uQueue[i * _config.MaxQueuedOrders + k]);
                if (order.Type == OrderType.Move || order.Type == OrderType.AttackMove || order.Type == OrderType.Patrol ||
                    order.Type == OrderType.Capture) return order.Position;
                // It comes out somewhere at the other end.
                if (order.Type != OrderType.Enter) continue;
                int w = WormholeAt(order.Position, 1f, out bool isNear);
                if (w >= 0) return isNear ? _wFar[w] : _wNear[w];
            }
            return _uPos[i];
        }

        /// <summary>
        /// Gives every unit its own slot in a diamond around the destination, one corner pointing the way the group
        /// travels. Sturdy units stand in front, artillery at the back. Slots go to units by their side of the group,
        /// so paths rarely cross. Everyone sets its speed so that all arrive together: the diamond takes shape on
        /// the way, not only at its end.
        /// </summary>
        private void OrderFormation(OrderType type, int count, Vec2 destination, bool queued)
        {
            Vec2 center = default;
            for (int k = 0; k < count; k++) center += LastWaypoint(_commandUnits[k], queued);
            center *= 1f / count;
            destination = ClampToMap(destination, 0f);
            Vec2 forward = (destination - center).NormalizedOr(_uFacing[_commandUnits[0]]);

            // Extra large ships fly alone: they are never part of a diamond.
            int small = 0;
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                if (_unitStats[_uType[i]].Size == (int)ShipSize.ExtraLarge) continue;
                _commandUnits[k] = _commandUnits[small];
                _commandUnits[small++] = i;
            }
            float slowest = float.MaxValue, room = 0f;
            for (int k = 0; k < small; k++) slowest = MathF.Min(slowest, _unitStats[_uType[_commandUnits[k]]].Speed);
            for (int k = small; k < count; k++)
            {
                int kind = _uType[_commandUnits[k]];
                room = MathF.Max(room, (_unitRadius[kind] + _unitBeyond[kind]) * 2.2f);
            }

            // The others escort at most one of them, which goes behind their diamond and sets the pace.
            int large = count - small, escorted = small > 0 && large > 0 ? small + large / 2 : -1;
            float gap = escorted < 0 ? 0f : (DiamondDepth(0, small) + room) * 0.5f;
            if (large > 0) PlaceAlone(type, small, large, small > 0 ? large / 2 : (large - 1) * 0.5f, destination - forward * (gap * 0.5f), forward, room, queued);
            if (escorted >= 0) slowest = MathF.Min(slowest, _unitStats[_uType[_commandUnits[escorted]]].Speed);
            if (small == 0) return;
            destination += forward * (gap * 0.5f);
            if (!MoveFormation(type, small, destination, slowest, SpacingOf(0, small), queued)) PlaceDiamond(type, 0, small, center, destination, forward, slowest, queued);
        }

        // Side by side with room to turn, each at its own speed; number middle goes to the destination. Afterwards they are sorted from left to right.
        private void PlaceAlone(OrderType type, int from, int count, float middle, Vec2 destination, Vec2 forward, float room, bool queued)
        {
            Vec2 right = new Vec2(forward.Z, -forward.X);
            for (int k = from; k < from + count; k++) _commandKeys[k] = Vec2.Dot(LastWaypoint(_commandUnits[k], queued), right);
            Array.Sort(_commandKeys, _commandUnits, from, count);
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[from + k];
                Vec2 slot = FreePoint(destination + right * ((k - middle) * room), _unitRadius[_uType[i]]);
                Give(i, new Order { Type = type, Position = slot, SpeedCap = _unitStats[_uType[i]].Speed, Origin = LastWaypoint(i, queued) }, queued);
            }
        }

        // Room between two ships in a formation of these.
        private float SpacingOf(int from, int count)
        {
            float largest = 0f;
            for (int k = from; k < from + count; k++) largest = MathF.Max(largest, _unitStats[_uType[_commandUnits[k]]].Radius);
            return largest * 2f * FormationSpacing;
        }

        // From the first row to the last, with half a gap at both ends.
        private float DiamondDepth(int from, int count)
        {
            int side = DiamondSide(count), rows = 0;
            for (int left = count; left > 0; rows++) left -= Math.Min(left, DiamondRow(rows, side, count));
            return rows * SpacingOf(from, count) * 0.70710678f + SpacingOf(from, count) * 0.3f;
        }

        private static int DiamondSide(int count) => Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(count) - 1e-4f));

        private void PlaceDiamond(OrderType type, int from, int count, Vec2 center, Vec2 destination, Vec2 forward, float slowest, bool queued)
        {
            Vec2 right = new Vec2(forward.Z, -forward.X);

            // Front to back: by rank first, then by who is ahead now.
            for (int k = from; k < from + count; k++)
            {
                int i = _commandUnits[k];
                float ahead = Vec2.Dot(LastWaypoint(i, queued) - center, forward) / (_half * 8f); // Within -1..1
                _commandKeys[k] = _unitStats[_uType[i]].FormationRank * 4f - ahead;
            }
            Array.Sort(_commandKeys, _commandUnits, from, count);

            // Rows of 1, 2, ... side, ... 2, 1 ships, each half a gap further out than the one before: a square on its
            // corner. When the last rows stay empty the diamond has a blunt tail. Two ships fly side by side.
            int side = DiamondSide(count);
            float spacing = SpacingOf(from, count);
            float across = spacing * 1.41421356f, along = spacing * 0.70710678f;
            float depth = 0f;
            for (int row = 0, left = count; left > 0; row++)
            {
                int inRow = Math.Min(left, DiamondRow(row, side, count));
                depth += row * along * inRow;
                left -= inRow;
            }
            depth /= count; // The middle of the ships, not of the full diamond, goes to the destination
            float travel = MathF.Max(1f, (destination - center).Length);
            int formation = NewFormation(count).Id;
            for (int row = 0, first = from; first < from + count; row++)
            {
                int inRow = Math.Min(DiamondRow(row, side, count), from + count - first);
                for (int k = first; k < first + inRow; k++)
                    _commandKeys[k] = Vec2.Dot(LastWaypoint(_commandUnits[k], queued), right);
                Array.Sort(_commandKeys, _commandUnits, first, inRow);
                for (int column = 0; column < inRow; column++)
                {
                    int i = _commandUnits[first + column];
                    var place = new Vec2((column - (inRow - 1) * 0.5f) * across, depth - row * along);
                    _uFormation[i] = formation;
                    _uSlot[i] = place;
                    Vec2 slot = FreePoint(destination + right * place.X + forward * place.Z, _unitRadius[_uType[i]]);
                    Vec2 origin = LastWaypoint(i, queued);
                    float pace = SimMath.Clamp(Vec2.Distance(slot, origin) / travel, 0.6f, 1.6f);
                    Give(i, new Order
                    {
                        Type = type, Position = slot, SpeedCap = MathF.Min(slowest * pace, _unitStats[_uType[i]].Speed), Origin = origin
                    }, queued);
                }
                first += inRow;
            }
        }

        private static int DiamondRow(int row, int side, int count) =>
            count == 2 ? 2 : Math.Max(1, row < side ? row + 1 : side * 2 - 1 - row);

        // Spreads Conquerors along the edge of the base, starting from the side they come from.
        private void OrderCapture(int count, EntityId target, bool queued)
        {
            Vec2 position = _bPos[target.Index];
            Vec2 center = default;
            float slowest = float.MaxValue, largest = OrdinaryRadius;
            for (int k = 0; k < count; k++)
            {
                center += LastWaypoint(_commandUnits[k], queued);
                largest = MathF.Max(largest, _unitRadius[_uType[_commandUnits[k]]]);
                slowest = MathF.Min(slowest, _unitStats[_uType[_commandUnits[k]]].Speed);
            }
            Vec2 side = (center * (1f / count) - position).NormalizedOr(new Vec2(0f, 1f));
            float spacing = largest * 2f * FormationSpacing;
            float inner = _obstacleRadius[target.Index] + largest + ObstacleMargin + 2f;
            float outer = MathF.Max(inner, _data.CaptureRadiusOf((BaseKind)_bKind[target.Index]) - largest);
            int ring = 0, used = 0;
            for (int k = 0; k < count; k++)
            {
                float radius = MathF.Min(inner + ring * spacing, outer);
                float step = spacing / radius;
                if (used >= (int)(2f * MathF.PI / step))
                {
                    ring++;
                    used = 0;
                    radius = MathF.Min(inner + ring * spacing, outer);
                    step = spacing / radius;
                }
                float angle = (used + 1) / 2 * step * ((used & 1) == 0 ? 1f : -1f);
                used++;
                Vec2 spot = position + side.Rotated(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                int i = _commandUnits[k];
                Give(i, new Order
                {
                    Type = OrderType.Capture, Target = target, Position = FreePoint(spot, _unitRadius[_uType[i]]),
                    SpeedCap = slowest
                }, queued);
            }
        }

        // Nearest place to a point where a unit can actually stand: on the map and not inside an obstacle.
        private Vec2 FreePoint(Vec2 p, float radius)
        {
            p = ClampToMap(p, radius);
            for (int pass = 0; pass < 4; pass++)
            {
                bool moved = false;
                int cell = _obstacleGrid.CellOf(p);
                for (int k = _obstacleGrid.Start[cell]; k < _obstacleGrid.Start[cell + 1]; k++)
                {
                    int o = _obstacleGrid.Items[k];
                    float reach = _obstacleRadius[o] + radius + ObstacleMargin + 1f;
                    Vec2 offset = p - _obstaclePos[o];
                    if (offset.LengthSquared >= reach * reach) continue;
                    p = ClampToMap(_obstaclePos[o] + offset.NormalizedOr(new Vec2(0f, 1f)) * (reach + 0.01f), radius);
                    moved = true;
                }
                if (!moved) break;
            }
            return p;
        }
    }
}
