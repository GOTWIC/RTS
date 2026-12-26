using System;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    public class MovementTests
    {
        [Test]
        public void UnitArrivesAndStandsStill([Values] UnitType type)
        {
            World world = TestWorld.Create();
            if (world.Data.Units[(int)type].IsCraft) return; // They take no orders
            EntityId id = world.Spawn(type, 1, -300f, 0f);
            var goal = new Vec2(100f, 50f);
            world.Accept(1, Command.Move(new[] { id }, 1, goal));
            world.RunUntil(() => world.Unit(id).Order == OrderType.Idle, 70f, "arrival");
            Assert.Less(Vec2.Distance(world.Unit(id).Position, goal), 1.5f);
            world.Run(1f);
            Vec2 rest = world.Unit(id).Position;
            world.Run(5f);
            Assert.AreEqual(rest, world.Unit(id).Position);
            Assert.AreEqual(Vec2.Zero, world.Unit(id).Velocity);
        }

        [Test]
        public void SpeedAccelerationAndTurnRateAreRespected()
        {
            World world = TestWorld.Create();
            EntityId id = world.Spawn(UnitType.Frigate, 1, 0f, -200f);
            UnitDef def = world.Data.Units[(int)UnitType.Frigate];
            world.Accept(1, Command.Move(new[] { id }, 1, new Vec2(-200f, -400f)));
            UnitInfo last = world.Unit(id);
            float dt = 1f / world.TickRate, fastest = 0f;
            for (int k = 0; k < 200; k++)
            {
                world.Step();
                UnitInfo now = world.Unit(id);
                float speed = now.Velocity.Length;
                fastest = Math.Max(fastest, speed);
                Assert.LessOrEqual(speed, def.Speed + 0.01f);
                Assert.LessOrEqual(speed - last.Velocity.Length, def.Acceleration * dt + 0.01f);
                double angle = Math.Acos(Math.Min(1.0, Vec2.Dot(now.Facing, last.Facing))) * 180.0 / Math.PI;
                Assert.LessOrEqual(angle, def.TurnRateDegrees * dt + 0.1);
                Assert.AreEqual(1f, now.Facing.Length, 1e-3f);
                last = now;
            }
            Assert.AreEqual(def.Speed, fastest, 0.1f);
        }

        [Test]
        public void GroupSettlesInFormationWithoutJitterOrOverlap()
        {
            World world = TestWorld.Create();
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, 100, new Vec2(-300f, -100f));
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(200f, 100f)));
            world.RunUntil(() => Array.TrueForAll(ids, id => world.Unit(id).Order == OrderType.Idle), 30f, "the group arriving");
            world.Run(1f);
            Vec2[] rest = Array.ConvertAll(ids, id => world.Unit(id).Position);
            for (int k = 0; k < 100; k++)
            {
                world.Step();
                for (int n = 0; n < ids.Length; n++)
                    Assert.AreEqual(rest[n], world.Unit(ids[n]).Position, "a resting unit moved");
            }
            Vec2 center = Vec2.Zero;
            for (int a = 0; a < ids.Length; a++)
            {
                center += rest[a] * (1f / ids.Length);
                for (int b = 0; b < a; b++) Assert.Greater(Vec2.Distance(rest[a], rest[b]), 6.7f, "two units overlap");
            }
            Assert.Less(Vec2.Distance(center, new Vec2(200f, 100f)), 5f);
        }

        [Test]
        public void TwoGroupsSentToTheSamePlaceStillComeToRest()
        {
            World world = TestWorld.Create();
            EntityId[] first = world.SpawnBlock(UnitType.Fighter, 1, 40, new Vec2(-250f, 0f));
            EntityId[] second = world.SpawnBlock(UnitType.Frigate, 1, 30, new Vec2(250f, 0f), 16f);
            world.Accept(1, Command.Move(first, first.Length, new Vec2(0f, 100f)));
            world.Accept(1, Command.Move(second, second.Length, new Vec2(0f, 100f)));
            world.Run(45f);
            var all = new EntityId[70];
            first.CopyTo(all, 0);
            second.CopyTo(all, 40);
            Vec2[] rest = Array.ConvertAll(all, id => world.Unit(id).Position);
            world.Run(5f);
            for (int n = 0; n < all.Length; n++)
            {
                Assert.AreEqual(OrderType.Idle, world.Unit(all[n]).Order);
                Assert.AreEqual(rest[n], world.Unit(all[n]).Position, "a resting unit moved");
            }
        }

        [Test]
        public void GroupMovesAtTheSpeedOfTheSlowest()
        {
            World world = TestWorld.Create();
            EntityId scout = world.Spawn(UnitType.Scout, 1, -400f, 0f);
            EntityId artillery = world.Spawn(UnitType.Artillery, 1, -400f, 30f);
            world.Accept(1, Command.Move(new[] { scout, artillery }, 2, new Vec2(300f, 0f)));
            float slowest = world.Data.Units[(int)UnitType.Artillery].Speed, fastest = 0f;
            for (int k = 0; k < 300; k++)
            {
                world.Step();
                fastest = Math.Max(fastest, world.Unit(scout).Velocity.Length);
            }
            Assert.AreEqual(slowest, fastest, 0.05f);
        }

        [Test]
        public void SturdyUnitsStandInFrontOfArtillery()
        {
            World world = TestWorld.Create();
            EntityId artillery = world.Spawn(UnitType.Artillery, 1, 0f, -200f);
            EntityId frigate = world.Spawn(UnitType.Frigate, 1, 0f, -230f);
            EntityId fighter = world.Spawn(UnitType.Fighter, 1, 20f, -230f);
            EntityId frigate2 = world.Spawn(UnitType.Frigate, 1, 40f, -230f);
            world.Accept(1, Command.Move(new[] { artillery, frigate, fighter, frigate2 }, 4, new Vec2(0f, 200f)));
            world.Run(30f);
            Assert.Greater(world.Unit(frigate).Position.Z, world.Unit(artillery).Position.Z + 5f);
            Assert.Greater(world.Unit(frigate2).Position.Z, world.Unit(artillery).Position.Z + 5f);
        }

        [Test]
        public void UnitsGoAroundObstaclesAndNeverEnterThem()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero));
            config.Map.Asteroids = new[]
            {
                new Asteroid(new Vec2(-150f, 20f), 30f), new Asteroid(new Vec2(-150f, -70f), 28f),
                new Asteroid(new Vec2(150f, -10f), 40f), new Asteroid(new Vec2(120f, 90f), 25f)
            };
            var world = new World(config);
            EntityId[] ids = world.SpawnBlock(UnitType.Frigate, 1, 16, new Vec2(-350f, 0f), 16f);
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(350f, 0f)));
            for (int k = 0; k < 45 * world.TickRate; k++)
            {
                world.Step();
                foreach (EntityId id in ids)
                {
                    Vec2 p = world.Unit(id).Position;
                    Assert.GreaterOrEqual(p.Length, config.Data.BaseRadius + 3f - 0.1f, "inside the base");
                    foreach (Asteroid rock in config.Map.Asteroids)
                        Assert.GreaterOrEqual(Vec2.Distance(p, rock.Position), rock.Radius + 3f - 0.1f, "inside a rock");
                }
            }
            foreach (EntityId id in ids)
            {
                Assert.AreEqual(OrderType.Idle, world.Unit(id).Order);
                Assert.Less(Vec2.Distance(world.Unit(id).Position, new Vec2(350f, 0f)), 60f);
            }
        }

        [Test]
        public void ArmiesCrossAGeneratedMapWithoutGettingStuck([Values(1, 2, 3)] int seed)
        {
            GameData data = GameData.CreateDefault();
            data.StartTurrets = new TurretType[0];
            var world = new World(new WorldConfig
            {
                Seed = (ulong)seed, FactionCount = 1, SkipGarrisons = true, SkipStartUnits = true, Data = data,
                MapSettings = new MapSettings { AsteroidFields = 150 }
            });
            var corners = new[] { new Vec2(-2100f, -2100f), new Vec2(2100f, -2100f), new Vec2(2100f, 2100f), new Vec2(-2100f, 2100f) };
            var armies = new EntityId[4][];
            for (int c = 0; c < 4; c++)
            {
                armies[c] = world.SpawnBlock(UnitType.Frigate, 1, 60, corners[c], 16f);
                world.Accept(1, Command.Move(armies[c], 60, corners[(c + 2) % 4]));
            }
            float speed = data.Units[(int)UnitType.Frigate].Speed;
            world.Run(5940f / speed * 1.25f); // A quarter more than the straight line
            float worst = 0f;
            foreach (EntityId[] army in armies)
            {
                foreach (EntityId id in army)
                {
                    UnitInfo unit = world.Unit(id);
                    Assert.AreEqual(OrderType.Idle, unit.Order, "still under way at " + unit.Position);
                    worst = Math.Max(worst, Vec2.Distance(unit.Position, corners[(Array.IndexOf(armies, army) + 2) % 4]));
                }
            }
            Assert.Less(worst, 170f, "somebody gave up on the way");
        }

        [Test]
        public void DestinationInsideAnObstacleOrOffTheMapIsMovedToFreeSpace()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId inside = world.Spawn(UnitType.Fighter, 1, -200f, 0f);
            EntityId outside = world.Spawn(UnitType.Scout, 1, 700f, 0f);
            world.Accept(1, Command.Move(new[] { inside }, 1, new Vec2(1f, 1f)));
            world.Accept(1, Command.Move(new[] { outside }, 1, new Vec2(99999f, 0f)));
            world.Run(15f);
            Assert.AreEqual(OrderType.Idle, world.Unit(inside).Order);
            Assert.AreEqual(OrderType.Idle, world.Unit(outside).Order);
            Assert.Less(world.Unit(inside).Position.Length, world.Data.BaseRadius + 10f);
            Assert.AreEqual(998.5f, world.Unit(outside).Position.X, 1.5f);
        }

        [Test]
        public void StackedUnitsSpreadOut()
        {
            World world = TestWorld.Create();
            var ids = new EntityId[20];
            for (int k = 0; k < ids.Length; k++) ids[k] = world.Spawn(UnitType.Fighter, 1, 10f, 10f);
            world.Run(20f);
            for (int a = 0; a < ids.Length; a++)
                for (int b = 0; b < a; b++)
                    Assert.Greater(Vec2.Distance(world.Unit(ids[a]).Position, world.Unit(ids[b]).Position), 3.25f);
        }

        [Test]
        public void ShiftQueuedOrdersRunInTurn()
        {
            World world = TestWorld.Create();
            EntityId[] id = { world.Spawn(UnitType.Scout, 1, 0f, 0f) };
            world.Accept(1, Command.Move(id, 1, new Vec2(200f, 0f)));
            world.Accept(1, Command.Move(id, 1, new Vec2(200f, 200f), true));
            world.Accept(1, Command.Move(id, 1, new Vec2(0f, 200f), true));
            Assert.AreEqual(2, world.Unit(id[0]).QueuedOrders);
            bool nearFirst = false, nearSecond = false;
            world.RunUntil(() =>
            {
                Vec2 p = world.Unit(id[0]).Position;
                nearFirst |= Vec2.Distance(p, new Vec2(200f, 0f)) < 30f;
                nearSecond |= nearFirst && Vec2.Distance(p, new Vec2(200f, 200f)) < 30f;
                return world.Unit(id[0]).Order == OrderType.Idle;
            }, 30f, "the last waypoint");
            Assert.IsTrue(nearFirst && nearSecond);
            Assert.Less(Vec2.Distance(world.Unit(id[0]).Position, new Vec2(0f, 200f)), 1.5f);
        }

        [Test]
        public void QueueHasALimitAndANewOrderReplacesIt()
        {
            World world = TestWorld.Create();
            EntityId[] id = { world.Spawn(UnitType.Artillery, 1, 0f, 0f) };
            for (int k = 0; k <= world.Config.MaxQueuedOrders; k++)
                world.Accept(1, Command.Move(id, 1, new Vec2(100f + k, 0f), true));
            world.Reject(1, Command.Move(id, 1, new Vec2(0f, 100f), true), RejectReason.OrderQueueFull);
            world.Accept(1, Command.Move(id, 1, new Vec2(0f, 100f)));
            Assert.AreEqual(0, world.Unit(id[0]).QueuedOrders);
        }

        [Test]
        public void PatrolGoesBackAndForth()
        {
            World world = TestWorld.Create();
            EntityId[] id = { world.Spawn(UnitType.Scout, 1, 0f, 0f) };
            world.Accept(1, Command.Patrol(id, 1, new Vec2(200f, 0f)));
            int turns = 0;
            bool outbound = true;
            for (int k = 0; k < 30 * world.TickRate; k++)
            {
                world.Step();
                float x = world.Unit(id[0]).Position.X;
                if (outbound ? x > 190f : x < 10f)
                {
                    outbound = !outbound;
                    turns++;
                }
            }
            Assert.GreaterOrEqual(turns, 4);
            Assert.AreEqual(OrderType.Patrol, world.Unit(id[0]).Order);
        }

        [Test]
        public void StopClearsEverything()
        {
            World world = TestWorld.Create();
            EntityId[] id = { world.Spawn(UnitType.Scout, 1, 0f, 0f) };
            world.Accept(1, Command.Move(id, 1, new Vec2(400f, 0f)));
            world.Accept(1, Command.Move(id, 1, new Vec2(400f, 400f), true));
            world.Run(2f);
            world.Accept(1, Command.Stop(id, 1));
            world.Run(2f);
            Assert.AreEqual(OrderType.Idle, world.Unit(id[0]).Order);
            Assert.AreEqual(0f, world.Unit(id[0]).Velocity.Length);
            Assert.Less(world.Unit(id[0]).Position.X, 220f);
        }

        [Test]
        public void FollowKeepsUpAndEndsWithItsTarget()
        {
            World world = TestWorld.Create();
            EntityId leader = world.Spawn(UnitType.Frigate, 1, 0f, 0f);
            EntityId[] tail = { world.Spawn(UnitType.Scout, 1, -40f, 0f) };
            world.Accept(1, Command.Follow(tail, 1, leader));
            world.Accept(1, Command.Move(new[] { leader }, 1, new Vec2(300f, 200f)));
            world.Run(20f);
            Assert.Less(Vec2.Distance(world.Unit(leader).Position, world.Unit(tail[0]).Position), 45f);
            Assert.AreEqual(OrderType.Follow, world.Unit(tail[0]).Order);
            world.KillUnit(leader);
            world.Run(0.2f);
            Assert.AreEqual(OrderType.Idle, world.Unit(tail[0]).Order);
        }
    }
}
