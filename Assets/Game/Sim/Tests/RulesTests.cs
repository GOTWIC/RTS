using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    /// <summary>Safe home bases, protection after a capture, shields, structures, fire arcs and formations.</summary>
    public class RulesTests
    {
        private static WorldConfig SafeConfig(int factions = 2, params BaseSpawn[] extraBases)
        {
            WorldConfig config = TestWorld.Config(factions, extraBases);
            config.Data.SafeHomeBases = true;
            return config;
        }

        private static float TurretHp(World world, int b, int slot = 0) => world.Turret(b, slot).Hp;

        // ------------------------------------------------------------------ Home bases

        [Test]
        public void HomeBasesCannotBeHurtOrTaken()
        {
            var world = new World(SafeConfig());
            Assert.IsTrue(world.Base(1).IsHome);
            EntityId turret = world.AddTurret(1, 0, TurretType.Laser);
            float full = TurretHp(world, 1);
            Vec2 home = TestWorld.HomeTwo;
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 6, home + new Vec2(-230f, 0f));
            EntityId eye = world.Spawn(UnitType.Conqueror, 1, home.X - 150f, home.Z);
            world.Run(1f);
            world.Reject(1, Command.Attack(guns, guns.Length, turret), RejectReason.HomeBase);
            world.Reject(1, Command.Attack(guns, guns.Length, EntityId.ForBase(1)), RejectReason.HomeBase);
            world.Reject(1, Command.Capture(new[] { eye }, 1, 1), RejectReason.HomeBase);
            world.Accept(1, Command.AttackMove(guns, guns.Length, home));
            world.Run(20f);
            Assert.AreEqual(full, TurretHp(world, 1));
        }

        [Test]
        public void AHomeBaseWithoutTurretsIsStillSafe()
        {
            var world = new World(SafeConfig());
            world.Spawn(UnitType.Conqueror, 1, TestWorld.HomeTwo.X - 80f, TestWorld.HomeTwo.Z);
            world.Run(world.Data.CaptureTime + 5f);
            Assert.AreEqual(2, world.Base(1).Owner);
            Assert.IsFalse(world.Base(1).IsConquerable);
        }

        private static World StrongHome(float hp, out EntityId[] guns)
        {
            WorldConfig config = TestWorld.Config();
            config.Data.HomeBaseHp = hp;
            var world = new World(config);
            guns = world.SpawnBlock(UnitType.Frigate, 1, 25, TestWorld.HomeTwo + new Vec2(-190f, 0f), 9f);
            return world;
        }

        [Test]
        public void AHomeBaseFallsOnceItsHitPointsAreGone()
        {
            World world = StrongHome(20000f, out EntityId[] guns);
            Assert.IsTrue(world.Base(1).IsHome);
            Assert.IsFalse(world.Base(1).IsSafe);
            EntityId turret = world.AddTurret(1, 0, TurretType.Laser);
            world.Run(1f);
            world.Accept(1, Command.Attack(guns, guns.Length, EntityId.ForBase(1)));
            world.RunUntil(() => !world.TryGetTurret(World.ServerView, turret, out _), 120f, "the turret to fall first");
            Assert.Greater(world.Base(1).HullHp, 10000f);
            Assert.IsFalse(world.Base(1).IsConquerable);
            EntityId taker = world.Spawn(UnitType.Conqueror, 1, TestWorld.HomeTwo.X - 90f, TestWorld.HomeTwo.Z);
            world.Run(world.Data.CaptureTime + 2f);
            Assert.AreEqual(2, world.Base(1).Owner, "taken while it stands");
            bool told = false;
            world.RunUntil(() => { told |= world.Events.ToArray().Any(e => e.Type == SimEventType.BaseConquerable); return world.Base(1).HullHp <= 0f; }, 200f, "the station to fall");
            world.RunUntil(() => world.Base(1).Owner == 1, 30f, "the capture");
            Assert.IsTrue(told);
            Assert.IsFalse(world.IsAlive(taker));
            Assert.IsFalse(world.Base(1).IsHome);
            Assert.AreEqual(0f, world.Base(1).HullHp);
            world.TryGetFaction(2, out FactionInfo loser);
            Assert.AreEqual(FactionState.Eliminated, loser.State);
        }

        [Test]
        public void AHomeBaseRepairsItselfWhenLeftAlone()
        {
            World world = StrongHome(20000f, out EntityId[] guns);
            world.Run(1f);
            world.Accept(1, Command.Attack(guns, guns.Length, EntityId.ForBase(1)));
            world.RunUntil(() => world.Base(1).HullHp < 15000f, 120f, "damage");
            foreach (EntityId gun in guns) world.KillUnit(gun);
            world.Run(3f);
            float left = world.Base(1).HullHp;
            world.Run(world.Data.HomeBaseQuietTime - 5f);
            Assert.AreEqual(left, world.Base(1).HullHp);
            byte[] save = world.Save();
            WorldConfig config = TestWorld.Config();
            config.Data.HomeBaseHp = 20000f;
            Assert.IsTrue(World.TryLoad(save, config, out World loaded, out _));
            Assert.AreEqual(left, loaded.Base(1).HullHp);
            StateStream old = world.WriteSave(5);
            Assert.IsTrue(World.TryLoad(old.Buffer.Take(old.Position).ToArray(), config, out loaded, out _));
            Assert.AreEqual(20000f, loaded.Base(1).HullHp, "older saves have no damage");
            world.Run(30f);
            Assert.AreEqual(20000f, world.Base(1).HullHp);
        }

        [Test]
        public void OnlyIdleShipsShootAtAHomeBaseByThemselves()
        {
            World world = StrongHome(20000f, out EntityId[] guns);
            Vec2 there = TestWorld.HomeTwo + new Vec2(-110f, 0f);
            world.Accept(1, Command.AttackMove(guns, guns.Length, there + new Vec2(0f, -300f)));
            world.Run(4f);
            Assert.AreEqual(20000f, world.Base(1).HullHp, "on the way to somewhere else");
            world.Accept(1, Command.AttackMove(guns, guns.Length, there));
            world.Run(25f);
            Assert.Less(world.Base(1).HullHp, 20000f);
        }

        [Test]
        public void HomeTurretsStillShoot()
        {
            var world = new World(SafeConfig());
            world.AddTurret(1, 0, TurretType.Laser);
            EntityId victim = world.Spawn(UnitType.Scout, 1, TestWorld.HomeTwo.X, TestWorld.HomeTwo.Z + 120f);
            world.Run(6f);
            Assert.IsFalse(world.IsAlive(victim));
        }

        [Test]
        public void ABaseStopsBeingHomeWhenItsOwnerLeaves()
        {
            var world = new World(SafeConfig(3));
            Assert.IsTrue(world.RemoveFaction(2));
            Assert.IsFalse(world.Base(1).IsHome);
            Assert.IsTrue(world.TryAddFaction(FactionController.Human, out int joined, 1));
            Assert.IsTrue(world.Base(1).IsHome);
            Assert.AreEqual(joined, world.Base(1).Owner);
        }

        [Test]
        public void ConquestNeedsMostOfTheOtherBases()
        {
            WorldConfig config = SafeConfig(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(-500f, 500f)));
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.Run(1f);
            Assert.IsFalse(world.GetMatch().IsOver);
            world.SetBaseOwner(3, 1);
            world.Run(1f);
            Assert.IsTrue(world.GetMatch().IsOver);
            Assert.AreEqual(1, world.GetMatch().Winner);
        }

        [Test]
        public void DominationDoesNotCountHomeBases()
        {
            WorldConfig config = SafeConfig(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(-500f, 500f)));
            config.Match = new MatchRules { Mode = MatchMode.Domination, DominationShare = 0.6f, DominationSeconds = 5f };
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.Run(1f);
            Assert.AreEqual(0, world.GetMatch().DominationLeader, "one of two is not 60 %");
            world.SetBaseOwner(3, 1);
            world.Run(6f);
            Assert.AreEqual(1, world.GetMatch().Winner);
        }

        // ------------------------------------------------------------------ Protection after a capture

        [Test]
        public void CapturedBasesAreProtectedForAWhile()
        {
            WorldConfig config = SafeConfig(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(-500f, 700f)));
            config.Data.CaptureProtection = 30f;
            var world = new World(config);
            EntityId taker = world.Spawn(UnitType.Conqueror, 1, 0f, -80f);
            world.RunUntil(() => world.Base(2).Owner == 1, 20f, "a capture");
            Assert.IsFalse(world.IsAlive(taker));
            int until = world.Base(2).ProtectedUntil;
            Assert.AreEqual(world.Tick + 30 * world.TickRate, until, 2);

            // A turret built later is protected as well, but does not make it last longer.
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.BuildTurret(2, 3, TurretType.Flak));
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 2, 24, new Vec2(0f, 235f));
            world.Spawn(UnitType.Scout, 2, 0f, 210f);
            world.Run(20f);
            Assert.AreEqual(until, world.Base(2).ProtectedUntil);
            Assert.AreEqual(world.Turret(2, 0).MaxHp, TurretHp(world, 2));
            Assert.AreEqual(world.Turret(2, 3).MaxHp, TurretHp(world, 2, 3));
            world.Accept(2, Command.AttackMove(guns, guns.Length, new Vec2(0f, 200f)));
            world.Run(30f);
            Assert.AreEqual(0, world.Base(2).ProtectedUntil);
            bool hurt = !world.TryGetTurret(World.ServerView, 2, 0, out TurretInfo t) || t.Hp < t.MaxHp || !world.TryGetTurret(World.ServerView, 2, 3, out t) || t.Hp < t.MaxHp;
            Assert.IsTrue(hurt, "nothing was hit after the protection ended");
        }

        // ------------------------------------------------------------------ Shields

        private static World Shielded(int level, out EntityId turret, Action<GameData> change = null)
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero));
            config.Data.Units[(int)UnitType.Artillery].Vision = 400f;
            change?.Invoke(config.Data);
            var world = new World(config);
            world.SetBaseOwner(2, 2);
            world.SetStructureLevel(2, StructureType.Shield, level);
            turret = world.AddTurret(2, 0, TurretType.Flak);
            return world;
        }

        [TestCase(1, 0.2f)]
        [TestCase(3, 0.6f)]
        [TestCase(5, 1f)]
        public void ShieldsTakeTheirShare(int level, float share)
        {
            World world = Shielded(level, out EntityId turret);
            float shield = world.Base(2).ShieldHp, hp = TurretHp(world, 2);
            Assert.AreEqual(share, world.Data.Level(StructureType.Shield, level).ShieldReduction, 1e-6f);
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, 280f);
            world.Accept(1, Command.HoldPosition(new[] { gun }, 1));
            world.RunUntil(() => world.Base(2).ShieldHp < shield, 15f, "a hit");
            float absorbed = shield - world.Base(2).ShieldHp, hurt = hp - TurretHp(world, 2);
            Assert.AreEqual(share, absorbed / (absorbed + hurt), 0.03f);
            Assert.AreEqual(turret, world.Turret(2, 0).Id);
        }

        [Test]
        public void ABrokenShieldStaysOffForItsTime()
        {
            World world = Shielded(1, out _, data =>
            {
                data.ShieldDownTime = 20f;
                data.Structures[(int)StructureType.Shield].Levels[0].ShieldHp = 500f;
                data.Turrets[(int)TurretType.Flak].MaxHp = 1e6f;
            });
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 9, new Vec2(0f, 270f), 8f);
            world.Accept(1, Command.HoldPosition(guns, guns.Length));
            world.RunUntil(() => world.Base(2).ShieldDownUntil != 0, 60f, "the shield to break");
            Assert.AreEqual(0f, world.Base(2).ShieldHp);
            Assert.AreEqual(world.Tick + 20 * world.TickRate, world.Base(2).ShieldDownUntil, 1);
            foreach (EntityId gun in guns) world.KillUnit(gun);
            world.Run(19f);
            Assert.AreEqual(0f, world.Base(2).ShieldHp, "it recharged while broken");
            Assert.IsTrue(world.Record(2f).Has(SimEventType.ShieldUp));
            Assert.Greater(world.Base(2).ShieldHp, 0f);
        }

        [Test]
        public void ASlotStaysEmptyForAMinuteAfterItsTurretWasDestroyed()
        {
            World world = Shielded(1, out EntityId turret);
            world.SetResources(2, 5000f, 5000f);
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 25, new Vec2(0f, 270f), 8f);
            world.Accept(1, Command.HoldPosition(guns, guns.Length));
            world.RunUntil(() => !world.TryGetTurret(World.ServerView, turret, out _), 120f, "the turret to fall");
            int fell = world.Tick;
            foreach (EntityId gun in guns) world.KillUnit(gun);
            world.Reject(2, Command.BuildTurret(2, 0, TurretType.Flak), RejectReason.NotReady);
            Assert.AreEqual(5000f, world.Faction(2).Metal, 100f, "it was paid for");
            world.TryGetTurret(2, 2, 0, out TurretInfo own);
            world.TryGetTurret(1, 2, 0, out TurretInfo foreign);
            Assert.AreEqual(fell + 60 * world.TickRate, own.BlockedUntil, 1);
            Assert.AreEqual(0, foreign.BlockedUntil);
            // Only that slot
            world.Accept(2, Command.BuildTurret(2, 1, TurretType.Flak));
            world.Accept(2, Command.CancelTurret(2, 1));
            world.Accept(2, Command.BuildTurret(2, 1, TurretType.Flak));
            world.Run(58f);
            world.Reject(2, Command.BuildTurret(2, 0, TurretType.Flak), RejectReason.NotReady);
            world.Run(3f);
            world.Accept(2, Command.BuildTurret(2, 0, TurretType.Flak));
        }

        [Test]
        public void TurretsRepairThemselves()
        {
            World world = Shielded(1, out EntityId turret);
            float full = TurretHp(world, 2);
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 10, new Vec2(0f, 270f), 8f);
            world.Accept(1, Command.HoldPosition(guns, guns.Length));
            world.RunUntil(() => TurretHp(world, 2) < full * 0.7f, 60f, "damage");
            foreach (EntityId gun in guns) world.KillUnit(gun);
            world.Run(3f); // Shells in the air
            float before = TurretHp(world, 2);
            Assert.Less(before, full * 0.8f);
            world.Run(10f);
            Assert.AreEqual(before + full * 0.1f, TurretHp(world, 2), full * 0.002f);
            world.Run(100f);
            Assert.AreEqual(full, TurretHp(world, 2));
            Assert.IsTrue(world.TryGetTurret(World.ServerView, turret, out _));
        }

        [Test]
        public void WhoTakesABaseCanBuildTurretsAtOnce()
        {
            World world = Shielded(1, out _);
            for (int slot = 1; slot < 3; slot++) world.AddTurret(2, slot, TurretType.Laser);
            for (int slot = 0; slot < 3; slot++) Assert.IsTrue(world.RemoveTurret(2, slot));
            world.SetResources(2, 5000f, 5000f);
            world.Reject(2, Command.BuildTurret(2, 1, TurretType.Flak), RejectReason.NotReady);
            world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.RunUntil(() => world.Base(2).Owner == 1, 30f, "the capture");
            world.SetResources(1, 5000f, 5000f);
            for (int slot = 1; slot < 3; slot++)
            {
                world.TryGetTurret(1, 2, slot, out TurretInfo info);
                Assert.AreEqual(0, info.BlockedUntil);
                world.Accept(1, Command.BuildTurret(2, slot, TurretType.Laser));
            }
        }

        [Test]
        public void AShieldWorksWhileItIsUpgraded()
        {
            World world = Shielded(1, out _, data =>
            {
                data.Turrets[(int)TurretType.Flak].MaxHp = 1e6f;
                data.Structures[(int)StructureType.Shield].Levels[0].ShieldHp = 500f;
            });
            world.SetResources(2, 5000f, 5000f);
            // Whole: it takes its share during the upgrade
            world.Accept(2, Command.UpgradeStructure(2, StructureType.Shield));
            float shield = world.Base(2).ShieldHp;
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 9, new Vec2(0f, 270f), 8f);
            world.Accept(1, Command.HoldPosition(guns, guns.Length));
            world.RunUntil(() => world.Base(2).ShieldHp < shield - 10f, 15f, "a hit");
            world.Accept(2, Command.CancelStructure(2, StructureType.Shield));

            // Broken: an upgrade brings it back at once, cancelling takes it away again
            world.RunUntil(() => world.Base(2).ShieldDownUntil != 0, 200f, "the shield to break");
            foreach (EntityId gun in guns) world.KillUnit(gun);
            world.Run(5f);
            Assert.AreEqual(0f, world.Base(2).ShieldHp);
            int until = world.Base(2).ShieldDownUntil;
            world.Accept(2, Command.UpgradeStructure(2, StructureType.Shield));
            world.Run(10f);
            Assert.AreEqual(0, world.Base(2).ShieldDownUntil);
            Assert.Greater(world.Base(2).ShieldHp, 10f);
            world.Accept(2, Command.CancelStructure(2, StructureType.Shield));
            world.Run(1f);
            Assert.AreEqual(until, world.Base(2).ShieldDownUntil);
            Assert.AreEqual(0f, world.Base(2).ShieldHp);

            world.Accept(2, Command.UpgradeStructure(2, StructureType.Shield));
            world.Run(world.Data.Level(StructureType.Shield, 1).UpgradeTime + 1f);
            Assert.AreEqual(2, world.Base(2).LevelOf(StructureType.Shield));
            Assert.AreEqual(0, world.Base(2).ShieldDownUntil);
            Assert.Greater(world.Base(2).ShieldHp, world.Data.Level(StructureType.Shield, 2).ShieldHp - world.Data.Level(StructureType.Shield, 1).ShieldHp);
        }

        [Test]
        public void ShieldsRechargeAtHalfSpeedUnderFire()
        {
            World world = Shielded(2, out _);
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, 280f);
            world.Accept(1, Command.HoldPosition(new[] { gun }, 1));
            float shield = world.Base(2).ShieldHp;
            world.RunUntil(() => world.Base(2).ShieldHp < shield - 10f, 15f, "a hit");
            world.KillUnit(gun);
            world.Run(0.1f);
            // Other shells may still be on their way in a longer test; here there was only one.
            float rate = world.Data.Level(StructureType.Shield, 2).ShieldRecharge;
            float before = world.Base(2).ShieldHp;
            world.Run(1f);
            Assert.AreEqual(rate * 0.5f, world.Base(2).ShieldHp - before, 0.1f);
            world.Run(4f);
            before = world.Base(2).ShieldHp;
            world.Run(0.5f);
            Assert.AreEqual(rate * 0.5f, world.Base(2).ShieldHp - before, 0.1f, "full speed after five quiet seconds");
        }

        // ------------------------------------------------------------------ Structures

        [Test]
        public void StructuresAreUpgradedOneByOneUpToTheLimitOfTheTier()
        {
            World world = TestWorld.Create();
            GameData data = world.Data;
            StructureLevelDef first = data.Level(StructureType.Refinery, 1);
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.UpgradeStructure(0, StructureType.Refinery));
            world.Reject(1, Command.UpgradeStructure(0, StructureType.Refinery), RejectReason.AlreadyUpgrading);
            world.Accept(1, Command.UpgradeStructure(0, StructureType.Reactor));
            world.Reject(2, Command.UpgradeStructure(0, StructureType.Storage), RejectReason.NotOwner);
            Assert.IsTrue(world.Base(0).IsUpgradingStructure(StructureType.Refinery));
            world.Run(first.UpgradeTime / 2f);
            Assert.AreEqual(0.5f, world.Base(0).StructureProgress[StructureType.Refinery], 0.02f);
            SimEvent done = world.Record(first.UpgradeTime / 2f + 0.2f).Find(e => e.Type == SimEventType.StructureUpgraded);
            Assert.AreEqual((int)StructureType.Refinery, done.Item);
            Assert.AreEqual(2f, done.Value);
            Assert.AreEqual(2, world.Base(0).LevelOf(StructureType.Refinery));
            Assert.AreEqual(1, world.Base(0).LevelOf(StructureType.Storage));
            Assert.AreEqual(data.Level(StructureType.Refinery, 2).MetalPerSecond, world.Faction(1).MetalPerSecond, 1e-4f);
            world.Reject(1, Command.UpgradeStructure(0, StructureType.Refinery), RejectReason.TierTooLow);
        }

        [Test]
        public void CancelledStructuresAreRefunded()
        {
            World world = TestWorld.Create();
            world.SetResources(1, 1000f, 500f);
            world.Reject(1, Command.CancelStructure(0, StructureType.Storage), RejectReason.NotUpgrading);
            world.Accept(1, Command.UpgradeStructure(0, StructureType.Storage));
            world.Accept(1, Command.CancelStructure(0, StructureType.Storage));
            Assert.AreEqual(1000f, world.Faction(1).Metal, 0.01f);
            Assert.AreEqual(500f, world.Faction(1).Energy, 0.01f);
            Assert.IsFalse(world.Base(0).IsUpgradingStructure(StructureType.Storage));
            world.Reject(1, new Command { Type = CommandType.UpgradeStructure, BaseIndex = 0, ItemType = 77 }, RejectReason.InvalidType);
            world.Reject(1, new Command { Type = CommandType.CancelStructure, BaseIndex = 0, ItemType = -1 }, RejectReason.InvalidType);
        }

        [Test]
        public void StructuresSurviveACaptureAndASave()
        {
            WorldConfig config = SafeConfig(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(-500f, 700f)));
            var world = new World(config);
            world.SetStructureLevel(2, StructureType.Shipyard, 4);
            world.SetStructureLevel(2, StructureType.Shield, 3);
            world.Spawn(UnitType.Conqueror, 1, 0f, -80f);
            world.RunUntil(() => world.Base(2).Owner == 1, 20f, "a capture");
            world.SetResources(1, 900f, 500f);
            world.Accept(1, Command.UpgradeStructure(0, StructureType.Refinery));
            world.Run(2f);
            Assert.IsTrue(World.TryLoad(world.Save(), config, out World loaded, out LoadError error), error.ToString());
            Assert.AreEqual(world.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(4, loaded.Base(2).LevelOf(StructureType.Shipyard));
            Assert.AreEqual(world.Base(2).ProtectedUntil, loaded.Base(2).ProtectedUntil);
            Assert.IsTrue(loaded.Base(0).IsHome);
            world.Run(20f);
            loaded.Run(20f);
            Assert.AreEqual(world.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void ARadarHasToBeBuiltAndExtendsSight()
        {
            World world = TestWorld.Create();
            Vec2 far = TestWorld.HomeOne + new Vec2(450f, 0f);
            Assert.AreEqual(0, world.Base(0).LevelOf(StructureType.Radar));
            Assert.IsFalse(world.IsVisible(1, far));
            world.SetResources(1, 1000f, 500f);
            world.Accept(1, Command.UpgradeStructure(0, StructureType.Radar));
            world.Run(world.Data.Level(StructureType.Radar, 0).UpgradeTime + 0.5f);
            Assert.AreEqual(1, world.Base(0).LevelOf(StructureType.Radar));
            Assert.IsTrue(world.IsVisible(1, far));
            Assert.IsFalse(world.IsVisible(2, far));
        }

        [Test]
        public void EveryoneWhoSeesABaseSeesTheShipOnItsPad()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Scout, 2, TestWorld.HomeOne.X + 200f, TestWorld.HomeOne.Z);
            world.Accept(1, Command.Train(0, UnitType.Frigate));
            world.Run(3f);
            Assert.IsTrue(world.TryGetBase(2, 0, out BaseInfo info));
            Assert.IsTrue(info.IsBuilding);
            Assert.AreEqual(UnitType.Frigate, info.Building);
            Assert.Greater(info.ProductionProgress, 0.1f);
            Assert.IsFalse(info.HasPrivateInfo);
            Assert.AreEqual(0, info.QueueLength);
        }

        [Test]
        public void HomeBasesNeedNoBetterShield()
        {
            var world = new World(SafeConfig());
            world.SetResources(1, 5000f, 5000f);
            world.Reject(1, Command.UpgradeStructure(0, StructureType.Shield), RejectReason.HomeBase);
        }

        // ------------------------------------------------------------------ Fire arcs

        [TestCase(UnitType.Fighter, 35f, true)]
        [TestCase(UnitType.Fighter, 60f, false)]
        [TestCase(UnitType.Artillery, 14f, true)]
        [TestCase(UnitType.Artillery, 30f, false)]
        [TestCase(UnitType.Frigate, 130f, true)]
        [TestCase(UnitType.Frigate, 175f, false)]
        public void ShipsOnlyTurnForTargetsOutsideTheirArc(UnitType type, float degrees, bool inside)
        {
            World world = TestWorld.Create();
            EntityId ship = world.Spawn(type, 1, 0f, 0f); // Faces +Z
            world.Accept(1, Command.HoldPosition(new[] { ship }, 1));
            float distance = world.Data.Units[(int)type].Weapon.Range * 0.7f, angle = degrees * MathF.PI / 180f;
            EntityId target = world.Spawn(UnitType.Conqueror, 2, MathF.Sin(angle) * distance, MathF.Cos(angle) * distance);
            world.Accept(2, Command.HoldPosition(new[] { target }, 1));
            world.RunUntil(() => world.Unit(target).Hp < world.Unit(target).MaxHp, 12f, "a hit");
            float turned = MathF.Acos(Math.Min(1f, world.Unit(ship).Facing.Z)) * 180f / MathF.PI;
            if (inside) Assert.AreEqual(0f, turned, 0.01f, "it turned for nothing");
            else Assert.Greater(turned, 1f);
            Assert.Less(turned, degrees, "it turned further than it had to");
        }

        // ------------------------------------------------------------------ Formation

        [TestCase(4)]
        [TestCase(9)]
        [TestCase(16)]
        public void GroupsFormADiamond(int count)
        {
            World world = TestWorld.Create();
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, count, new Vec2(0f, -300f), 9f);
            world.Accept(1, Command.Move(ids, count, new Vec2(0f, 200f)));
            world.Run(16f);
            var rows = new SortedDictionary<int, List<float>>();
            foreach (EntityId id in ids)
            {
                Vec2 p = world.Unit(id).Position;
                int row = -(int)MathF.Round(p.Z * 2f);
                bool found = false;
                foreach (int key in rows.Keys) if (Math.Abs(key - row) <= 2) { rows[key].Add(p.X); found = true; break; }
                if (!found) rows[row] = new List<float> { p.X };
            }
            int side = (int)MathF.Round(MathF.Sqrt(count));
            Assert.AreEqual(side * 2 - 1, rows.Count, "rows");
            int k = 0;
            foreach (List<float> row in rows.Values)
            {
                Assert.AreEqual(k < side ? k + 1 : side * 2 - 1 - k, row.Count, "ships in row " + k);
                float sum = 0f;
                foreach (float x in row) sum += x;
                Assert.AreEqual(0f, sum / row.Count, 1f, "row " + k + " is off centre");
                k++;
            }
        }

        // Largest change of any distance between two of them
        private static float Distortion(World world, EntityId[] ids, Vec2[] before)
        {
            float worst = 0f;
            for (int a = 0; a < ids.Length; a++)
                for (int b = 0; b < a; b++)
                    worst = Math.Max(worst, Math.Abs(Vec2.Distance(before[a], before[b]) - Vec2.Distance(world.Unit(ids[a]).Position, world.Unit(ids[b]).Position)));
            return worst;
        }

        [TestCase(0f, 500f)] // Straight on
        [TestCase(400f, 0f)] // To the right
        [TestCase(0f, -700f)] // Back
        public void AFormationTurnsAndTravelsAsOne(float x, float z)
        {
            World world = TestWorld.Create();
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, 12, new Vec2(0f, -500f));
            var place = new Vec2(0f, -100f);
            world.Accept(1, Command.Move(ids, ids.Length, place));
            world.RunUntil(() => Array.TrueForAll(ids, id => world.Unit(id).Order == OrderType.Idle), 30f, "forming up");
            Vec2[] shape = Array.ConvertAll(ids, id => world.Unit(id).Position);

            var target = new Vec2(x, z);
            world.Accept(1, Command.Move(ids, ids.Length, target));
            float worst = 0f;
            int ticks = 0;
            while (!Array.TrueForAll(ids, id => world.Unit(id).Order == OrderType.Idle))
            {
                world.Step();
                worst = Math.Max(worst, Distortion(world, ids, shape));
                Assert.Less(++ticks, 40 * world.TickRate, "it never arrived");
            }
            // They stand 7.7 apart and the whole is 46 wide. Turning round is the hardest
            Assert.Less(worst, z < -600f ? 11f : 7f, "ships left their places on the way");
            Assert.Less(Distortion(world, ids, shape), 1.5f, "ships changed places");
            Vec2 center = default;
            foreach (EntityId id in ids) center += world.Unit(id).Position * (1f / ids.Length);
            Assert.Less(Vec2.Distance(center, target), 2f);
            // The front is the same ship as before, now on the side of the new direction
            Vec2 way = (target - place).NormalizedOr(default);
            int front = 0;
            for (int k = 1; k < ids.Length; k++) if (shape[k].Z > shape[front].Z) front = k;
            foreach (EntityId id in ids) Assert.LessOrEqual(Vec2.Dot(world.Unit(id).Position - center, way), Vec2.Dot(world.Unit(ids[front]).Position - center, way) + 0.6f);
        }

        private static float[] Shape(World world, EntityId[] ships)
        {
            var result = new List<float>();
            foreach (EntityId a in ships) foreach (EntityId b in ships) result.Add(Vec2.Distance(world.Unit(a).Position, world.Unit(b).Position));
            return result.ToArray();
        }

        private static float Worst(float[] a, float[] b)
        {
            float worst = 0f;
            for (int k = 0; k < a.Length; k++) worst = Math.Max(worst, Math.Abs(a[k] - b[k]));
            return worst;
        }

        [Test]
        public void EveryoneKeepsTheirPlaceWhateverHappensToTheFormation()
        {
            World world = TestWorld.Create();
            var ships = new List<EntityId>(world.SpawnBlock(UnitType.Fighter, 1, 9, new Vec2(-300f, 0f)));
            ships.AddRange(world.SpawnBlock(UnitType.Frigate, 1, 5, new Vec2(-300f, 60f), 16f));
            EntityId[] all = ships.ToArray();
            world.Accept(1, Command.Move(all, all.Length, new Vec2(0f, -200f)));
            world.Run(25f);
            float[] shape = Shape(world, all);

            // Another way while they are still turning, twice
            world.Accept(1, Command.Move(all, all.Length, new Vec2(200f, 200f)));
            world.Run(2f);
            world.Accept(1, Command.Move(all, all.Length, new Vec2(-250f, 150f)));
            world.Run(2f);
            world.Accept(1, Command.Move(all, all.Length, new Vec2(100f, -250f)));
            world.Run(40f);
            Assert.Less(Worst(shape, Shape(world, all)), 6f, "new orders on the way");

            // Drawn apart: they chase enemies on two sides, then all of them get one order
            EntityId left1 = world.Spawn(UnitType.Scout, 2, -100f, -250f), right1 = world.Spawn(UnitType.Scout, 2, 300f, -250f);
            world.Accept(1, Command.Attack(new[] { all[1], all[3], all[11] }, 3, left1));
            world.Accept(1, Command.Attack(new[] { all[0], all[7], all[12] }, 3, right1));
            world.Run(4f);
            Assert.Greater(Worst(shape, Shape(world, all)), 30f, "the chase did not draw them apart");
            world.KillUnit(left1);
            world.KillUnit(right1);
            world.Accept(1, Command.Move(all, all.Length, new Vec2(-200f, 100f)));
            world.Run(40f);
            Assert.Less(Worst(shape, Shape(world, all)), 6f, "after it was drawn apart");

            // Losses leave gaps, they do not move the others
            for (int k = 4; k < 9; k++) world.KillUnit(all[k]);
            var left = ships.FindAll(id => world.TryGetUnit(World.ServerView, id, out _)).ToArray();
            shape = Shape(world, left);
            world.Accept(1, Command.Move(left, left.Length, new Vec2(200f, -100f)));
            world.Run(40f);
            Assert.Less(Worst(shape, Shape(world, left)), 6f, "after losses");
        }

        [Test]
        public void AnOrderWhileFormingUpDoesNotDealThePlacesAgain()
        {
            World world = TestWorld.Create();
            EntityId[] all = world.SpawnBlock(UnitType.Fighter, 1, 16, new Vec2(-300f, 0f), 8f), other;
            World same = TestWorld.Create();
            other = same.SpawnBlock(UnitType.Fighter, 1, 16, new Vec2(-300f, 0f), 8f);
            world.Accept(1, Command.Move(all, all.Length, new Vec2(100f, -200f)));
            same.Accept(1, Command.Move(other, other.Length, new Vec2(100f, -200f)));
            same.Run(30f);
            world.Run(1.5f);
            world.Accept(1, Command.Move(all, all.Length, new Vec2(100f, 250f)));
            world.Run(40f);
            Assert.Less(Worst(Shape(same, other), Shape(world, all)), 6f);
        }

        [Test]
        public void AFormationSurvivesASaveOnItsWay()
        {
            WorldConfig config = TestWorld.Config();
            var world = new World(config);
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, 9, new Vec2(0f, -300f));
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(0f, 0f)));
            world.Run(12f);
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(-300f, -100f)));
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(-300f, 200f), true));
            world.Run(1f);
            Assert.IsTrue(World.TryLoad(world.Save(), config, out World copy, out LoadError error), error.ToString());
            world.Run(10f);
            copy.Run(10f);
            Assert.AreEqual(world.ComputeStateHash(), copy.ComputeStateHash());
        }

        [Test]
        public void ShipsSpreadEvenlyAlongAPath()
        {
            World world = TestWorld.Create();
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, 11, new Vec2(0f, -300f));
            var path = new[] { new Vec2(-100f, 0f), new Vec2(0f, 0f), new Vec2(0f, 100f) };
            world.Accept(1, Command.Along(CommandType.Move, ids, ids.Length, path, path.Length));
            world.RunUntil(() => Array.TrueForAll(ids, id => world.Unit(id).Order == OrderType.Idle), 30f, "arrival");
            for (int k = 0; k < 11; k++)
            {
                Vec2 place = k <= 5 ? new Vec2(-100f + k * 20f, 0f) : new Vec2(0f, (k - 5) * 20f);
                int near = 0;
                foreach (EntityId id in ids) if (Vec2.Distance(world.Unit(id).Position, place) < 1.5f) near++;
                Assert.AreEqual(1, near, "ships at place " + k);
            }
            // A click after that brings them together again
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(200f, 0f)));
            world.Run(12f);
            foreach (EntityId id in ids) Assert.Less(Vec2.Distance(world.Unit(id).Position, new Vec2(200f, 0f)), 30f);

            var one = new[] { ids[0] };
            world.Accept(1, Command.Along(CommandType.AttackMove, one, 1, path, 2, true));
            Assert.AreEqual(new Vec2(0f, 0f), world.Unit(ids[0]).OrderPosition);
            world.Reject(1, Command.Along(CommandType.Move, ids, 3, path, 1), RejectReason.InvalidPosition);
            world.Reject(1, Command.Along(CommandType.Move, ids, 3, new[] { default, new Vec2(float.NaN, 0f) }, 2), RejectReason.InvalidPosition);
            world.Reject(1, Command.Along(CommandType.Move, ids, 3, new Vec2[World.MaxPathPoints + 1], World.MaxPathPoints + 1), RejectReason.InvalidPosition);
        }

        [Test]
        public void AFormationTakesShapeOnTheWay()
        {
            World world = TestWorld.Create();
            EntityId[] ids = world.SpawnBlock(UnitType.Fighter, 1, 9, new Vec2(0f, -600f), 30f);
            world.Accept(1, Command.Move(ids, ids.Length, new Vec2(0f, 600f)));
            int last = 0, first = int.MaxValue;
            for (int tick = 0; tick < 60 * world.TickRate; tick++)
            {
                world.Step();
                int idle = 0;
                foreach (EntityId id in ids) if (world.Unit(id).Order == OrderType.Idle) idle++;
                if (idle > 0) first = Math.Min(first, tick);
                if (idle == ids.Length) { last = tick; break; }
            }
            Assert.Greater(last, 0, "not everyone arrived");
            Assert.Less(last - first, 3 * world.TickRate, "they arrived one by one");
        }
    }
}
