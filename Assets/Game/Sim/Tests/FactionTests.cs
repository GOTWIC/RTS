using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    public class FactionTests
    {
        // ------------------------------------------------------------------ Elimination and victory

        [Test]
        public void AFactionWithoutBasesLivesWhileItHasAConqueror()
        {
            World world = TestWorld.Create(3);
            EntityId hope = world.Spawn(UnitType.Conqueror, 2, 300f, 0f);
            EntityId fighter = world.Spawn(UnitType.Fighter, 2, 320f, 0f);
            world.SetBaseOwner(1, 0);
            world.Run(1f);
            Assert.AreEqual(FactionState.Alive, world.Faction(2).State);
            world.KillUnit(hope);
            List<SimEvent> events = world.Record(0.1f);
            Assert.AreEqual(2, events.Find(e => e.Type == SimEventType.FactionEliminated).Faction);
            Assert.AreEqual(FactionState.Eliminated, world.Faction(2).State);
            Assert.IsFalse(world.IsAlive(fighter));
            Assert.IsFalse(world.GetMatch().IsOver, "two factions are left");
            world.Reject(2, Command.Train(1, UnitType.Scout), RejectReason.FactionEliminated);
        }

        [Test]
        public void LastStandingWinsOnce()
        {
            World world = TestWorld.Create();
            world.Step();
            world.SetBaseOwner(1, 0);
            List<SimEvent> events = world.Record(3f);
            Assert.AreEqual(1, events.FindAll(e => e.Type == SimEventType.MatchEnded).Count);
            Assert.IsTrue(world.GetMatch().IsOver);
            Assert.AreEqual(1, world.GetMatch().Winner);
            world.Reject(1, Command.Train(0, UnitType.Scout), RejectReason.MatchOver);
        }

        [Test]
        public void EverybodyDyingAtOnceIsADraw()
        {
            World world = TestWorld.Create();
            world.Step();
            world.SetBaseOwner(0, 0);
            world.SetBaseOwner(1, 0);
            world.Step();
            Assert.IsTrue(world.GetMatch().IsOver);
            Assert.AreEqual(0, world.GetMatch().Winner);
        }

        [Test]
        public void ASinglePlayerWorldDoesNotEnd()
        {
            World world = TestWorld.Create(1);
            world.Run(5f);
            Assert.IsFalse(world.GetMatch().IsOver);
        }

        [Test]
        public void DominationNeedsTheShareForTheWholeTime()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(300f, 0f)), new BaseSpawn(new Vec2(-300f, 0f)));
            config.Match = new MatchRules { Mode = MatchMode.Domination, DominationShare = 0.6f, DominationSeconds = 10f };
            var world = new World(config);
            world.SetBaseOwner(2, 1);
            world.Run(12f);
            Assert.IsFalse(world.GetMatch().IsOver);
            world.SetBaseOwner(3, 1); // Three of five
            world.Run(6f);
            Assert.AreEqual(1, world.GetMatch().DominationLeader);
            Assert.AreEqual(0.6f, world.GetMatch().DominationProgress, 0.02f);
            world.SetBaseOwner(3, 0);
            world.Run(1f);
            Assert.AreEqual(0f, world.GetMatch().DominationProgress);
            world.SetBaseOwner(3, 1);
            world.Run(9.5f);
            Assert.IsFalse(world.GetMatch().IsOver);
            world.Run(1f);
            Assert.AreEqual(1, world.GetMatch().Winner);
        }

        [Test]
        public void EndlessWorldsNeverEndAndLetPlayersComeAndGo()
        {
            WorldConfig config = TestWorld.Config(2, new BaseSpawn(Vec2.Zero), new BaseSpawn(new Vec2(300f, 0f)));
            config.Match.Mode = MatchMode.Endless;
            config.MaxFactions = 3;
            config.SkipStartUnits = false;
            config.Data.StartTurrets = new[] { TurretType.Laser };
            var world = new World(config);
            Assert.IsTrue(world.TryAddFaction(FactionController.Ai, out int late));
            Assert.AreEqual(3, late);
            FactionInfo info = world.Faction(3);
            Assert.AreEqual(FactionController.Ai, info.Controller);
            Assert.AreEqual(1, info.BaseCount);
            Assert.AreEqual(config.Data.StartUnits.Length, info.UnitCount);
            Assert.AreEqual(config.Data.StartResources.Metal, info.Metal);
            Assert.IsFalse(world.TryAddFaction(FactionController.Human, out _), "no id left");

            world.Step();
            world.RemoveFaction(1);
            world.RemoveFaction(2);
            List<SimEvent> events = world.Record(3f);
            Assert.AreEqual(2, events.FindAll(e => e.Type == SimEventType.FactionEliminated && e.Item == 1).Count);
            Assert.IsFalse(world.GetMatch().IsOver);
            Assert.IsTrue(world.IsExplored(1, TestWorld.HomeOne));
            Assert.IsTrue(world.TryAddFaction(FactionController.Human, out int reused, 1));
            Assert.AreEqual(1, reused);
            Assert.IsFalse(world.IsExplored(1, TestWorld.HomeOne), "the new player inherited the old map");
            Assert.AreEqual(0, world.Faction(1).Stats.UnitsLost);
        }

        [Test]
        public void ALeavingPlayersBasesTurnNeutralAndGetTheirGarrisonBack()
        {
            World world = TestWorld.Create(3);
            world.Spawn(UnitType.Fighter, 2, 700f, 700f);
            Assert.IsTrue(world.RemoveFaction(2));
            Assert.AreEqual(0, world.Base(1).Owner);
            Assert.AreEqual(world.Data.BaseTiers[0].NeutralGarrison.Length, world.Base(1).TurretCount);
            Assert.AreEqual(0, world.CountUnits(2));
            Assert.IsFalse(world.RemoveFaction(2));
        }

        [Test]
        public void ControllerChangesKeepEverythingElse()
        {
            World world = TestWorld.Create();
            EntityId id = world.Spawn(UnitType.Scout, 1, 0f, 0f);
            world.Accept(1, Command.Move(new[] { id }, 1, new Vec2(300f, 0f)));
            Assert.IsTrue(world.SetController(1, FactionController.None));
            world.Run(1f);
            Assert.AreEqual(OrderType.Move, world.Unit(id).Order);
            Assert.IsTrue(world.SetController(1, FactionController.Human));
            Assert.AreEqual(FactionController.Human, world.Faction(1).Controller);
            Assert.IsFalse(world.SetController(0, FactionController.Ai));
            Assert.IsFalse(world.SetController(99, FactionController.Ai));
        }

        // ------------------------------------------------------------------ Alliances

        [Test]
        public void AlliesDoNotFightAndStopFightingAtOnce()
        {
            World world = TestWorld.Create(3);
            EntityId a = world.Spawn(UnitType.Fighter, 1, 0f, 0f);
            EntityId b = world.Spawn(UnitType.Frigate, 2, 0f, 50f);
            world.Run(2f);
            Assert.Less(world.Unit(b).Hp, world.Unit(b).MaxHp, "enemies until now");
            Assert.IsTrue(world.SetAlliance(1, 5));
            Assert.IsTrue(world.SetAlliance(2, 5));
            float hpA = world.Unit(a).Hp, hpB = world.Unit(b).Hp;
            List<SimEvent> events = world.Record(3f);
            Assert.AreEqual(hpA, world.Unit(a).Hp);
            Assert.AreEqual(hpB, world.Unit(b).Hp);
            Assert.IsFalse(events.Has(SimEventType.Hit), "shots in the air must not hurt a new ally");
            world.Reject(1, Command.Attack(new[] { a }, 1, b), RejectReason.InvalidTarget);
            world.SetAlliance(2, 0);
            world.Run(3f);
            Assert.Less(world.Unit(b).Hp, hpB, "the alliance is over");
        }

        [Test]
        public void AlliesShareVisionOnlyWhileAllied()
        {
            World world = TestWorld.Create(3);
            world.Spawn(UnitType.Scout, 2, 0f, 0f);
            EntityId enemy = world.Spawn(UnitType.Fighter, 3, 100f, 200f);
            world.Run(0.5f);
            Assert.IsFalse(world.TryGetUnit(1, enemy, out _));
            world.SetAlliance(1, 1);
            world.SetAlliance(2, 1);
            Assert.IsTrue(world.TryGetUnit(1, enemy, out _));
            world.Run(0.5f);
            Assert.IsTrue(world.TryGetUnit(1, enemy, out UnitInfo info));
            Assert.IsFalse(info.HasOrders);
            world.SetAlliance(1, 0);
            Assert.IsFalse(world.TryGetUnit(1, enemy, out _));
            Assert.IsTrue(world.IsExplored(1, Vec2.Zero), "what was seen stays explored");
        }

        [Test]
        public void AlliesRepairEachOtherAndCannotTakeEachOthersBases()
        {
            World world = TestWorld.WithNeutralMiddle(3);
            world.SetAlliance(1, 9);
            world.SetAlliance(2, 9);
            world.SetBaseOwner(3, 2);
            EntityId conqueror = world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.Spawn(UnitType.Support, 2, 20f, -80f);
            world.SetUnitHp(conqueror, 100f);
            world.Run(12f);
            Assert.AreEqual(2, world.Base(3).Owner);
            Assert.Greater(world.Unit(conqueror).Hp, 200f);
            world.Reject(1, Command.Capture(new[] { conqueror }, 1, 3), RejectReason.InvalidTarget);
        }

        [Test]
        public void AnAllyInTheZoneDoesNotContest()
        {
            World world = TestWorld.WithNeutralMiddle(3);
            world.SetAlliance(1, 9);
            world.SetAlliance(2, 9);
            world.Spawn(UnitType.Conqueror, 1, 0f, -60f);
            world.Spawn(UnitType.Fighter, 2, 0f, 70f);
            world.Run(9f);
            Assert.AreEqual(1, world.Base(3).Owner);
        }

        [Test]
        public void AnAllianceWinsTogether()
        {
            World world = TestWorld.Create(3);
            world.SetAlliance(1, 4);
            world.SetAlliance(3, 4);
            world.Step();
            world.RemoveFaction(2);
            world.Step();
            MatchInfo match = world.GetMatch();
            Assert.IsTrue(match.IsOver);
            Assert.AreEqual(1, match.Winner);
            Assert.AreEqual(4, match.WinnerAlliance);
        }

        [Test]
        public void AllianceIdsAreCheckedAndNeutralHasNone()
        {
            World world = TestWorld.Create();
            Assert.IsFalse(world.SetAlliance(0, 3));
            Assert.IsFalse(world.SetAlliance(1, -1));
            Assert.IsFalse(world.SetAlliance(77, 1));
            Assert.IsFalse(world.AreAllied(1, 2));
            Assert.IsFalse(world.AreAllied(-1, 5000));
            Assert.AreEqual(0, world.GetAlliance(1));
        }
    }
}
