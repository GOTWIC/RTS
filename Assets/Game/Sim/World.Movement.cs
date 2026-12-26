using System;

namespace Rts.Sim
{
    // Turns movement goals into motion: turn-rate limit, acceleration, obstacle avoidance and separation.
    public sealed partial class World
    {
        private const float StaticPushSpeed = 15f; // How fast resting units make room, per second
        private const int MaxNeighbours = 16;
        private const int DetourMemory = 40; // Ticks
        private const int DetourPasses = 6;

        private void MoveUnits()
        {
            byte[] alive = _units.Alive;
            int high = _units.High;
            for (int i = 0; i < high; i++)
            {
                if (alive[i] != 0) MoveUnit(i);
            }
        }

        // Neighbours are read from the grid's copy of last tick's positions, so the update order does not matter.
        private void MoveUnit(int i)
        {
            ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
            ref readonly Goal goal = ref _goals[i];
            Vec2 position = _uPos[i];
            Vec2 facing = _uFacing[i];
            float speed = _uSpeed[i];
            float targetSpeed = 0f;
            float remaining = 0f;
            int obstacleCell = _obstacleGrid.CellOf(position);
            int obstacleFrom = _obstacleGrid.Start[obstacleCell], obstacleTo = _obstacleGrid.Start[obstacleCell + 1];

            if (goal.Active)
            {
                Vec2 toGoal = goal.Position - position;
                float distance = toGoal.Length;
                remaining = distance - goal.StopDistance;
                if (remaining > 0.01f)
                {
                    Vec2 direction = toGoal * (1f / distance);
                    if (obstacleFrom != obstacleTo)
                        direction = Avoid(ref _uDetour[i], position, direction, remaining, stats.Radius, obstacleFrom, obstacleTo);
                    facing = TurnTowards(facing, direction, stats.TurnCos, stats.TurnSin);
                    targetSpeed = MathF.Min(goal.Speed, stats.Speed);
                    if (goal.Brake) targetSpeed = MathF.Min(targetSpeed, MathF.Sqrt(2f * stats.Braking * remaining));
                    // Slowing down while facing the wrong way keeps ships from circling a goal they cannot turn into.
                    targetSpeed *= MathF.Max(0f, Vec2.Dot(facing, direction));
                }
            }
            else if (_look[i].LengthSquared > 1e-6f)
            {
                facing = TurnTowards(facing, _look[i].NormalizedOr(facing), stats.TurnCos, stats.TurnSin);
            }

            if (speed < targetSpeed) speed = MathF.Min(targetSpeed, speed + stats.SpeedGain);
            else speed = MathF.Max(targetSpeed, speed - stats.SpeedGain * 2f);

            Vec2 next = position;
            if (speed > 0f)
            {
                float step = speed * _dt;
                if (goal.Active && goal.Brake && remaining > 0f) step = MathF.Min(step, remaining);
                next += facing * step;
            }
            next += Separation(i, position, stats.Radius, speed);

            for (int k = obstacleFrom; k < obstacleTo; k++)
            {
                int o = _obstacleGrid.Items[k];
                float reach = _obstacleRadius[o] + stats.Radius;
                Vec2 offset = next - _obstaclePos[o];
                if (offset.LengthSquared < reach * reach)
                    next = _obstaclePos[o] + offset.NormalizedOr(new Vec2(0f, 1f)) * reach;
            }
            _uPos[i] = ClampToMap(next, stats.Radius);
            _uFacing[i] = facing;
            _uSpeed[i] = speed;
        }

