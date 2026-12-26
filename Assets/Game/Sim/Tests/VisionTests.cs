using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    public class VisionTests
    {
        [Test]
        public void FogGoesFromUnexploredToVisibleToExplored()
        {
            World world = TestWorld.Create();
            Assert.AreEqual(FogState.Unexplored, world.GetFog(1, Vec2.Zero));
            Assert.AreEqual(FogState.Visible, world.GetFog(1, TestWorld.HomeOne));
            EntityId id = world.Spawn(UnitType.Scout, 1, 0f, 0f);
            world.Run(0.3f);
            Assert.AreEqual(FogState.Visible, world.GetFog(1, new Vec2(300f, 0f)));
            Assert.AreEqual(FogState.Unexplored, world.GetFog(1, new Vec2(500f, 0f)));
            Assert.AreEqual(FogState.Unexplored, world.GetFog(2, Vec2.Zero));
            world.KillUnit(id);
            world.Run(0.3f);
            Assert.AreEqual(FogState.Explored, world.GetFog(1, new Vec2(300f, 0f)));

            var fog = new byte[world.FogWidth * world.FogWidth];
            Assert.AreEqual(fog.Length, world.CopyFog(1, fog));
            for (int z = 0; z < world.FogWidth; z++)
            {
                for (int x = 0; x < world.FogWidth; x++)
                {
                    var center = new Vec2((x + 0.5f) * world.FogCellSize - 1000f, (z + 0.5f) * world.FogCellSize - 1000f);
                    Assert.AreEqual(world.GetFog(1, center), (FogState)fog[z * world.FogWidth + x]);
                }
            }
            Assert.AreEqual(0, world.CopyFog(1, new byte[3]));
        }

        [Test]
        public void HiddenUnitsCannotBeReadQueriedOrTargeted()
        {
            World world = TestWorld.Create();
            EntityId own = world.Spawn(UnitType.Fighter, 1, -300f, 0f);
            EntityId hidden = world.Spawn(UnitType.Fighter, 2, 300f, 0f);
            world.Run(0.5f);
            var all = new Rect2(new Vec2(-1000f, -1000f), new Vec2(1000f, 1000f));
            var ids = new EntityId[16];
            Assert.AreEqual(1, world.QueryUnits(1, all, ids));
            Assert.AreEqual(own, ids[0]);
            Assert.AreEqual(2, world.QueryUnits(World.ServerView, all, ids));
            Assert.AreEqual(0, world.QueryUnits(1, Vec2.Zero, 2000f, ids, QueryFilter.Enemies));
            Assert.IsFalse(world.TryGetUnit(1, hidden, out UnitInfo info));
            Assert.AreEqual(Vec2.Zero, info.Position);

            // A hidden unit and one that never existed must look the same to the client.
            var madeUp = new EntityId(hidden.Value + 5);
            Assert.AreEqual(world.Submit(1, Command.Attack(new[] { own }, 1, madeUp)),
                world.Submit(1, Command.Attack(new[] { own }, 1, hidden)));
            world.Reject(1, Command.Stop(new[] { hidden }, 1), RejectReason.NoValidUnits);
            world.Reject(1, Command.Stop(new[] { madeUp }, 1), RejectReason.NoValidUnits);
        }

        [Test]
        public void OrdersOfVisibleEnemiesStayPrivate()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Scout, 1, 0f, 0f);
            EntityId enemy = world.Spawn(UnitType.Conqueror, 2, 100f, 0f);
            world.Accept(2, Command.Move(new[] { enemy }, 1, new Vec2(250f, 0f)));
            world.Run(0.5f);
            Assert.IsTrue(world.TryGetUnit(1, enemy, out UnitInfo info));
            Assert.IsFalse(info.HasOrders);
            Assert.AreEqual(OrderType.Idle, info.Order);
            Assert.AreEqual(Vec2.Zero, info.OrderPosition);
        }

        [Test]
        public void BasesShowOnlyWhatWasLastSeen()
        {
            World world = TestWorld.WithNeutralMiddle();
            Assert.IsTrue(world.TryGetBase(1, 2, out BaseInfo info));
            Assert.IsFalse(info.IsExplored);
            EntityId scout = world.Spawn(UnitType.Scout, 1, 0f, -200f);
            world.Run(0.3f);
            world.TryGetBase(1, 2, out info);
            Assert.IsTrue(info.IsVisible);
            Assert.IsTrue(info.IsConquerable);
            world.KillUnit(scout);
            world.Run(0.3f);
            world.SetBaseOwner(2, 2);
            world.AddTurret(2, 0, TurretType.Laser);
            world.Accept(2, Command.Train(2, UnitType.Scout));
            world.Run(0.3f);
            world.TryGetBase(1, 2, out info);
            Assert.IsTrue(info.IsExplored);
            Assert.IsFalse(info.IsVisible);
            Assert.AreEqual(0, info.Owner, "the new owner leaked");
            Assert.IsFalse(info.HasPrivateInfo);
            Assert.AreEqual(0, info.TurretCount);
            Assert.IsFalse(world.TryGetTurret(1, 2, 0, out _));
            Assert.AreEqual(0, world.GetProductionQueue(1, 2, new QueueEntry[5]));

            world.Spawn(UnitType.Scout, 1, 0f, -300f);
            world.Run(0.3f);
            world.TryGetBase(1, 2, out info);
            Assert.AreEqual(2, info.Owner);
            Assert.AreEqual(1, info.TurretCount);
            Assert.IsFalse(info.HasPrivateInfo);
            Assert.AreEqual(0, info.QueueLength);
        }

        [Test]
        public void UnitsDoNotShootWhatTheirSideCannotSee()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            EntityId target = world.Spawn(UnitType.Conqueror, 2, 0f, 245f);
            // Without the jammer it would see as far as it shoots
            world.Spawn(UnitType.Jammer, 2, 10f, 250f);
            world.Run(6f);
            Assert.AreEqual(450f, world.Unit(target).Hp, "it shot into the fog");
            EntityId spotter = world.Spawn(UnitType.Support, 1, -50f, 200f);
            world.Accept(1, Command.HoldPosition(new[] { spotter }, 1));
            world.Run(8f);
            Assert.Less(world.Unit(target).Hp, 450f);
        }

        [Test]
        public void AnAttackOrderEndsWhereTheTargetWasLastSeen()
        {
            World world = TestWorld.Create();
            EntityId hunter = world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            EntityId prey = world.Spawn(UnitType.Conqueror, 2, 0f, 160f);
            world.Run(0.3f);
            world.Accept(1, Command.Attack(new[] { hunter }, 1, prey));
            world.Accept(2, Command.Move(new[] { prey }, 1, new Vec2(0f, 900f)));
            for (int k = 0; k < 40 && world.Unit(hunter).Order != OrderType.Idle; k++)
            {
                world.Run(1f);
                world.SetUnitHp(prey, 450f);
            }
            Assert.AreEqual(OrderType.Idle, world.Unit(hunter).Order);
            Assert.Less(world.Unit(hunter).Position.Z, 260f, "it kept tracking a hidden unit");
        }

        [Test]
        public void EventsAreFilteredAndHiddenShootersStayAnonymous()
        {
            World world = TestWorld.Create(3);
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            EntityId spotter = world.Spawn(UnitType.Support, 1, 0f, 60f);
            world.Accept(1, Command.HoldPosition(new[] { gun, spotter }, 2));
            EntityId victim = world.Spawn(UnitType.Conqueror, 2, 0f, 250f);
            world.Run(0.3f);
            Assert.IsFalse(world.TryGetUnit(2, gun, out _));
            int hits = 0;
            for (int k = 0; k < 160; k++)
            {
                world.Step();
                foreach (SimEvent original in world.Events)
                {
                    SimEvent forVictim = original, forStranger = original;
                    Assert.IsFalse(world.FilterEvent(3, ref forStranger), "faction 3 sees none of this: " + original);
                    bool told = world.FilterEvent(2, ref forVictim);
                    if (original.Type == SimEventType.ShotFired) Assert.IsFalse(told, "the muzzle flash is in the fog");
                    if (original.Type != SimEventType.Hit) continue;
                    hits++;
                    Assert.IsTrue(told);
                    Assert.AreEqual(gun, original.Source);
                    Assert.IsTrue(forVictim.Source.IsNone, "the hidden gun was given away");
                    Assert.AreEqual(1, forVictim.OtherFaction);
                }
            }
            Assert.Greater(hits, 0);
            Assert.IsTrue(world.IsAlive(victim));
            var rejected = new SimEvent { Type = SimEventType.OrderRejected, Faction = 1, Position = TestWorld.HomeTwo };
            Assert.IsFalse(world.FilterEvent(2, ref rejected));
            Assert.IsFalse(world.FilterEvent(1234, ref rejected));
        }

        [Test]
        public void ProjectilesAreFilteredAndHideTheirHiddenGoal()
        {
            World world = TestWorld.Create(3);
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            EntityId spotter = world.Spawn(UnitType.Support, 1, 0f, 60f);
            world.Accept(1, Command.HoldPosition(new[] { gun, spotter }, 2));
            world.Spawn(UnitType.Conqueror, 2, 0f, 250f);
            // Sees the gun from outside its range, but not what it shoots at.
            world.Spawn(UnitType.Scout, 3, 0f, -300f);
            var ids = new EntityId[8];
            world.RunUntil(() =>
            {
                int n = world.QueryProjectiles(World.ServerView, Vec2.Zero, 500f, ids);
                for (int k = 0; k < n; k++)
                {
                    world.TryGetProjectile(World.ServerView, ids[k], out ProjectileInfo any);
                    if (any.TargetPosition.Z < 200f || any.Position.Z > 20f) continue;
                    ids[0] = ids[k];
                    return true;
                }
                return false;
            }, 20f, "a shell flying north");
            Assert.IsTrue(world.TryGetProjectile(1, ids[0], out ProjectileInfo shell));
            Assert.IsTrue(shell.HasTargetPosition);
            Assert.AreEqual(ProjectileKind.Ballistic, shell.Kind);
            Assert.IsTrue(world.TryGetProjectile(3, ids[0], out shell));
            Assert.IsFalse(shell.HasTargetPosition);
            Assert.AreEqual(Vec2.Zero, shell.TargetPosition);
            Assert.IsFalse(world.TryGetProjectile(2, ids[0], out _));
            Assert.AreEqual(0, world.QueryProjectiles(2, new Rect2(new Vec2(-50f, -50f), new Vec2(50f, 50f)), ids));
        }

        [Test]
        public void BadViewersAndAreasGiveNothing()
        {
            World world = TestWorld.Create();
            EntityId id = world.Spawn(UnitType.Scout, 1, 0f, 0f);
            var ids = new EntityId[4];
            foreach (int viewer in new[] { -2, 3, int.MaxValue, int.MinValue })
            {
                Assert.IsFalse(world.IsVisible(viewer, Vec2.Zero));
                Assert.IsFalse(world.TryGetUnit(viewer, id, out _));
                Assert.AreEqual(0, world.QueryUnits(viewer, Vec2.Zero, 100f, ids));
                Assert.AreEqual(0, world.QueryProjectiles(viewer, Vec2.Zero, 100f, ids));
                Assert.IsFalse(world.TryGetFaction(viewer, out _));
                Assert.AreEqual(0, world.CopyFog(viewer, new byte[10000]));
            }
            Assert.AreEqual(0, world.QueryUnits(1, new Vec2(float.NaN, 0f), 100f, ids));
            Assert.AreEqual(0, world.QueryUnits(1, Vec2.Zero, float.NaN, ids));
            Assert.AreEqual(0, world.QueryUnits(1, Vec2.Zero, -5f, ids));
            Assert.AreEqual(1, world.QueryUnits(1, Vec2.Zero, float.MaxValue, ids));
            Assert.AreEqual(1, world.QueryUnits(1, Vec2.Zero, float.PositiveInfinity, ids));
            Assert.AreEqual(0, world.QueryUnits(1, new Rect2(new Vec2(50f, 50f), new Vec2(-50f, -50f)), ids));
            Assert.AreEqual(0, world.QueryUnits(1, Vec2.Zero, 100f, Span<EntityId>.Empty));
            Assert.IsFalse(world.IsVisible(1, new Vec2(float.NaN, float.PositiveInfinity)));
        }

        [Test]
        public void QueriesMatchABruteForceSearch()
        {
            World world = TestWorld.Create(3);
            var random = new SimRandom(5);
            for (int k = 0; k < 600; k++)
                world.Spawn((UnitType)random.NextInt(6), 1 + random.NextInt(3), random.Range(-900f, 900f), random.Range(-900f, 900f));
            world.Run(1f);
            var ids = new EntityId[2000];
            var everyone = new EntityId[2000];
            int total = world.QueryUnits(World.ServerView, Vec2.Zero, 5000f, everyone);
            Assert.AreEqual(world.UnitCount, total);
            for (int k = 0; k < 60; k++)
            {
                var center = new Vec2(random.Range(-1000f, 1000f), random.Range(-1000f, 1000f));
                float radius = random.Range(0f, 400f);
                int found = world.QueryUnits(2, center, radius, ids);
                var expected = new HashSet<EntityId>();
                for (int n = 0; n < total; n++)
                {
                    UnitInfo unit = world.Unit(everyone[n]);
                    if (Vec2.DistanceSquared(unit.Position, center) <= radius * radius &&
                        (unit.Faction == 2 || world.IsVisible(2, unit.Position)))
                        expected.Add(everyone[n]);
                }
                Assert.IsTrue(expected.SetEquals(new ArraySegment<EntityId>(ids, 0, found)));
                Assert.AreEqual(expected.Count, found);
            }
        }
    }
}
