using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    // Special bases and what their ships can do.
    public class SpecialTests
    {
        private static EntityId[] One(EntityId id) => new[] { id };

        private static List<EntityId> UnitsOf(World world, int faction, UnitType type)
        {
            var ids = new EntityId[256];
            var found = new List<EntityId>();
            int count = world.GetFactionUnits(faction, ids);
            for (int k = 0; k < count; k++) if (world.Unit(ids[k]).Type == type) found.Add(ids[k]);
            return found;
        }

        // ------------------------------------------------------------------ Bases

        [Test]
        public void EachKindOfBaseBuildsItsOwnShips()
        {
            World world = TestWorld.Create(1, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Capital),
                new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Void), new BaseSpawn(new Vec2(500f, -500f), 1, 0, BaseKind.Support));
            for (int b = 1; b < 4; b++)
            {
                world.SetBaseOwner(b, 1);
                Assert.AreEqual((BaseKind)b, world.Base(b).Kind);
            }
            for (int t = 0; t < world.Data.Units.Length; t++)
            {
                UnitDef def = world.Data.Units[t];
                for (int b = 0; b < 4; b++)
                {
                    world.SetResources(1, 1e6f, 1e6f);
                    RejectReason expected = def.IsCraft ? RejectReason.InvalidType
                        : def.BuiltAt == BaseKind.Standard || (int)def.BuiltAt == b ? RejectReason.None : RejectReason.WrongBase;
                    world.Reject(1, Command.Train(b, (UnitType)t), expected);
                    if (expected == RejectReason.None) world.Accept(1, Command.CancelTraining(b, (UnitType)t));
                }
            }
        }

        [Test]
        public void CapitalBasesAreLargerThroughout()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Capital));
            world.SetBaseOwner(2, 2);
            Assert.AreEqual(world.Data.RingOf(BaseKind.Capital), world.GetTurretPosition(2, 0).Length, 0.01f);
            EntityId ship = world.Spawn(UnitType.Frigate, 1, 0f, -250f);
            world.Accept(1, Command.Move(One(ship), 1, new Vec2(0f, 250f)));
            for (int k = 0; k < 500; k++)
            {
                world.Step();
                Assert.GreaterOrEqual(world.Unit(ship).Position.Length, world.Data.RadiusOf(BaseKind.Capital));
            }
            world.Spawn(UnitType.Conqueror, 1, 0f, -140f); // Too far from the centre of an ordinary base
            world.RunUntil(() => world.Base(2).Owner == 1, 20f, "a capture");
            world.SetResources(1, 1e5f, 1e5f);
            world.SetStructureLevel(2, StructureType.Shipyard, 5);
            world.Accept(1, Command.Train(2, UnitType.Dreadnought));
            world.RunUntil(() => UnitsOf(world, 1, UnitType.Dreadnought).Count == 1, 100f, "a dreadnought");
            Assert.Greater(world.Unit(UnitsOf(world, 1, UnitType.Dreadnought)[0]).Position.Length, world.Data.RadiusOf(BaseKind.Capital));
        }

        [Test]
        public void LongHullsKeepClearOfEachOther()
        {
            World world = TestWorld.Create(1);
            // Bow to stern, and side by side
            EntityId ahead = world.Spawn(UnitType.Carrier, 1, 0f, 0f), behind = world.Spawn(UnitType.HeavyCarrier, 1, 0f, -27f);
            EntityId left = world.Spawn(UnitType.Carrier, 1, 300f, 0f), right = world.Spawn(UnitType.Dreadnought, 1, 327f, 0f);
            Vec2 line = world.Unit(ahead).Facing;
            Assert.AreEqual(1f, Math.Abs(line.Z), 0.01f);
            world.Run(20f);
            Assert.Greater(Vec2.Distance(world.Unit(ahead).Position, world.Unit(behind).Position), 50f);
            Assert.AreEqual(27f, Vec2.Distance(world.Unit(left).Position, world.Unit(right).Position), 0.5f);

            // Several of them fly alone: side by side, none waits for another
            var fleet = new EntityId[5];
            for (int k = 0; k < fleet.Length; k++) fleet[k] = world.Spawn((UnitType)((int)UnitType.Dreadnought + k % 4), 1, -300f + k * 60f, -300f);
            world.Accept(1, Command.Move(fleet, fleet.Length, new Vec2(-200f, 200f)));
            world.Run(30f);
            Assert.Greater(world.Unit(fleet[2]).Position.Z, world.Unit(fleet[1]).Position.Z + 60f, "a carrier waited for a slower ship");
            world.Run(50f);
            for (int a = 0; a < fleet.Length; a++)
            {
                Assert.AreEqual(200f, world.Unit(fleet[a]).Position.Z, 30f);
                for (int b = a + 1; b < fleet.Length; b++)
                {
                    UnitInfo one = world.Unit(fleet[a]), other = world.Unit(fleet[b]);
                    Vec2 between = one.Position - other.Position;
                    float along = Math.Max(Math.Abs(Vec2.Dot(between, one.Facing)), Math.Abs(Vec2.Dot(between, other.Facing))) / between.Length;
                    Assert.Greater(between.Length, 24f + 20f * along * along);
                }
            }
        }

        [Test]
        public void EscortsTakeOneCapitalShip()
        {
            World world = TestWorld.Create(1);
            var ships = new EntityId[11];
            for (int k = 0; k < 9; k++) ships[k] = world.Spawn(UnitType.Frigate, 1, -40f + k * 10f, -200f);
            ships[9] = world.Spawn(UnitType.Carrier, 1, -60f, -260f);
            ships[10] = world.Spawn(UnitType.Carrier, 1, 60f, -260f);
            world.Accept(1, Command.Move(ships, ships.Length, new Vec2(0f, 200f)));
            world.Run(60f);
            Vec2 escorts = Vec2.Zero;
            for (int k = 0; k < 9; k++) escorts += world.Unit(ships[k]).Position * (1f / 9f);
            float one = Math.Abs(world.Unit(ships[9]).Position.X - escorts.X), other = Math.Abs(world.Unit(ships[10]).Position.X - escorts.X);
            Assert.Less(Math.Min(one, other), 12f);
            Assert.Greater(Math.Max(one, other), 40f);
            Assert.Less(world.Unit(ships[9]).Position.Z, escorts.Z);
        }

        [TestCase(UnitType.VoidFighter, UnitType.Fighter)]
        [TestCase(UnitType.VoidArtillery, UnitType.Artillery)]
        [TestCase(UnitType.VoidDestroyer, UnitType.Frigate)]
        public void VoidShipsNeedNoMoreRoomThanOrdinaryOnes(UnitType ship, UnitType ordinary)
        {
            GameData data = GameData.CreateDefault();
            Assert.AreEqual(data.Units[(int)ordinary].Population, data.Units[(int)ship].Population);
        }

        [Test]
        public void MapsHaveSpecialBases([Values(12, 40, 150)] int bases)
        {
            GameData data = GameData.CreateDefault();
            var total = new int[World.BaseKindCount];
            for (int seed = 1; seed <= 12; seed++)
            {
                float half = MapGenerator.HalfSizeFor(bases);
                MapDefinition map = MapGenerator.Generate(new MapSettings { BaseCount = bases }, half, 2, data, (ulong)seed);
                var count = new int[World.BaseKindCount];
                for (int b = 0; b < map.Bases.Length; b++)
                {
                    BaseSpawn spawn = map.Bases[b];
                    count[(int)spawn.Kind]++;
                    total[(int)spawn.Kind]++;
                    if (spawn.Kind == BaseKind.Standard) continue;
                    Assert.AreEqual(0, spawn.Faction, "somebody starts on a special base");
                    for (int o = 0; o < map.Bases.Length; o++)
                        if (o != b) Assert.GreaterOrEqual(Vec2.Distance(spawn.Position, map.Bases[o].Position), data.CaptureRadiusOf(spawn.Kind) + data.CaptureRadiusOf(map.Bases[o].Kind));
                    foreach (Asteroid rock in map.Asteroids)
                        Assert.GreaterOrEqual(Vec2.Distance(spawn.Position, rock.Position), data.CaptureRadiusOf(spawn.Kind) + rock.Radius);
                }
                foreach (int n in count) Assert.GreaterOrEqual(n, 1, "a kind of base is missing");
            }
            if (bases < 150) return;
            Assert.AreEqual(1.0 / 30, total[(int)BaseKind.Capital] / 1776.0, 0.015);
            Assert.AreEqual(1.0 / 30, total[(int)BaseKind.Void] / 1776.0, 0.015);
            Assert.AreEqual(1.0 / 10, total[(int)BaseKind.Support] / 1776.0, 0.025);
        }

        [Test]
        public void NeutralCapitalAndVoidBasesHaveAllTheirTurrets()
        {
            WorldConfig config = TestWorld.Config(1, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Capital),
                new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Void), new BaseSpawn(new Vec2(500f, -500f), 1, 0, BaseKind.Support));
            config.SkipGarrisons = false;
            var world = new World(config);
            Assert.AreEqual(World.TurretSlots, world.Base(1).TurretCount);
            Assert.AreEqual(World.TurretSlots, world.Base(2).TurretCount);
            Assert.AreEqual(world.Data.BaseTiers[0].NeutralGarrison.Length, world.Base(3).TurretCount);
        }

        [Test]
        public void NobodyJoinsOnASpecialBase()
        {
            WorldConfig config = TestWorld.Config(1, new BaseSpawn(new Vec2(500f, 500f), 2, 0, BaseKind.Void));
            config.MaxFactions = 4;
            var world = new World(config);
            Assert.IsFalse(world.TryAddFaction(FactionController.Human, out _));
            Assert.IsFalse(world.TryAddFaction(FactionController.Human, out _, 1));
        }

        [Test]
        public void OnlyVoidBasesMakeAndHoldVoidEnergy()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Void));
            world.Run(5f);
            Assert.AreEqual(0f, world.Faction(1).Void);
            world.SetBaseOwner(2, 1);
            world.Run(5f);
            Assert.AreEqual(world.Faction(1).VoidPerSecond * 5f, world.Faction(1).Void, 0.5f);
            Assert.Greater(world.Faction(1).VoidPerSecond, 0f);
            world.SetVoid(1, 1e6f);
            world.Step();
            Assert.AreEqual(world.Faction(1).VoidStorage, world.Faction(1).Void);
            world.SetBaseOwner(2, 2);
            world.Step();
            Assert.AreEqual(0f, world.Faction(1).Void, "it is stored on the base");
        }

        // ------------------------------------------------------------------ Carriers

        [TestCase(UnitType.Carrier)]
        [TestCase(UnitType.HeavyCarrier)]
        public void CraftFlyOutFightAndComeBack(UnitType type)
        {
            WorldConfig config = TestWorld.Config();
            config.Data.Units[(int)UnitType.Conqueror].MaxHp = 3500f;
            var world = new World(config);
            HangarDef hangar = world.Data.Units[(int)type].Hangar;
            EntityId carrier = world.Spawn(type, 1, 0f, 0f);
            world.Run(2f);
            Assert.AreEqual(1, world.CountUnits(1), "nothing to do outside");
            EntityId[] prey = world.SpawnBlock(UnitType.Conqueror, 2, 3, new Vec2(0f, 180f), 20f);
            world.RunUntil(() => world.Unit(carrier).CraftAway == hangar.Capacity, 12f, "all craft outside");
            Assert.AreEqual(hangar.Capacity, UnitsOf(world, 1, hangar.Craft).Count);
            Assert.AreEqual(0, world.Unit(carrier).CraftAboard);
            List<EntityId> craft = UnitsOf(world, 1, hangar.Craft);
            world.Reject(1, Command.Move(craft.ToArray(), craft.Count, new Vec2(500f, 0f)), RejectReason.NoValidUnits);
            world.RunUntil(() => !Array.Exists(prey, id => world.IsAlive(id)), 90f, "the prey is destroyed");
            var events = world.Record(25f);
            Assert.AreEqual(hangar.Capacity, world.Unit(carrier).CraftAboard);
            Assert.AreEqual(0, world.Unit(carrier).CraftAway);
            Assert.AreEqual(1, world.CountUnits(1));
            Assert.IsFalse(events.Has(SimEventType.UnitDied), "landing is not dying");
        }

        [Test]
        public void LostCraftAreReplacedUpToTheLimit()
        {
            World world = TestWorld.Create();
            HangarDef hangar = world.Data.Units[(int)UnitType.HeavyCarrier].Hangar;
            EntityId carrier = world.Spawn(UnitType.HeavyCarrier, 1, 0f, 0f);
            EntityId bait = world.Spawn(UnitType.Dreadnought, 2, 0f, 150f);
            world.RunUntil(() => world.Unit(carrier).CraftAway >= 2, 10f, "craft outside");
            List<EntityId> craft = UnitsOf(world, 1, hangar.Craft);
            world.KillUnit(craft[0]);
            world.KillUnit(craft[1]);
            world.KillUnit(bait);
            world.Run(20f);
            Assert.AreEqual(hangar.Capacity - 2, world.Unit(carrier).CraftAboard);
            world.Run(hangar.BuildTime - 15f);
            Assert.AreEqual(hangar.Capacity - 1, world.Unit(carrier).CraftAboard);
            world.Run(hangar.BuildTime * 3f);
            Assert.AreEqual(hangar.Capacity, world.Unit(carrier).CraftAboard);
        }

        [Test]
        public void CraftDoNotOutliveTheirCarrierForLong()
        {
            World world = TestWorld.Create();
            EntityId carrier = world.Spawn(UnitType.Carrier, 1, 0f, 0f);
            world.Spawn(UnitType.Carrier, 2, 0f, 180f);
            world.Run(4f);
            world.KillUnit(carrier);
            Assert.Greater(world.CountUnits(1), 3);
            world.Run(25f);
            Assert.AreEqual(0, world.CountUnits(1));
        }

        [Test]
        public void CarriersAttackOnOrderWithoutGoingClose()
        {
            World world = TestWorld.Create();
            EntityId carrier = world.Spawn(UnitType.Carrier, 1, 0f, -400f);
            EntityId target = world.Spawn(UnitType.Conqueror, 2, 0f, 0f);
            world.Spawn(UnitType.Scout, 1, 40f, -80f);
            world.Run(0.5f);
            world.Accept(1, Command.Attack(One(carrier), 1, target));
            world.RunUntil(() => !world.IsAlive(target), 60f, "the target is destroyed");
            Assert.Less(world.Unit(carrier).Position.Z, -200f);
        }

        // ------------------------------------------------------------------ Dreadnoughts

        [Test]
        public void SecondaryGunsPickTheirOwnTargets()
        {
            World world = TestWorld.Create();
            EntityId ship = world.Spawn(UnitType.Dreadnought, 1, 0f, 0f);
            EntityId big = world.Spawn(UnitType.Carrier, 2, 0f, 140f), small = world.Spawn(UnitType.Conqueror, 2, 0f, -80f);
            world.Run(0.3f);
            world.Accept(1, Command.Attack(One(ship), 1, big));
            var hit = new HashSet<uint>();
            foreach (SimEvent e in world.Record(3f)) if (e.Type == SimEventType.Hit && e.Source == ship) hit.Add(e.Target.Value);
            Assert.IsTrue(hit.Contains(big.Value) && hit.Contains(small.Value));
        }

        [Test]
        public void TheGreatGunFiresOncePerMinuteAndNotAtSmallFry()
        {
            World world = TestWorld.Create();
            EntityId ship = world.Spawn(UnitType.SuperDreadnought, 1, 0f, 0f);
            world.Accept(1, Command.HoldPosition(One(ship), 1));
            EntityId fighter = world.Spawn(UnitType.VoidFighter, 2, 0f, 150f);
            Assert.IsFalse(world.Record(3f).Has(SimEventType.ShotFired));
            world.KillUnit(fighter);
            EntityId target = world.Spawn(UnitType.Carrier, 2, 0f, 200f);
            int shots = 0;
            foreach (SimEvent e in world.Record(65f)) if (e.Type == SimEventType.ShotFired && e.Source == ship) shots++;
            Assert.AreEqual(2, shots);
            Assert.Less(world.Unit(target).Hp, world.Unit(target).MaxHp * 0.6f);
        }

        // ------------------------------------------------------------------ Void weapons

        [Test]
        public void VoidShotsDisableShipsAndUseVoidEnergy()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Void));
            config.Data.Units[(int)UnitType.VoidFighter].Weapon.Damage = 0f;
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.SetVoid(1, 20f);
            EntityId shooter = world.Spawn(UnitType.VoidFighter, 1, 0f, 0f), prey = world.Spawn(UnitType.Fighter, 2, 0f, 60f);
            world.Accept(2, Command.Move(One(prey), 1, new Vec2(0f, 500f)));
            world.Accept(1, Command.HoldPosition(One(shooter), 1));
            world.Run(2f);
            Assert.IsTrue(world.Unit(prey).IsDisabled);
            Assert.AreEqual(world.Unit(shooter).MaxHp, world.Unit(shooter).Hp, "a disabled ship fired");
            float used = 20f + world.Faction(1).VoidPerSecond * 2f - world.Faction(1).Void, shot = config.Data.Units[(int)UnitType.VoidFighter].Weapon.VoidCost;
            Assert.AreEqual(4f * shot, used, 1.1f * shot, "four shots, one more or less");
            Vec2 at = world.Unit(prey).Position;
            world.Run(3f);
            Assert.AreEqual(at, world.Unit(prey).Position, "a disabled ship moved");
            world.KillUnit(shooter);
            world.Run(3f);
            Assert.IsFalse(world.Unit(prey).IsDisabled);
            Assert.AreNotEqual(at, world.Unit(prey).Position);

            world.SetBaseOwner(2, 2); // No void energy any more
            world.Spawn(UnitType.VoidFighter, 1, -500f, -300f);
            world.Spawn(UnitType.Conqueror, 2, -500f, -250f);
            Assert.IsFalse(world.Record(3f).Exists(e => e.Type == SimEventType.ShotFired && e.Faction == 1));
        }

        [Test]
        public void LargeShipsRecoverBeforeTheyAreDisabledAgain()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Void));
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.SetVoid(1, 1000f);
            world.SpawnBlock(UnitType.VoidFighter, 1, 4, new Vec2(0f, 0f), 8f);
            EntityId ship = world.Spawn(UnitType.SuperDreadnought, 2, 0f, 60f);
            int off = 0;
            for (int k = 0; k < 600; k++)
            {
                world.Step();
                if (world.Unit(ship).IsDisabled) off++;
            }
            Assert.That(off / 600f, Is.InRange(0.12f, 0.35f));
        }

        [Test]
        public void VoidShotsPassShieldsAndHurtTurretsWithoutStoppingThem()
        {
            World world = TestWorld.Create(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Void));
            world.SetBaseOwner(2, 2);
            world.SetBaseOwner(3, 1);
            world.SetVoid(1, 1000f);
            world.SetStructureLevel(2, StructureType.Shield, 5);
            world.AddTurret(2, 0, TurretType.Flak);
            float shield = world.Base(2).ShieldHp;
            EntityId ship = world.Spawn(UnitType.VoidDestroyer, 1, 0f, 130f);
            List<SimEvent> events = world.Record(2f);
            Assert.AreEqual(shield, world.Base(2).ShieldHp);
            Assert.Less(world.Turret(2, 0).Hp, world.Turret(2, 0).MaxHp);
            Assert.Greater(events.FindAll(e => e.Type == SimEventType.ShotFired && e.Faction == 2).Count, 10);
            Assert.Less(world.Unit(ship).Hp, world.Unit(ship).MaxHp);
        }

        // ------------------------------------------------------------------ Wormholes

        private static World WithWormhole(out EntityId opener)
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Void));
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            opener = world.Spawn(UnitType.Wormhole, 1, 0f, 0f);
            world.Spawn(UnitType.Scout, 1, 600f, 0f);
            world.Run(0.5f);
            return world;
        }

        [Test]
        public void WormholesCarryShipsBothWaysForAWhile()
        {
            World world = WithWormhole(out EntityId opener);
            var far = new Vec2(600f, 0f);
            world.Reject(1, Command.OpenWormhole(One(opener), 1, far), RejectReason.InsufficientResources);
            world.SetVoid(1, 1e6f);
            world.Run(0.1f);
            float full = world.Faction(1).Void;
            world.Reject(1, Command.OpenWormhole(One(opener), 1, new Vec2(900f, -900f)), RejectReason.InvalidPosition); // Never seen
            world.Accept(1, Command.OpenWormhole(One(opener), 1, far));
            Assert.AreEqual(full * 0.6f, full - world.Faction(1).Void, 1f);
            world.SetVoid(1, full);
            world.Reject(1, Command.OpenWormhole(One(opener), 1, far), RejectReason.NotReady);
            Assert.IsTrue(world.TryGetWormhole(1, 0, out WormholeInfo hole));
            Assert.IsTrue(hole.SeesNear && hole.SeesFar);

            EntityId whale = world.Spawn(UnitType.Carrier, 1, -60f, -60f);
            world.Reject(1, Command.Move(One(whale), 1, hole.Near), RejectReason.WrongUnitType);
            world.KillUnit(whale);
            EntityId enemy = world.Spawn(UnitType.Support, 2, 600f, 60f); // Anyone may use it
            world.Run(0.5f);
            world.Accept(2, Command.Move(One(enemy), 1, hole.Far));
            List<SimEvent> events = world.Record(4f);
            Assert.Less(world.Unit(enemy).Position.X, 200f);
            EntityId[] fleet = world.SpawnBlock(UnitType.Frigate, 1, 6, new Vec2(0f, -60f));
            world.Accept(1, Command.Move(fleet, fleet.Length, hole.Near));
            events.AddRange(world.Record(8f));
            foreach (EntityId id in fleet) Assert.Greater(world.Unit(id).Position.X, 400f);
            Assert.AreEqual(7, events.FindAll(e => e.Type == SimEventType.UnitWarped).Count);

            world.Run(9f);
            Assert.IsFalse(world.TryGetWormhole(World.ServerView, 0, out _));
            world.Accept(1, Command.Move(fleet, fleet.Length, hole.Far)); // Just a place now
            world.Run(5f);
            Assert.Greater(world.Unit(fleet[0]).Position.X, 400f);
        }

        [Test]
        public void OrdersBehindAWormholeGoOnAtTheOtherEnd()
        {
            World world = WithWormhole(out EntityId opener);
            world.SetVoid(1, 1e6f);
            world.Run(0.1f);
            world.Accept(1, Command.OpenWormhole(One(opener), 1, new Vec2(600f, 0f)));
            world.TryGetWormhole(1, 0, out WormholeInfo hole);
            EntityId ship = world.Spawn(UnitType.Frigate, 1, 0f, -30f);
            world.Accept(1, Command.Move(One(ship), 1, hole.Near));
            world.Accept(1, Command.Move(One(ship), 1, new Vec2(700f, 100f), true));
            world.RunUntil(() => Vec2.Distance(world.Unit(ship).Position, new Vec2(700f, 100f)) < 3f, 15f, "arrival");
        }

        [Test]
        public void StrangersOnlySeeTheEndInFrontOfThem()
        {
            World world = WithWormhole(out EntityId opener);
            world.Spawn(UnitType.Scout, 2, 0f, 80f);
            world.SetVoid(1, 1e6f);
            world.Run(0.5f);
            world.Accept(1, Command.OpenWormhole(One(opener), 1, new Vec2(600f, 0f)));
            Assert.IsTrue(world.TryGetWormhole(2, 0, out WormholeInfo hole));
            Assert.IsTrue(hole.SeesNear && !hole.SeesFar);
            Assert.AreEqual(Vec2.Zero, hole.Far);
            world.Step();
            foreach (SimEvent original in world.Events)
            {
                SimEvent e = original;
                if (e.Type != SimEventType.WormholeOpened) continue;
                Assert.IsTrue(world.FilterEvent(2, ref e));
                Assert.AreEqual(e.Position, e.TargetPosition);
            }
        }

        // ------------------------------------------------------------------ Support ships

        [Test]
        public void ShieldShipsProtectWhoIsNear()
        {
            WorldConfig config = TestWorld.Config();
            config.Data.ShieldDownTime = 10f;
            var world = new World(config);
            EntityId shield = world.Spawn(UnitType.ShieldShip, 1, 0f, 0f), inside = world.Spawn(UnitType.Conqueror, 1, 0f, 30f);
            EntityId gun = world.Spawn(UnitType.Dreadnought, 2, 0f, 150f);
            world.Run(0.3f);
            world.Accept(2, Command.Attack(One(gun), 1, inside));
            ShipShieldDef def = world.Data.Units[(int)UnitType.ShieldShip].Shield;
            world.RunUntil(() => world.Unit(shield).ShieldShare < 1f, 8f, "a hit");
            float absorbed = (1f - world.Unit(shield).ShieldShare) * def.Hp, hurt = world.Unit(inside).MaxHp - world.Unit(inside).Hp;
            Assert.AreEqual(def.Reduction, absorbed / (absorbed + hurt), 0.05f);
            world.KillUnit(gun);
            world.Run(80f);
            Assert.AreEqual(1f, world.Unit(shield).ShieldShare);
        }

        [Test]
        public void JammersHideAnAreaFromRadar()
        {
            World world = TestWorld.Create();
            EntityId radar = world.Spawn(UnitType.RadarShip, 1, 0f, 0f);
            EntityId hidden = world.Spawn(UnitType.Frigate, 2, 0f, 400f), open = world.Spawn(UnitType.Frigate, 2, 400f, 0f);
            world.Run(0.5f);
            Assert.IsTrue(world.TryGetUnit(1, hidden, out _));
            EntityId jammer = world.Spawn(UnitType.Jammer, 2, 0f, 380f);
            world.Run(0.5f);
            Assert.IsFalse(world.TryGetUnit(1, hidden, out _));
            Assert.IsFalse(world.TryGetUnit(1, jammer, out _));
            Assert.IsTrue(world.TryGetUnit(1, open, out _));
            Assert.IsTrue(world.TryGetUnit(2, hidden, out _), "a jammer blinds its own side");
            world.Spawn(UnitType.Scout, 1, 0f, 330f); // Close enough to look out of the window
            world.Run(0.5f);
            Assert.IsTrue(world.TryGetUnit(1, hidden, out _));
            Assert.IsTrue(world.IsAlive(radar));
        }

        [Test]
        public void CloakedShipsAppearWhenTheyFireAndVanishAgain()
        {
            WorldConfig config = TestWorld.Config();
            config.Data.Units[(int)UnitType.Conqueror].MaxHp = 5000f;
            var world = new World(config);
            EntityId ghost = world.Spawn(UnitType.Stealth, 1, 0f, 0f), prey = world.Spawn(UnitType.Conqueror, 2, 0f, 80f);
            EntityId guard = world.Spawn(UnitType.Fighter, 2, 0f, 60f);
            world.Run(3f);
            Assert.IsTrue(world.Unit(ghost).IsCloaked, "it gave itself away without an order");
            Assert.IsFalse(world.TryGetUnit(2, ghost, out _));
            Assert.IsTrue(world.TryGetUnit(1, ghost, out _));
            Assert.AreEqual(world.Unit(ghost).MaxHp, world.Unit(ghost).Hp);
            Assert.AreEqual(0, world.QueryUnits(2, new Vec2(0f, 0f), 20f, new EntityId[4]));
            world.KillUnit(guard);

            world.Accept(1, Command.Attack(One(ghost), 1, prey));
            world.RunUntil(() => world.TryGetUnit(2, ghost, out _), 3f, "it is seen");
            world.KillUnit(prey);
            world.Run(9f);
            Assert.IsFalse(world.Unit(ghost).IsCloaked);
            world.Run(2f);
            Assert.IsTrue(world.Unit(ghost).IsCloaked);
        }

        // ------------------------------------------------------------------ Formation, saving

        [Test]
        public void CapitalShipsFollowBehindTheOthers()
        {
            World world = TestWorld.Create();
            EntityId[] small = world.SpawnBlock(UnitType.Fighter, 1, 16, new Vec2(0f, -500f));
            EntityId[] large = world.SpawnBlock(UnitType.Dreadnought, 1, 4, new Vec2(0f, -600f), 40f);
            var all = new List<EntityId>(small);
            all.AddRange(large);
            world.Accept(1, Command.Move(all.ToArray(), all.Count, new Vec2(0f, -100f)));
            world.RunUntil(() => all.TrueForAll(id => world.Unit(id).Order == OrderType.Idle), 90f, "arrival");
            float back = float.MaxValue, front = float.MinValue, width = 0f;
            foreach (EntityId id in small)
            {
                back = Math.Min(back, world.Unit(id).Position.Z);
                width = Math.Max(width, Math.Abs(world.Unit(id).Position.X));
            }
            foreach (EntityId id in large) front = Math.Max(front, world.Unit(id).Position.Z);
            Assert.Less(front + 12f, back);
            Assert.Less(width, 40f, "the fighters keep the distance of dreadnoughts");
        }

        [Test]
        public void EverythingSpecialSurvivesASave()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(new Vec2(-500f, 500f), 2, 0, BaseKind.Void), new BaseSpawn(new Vec2(500f, -500f), 2, 0, BaseKind.Capital));
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.SetVoid(1, 1e6f);
            EntityId opener = world.Spawn(UnitType.Wormhole, 1, -100f, 0f);
            for (int t = 0; t < world.Data.Units.Length; t++)
            {
                if (world.Data.Units[t].IsCraft) continue;
                world.Spawn((UnitType)t, 1, -150f + t * 15f, -60f);
                world.Spawn((UnitType)t, 2, -150f + t * 15f, 60f);
            }
            world.Run(0.5f);
            world.Accept(1, Command.OpenWormhole(One(opener), 1, new Vec2(-250f, 100f)));
            world.Run(5f);
            byte[] data = world.Save();
            Assert.IsTrue(World.TryLoad(data, config, out World copy, out LoadError error), error.ToString());
            Assert.AreEqual(world.ComputeStateHash(), copy.ComputeStateHash());
            for (int k = 0; k < 20; k++)
            {
                world.Run(1f);
                copy.Run(1f);
                Assert.AreEqual(world.ComputeStateHash(), copy.ComputeStateHash(), "after " + k + " s");
            }
        }
    }
}
