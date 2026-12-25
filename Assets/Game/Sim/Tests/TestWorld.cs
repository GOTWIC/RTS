using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    /// <summary>Small, empty worlds and shortcuts for the tests.</summary>
    internal static class TestWorld
    {
        public static readonly Vec2 HomeOne = new Vec2(-800f, -800f);
        public static readonly Vec2 HomeTwo = new Vec2(800f, 800f);
        public static readonly Vec2 Middle = Vec2.Zero;

        /// <summary>
        /// Bases 0, 1, ... belong to factions 1, 2, ... in the map corners, without turrets or units. Extra bases follow.
        /// </summary>
        public static WorldConfig Config(int factions = 2, params BaseSpawn[] extraBases)
        {
            var homes = new[] { HomeOne, HomeTwo, new Vec2(-800f, 800f), new Vec2(800f, -800f) };
            var bases = new List<BaseSpawn>();
            for (int f = 0; f < factions; f++) bases.Add(new BaseSpawn(homes[f], 1, f + 1));
            bases.AddRange(extraBases);
            GameData data = GameData.CreateDefault();
            data.StartTurrets = new TurretType[0];
            data.SafeHomeBases = false; // Most tests fight over the only bases there are. RulesTests covers the rule.
            return new WorldConfig
            {
                Seed = 7, MapHalfSize = 1000f, FactionCount = factions, MaxUnits = 2048, MaxProjectiles = 1024,
                SkipStartUnits = true, SkipGarrisons = true, Data = data,
                Map = new MapDefinition { Bases = bases.ToArray() }
            };
        }

        public static World Create(int factions = 2, params BaseSpawn[] extraBases) => new World(Config(factions, extraBases));

        /// <summary>The neutral base in the middle has the index <paramref name="factions"/>.</summary>
        public static World WithNeutralMiddle(int factions = 2) => Create(factions, new BaseSpawn(Middle));

        public static void Run(this World world, float seconds)
        {
            int ticks = (int)Math.Round(seconds * world.TickRate);
            for (int k = 0; k < ticks; k++) world.Step();
        }

        /// <summary>Steps until the condition holds. Fails the test if it never does.</summary>
        public static void RunUntil(this World world, Func<bool> condition, float maxSeconds, string what)
        {
            for (int k = 0; k < maxSeconds * world.TickRate; k++)
            {
                if (condition()) return;
                world.Step();
            }
            Assert.IsTrue(condition(), $"Not within {maxSeconds} s: {what}");
        }

        /// <summary>Runs and keeps every event.</summary>
        public static List<SimEvent> Record(this World world, float seconds)
        {
            var events = new List<SimEvent>();
            int ticks = (int)Math.Round(seconds * world.TickRate);
            for (int k = 0; k < ticks; k++)
            {
                world.Step();
                foreach (SimEvent e in world.Events) events.Add(e);
            }
            return events;
        }

        public static EntityId Spawn(this World world, UnitType type, int faction, float x, float z)
        {
            EntityId id = world.SpawnUnit(type, faction, new Vec2(x, z));
            Assert.IsFalse(id.IsNone, "The unit was not spawned");
            return id;
        }

        public static EntityId[] SpawnBlock(this World world, UnitType type, int faction, int count, Vec2 center, float spacing = 12f)
        {
            var ids = new EntityId[count];
            int columns = (int)Math.Ceiling(Math.Sqrt(count));
            for (int k = 0; k < count; k++)
            {
                ids[k] = world.Spawn(type, faction, center.X + (k % columns - (columns - 1) / 2f) * spacing,
                    center.Z + (k / columns - (columns - 1) / 2f) * spacing);
            }
            return ids;
        }

        public static UnitInfo Unit(this World world, EntityId id)
        {
            Assert.IsTrue(world.TryGetUnit(World.ServerView, id, out UnitInfo info), $"{id} is dead");
            return info;
        }

        public static bool IsAlive(this World world, EntityId id) => world.TryGetUnit(World.ServerView, id, out _);

        public static BaseInfo Base(this World world, int index)
        {
            Assert.IsTrue(world.TryGetBase(World.ServerView, index, out BaseInfo info));
            return info;
        }

        public static TurretInfo Turret(this World world, int baseIndex, int slot)
        {
            Assert.IsTrue(world.TryGetTurret(World.ServerView, baseIndex, slot, out TurretInfo info), "no turret there");
            return info;
        }

        public static FactionInfo Faction(this World world, int id)
        {
            Assert.IsTrue(world.TryGetFaction(id, out FactionInfo info));
            return info;
        }

        public static void Accept(this World world, int faction, Command command) =>
            Assert.AreEqual(RejectReason.None, world.Submit(faction, command));

        public static void Reject(this World world, int faction, Command command, RejectReason reason) =>
            Assert.AreEqual(reason, world.Submit(faction, command));

        public static int CountUnits(this World world, int faction) => world.Faction(faction).UnitCount;

        public static bool Has(this List<SimEvent> events, SimEventType type) => events.Exists(e => e.Type == type);
    }
}
