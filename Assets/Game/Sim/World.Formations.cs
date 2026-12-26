using System;

namespace Rts.Sim
{
    // Groups that keep their shape: once the ships stand in formation, the whole of it turns and travels as one body.
    // Also ships spread along a path.
    public sealed partial class World
    {
        // An old one is forgotten when this many newer ones exist; its ships then form up again
        private const int FormationRecords = 1024;
        private const float FormationLead = 0.8f; // Seconds that ships look ahead, so they do not lag behind their place
        private const float FormationTurnShare = 0.55f, FormationTurnAdvance = 0.3f; // Of the speed, while it turns
        private const float FormationTurnLimit = 1.2f; // Radians per second
        private const float FormationStart = 1.2f; // Seconds until it has its speed
        private const float FormationPace = 0.88f; // Of the slowest ship, so that nobody who falls behind stays behind

        private struct Formation
        {
            public int Id;
            /// <summary>Ships it was made for.</summary>
            public int Size;
            /// <summary>Tick at which it set off, -1 before that.</summary>
            public int Start;
            public Vec2 From, To;
            /// <summary>Clockwise from +Z, in radians.</summary>
            public float Heading;
            /// <summary>How far it turns, with its sign.</summary>
            public float Turn;
            public float TurnRate;
            public float Speed;
        }

        private Formation[] _formations;
        private int _formationCount;
        private int[] _uFormation; // The formation the unit has a place in, 0 for none
        private Vec2[] _uSlot; // Its place: X to the right of the middle, Z ahead of it
        private Vec2[] _commandPlaces;

        private void AllocateFormations(int units, int perCommand)
        {
            _formations = new Formation[FormationRecords];
            _uFormation = new int[units];
            _uSlot = new Vec2[units];
            _commandPlaces = new Vec2[perCommand];
        }

        private bool IsFormation(int id) => id > 0 && _formations[id % FormationRecords].Id == id;

        private ref Formation NewFormation(int size)
        {
            _formationCount = _formationCount == int.MaxValue ? 1 : _formationCount + 1;
            ref Formation formation = ref _formations[_formationCount % FormationRecords];
            formation = new Formation { Id = _formationCount, Size = size, Start = -1 };
            return ref formation;
        }

        private static Vec2 InFrame(Vec2 slot, float heading)
        {
            float sin = MathF.Sin(heading), cos = MathF.Cos(heading);
            return new Vec2(slot.X * cos + slot.Z * sin, slot.Z * cos - slot.X * sin);
        }

        /// <summary>
        /// If the first units of the command stand in formation already, or will when they get to a queued order, moves
        /// it as it is and returns true. Nobody changes places.
        /// </summary>
        private bool MoveFormation(OrderType type, int count, Vec2 destination, float speed, float spacing, bool queued)
        {
            int id = _uFormation[_commandUnits[0]];
            if (count < 2 || type == OrderType.Patrol || !IsFormation(id) || count < _formations[id % FormationRecords].Size * 0.7f) return false;
            int size = _formations[id % FormationRecords].Size;
            Vec2 center = default, middle = default;
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                if (_uFormation[i] != id) return false;
                center += LastWaypoint(i, queued);
                middle += _uSlot[i];
            }
            center *= 1f / count;
            middle *= 1f / count;

