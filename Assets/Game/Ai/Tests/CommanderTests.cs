using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rts.Sim;

namespace Rts.Ai.Tests
{
    public sealed class CommanderTests
    {
        private static World Create(ulong seed, int players, int bases = 10) => new World(new WorldConfig
        {
            Seed = seed, FactionCount = players, MapHalfSize = 700f, MaxUnits = 4096,
            MapSettings = new MapSettings { BaseCount = bases, AsteroidFields = 2 }
        });

        private static CommanderBrain Brain(Difficulty difficulty, ulong seed) => new CommanderBrain(difficulty, new Personality(), seed);

        private static void Run(World world, float minutes, Action<SimEvent> each, params CommanderBrain[] brains)
        {
            for (int tick = 0; tick < minutes * 60 * world.TickRate && !world.GetMatch().IsOver; tick++)
            {
                for (int f = 0; f < brains.Length; f++) { brains[f]?.Think(world, f + 1); }
                world.Step();
                if (each == null) { continue; }
                foreach (SimEvent e in world.Events) { each(e); }
            }
        }

        [Test]
        public void Expands([Values] Difficulty difficulty)
        {
            World world = Create(3, 2);
            Run(world, difficulty == Difficulty.Easy ? 20f : 10f, null, Brain(difficulty, 31), null);
            world.TryGetFaction(1, out FactionInfo info);
            Assert.Greater(info.BaseCount, 1, "took no base");
            Assert.Greater(info.UnitCount, 4, "has no army");
        }

        [Test]
        public void GivesFewOrdersTheRulesRefuse()
        {
            World world = Create(5, 2);
            int refused = 0, trained = 0;
            Run(world, 12f, e =>
            {
                if (e.Type == SimEventType.OrderRejected) { refused++; }
                if (e.Type == SimEventType.UnitSpawned) { trained++; }
            }, Brain(Difficulty.Hard, 51), Brain(Difficulty.Normal, 52));
            Assert.Greater(trained, 40);
            Assert.Less(refused, trained / 4, "an AI that knows the rules is not refused often");
        }

        [Test]
        public void SameSeedPlaysTheSameMatch()
        {
            var histories = new List<string>();
            for (int run = 0; run < 2; run++)
            {
                World world = Create(9, 2);
                Run(world, 5f, null, Brain(Difficulty.Brutal, 91), Brain(Difficulty.Hard, 92));
                world.TryGetFaction(1, out FactionInfo a);
                world.TryGetFaction(2, out FactionInfo b);
                histories.Add($"{a.BaseCount} {a.UnitCount} {a.Metal} {a.Stats.UnitsKilled} | {b.BaseCount} {b.UnitCount} {b.Metal} {b.Stats.UnitsKilled}");
            }
            Assert.AreEqual(histories[0], histories[1]);
        }

        [Test]
        public void BeatsAPlayerWhoDoesNothing()
        {
            World world = Create(2, 2, 6);
            Run(world, 40f, null, Brain(Difficulty.Hard, 21), null);
            Assert.IsTrue(world.GetMatch().IsOver, "the match did not end");
            Assert.AreEqual(1, world.GetMatch().Winner);
        }

        [Test]
        public void DoesNotAttackAllies()
        {
            World world = Create(4, 3);
            world.SetAlliance(1, 7);
            world.SetAlliance(2, 7);
            Run(world, 12f, e =>
            {
                if (e.Type == SimEventType.BaseCaptured && e.Faction == 1) { Assert.AreNotEqual(2, e.OtherFaction, "took a base of its ally"); }
            }, Brain(Difficulty.Hard, 41), null, null);
            world.TryGetFaction(2, out FactionInfo ally);
            Assert.AreEqual(FactionState.Alive, ally.State);
        }

        [Test]
        public void EveryPlayerHasAnotherNameAndTheSameStyleEachTime()
        {
            for (ulong seed = 1; seed < 40; seed += 13)
            {
                string[] names = Enumerable.Range(1, 32).Select(f => Personality.Create(seed, f).Name).ToArray();
                Assert.AreEqual(names.Length, names.Distinct().Count());
                Assert.AreEqual(Personality.Create(seed, 3).Aggression, Personality.Create(seed, 3).Aggression);
            }
        }
    }
}
