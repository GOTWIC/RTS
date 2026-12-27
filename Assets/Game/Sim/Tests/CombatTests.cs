using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    public class CombatTests
    {
        [Test]
        public void DamageIsTheSameForEveryShipAndIsReported()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            EntityId target = world.Spawn(UnitType.Frigate, 2, 0f, 50f);
            world.Accept(2, Command.HoldPosition(new[] { target }, 1));
            List<SimEvent> events = world.Record(1f);
            SimEvent hit = events.Find(e => e.Type == SimEventType.Hit && e.Target == target);
            float expected = world.Data.Units[(int)UnitType.Fighter].Weapon.Damage;
            Assert.AreEqual(expected, hit.Value, 1e-3f);
            Assert.AreEqual(2, hit.Faction);
            Assert.AreEqual(1, hit.OtherFaction);
        }

        [Test]
        public void CooldownLimitsTheRateOfFire()
        {
            World world = TestWorld.Create();
            EntityId shooter = world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            world.Spawn(UnitType.Conqueror, 2, 0f, 40f);
            int shots = world.Record(6f).FindAll(e => e.Type == SimEventType.ShotFired && e.Source == shooter).Count;
            Assert.That(shots, Is.InRange(28, 31)); // 6 s at one shot per 0.2 s
        }

        [Test]
        public void MutualKillsHappenInTheSameTick()
        {
            World world = TestWorld.Create();
            EntityId a = world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            EntityId b = world.Spawn(UnitType.Fighter, 2, 0f, 40f);
            // Both load their guns while the other is out of reach, then meet face to face.
            world.Accept(1, Command.HoldPosition(new[] { a }, 1));
            world.Accept(2, Command.HoldPosition(new[] { b }, 1));
            world.RunUntil(() => world.Unit(a).Hp < 110f && world.Unit(b).Hp < 110f, 5f, "both firing");
            Assert.AreEqual(world.Unit(a).Hp, world.Unit(b).Hp, 9.01f);
            WorldConfig config = TestWorld.Config();
            config.Data.Units[(int)UnitType.Fighter].Weapon.FireArcDegrees = 360f;
            config.Data.Units[(int)UnitType.Fighter].Weapon.Damage = 1000f;
            world = new World(config);
            for (int k = 0; k < 8; k++) world.Step();
            // Slots 0 and 8 look for targets in the same tick.
            a = world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            for (int k = 0; k < 7; k++) world.Spawn(UnitType.Scout, 1, 500f, k * 10f);
            b = world.Spawn(UnitType.Fighter, 2, 0f, 40f);
            world.RunUntil(() => !world.IsAlive(a) || !world.IsAlive(b), 3f, "a kill");
            Assert.AreEqual(world.IsAlive(a), world.IsAlive(b), "the lower slot must not have the advantage");
        }

        [Test]
        public void ArtilleryHasSplashAndAMinimumRange()
        {
            World world = TestWorld.Create();
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            world.Accept(1, Command.HoldPosition(new[] { gun }, 1));
            EntityId near = world.Spawn(UnitType.Conqueror, 2, 0f, 40f);
            world.Run(6f);
            Assert.AreEqual(world.Unit(near).MaxHp, world.Unit(near).Hp, "hit below minimum range");

            EntityId far1 = world.Spawn(UnitType.Conqueror, 2, 0f, 150f);
            EntityId far2 = world.Spawn(UnitType.Conqueror, 2, 15f, 150f);
            EntityId own = world.Spawn(UnitType.Conqueror, 1, -16f, 150f);
            List<SimEvent> events = world.Record(8f);
            Assert.IsTrue(events.Has(SimEventType.Explosion));
            Assert.Less(world.Unit(far1).Hp, world.Unit(far1).MaxHp);
            Assert.Less(world.Unit(far2).Hp, world.Unit(far2).MaxHp, "no splash on the neighbour");
            Assert.AreEqual(world.Unit(own).MaxHp, world.Unit(own).Hp, "friendly fire");
        }

        [Test]
        public void SplashIsWeakerAtTheEdge()
        {
            WorldConfig config = TestWorld.Config();
            config.Data.Units[(int)UnitType.Artillery].Weapon.Scatter = 0f;
            var world = new World(config);
            EntityId gun = world.Spawn(UnitType.Artillery, 1, 0f, -150f);
            EntityId center = world.Spawn(UnitType.Conqueror, 2, 0f, 0f);
            EntityId edge = world.Spawn(UnitType.Conqueror, 2, 14f, 0f);
            world.Run(0.3f);
            world.Accept(1, Command.Attack(new[] { gun }, 1, center));
            List<SimEvent> hits = world.Record(6f).FindAll(e => e.Type == SimEventType.Hit);
            float full = hits.Find(e => e.Target == center).Value, partial = hits.Find(e => e.Target == edge).Value;
            Assert.Greater(full, partial);
            Assert.GreaterOrEqual(partial, full * 0.5f - 0.01f);
        }

        [Test]
        public void HomingShotsFollowAMovingTarget()
        {
            World world = TestWorld.Create();
            EntityId frigate = world.Spawn(UnitType.Frigate, 1, 0f, 0f);
            EntityId runner = world.Spawn(UnitType.Scout, 2, 0f, 60f);
            world.Accept(2, Command.Move(new[] { runner }, 1, new Vec2(500f, 60f)));
            Assert.IsTrue(world.Record(4f).Exists(e => e.Type == SimEventType.Hit && e.Target == runner && e.Source == frigate));
        }

        [Test]
        public void ProjectilesOfADeadTargetDisappear()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Frigate, 1, 0f, 0f);
            EntityId target = world.Spawn(UnitType.Fighter, 2, 0f, 80f);
            world.RunUntil(() => world.ProjectileCount > 0, 5f, "a shot");
            world.KillUnit(target);
            world.Run(3f);
            Assert.AreEqual(0, world.ProjectileCount);
        }

        [Test]
        public void AFullProjectilePoolIsHarmless()
        {
            WorldConfig config = TestWorld.Config();
            config.MaxProjectiles = 2;
            var world = new World(config);
            world.SpawnBlock(UnitType.Frigate, 1, 20, new Vec2(0f, 0f), 14f);
            EntityId target = world.Spawn(UnitType.Conqueror, 2, 0f, 90f);
            world.Run(3f);
            Assert.Less(world.IsAlive(target) ? world.Unit(target).Hp : 0f, 450f);
        }

        [TestCase(UnitType.Fighter, 32, UnitType.Frigate, 12)]
        [TestCase(UnitType.Fighter, 34, UnitType.Artillery, 9)]
        [TestCase(UnitType.Frigate, 12, UnitType.Artillery, 8)]
        [TestCase(UnitType.Fighter, 6, UnitType.Scout, 9)]
        public void TheBetterShipWinsAtEqualCost(UnitType winner, int winners, UnitType loser, int losers)
        {
            WorldConfig config = TestWorld.Config();
            // The same view for both sides, so that this is about weapons and not about scouting.
            config.Data.Units[(int)winner].Vision = config.Data.Units[(int)loser].Vision = 400f;
            var world = new World(config);
            EntityId[] a = world.SpawnBlock(winner, 1, winners, new Vec2(0f, -190f), 17f);
            EntityId[] b = world.SpawnBlock(loser, 2, losers, new Vec2(0f, 190f), 17f);
            world.Accept(1, Command.AttackMove(a, a.Length, new Vec2(0f, 190f)));
            world.Accept(2, Command.AttackMove(b, b.Length, new Vec2(0f, -190f)));
            for (int k = 0; k < 120 && world.CountUnits(1) > 0 && world.CountUnits(2) > 0; k++) world.Run(1f);
            string result = $"{winners} {winner} vs {losers} {loser}: {world.CountUnits(1)} vs {world.CountUnits(2)} left";
            TestContext.WriteLine(result);
            Assert.IsTrue(world.CountUnits(1) > 0 && world.CountUnits(2) == 0, result);
        }

        [TestCase(UnitType.Artillery, 5f)]
        [TestCase(UnitType.VoidArtillery, 5f)]
        [TestCase(UnitType.Frigate, 1f)]
        [TestCase(UnitType.Dreadnought, 1f)]
        public void OnlyArtilleryDoesMoreDamageToTurrets(UnitType type, float times)
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero));
            WeaponDef weapon = config.Data.Units[(int)type].Weapon;
            // One clean hit, with nothing in between
            weapon.Scatter = weapon.VoidCost = 0f;
            foreach (StructureLevelDef level in config.Data.Structures[(int)StructureType.Shield].Levels) level.ShieldReduction = 0f;
            foreach (TurretDef def in config.Data.Turrets) def.MaxHp = 1e5f;
            var world = new World(config);
            world.SetBaseOwner(2, 2);
            EntityId turret = world.AddTurret(2, 0, TurretType.Flak);
            Vec2 at = world.GetTurretPosition(2, 0);
            world.Spawn(type, 1, at.X, at.Z + weapon.Range * 0.8f);
            world.Spawn(UnitType.Scout, 1, at.X + 20f, at.Z + weapon.Range * 0.8f);
            SimEvent hit = world.Record(12f).Find(e => e.Type == SimEventType.Hit && e.Target == turret && e.Value > 2f);
            Assert.AreEqual(weapon.Damage * times, hit.Value, 0.01f);
        }

        [Test]
        public void TargetChoicePrefersTheWoundedOfEquals()
        {
            World world = TestWorld.Create();
            EntityId shooter = world.Spawn(UnitType.Artillery, 1, 0f, 0f);
            world.Spawn(UnitType.Conqueror, 2, 50f, 120f);
            EntityId wounded = world.Spawn(UnitType.Conqueror, 2, -50f, 120f);
            world.SetUnitHp(wounded, 50f);
            world.RunUntil(() => !world.Unit(shooter).Target.IsNone, 1f, "a target");
            Assert.AreEqual(wounded, world.Unit(shooter).Target);
        }

        [Test]
        public void IdleUnitsChaseOnlyAsFarAsTheirLeashAndReturn()
        {
            World world = TestWorld.Create();
            EntityId guard = world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            EntityId bait = world.Spawn(UnitType.Conqueror, 2, 0f, 120f);
            world.Accept(2, Command.Move(new[] { bait }, 1, new Vec2(0f, 900f)));
            float farthest = 0f;
            for (int k = 0; k < 40 * world.TickRate; k++)
            {
                world.Step();
                world.SetUnitHp(bait, 450f);
                farthest = Math.Max(farthest, world.Unit(guard).Position.Length);
            }
            Assert.Greater(farthest, 100f, "it did not chase");
            Assert.Less(farthest, world.Data.LeashDistance + 20f, "it ran after the bait");
            Assert.Less(world.Unit(guard).Position.Length, 3f, "it did not come back");
        }

        [Test]
        public void HoldPositionShootsButDoesNotMove()
        {
            World world = TestWorld.Create();
            EntityId[] holder = { world.Spawn(UnitType.Fighter, 1, 0f, 0f) };
            world.Accept(1, Command.HoldPosition(holder, 1));
            EntityId far = world.Spawn(UnitType.Conqueror, 2, 0f, 110f);
            world.Run(4f);
            Assert.AreEqual(Vec2.Zero, world.Unit(holder[0]).Position);
            Assert.AreEqual(450f, world.Unit(far).Hp);
            EntityId near = world.Spawn(UnitType.Conqueror, 2, 60f, 0f);
            world.Run(3f);
            Assert.AreEqual(Vec2.Zero, world.Unit(holder[0]).Position);
            Assert.Less(world.Unit(near).Hp, 450f);
        }

        [Test]
        public void MoveIgnoresEnemiesAndAttackMoveFightsThem()
        {
            World world = TestWorld.Create();
            EntityId[] mover = { world.Spawn(UnitType.Fighter, 1, -200f, -300f) };
            EntityId[] fighter = { world.Spawn(UnitType.Fighter, 1, -200f, 300f) };
            EntityId a = world.Spawn(UnitType.Conqueror, 2, 0f, -330f);
            EntityId b = world.Spawn(UnitType.Conqueror, 2, 0f, 330f);
            world.SetUnitHp(b, 40f);
            world.Accept(1, Command.Move(mover, 1, new Vec2(200f, -300f)));
            world.Accept(1, Command.AttackMove(fighter, 1, new Vec2(200f, 300f)));
            world.Run(12f);
            Assert.IsTrue(world.IsAlive(a));
            Assert.IsFalse(world.IsAlive(b));
            world.Run(6f);
            Assert.Less(Vec2.Distance(world.Unit(fighter[0]).Position, new Vec2(200f, 300f)), 2f);
        }

        [Test]
        public void AttackOrderChasesUntilTheTargetIsDead()
        {
            World world = TestWorld.Create();
            EntityId[] hunters = world.SpawnBlock(UnitType.Fighter, 1, 4, new Vec2(0f, 0f));
            EntityId prey = world.Spawn(UnitType.Conqueror, 2, 150f, 0f);
            world.Run(0.5f);
            world.Accept(2, Command.Move(new[] { prey }, 1, new Vec2(600f, 0f)));
            world.Accept(1, Command.Attack(hunters, 4, prey));
            world.RunUntil(() => !world.IsAlive(prey), 40f, "the kill");
            world.Run(0.5f);
            foreach (EntityId id in hunters) Assert.AreEqual(OrderType.Idle, world.Unit(id).Order);
            Assert.AreEqual(1, world.Faction(1).Stats.UnitsKilled);
            Assert.AreEqual(1, world.Faction(2).Stats.UnitsLost);
        }

        [Test]
        public void SupportRepairsNearbyAlliesOnly()
        {
            World world = TestWorld.Create();
            world.Spawn(UnitType.Support, 1, 0f, 0f);
            EntityId hurt = world.Spawn(UnitType.Frigate, 1, 30f, 0f);
            EntityId far = world.Spawn(UnitType.Frigate, 1, 400f, 0f);
            world.SetUnitHp(hurt, 100f);
            world.SetUnitHp(far, 100f);
            world.Run(5f);
            float healed = world.Unit(hurt).Hp - 100f;
            Assert.AreEqual(world.Data.Units[(int)UnitType.Support].RepairPerSecond * 5f, healed, 10f);
            Assert.AreEqual(100f, world.Unit(far).Hp);
            world.Run(30f);
            Assert.AreEqual(world.Unit(hurt).MaxHp, world.Unit(hurt).Hp);
        }

        [Test]
        public void RepairersSpreadOverSeveralPatients()
        {
            World world = TestWorld.Create();
            EntityId[] hurt = world.SpawnBlock(UnitType.Frigate, 1, 9, new Vec2(0f, 0f), 14f);
            world.SpawnBlock(UnitType.Support, 1, 9, new Vec2(0f, 50f), 12f);
            foreach (EntityId id in hurt) { world.SetUnitHp(id, 100f); }
            var treated = new HashSet<EntityId>();
            foreach (SimEvent e in world.Record(2f)) { if (e.Type == SimEventType.Repairing) { treated.Add(e.Target); } }
            Assert.GreaterOrEqual(treated.Count, 4);
        }

        [Test]
        public void RepairsAreReportedWhileTheyLast()
        {
            World world = TestWorld.Create();
            EntityId support = world.Spawn(UnitType.Support, 1, -300f, 0f), hurt = world.Spawn(UnitType.Frigate, 1, -270f, 0f);
            Assert.IsFalse(world.Record(1f).Exists(e => e.Type == SimEventType.Repairing), "nothing to repair yet");
            world.SetUnitHp(hurt, world.Unit(hurt).MaxHp - 60f);
            List<SimEvent> repairs = world.Record(6f).FindAll(e => e.Type == SimEventType.Repairing);
            Assert.IsNotEmpty(repairs);
            Assert.IsTrue(repairs.TrueForAll(e => e.Source == support && e.Target == hurt && e.Faction == 1));
            Assert.LessOrEqual(repairs.Count, 60f / world.Data.Units[(int)UnitType.Support].RepairPerSecond * 20f / World.RepairEventTicks + 2f);
            Assert.IsFalse(world.Record(1f).Exists(e => e.Type == SimEventType.Repairing), "it is whole again");
        }

        [Test]
        public void SupportRepairsTurretsOfAFollowedBase()
        {
            World world = TestWorld.Create();
            world.AddTurret(0, 0, TurretType.Laser);
            EntityId gun = world.Spawn(UnitType.Artillery, 2, -640f, -640f);
            world.Accept(2, Command.HoldPosition(new[] { gun }, 1));
            EntityId spotter = world.Spawn(UnitType.Scout, 2, -600f, -600f);
            world.RunUntil(() => world.Turret(0, 0).Hp < world.Turret(0, 0).MaxHp - 50f, 30f, "turret damage");
            world.KillUnit(gun);
            world.KillUnit(spotter);
            EntityId[] support = { world.Spawn(UnitType.Support, 1, -600f, -800f) };
            world.Accept(1, Command.Follow(support, 1, EntityId.ForBase(0)));
            world.Run(40f);
            Assert.AreEqual(world.Turret(0, 0).MaxHp, world.Turret(0, 0).Hp);
        }

        [Test]
        public void EveryTurretTypeKillsAnIntruder([Values] TurretType type)
        {
            World world = TestWorld.WithNeutralMiddle();
            world.AddTurret(2, 0, type);
            EntityId intruder = world.Spawn(UnitType.Fighter, 1, 0f, 120f);
            world.Accept(1, Command.HoldPosition(new[] { intruder }, 1));
            world.RunUntil(() => !world.IsAlive(intruder), 20f, "the turret killing it");
            Assert.AreEqual(1, world.Faction(1).Stats.UnitsLost);
        }

        [Test]
        public void TurretsTurnBeforeTheyFire()
        {
            World world = TestWorld.WithNeutralMiddle();
            world.AddTurret(2, 0, TurretType.Laser); // Faces +Z
            world.Spawn(UnitType.Fighter, 1, 0f, -90f);
            float cos = (float)Math.Cos(world.Data.Turrets[(int)TurretType.Laser].Weapon.FireArcDegrees * 0.5 * Math.PI / 180.0);
            bool fired = false;
            for (int k = 0; k < 60; k++)
            {
                world.Step();
                foreach (SimEvent e in world.Events)
                {
                    if (e.Type != SimEventType.ShotFired || e.Source.Kind != EntityKind.Turret) continue;
                    fired = true;
                    TurretInfo turret = world.Turret(2, 0);
                    Vec2 direction = (e.TargetPosition - turret.Position).NormalizedOr(Vec2.Zero);
                    Assert.GreaterOrEqual(Vec2.Dot(direction, turret.Facing), cos - 1e-3f, "fired while facing away");
                    Assert.Greater(k, 8, "it cannot have turned that fast");
                }
            }
            Assert.IsTrue(fired);
        }

        [Test]
        public void ArtilleryStopsAsSoonAsATurretIsInRange([Values(UnitType.Artillery, UnitType.SuperDreadnought)] UnitType type)
        {
            World world = TestWorld.WithNeutralMiddle();
            world.AddTurret(2, 3, TurretType.Flak);
            Vec2 turret = world.Turret(2, 3).Position;
            float range = world.Data.Units[(int)type].Weapon.Range;
            // The base was seen once, but nobody watches it for the gun any more
            EntityId scout = world.Spawn(UnitType.Scout, 1, 0f, -360f), gun = world.Spawn(type, 1, 0f, -470f);
            world.Run(0.5f);
            world.Accept(1, Command.Move(new[] { scout }, 1, new Vec2(0f, -640f)));
            world.Run(8f);
            Assert.IsFalse(world.IsVisible(1, turret));
            world.Accept(1, Command.Attack(new[] { gun }, 1, EntityId.ForBase(2)));
            bool fired = false;
            for (int k = 0; k < 60 && !fired; k++)
            {
                fired = world.Record(0.5f).Exists(e => e.Type == SimEventType.ShotFired && e.Source == gun);
                Assert.Greater(Vec2.Distance(world.Unit(gun).Position, turret), range * 0.9f, "it flew closer than it has to");
            }
            Assert.IsTrue(fired);
        }

        [Test]
        public void AttackingABaseDestroysAllItsTurrets()
        {
            World world = TestWorld.WithNeutralMiddle();
            for (int s = 0; s < 3; s++) world.AddTurret(2, s, TurretType.Flak);
            EntityId[] guns = world.SpawnBlock(UnitType.Artillery, 1, 8, new Vec2(0f, -300f), 16f);
            EntityId scout = world.Spawn(UnitType.Scout, 1, 0f, -230f);
            world.Accept(1, Command.HoldPosition(new[] { scout }, 1));
            world.Run(0.5f);
            world.Accept(1, Command.Attack(guns, guns.Length, EntityId.ForBase(2)));
            List<SimEvent> events = world.Record(60f);
            Assert.AreEqual(3, events.FindAll(e => e.Type == SimEventType.TurretDestroyed).Count);
            Assert.AreEqual(1, events.FindAll(e => e.Type == SimEventType.BaseConquerable).Count);
            Assert.IsTrue(world.Base(2).IsConquerable);
            Assert.AreEqual(3, world.Faction(1).Stats.TurretsDestroyed);
            foreach (EntityId id in guns) Assert.AreEqual(OrderType.Idle, world.Unit(id).Order);
        }
    }
}