            // The heading at which the places fit best to where the ships are
            float along = 0f, across = 0f, reach = 1f;
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                Vec2 offset = LastWaypoint(i, queued) - center, slot = _uSlot[i] - middle;
                along += offset.X * slot.X + offset.Z * slot.Z;
                across += offset.X * slot.Z - offset.Z * slot.X;
                reach = MathF.Max(reach, slot.Length);
            }
            float heading = MathF.Atan2(across, along), error = 0f;
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                error += Vec2.DistanceSquared(LastWaypoint(i, queued), center + InFrame(_uSlot[i] - middle, heading));
            }
            if (error > count * spacing * spacing * 0.25f) return false;

            Vec2 way = destination - center;
            // Not worth turning around for a small step
            float turn = way.Length < reach * 0.8f ? 0f : MathF.IEEERemainder(MathF.Atan2(way.X, way.Z) - heading, 2f * MathF.PI);
            ref Formation formation = ref NewFormation(size);
            formation.From = center;
            formation.To = destination;
            formation.Heading = heading;
            formation.Turn = turn;
            formation.Speed = speed *= FormationPace;
            formation.TurnRate = MathF.Min(speed * FormationTurnShare / reach, FormationTurnLimit);
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                Vec2 slot = _uSlot[i] - middle;
                _uFormation[i] = formation.Id;
                _uSlot[i] = slot;
                Give(i, new Order
                {
                    Type = type, Position = FreePoint(destination + InFrame(slot, heading + turn), _unitRadius[_uType[i]]), SpeedCap = speed,
                    Origin = LastWaypoint(i, queued), Formation = formation.Id
                }, queued);
            }
            return true;
        }

        /// <summary>Follows the unit's place in a formation on its way. False once that has arrived, or without one.</summary>
        private bool FollowFormation(int i, in UnitRuntime stats)
        {
            int id = _uOrder[i].Formation;
            if (!IsFormation(id)) return false;
            ref Formation f = ref _formations[id % FormationRecords];
            if (!(f.Speed > 0f)) return false;
            if (f.Start < 0) f.Start = _tick;
            float now = (_tick - f.Start) * _dt - FormationStart * 0.5f, turning = f.TurnRate > 0f ? MathF.Abs(f.Turn) / f.TurnRate : 0f;
            Vec2 way = f.To - f.From;
            float length = way.Length, slow = f.Speed * FormationTurnAdvance;
            float end = slow * turning >= length ? turning : turning + (length - slow * turning) / f.Speed;
            if (now >= end) return false;

            // It gathers speed: the first seconds pass slower for it
            float then = now + FormationStart * 0.5f + FormationLead;
            then = then < FormationStart ? then * then / (2f * FormationStart) : then - FormationStart * 0.5f;
            float done = MathF.Min(length, slow * MathF.Min(then, turning) + f.Speed * MathF.Max(0f, then - turning));
            float turned = MathF.Min(MathF.Abs(f.Turn), then * f.TurnRate) * MathF.Sign(f.Turn);
            Vec2 place = f.From + way * (length > 0f ? done / length : 0f) + InFrame(_uSlot[i], f.Heading + turned);
            SetGoal(i, ClampToMap(place, stats.Radius), 0f, MathF.Min(stats.Speed, Vec2.Distance(place, _uPos[i]) / FormationLead), false);
            // Waiting for its turn is not being stuck
            _uStuckFrom[i] = _uPos[i];
            _uStuckStrikes[i] = 0;
            return true;
        }

        /// <summary>Spreads the units of the command evenly along a path. Each takes a place near it, so few ways cross.</summary>
        private void OrderAlong(OrderType type, int count, ReadOnlySpan<Vec2> path, bool queued)
        {
            Span<Vec2> places = _commandPlaces.AsSpan(0, count);
            Spread.Along(path, places);

            // A good start: in the order they stand along the line from the first place to the last
            Vec2 line = path[path.Length - 1] - path[0];
            for (int k = 0; k < count; k++) _commandKeys[k] = Vec2.Dot(LastWaypoint(_commandUnits[k], queued), line);
            Array.Sort(_commandKeys, _commandUnits, 0, count);
            // Then any two swap when that makes their ways shorter
            int passes = count <= 200 ? 10 : 3;
            for (int pass = 0; pass < passes; pass++)
            {
                bool changed = false;
                for (int a = 1; a < count; a++)
                {
                    Vec2 fromA = LastWaypoint(_commandUnits[a], queued);
                    for (int b = 0; b < a; b++)
                    {
                        // |A-a|2 + |B-b|2 against |A-b|2 + |B-a|2
                        Vec2 fromB = LastWaypoint(_commandUnits[b], queued);
                        if (Vec2.Dot(fromA - fromB, places[a] - places[b]) >= -1e-3f) continue;
                        (_commandUnits[a], _commandUnits[b]) = (_commandUnits[b], _commandUnits[a]);
                        fromA = fromB;
                        changed = true;
                    }
                }
                if (!changed) break;
            }
            for (int k = 0; k < count; k++)
            {
                int i = _commandUnits[k];
                _uFormation[i] = 0;
                Give(i, new Order
                {
                    Type = type, Position = FreePoint(ClampToMap(places[k], 0f), _unitRadius[_uType[i]]), SpeedCap = _unitStats[_uType[i]].Speed, Origin = LastWaypoint(i, queued)
                }, queued);
            }
        }

        private void SyncFormations(StateStream s, int units)
        {
            s.Sync(ref _formationCount);
            s.Check(_formationCount >= 0);
            s.Sync(_formations, FormationRecords);
            s.Sync(_uFormation, units);
            s.Sync(_uSlot, units);
            if (s.IsWriting) return;
            foreach (Formation f in _formations)
            {
                s.Check(f.Id >= 0 && f.Start >= -1 && f.Start <= _tick && f.From.IsFinite && f.To.IsFinite && SimMath.IsFinite(f.Heading));
                s.Check(SimMath.IsFinite(f.Turn) && SimMath.IsFinite(f.TurnRate) && SimMath.IsFinite(f.Speed) && f.TurnRate >= 0f && f.Speed >= 0f);
            }
            for (int i = 0; i < units; i++) s.Check(_uSlot[i].IsFinite);
        }
    }
}