        // Displacement that keeps units apart. Moving units keep some room to everybody but never lose ground, so
        // groups can pass through each other. Resting units ignore traffic, or late arrivals would push the front of
        // a formation out of its slots. They only make room for other resting units that really overlap them.
        private Vec2 Separation(int self, Vec2 position, float radius, float speed)
        {
            bool moving = speed > 0f;
            float room = moving ? 1.25f : 1f;
            float beyond = _unitBeyond[_uType[self]];
            float search = (radius + beyond + _largestUnitRadius + _largestBeyond) * room;
            SpatialGrid grid = _grid;
            int x0 = grid.CellCoordinate(position.X - search), x1 = grid.CellCoordinate(position.X + search);
            int z0 = grid.CellCoordinate(position.Z - search), z1 = grid.CellCoordinate(position.Z + search);
            Vec2[] positions = grid.Positions;
            float pushX = 0f, pushZ = 0f;
            int neighbours = 0;

            for (int z = z0; z <= z1; z++)
            {
                int from = grid.Start[z * grid.Width + x0], to = grid.Start[z * grid.Width + x1 + 1];
                for (int k = from; k < to; k++)
                {
                    float dx = position.X - positions[k].X, dz = position.Z - positions[k].Z;
                    float d2 = dx * dx + dz * dz;
                    float touch = (radius + grid.Radii[k]) * room;
                    int other = grid.Items[k];
                    float otherBeyond = _unitBeyond[_uType[other]];
                    if (beyond + otherBeyond > 0f && d2 > 1e-6f)
                    {
                        // Long hulls need more room ahead and behind than at their sides
                        float a = dx * _uFacing[self].X + dz * _uFacing[self].Z, b = dx * _uFacing[other].X + dz * _uFacing[other].Z;
                        touch += (beyond * a * a + otherBeyond * b * b) / d2 * room;
                    }
                    if (d2 >= touch * touch) continue;
                    if (other == self || _units.Alive[other] == 0) continue;

                    float overlap;
                    if (d2 > 1e-6f)
                    {
                        float distance = MathF.Sqrt(d2);
                        overlap = touch - distance;
                        float inverse = 1f / distance;
                        dx *= inverse;
                        dz *= inverse;
                    }
                    else
                    {
                        // Exactly on top of each other: split along a direction both sides agree on.
                        overlap = touch;
                        dx = self < other ? 1f : -1f;
                        dz = 0f;
                    }
                    // Resting units tolerate a small overlap and are pushed past it, so they come to a full stop.
                    if (!moving && (overlap < touch * 0.04f || _goals[other].Active)) continue;
                    pushX += dx * overlap;
                    pushZ += dz * overlap;
                    if (++neighbours == MaxNeighbours)
                    {
                        z = z1;
                        break;
                    }
                }
            }
            if (neighbours == 0) return default;

            float limit = (moving ? speed * 0.6f : StaticPushSpeed) * _dt;
            pushX *= 0.5f;
            pushZ *= 0.5f;
            float length2 = pushX * pushX + pushZ * pushZ;
            if (length2 > limit * limit)
            {
                float scale = limit / MathF.Sqrt(length2);
                pushX *= scale;
                pushZ *= scale;
            }
            return new Vec2(pushX, pushZ);
        }

        // Bends the direction along the tangent of the first obstacle in the way, then of the next one that this new
        // direction runs into, and so on. The side is chosen once and kept until the way has been clear for a while.
        // That makes a unit follow the outline of a whole cluster of rocks, where choosing again every tick would
        // send it back and forth between two of them.
        private Vec2 Avoid(ref sbyte detour, Vec2 position, Vec2 direction, float distance, float radius, int from, int to)
        {
            float lookahead = MathF.Min(distance, ObstacleLookahead);
            for (int pass = 0; pass < DetourPasses; pass++)
            {
                int blocker = FirstObstacle(position, direction, lookahead, radius, from, to);
                if (blocker < 0)
                {
                    if (pass == 0 && detour != 0) detour -= (sbyte)Math.Sign(detour);
                    return direction;
                }
                Vec2 toCenter = _obstaclePos[blocker] - position;
                if (pass == 0)
                {
                    bool left = detour != 0 ? detour > 0 : Vec2.Cross(direction, toCenter) < 0f;
                    int memory = Math.Max(DetourMemory, Math.Abs((int)detour) - 1);
                    detour = (sbyte)(left ? memory : -memory);
                }
                float range = MathF.Max(toCenter.Length, 1e-3f);
                float sin = MathF.Min(1f, (_obstacleRadius[blocker] + radius + ObstacleMargin + 0.05f) / range);
                float cos = MathF.Sqrt(1f - sin * sin);
                direction = (toCenter * (1f / range)).Rotated(cos, detour > 0 ? sin : -sin);
            }
            return direction;
        }

        private int FirstObstacle(Vec2 position, Vec2 direction, float nearest, float radius, int from, int to)
        {
            int first = -1;
            for (int k = from; k < to; k++)
            {
                int o = _obstacleGrid.Items[k];
                Vec2 offset = _obstaclePos[o] - position;
                float along = Vec2.Dot(offset, direction);
                if (along <= 0f) continue;
                float clear = _obstacleRadius[o] + radius + ObstacleMargin;
                float side2 = offset.LengthSquared - along * along;
                if (side2 >= clear * clear) continue;
                float entry = MathF.Max(0f, along - MathF.Sqrt(clear * clear - side2));
                if (entry >= nearest) continue;
                nearest = entry;
                first = o;
            }
            return first;
        }

        private static Vec2 TurnTowards(Vec2 facing, Vec2 direction, float turnCos, float turnSin)
        {
            if (Vec2.Dot(facing, direction) >= turnCos) return direction;
            float sin = Vec2.Cross(facing, direction) >= 0f ? turnSin : -turnSin;
            // Normalising stops rounding errors from growing or shrinking the vector over thousands of turns.
            return facing.Rotated(turnCos, sin).NormalizedOr(direction);
        }
    }
}
