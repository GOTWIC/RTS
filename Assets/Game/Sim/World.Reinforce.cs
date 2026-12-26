using System;

namespace Rts.Sim
{
    // A new ship joins the group that stands nearest to its hangar.
    public sealed partial class World
    {
        /// <summary>How far from the hangar a group may be, and may be going to be.</summary>
        public const float JoinRange = 450f;

        /// <summary>
        /// Sends a new ship of a person to a free place next to the nearest own ship. If that one stands in a
        /// formation, the new ship becomes part of it. Computer players send theirs themselves.
        /// </summary>
        private void JoinNearestGroup(int i)
        {
            int faction = _uFaction[i];
            if (_fController[faction] != (byte)FactionController.Human || _unitStats[_uType[i]].IsCraft) return;
            int leader = -1;
            float best = JoinRange * JoinRange;
            for (int k = 0; k < _units.High; k++)
            {
                if (k == i || !IsOwnShip(k, faction) || !CanBeJoined(k)) continue;
                float distance = Vec2.DistanceSquared(_uPos[k], _uPos[i]);
                if (distance >= best || Vec2.DistanceSquared(LastWaypoint(k, true), _uPos[i]) > JoinRange * JoinRange) continue;
                best = distance;
                leader = k;
            }
            if (leader < 0) return;

            // Its formation, if that still holds together and has room for this kind of ship
            int id = _uFormation[leader];
            bool single = _unitStats[_uType[i]].Size == (int)ShipSize.ExtraLarge;
            float spacing = MathF.Max(JoinRoom(_uType[i]), JoinRoom(_uType[leader])) * 2f, heading = 0f;
            Vec2 center = default, middle = default, from = default;
            bool joins = !single && IsFormation(id);
            if (joins)
            {
                int count = 0;
                for (int k = 0; k < _units.High && count < _commandUnits.Length; k++)
                    if (IsOwnShip(k, faction) && _uFormation[k] == id) _commandUnits[count++] = k;
                float gap = SpacingOf(0, count);
                joins = count > 1 && FitFormation(count, true, gap, out center, out middle, out heading, out _, out _);
                if (joins)
                {
                    spacing = gap;
                    from = _uSlot[leader] - middle;
                }
            }
            if (!joins)
            {
                // Around the middle of those who stand together there, or newcomers would line up towards the hangar
                Vec2 beside = LastWaypoint(leader, true);
                float reach = MathF.Max(spacing * 4f, 80f);
                int count = 0;
                center = default;
                for (int k = 0; k < _units.High; k++)
                {
                    if (k == i || !IsOwnShip(k, faction) || !CanBeJoined(k) || Vec2.DistanceSquared(LastWaypoint(k, true), beside) > reach * reach) continue;
                    center += LastWaypoint(k, true);
                    count++;
                }
                center *= 1f / count;
                heading = MathF.Atan2(_uFacing[leader].X, _uFacing[leader].Z);
                from = InFrame(beside - center, -heading);
            }

            // Places like those of a diamond, the one closest to its middle that is free
            const int Reach = 12;
            float half = spacing * 0.70710678f, nearest = float.MaxValue;
            Vec2 place = default, slot = default;
            for (int a = -Reach; a <= Reach; a++)
                for (int b = -Reach; b <= Reach; b++)
                {
                    Vec2 offset = from + new Vec2((a - b) * half, (a + b) * half);
                    // Behind rather than ahead when both are as good
                    float far = MathF.Abs(offset.X) + MathF.Abs(offset.Z) + (offset.Z > 0f ? 0.01f : 0f) * spacing;
                    if (far >= nearest) continue;
                    Vec2 there = center + InFrame(offset, heading);
                    if (!IsPlaceFree(there, i, faction)) continue;
                    nearest = far;
                    place = there;
                    slot = offset;
                }
            if (nearest == float.MaxValue) return;
            if (joins)
            {
                _uFormation[i] = id;
                _uSlot[i] = slot + middle;
                _formations[id % FormationRecords].Size++;
            }
            StartOrder(i, new Order { Type = OrderType.Move, Position = place, SpeedCap = _unitStats[_uType[i]].Speed, Formation = joins ? -id : 0 });
            Emit(new SimEvent
            {
                Type = SimEventType.UnitJoined, Faction = (ushort)faction, Source = _units.IdOf(i), Target = _units.IdOf(leader),
                Position = _uPos[i], Item = _uType[i]
            });
        }

        private bool IsOwnShip(int k, int faction) => _units.Alive[k] != 0 && _uFaction[k] == faction && _uHp[k] > 0f && !_unitStats[_uType[k]].IsCraft;

        // Not one that is busy with a target, a capture or a patrol
        private bool CanBeJoined(int k)
        {
            for (int q = -1; q < _uQueueCount[k]; q++)
            {
                OrderType type = q < 0 ? _uOrder[k].Type : _uQueue[k * _config.MaxQueuedOrders + q].Type;
                if (type != OrderType.Idle && type != OrderType.Move && type != OrderType.AttackMove && type != OrderType.HoldPosition) return false;
            }
            return true;
        }

        // Half the distance to another ship of its kind
        private float JoinRoom(int type) => (_unitStats[type].Size == (int)ShipSize.ExtraLarge ? _unitRadius[type] + _unitBeyond[type] : _unitStats[type].Radius) * FormationSpacing;

        private bool IsPlaceFree(Vec2 place, int i, int faction)
        {
            if (Vec2.DistanceSquared(FreePoint(place, _unitRadius[_uType[i]]), place) > 0.25f) return false;
            float room = JoinRoom(_uType[i]);
            for (int k = 0; k < _units.High; k++)
            {
                if (k == i || !IsOwnShip(k, faction)) continue;
                // In a formation of mixed sizes the largest set the distance, so its places are always wide enough
                float reach = (room + JoinRoom(_uType[k])) * 0.95f;
                if (Vec2.DistanceSquared(LastWaypoint(k, true), place) < reach * reach) return false;
            }
            return true;
        }
    }
}
