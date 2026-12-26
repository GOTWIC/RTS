using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    public class BaseTests
    {
        // ------------------------------------------------------------------ Economy

        [Test]
        public void IncomeFollowsTierAndStopsAtTheStorageCap()
        {
            World world = TestWorld.Create();
            float metal = world.Data.Level(StructureType.Refinery, 1).MetalPerSecond, energy = world.Data.Level(StructureType.Reactor, 1).EnergyPerSecond;
            StructureLevelDef storage = world.Data.Level(StructureType.Storage, 1);
            world.SetResources(1, 0f, 0f);
            world.Run(10f);
            Assert.AreEqual(metal * 10f, world.Faction(1).Metal, 0.05f);
            Assert.AreEqual(energy * 10f, world.Faction(1).Energy, 0.05f);
            Assert.AreEqual(metal * 10f, world.Faction(1).Stats.MetalEarned, 0.1f);
            world.SetResources(1, storage.MetalStorage - 1f, storage.EnergyStorage - 1f);
            world.Run(10f);
            Assert.AreEqual(storage.MetalStorage, world.Faction(1).Metal, 0.01f);
            Assert.AreEqual(storage.EnergyStorage, world.Faction(1).Energy, 0.01f);
        }

        [Test]
        public void MoreBasesRaiseIncomeStorageAndPopulation()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero, 3));
            FactionInfo before = world.Faction(1);
            Assert.IsTrue(world.SetBaseOwner(2, 1));
            FactionInfo after = world.Faction(1);
            BaseTierDef top = world.Data.BaseTiers[2];
            int level = top.NeutralStructureLevel;
            Assert.AreEqual(before.MetalPerSecond + world.Data.Level(StructureType.Refinery, level).MetalPerSecond, after.MetalPerSecond, 1e-4f);
            Assert.AreEqual(before.MetalStorage + world.Data.Level(StructureType.Storage, level).MetalStorage, after.MetalStorage);
            Assert.AreEqual(before.PopulationCap + top.Population, after.PopulationCap);
            Assert.AreEqual(2, after.BaseCount);
        }

        [Test]
        public void UpgradeCostsTimeAndRaisesTheTier()
        {
            World world = TestWorld.Create();
            BaseTierDef tier = world.Data.BaseTiers[0];
            world.SetResources(1, 10f, 10f);
            world.Reject(1, Command.UpgradeBase(0), RejectReason.InsufficientResources);
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.UpgradeBase(0));
            world.Reject(1, Command.UpgradeBase(0), RejectReason.AlreadyUpgrading);
            Assert.AreEqual(1000f - tier.UpgradeCost.Metal, world.Faction(1).Metal, 0.01f);
            world.Run(tier.UpgradeTime - 0.5f);
            Assert.AreEqual(1, world.Base(0).Tier);
            Assert.Greater(world.Base(0).UpgradeProgress, 0.95f);
            Assert.IsTrue(world.Record(1f).Has(SimEventType.BaseUpgraded));
            Assert.AreEqual(2, world.Base(0).Tier);
            Assert.AreEqual(world.Data.BaseTiers[1].Population, world.Faction(1).PopulationCap);
        }

        [Test]
        public void CancelledUpgradeIsRefundedAndTheTopTierIsFinal()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero, 3));
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.UpgradeBase(0));
            world.Accept(1, Command.CancelUpgrade(0));
            Assert.AreEqual(1000f, world.Faction(1).Metal, 0.01f);
            Assert.AreEqual(500f, world.Faction(1).Energy, 0.01f);
            world.Reject(1, Command.CancelUpgrade(0), RejectReason.NotUpgrading);
            world.SetBaseOwner(2, 1);
            world.Reject(1, Command.UpgradeBase(2), RejectReason.MaxTier);
        }

        // ------------------------------------------------------------------ Production

        [Test]
        public void ProductionTakesItsTimeAndUsesTheRallyPoint()
        {
            World world = TestWorld.Create();
            var rally = new Vec2(-600f, -650f);
            world.Accept(1, Command.SetRally(0, rally));
            world.Accept(1, Command.Train(0, UnitType.Fighter));
            float buildTime = world.Data.Units[(int)UnitType.Fighter].BuildTime;
            world.Run(buildTime / 2f);
            Assert.AreEqual(0.5f, world.Base(0).ProductionProgress, 0.02f);
            Assert.AreEqual(0, world.Faction(1).UnitCount);
            List<SimEvent> events = world.Record(buildTime / 2f + 0.1f);
            SimEvent done = events.Find(e => e.Type == SimEventType.ProductionComplete);
            Assert.AreEqual(SimEventType.ProductionComplete, done.Type);
            Assert.AreEqual(1, world.Faction(1).Stats.UnitsBuilt);
            Assert.AreEqual(0, world.Base(0).QueueLength);
            world.Run(10f);
            Assert.Less(Vec2.Distance(world.Unit(done.Target).Position, rally), 3f);
        }

        private static EntityId BuildOne(World world, UnitType type)
        {
            world.Accept(1, Command.Train(0, type));
            SimEvent done = default;
            for (int k = 0; k < 60 && done.Target.IsNone; k++) done = world.Record(0.5f).Find(e => e.Type == SimEventType.ProductionComplete);
            Assert.IsFalse(done.Target.IsNone, "nothing was built");
            return done.Target;
        }

        [Test]
        public void ANewShipJoinsTheDiamondNearestToItsHangar()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 5000f, 2000f);
            Vec2 home = world.Base(0).Position, spot = home + new Vec2(150f, 200f);
            EntityId[] group = world.SpawnBlock(UnitType.Fighter, 1, 9, home + new Vec2(100f, 150f));
            EntityId[] far = world.SpawnBlock(UnitType.Fighter, 1, 4, home + new Vec2(900f, 900f));
            world.Accept(1, Command.Move(group, group.Length, spot));
            world.Run(12f);
            EntityId first = BuildOne(world, UnitType.Fighter), second = BuildOne(world, UnitType.Fighter);
            world.Run(15f);
            var all = new List<EntityId>(group) { first, second };
            float gap = float.MaxValue;
            foreach (EntityId a in all)
            {
                Assert.Less(Vec2.Distance(world.Unit(a).Position, spot), 70f);
                foreach (EntityId b in all) if (a.Value != b.Value) gap = Math.Min(gap, Vec2.Distance(world.Unit(a).Position, world.Unit(b).Position));
            }
            Assert.Greater(gap, 5f, "two ships share a place");

            // From now on it is one body: with all of them on the way, nobody changes places
            Vec2 before = world.Unit(first).Position - world.Unit(group[4]).Position;
            world.Accept(1, Command.Move(all.ToArray(), all.Count, spot + new Vec2(200f, 250f)));
            for (int k = 0; k < 8; k++)
            {
                world.Run(1f);
                Assert.AreEqual(before.Length, Vec2.Distance(world.Unit(first).Position, world.Unit(group[4]).Position), 8f);
            }
        }

        [Test]
        public void NewShipsGatherAroundALooseGroup()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 5000f, 2000f);
            Vec2 middle = world.Base(0).Position + new Vec2(150f, 200f);
            world.SpawnBlock(UnitType.Frigate, 1, 4, middle, 18f);
            var built = new List<EntityId>();
            for (int k = 0; k < 6; k++) built.Add(BuildOne(world, UnitType.Fighter));
            world.Run(12f);
            Vec2 center = default;
            foreach (EntityId id in built) center += (world.Unit(id).Position - middle) * (1f / built.Count);
            foreach (EntityId id in built) Assert.Less(Vec2.Distance(world.Unit(id).Position, middle), 50f);
            Assert.Less(center.Length, 25f, "they are all on one side");
        }

        [Test]
        public void AGroupThatLeavesDoesNotBreakUpForAShipOnItsWay()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 5000f, 2000f);
            Vec2 home = world.Base(0).Position, spot = home + new Vec2(200f, 300f);
            EntityId[] group = world.SpawnBlock(UnitType.Frigate, 1, 9, home + new Vec2(150f, 250f), 16f);
            world.Accept(1, Command.Move(group, group.Length, spot));
            world.Run(15f);
            EntityId late = BuildOne(world, UnitType.Fighter);
            Assert.Greater(Vec2.Distance(world.Unit(late).Position, spot), 150f);
            var all = new List<EntityId>(group) { late };
            Vec2 a = world.Unit(group[0]).Position, b = world.Unit(group[8]).Position;
            Vec2 goal = spot + new Vec2(300f, 500f);
            world.Accept(1, Command.Move(all.ToArray(), all.Count, goal));
            for (int k = 0; k < 30; k++)
            {
                world.Run(1f);
                Assert.AreEqual(Vec2.Distance(a, b), Vec2.Distance(world.Unit(group[0]).Position, world.Unit(group[8]).Position), 11f);
            }
            world.Run(20f);
            Assert.Less(Vec2.Distance(world.Unit(late).Position, goal), 110f);
        }

        [Test]
        public void ANewShipStaysWhereNoGroupIsNearOrAComputerPlays()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 5000f, 2000f);
            Vec2 home = world.Base(0).Position;
            EntityId other = world.Spawn(UnitType.Frigate, 1, home.X + World.JoinRange + 150f, home.Z);
            EntityId alone = BuildOne(world, UnitType.Fighter);
            Assert.AreEqual(OrderType.Idle, world.Unit(alone).Order);
            // A single ship is good company too
            EntityId next = BuildOne(world, UnitType.Fighter);
            world.Run(5f);
            Assert.Less(Vec2.Distance(world.Unit(alone).Position, world.Unit(next).Position), 25f);
            world.SetController(1, FactionController.Ai);
            Assert.AreEqual(OrderType.Idle, world.Unit(BuildOne(world, UnitType.Fighter)).Order);
        }

        [Test]
        public void AnyNumberOfShipsCanWaitAndOnlyTheOneOnThePadCosts()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.Train(0, UnitType.Fighter, 20));
            world.Accept(1, Command.Train(0, UnitType.Frigate, 3));
            world.Accept(1, Command.Train(0, UnitType.Fighter, 5));
            Assert.AreEqual(28, world.Base(0).QueueLength);
            Assert.AreEqual(1000f, world.Faction(1).Metal, 0.01f, "nothing is built yet");
            Assert.AreEqual(world.Data.Units[(int)UnitType.Fighter].Population, world.Faction(1).PopulationQueued, "only the ship on the pad needs room");
            var queue = new QueueEntry[World.QueueTypes];
            Assert.AreEqual(2, world.GetProductionQueue(1, 0, queue));
            Assert.AreEqual(UnitType.Fighter, queue[0].Type);
            Assert.AreEqual(25, queue[0].Count);
            Assert.AreEqual(3, queue[1].Count);

            world.Accept(1, Command.CancelTraining(0, UnitType.Frigate));
            Assert.AreEqual(27, world.Base(0).QueueLength);
            world.Accept(1, Command.CancelTraining(0, UnitType.Frigate, 100));
            world.Reject(1, Command.CancelTraining(0, UnitType.Frigate), RejectReason.SlotEmpty);
            Assert.AreEqual(25, world.Base(0).QueueLength);
            world.Accept(1, Command.Train(0, UnitType.Scout, int.MaxValue));
            Assert.AreEqual(25 + World.MaxQueued, world.Base(0).QueueLength);
            world.Reject(1, Command.Train(0, UnitType.Scout), RejectReason.QueueFull);
            world.Reject(1, Command.Train(0, UnitType.Scout, 0), RejectReason.InvalidSlot);
            world.Reject(1, Command.CancelTraining(0, UnitType.Scout, -1), RejectReason.InvalidSlot);
        }

        [Test]
        public void AShipIsPaidForWhileItGrows()
        {
            World world = TestWorld.Create();
            UnitDef frigate = world.Data.Units[(int)UnitType.Frigate];
            world.SetResources(1, 5000f, 5000f); // More than fits, so nothing is earned
            world.Accept(1, Command.Train(0, UnitType.Frigate, 2));
            world.Run(frigate.BuildTime / 2f);
            Assert.AreEqual(5000f - frigate.Cost.Metal / 2f, world.Faction(1).Metal, 2f);
            Assert.AreEqual(5000f - frigate.Cost.Energy / 2f, world.Faction(1).Energy, 1f);
            world.Accept(1, Command.CancelTraining(0, UnitType.Frigate));
            Assert.Greater(world.Base(0).ProductionProgress, 0.4f, "the one on the pad goes last");
            world.Accept(1, Command.CancelTraining(0, UnitType.Frigate));
            Assert.AreEqual(5000f, world.Faction(1).Metal, 0.05f);
            Assert.AreEqual(5000f, world.Faction(1).Energy, 0.05f);
            Assert.AreEqual(0f, world.Faction(1).Stats.MetalSpent, 0.05f);
            Assert.AreEqual(0, world.Faction(1).PopulationQueued);

            world.Accept(1, Command.Train(0, UnitType.Frigate));
            world.Run(frigate.BuildTime + 0.2f);
            Assert.AreEqual(1, world.Faction(1).UnitCount);
            Assert.AreEqual(5000f - frigate.Cost.Metal, world.Faction(1).Metal, 0.1f);
        }

        [Test]
        public void WithoutMoneyShipsGrowAsFastAsTheIncomeAllows()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero));
            world.SetBaseOwner(2, 1);
            world.SetResources(1, 0f, 5000f);
            world.Accept(1, Command.Train(0, UnitType.Frigate, 5));
            world.Accept(1, Command.Train(2, UnitType.Frigate, 5));
            float income = world.Faction(1).MetalPerSecond;
            world.Run(4f);
            float metal = world.Data.Units[(int)UnitType.Frigate].Cost.Metal, first = world.Base(0).ProductionProgress, second = world.Base(2).ProductionProgress;
            Assert.AreEqual(income * 4f, (first + second) * metal + world.Faction(1).Metal, income * 0.2f);
            Assert.Greater(first, 0.02f, "one base got nothing");
            Assert.Greater(second, 0.02f, "one base got nothing");
        }

        [Test]
        public void CancellingTheFirstEntryRestartsProgressForTheNext()
        {
            World world = TestWorld.Create();
            world.Accept(1, Command.Train(0, UnitType.Fighter));
            world.Accept(1, Command.Train(0, UnitType.Scout));
            world.Run(4.5f);
            world.Accept(1, Command.CancelTraining(0, UnitType.Fighter));
            Assert.AreEqual(0f, world.Base(0).ProductionProgress);
            world.Run(4f);
            Assert.AreEqual(0, world.Faction(1).UnitCount);
            world.Run(1.3f);
            Assert.AreEqual(1, world.Faction(1).UnitCount);
        }

        [Test]
        public void ShipsWaitForRoom()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 5000f, 5000f);
            int cap = world.Faction(1).PopulationCap;
            var ids = new EntityId[cap - 1];
            for (int k = 0; k < cap - 1; k++) ids[k] = world.Spawn(UnitType.Scout, 1, k * 8f - 100f, 0f);
            world.Accept(1, Command.Train(0, UnitType.Frigate));
            world.Run(3f);
            Assert.IsFalse(world.Base(0).IsBuilding);
            Assert.AreEqual(1, world.Base(0).QueueLength);
            Assert.AreEqual(5000f, world.Faction(1).Metal, 0.01f);
            world.KillUnit(ids[0]);
            world.Run(0.2f);
            Assert.IsTrue(world.Base(0).IsBuilding);
        }

        [Test]
        public void HigherTiersBuildFaster()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero, 3));
            world.SetBaseOwner(2, 1);
            world.SetResources(1, 1000f, 1000f);
            world.Accept(1, Command.Train(0, UnitType.Frigate));
            world.Accept(1, Command.Train(2, UnitType.Frigate));
            world.Run(world.Data.Units[(int)UnitType.Frigate].BuildTime / world.Data.Level(StructureType.Shipyard, world.Data.BaseTiers[2].NeutralStructureLevel).BuildSpeed + 0.2f);
            Assert.AreEqual(1, world.Base(0).QueueLength);
            Assert.AreEqual(0, world.Base(2).QueueLength);
        }

        [Test]
        public void AFullWorldHoldsFinishedUnitsBack()
        {
            WorldConfig config = TestWorld.Config();
            config.MaxUnits = 3;
            var world = new World(config);
            EntityId[] ids = world.SpawnBlock(UnitType.Scout, 1, 3, Vec2.Zero);
            Assert.IsTrue(world.SpawnUnit(UnitType.Scout, 1, Vec2.Zero).IsNone);
            world.Accept(1, Command.Train(0, UnitType.Scout));
            world.Run(10f);
            Assert.AreEqual(1, world.Base(0).QueueLength);
            world.KillUnit(ids[0]);
            world.Run(0.2f);
            Assert.AreEqual(0, world.Base(0).QueueLength);
            Assert.AreEqual(3, world.UnitCount);
            Assert.IsFalse(world.IsAlive(ids[0]), "a stale id must not find the new unit");
        }

        // ------------------------------------------------------------------ Turrets

        [Test]
        public void TurretsCostTimeAndCancelRefunds()
        {
            World world = TestWorld.Create();
            world.Accept(1, Command.BuildTurret(0, 2, TurretType.Laser));
            world.Reject(1, Command.BuildTurret(0, 2, TurretType.Flak), RejectReason.SlotOccupied);
            Assert.IsTrue(world.Base(0).IsConquerable, "an unfinished turret does not protect");
            Assert.AreEqual(world.Data.StartResources.Metal - world.Data.Turrets[(int)TurretType.Laser].Cost.Metal, world.Faction(1).Metal, 0.01f);
            world.Accept(1, Command.CancelTurret(0, 2));
            Assert.AreEqual(world.Data.StartResources.Metal, world.Faction(1).Metal, 0.01f);
            world.Reject(1, Command.CancelTurret(0, 2), RejectReason.SlotEmpty);

            world.Accept(1, Command.BuildTurret(0, 2, TurretType.Laser));
            TurretDef def = world.Data.Turrets[(int)TurretType.Laser];
            world.Run(def.BuildTime / 2f);
            TurretInfo turret = world.Turret(0, 2);
            Assert.AreEqual(TurretState.Building, turret.State);
            Assert.AreEqual(0.5f, turret.Progress, 0.02f);
            Assert.AreEqual(def.MaxHp * 0.55f, turret.Hp, 5f);
            Assert.IsTrue(world.Record(def.BuildTime / 2f + 0.1f).Has(SimEventType.TurretBuilt));
            turret = world.Turret(0, 2);
            Assert.AreEqual(TurretState.Active, turret.State);
            Assert.AreEqual(def.MaxHp, turret.Hp, 1f);
            Assert.IsFalse(world.Base(0).IsConquerable);
            world.Reject(1, Command.CancelTurret(0, 2), RejectReason.SlotOccupied);
        }

        [Test]
        public void NeutralBasesStartWithTheGarrisonOfTheirTier()
        {
            WorldConfig config = TestWorld.Config(1, new BaseSpawn(new Vec2(-300f, 0f), 1), new BaseSpawn(new Vec2(300f, 0f), 3));
            config.SkipGarrisons = false;
            var world = new World(config);
            Assert.AreEqual(config.Data.BaseTiers[0].NeutralGarrison.Length, world.Base(1).TurretCount);
            Assert.AreEqual(config.Data.BaseTiers[2].NeutralGarrison.Length, world.Base(2).TurretCount);
        }

        // ------------------------------------------------------------------ Capture. Base 2 is the neutral one in the middle.

        private static EntityId SendConqueror(World world, int faction, float x, float z)
        {
            EntityId id = world.Spawn(UnitType.Conqueror, faction, x, z);
            world.Run(0.3f);
            world.Accept(faction, Command.Capture(new[] { id }, 1, 2));
            return id;
        }

        [Test]
        public void AConquerorTakesAnUndefendedBaseAndIsUsedUp()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId id = SendConqueror(world, 1, 0f, -110f);
            List<SimEvent> events = world.Record(world.Data.CaptureTime + 5f);
            SimEvent captured = events.Find(e => e.Type == SimEventType.BaseCaptured);
            Assert.AreEqual(1, captured.Faction);
            Assert.AreEqual(0, captured.OtherFaction);
            Assert.AreEqual(1, world.Base(2).Owner);
            Assert.AreEqual(1, world.Base(2).TurretCount, "one free turret");
            Assert.IsFalse(world.IsAlive(id));
            Assert.AreEqual(1, world.Faction(1).Stats.BasesCaptured);
            Assert.AreEqual(0, world.Faction(1).Stats.UnitsLost);
        }

        [Test]
        public void ATurretPreventsCapture()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero));
            config.Data.Turrets[0].Weapon.Damage = 0f;
            var world = new World(config);
            world.AddTurret(2, 0, TurretType.Missile);
            SendConqueror(world, 1, 0f, -80f);
            world.Run(20f);
            Assert.AreEqual(0, world.Base(2).Owner);
            Assert.AreEqual(0f, world.Base(2).CaptureProgress);
            world.RemoveTurret(2, 0);
            world.Run(12f);
            Assert.AreEqual(1, world.Base(2).Owner);
        }

        [Test]
        public void EnemiesInTheZoneContestAndProgressDecays()
        {
            World world = TestWorld.WithNeutralMiddle();
            SendConqueror(world, 1, 0f, -70f);
            world.Run(4f);
            float progress = world.Base(2).CaptureProgress;
            Assert.Greater(progress, 0.3f);
            EntityId blocker = world.Spawn(UnitType.Support, 2, 0f, 70f); // Unarmed, but in the way
            world.Run(1f);
            Assert.IsTrue(world.Base(2).IsContested);
            Assert.Less(world.Base(2).CaptureProgress, progress);
            world.Run(10f);
            Assert.AreEqual(0f, world.Base(2).CaptureProgress);
            Assert.AreEqual(0, world.Base(2).Owner);
            world.KillUnit(blocker);
            world.Run(world.Data.CaptureTime + 0.5f);
            Assert.AreEqual(1, world.Base(2).Owner);
        }

        [Test]
        public void ProgressDecaysWhenTheConquerorLeaves()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId id = SendConqueror(world, 1, 0f, -70f);
            world.Run(5f);
            world.KillUnit(id);
            world.Run(1f);
            Assert.That(world.Base(2).CaptureProgress, Is.InRange(0.01f, 0.6f));
            world.Run(5f);
            Assert.AreEqual(0f, world.Base(2).CaptureProgress);
            Assert.AreEqual(0, world.Base(2).CapturingFaction);
        }

        [Test]
        public void TwoConquerorsOfOneSideUseUpOnlyOne()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId a = world.Spawn(UnitType.Conqueror, 1, -20f, -110f);
            EntityId b = world.Spawn(UnitType.Conqueror, 1, 20f, -110f);
            world.Run(0.3f);
            world.Accept(1, Command.Capture(new[] { a, b }, 2, 2));
            world.RunUntil(() => world.Base(2).Owner == 1, 20f, "the capture");
            Assert.AreEqual(1, world.Faction(1).ConquerorCount);
            Assert.IsTrue(world.IsAlive(a) ^ world.IsAlive(b));
            world.Run(1f);
            Assert.AreEqual(OrderType.Idle, world.Unit(world.IsAlive(a) ? a : b).Order);
        }

        [Test]
        public void TwoConquerorsOfDifferentSidesBlockEachOther()
        {
            World world = TestWorld.WithNeutralMiddle();
            SendConqueror(world, 1, 0f, -70f);
            EntityId other = SendConqueror(world, 2, 0f, 70f);
            world.Run(20f);
            Assert.AreEqual(0, world.Base(2).Owner);
            Assert.IsTrue(world.Base(2).IsContested);
            world.KillUnit(other);
            world.Run(world.Data.CaptureTime + 1f);
            Assert.AreEqual(1, world.Base(2).Owner);
        }

        [Test]
        public void AConquerorPassingThroughIsNotUsedUp()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero));
            config.Data.CaptureTime = 1f;
            var world = new World(config);
            EntityId id = world.Spawn(UnitType.Conqueror, 1, -200f, 60f);
            world.Accept(1, Command.Move(new[] { id }, 1, new Vec2(200f, 60f)));
            world.Run(16f);
            Assert.AreEqual(OrderType.Idle, world.Unit(id).Order);
            Assert.AreEqual(0, world.Base(2).Owner);
            world.Accept(1, Command.Move(new[] { id }, 1, new Vec2(60f, 40f)));
            world.RunUntil(() => world.Base(2).Owner == 1, 15f, "a parked Conqueror capturing");
        }

        [Test]
        public void ProgressOfOneFactionIsNotInheritedByAnother()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId first = SendConqueror(world, 1, 0f, -70f);
            world.Run(world.Data.CaptureTime * 0.8f);
            world.KillUnit(first);
            SendConqueror(world, 2, 0f, 70f);
            world.Run(world.Data.CaptureTime * 0.5f);
            Assert.AreEqual(0, world.Base(2).Owner, "it finished the other side's capture");
            world.Run(world.Data.CaptureTime * 1.2f);
            Assert.AreEqual(2, world.Base(2).Owner);
        }

        [Test]
        public void LosingABaseClearsQueueUpgradeRallyAndTurrets()
        {
            World world = TestWorld.WithNeutralMiddle(3);
            world.SetBaseOwner(3, 2);
            world.SetResources(2, 2000f, 2000f);
            world.Accept(2, Command.Train(3, UnitType.Conqueror));
            world.Accept(2, Command.SetRally(3, new Vec2(300f, 300f)));
            world.Accept(2, Command.UpgradeBase(3));
            world.Accept(2, Command.BuildTurret(3, 4, TurretType.Missile));
            Assert.AreEqual(3, world.Faction(2).PopulationQueued);
            world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.RunUntil(() => world.Base(3).Owner == 1, 12f, "the capture");
            BaseInfo info = world.Base(3);
            Assert.AreEqual(0, info.QueueLength);
            Assert.IsFalse(info.HasRally);
            Assert.IsFalse(info.IsUpgrading);
            Assert.AreEqual(1, info.Tier);
            Assert.IsFalse(world.TryGetTurret(World.ServerView, 3, 4, out _));
            Assert.AreEqual(0, world.Faction(2).PopulationQueued);
            Assert.AreEqual(1, world.Faction(2).Stats.BasesLost);
            world.Reject(2, Command.CancelTraining(3, 0), RejectReason.NotOwner);
            world.Run(40f);
            Assert.AreEqual(0, world.Faction(2).UnitCount);
        }

        [Test]
        public void AnOwnerLeavingDuringACaptureDoesNotStopIt()
        {
            World world = TestWorld.WithNeutralMiddle(3);
            world.SetBaseOwner(3, 2);
            world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.Run(4f);
            float progress = world.Base(3).CaptureProgress;
            Assert.IsTrue(world.RemoveFaction(2, false));
            Assert.AreEqual(0, world.Base(3).Owner);
            world.Run(1f);
            Assert.Greater(world.Base(3).CaptureProgress, progress);
            world.Run(4f);
            Assert.AreEqual(1, world.Base(3).Owner);
        }

        [Test]
        public void ACapturingFactionLeavingFreesTheBase()
        {
            World world = TestWorld.WithNeutralMiddle(3);
            world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.Run(4f);
            Assert.AreEqual(1, world.Base(3).CapturingFaction);
            world.RemoveFaction(1);
            Assert.AreEqual(0f, world.Base(3).CaptureProgress);
            Assert.AreEqual(0, world.Base(3).CapturingFaction);
        }
    }
}
