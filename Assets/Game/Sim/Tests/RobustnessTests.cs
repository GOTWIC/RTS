using System;
using System.IO;
using NUnit.Framework;

namespace Rts.Sim.Tests
{
    /// <summary>Hostile input, determinism, persistence, limits and map generation.</summary>
    public class RobustnessTests
    {
        private static WorldConfig BattleConfig(ulong seed = 11)
        {
            var config = new WorldConfig
            {
                Seed = seed, MapHalfSize = 1000f, FactionCount = 6, MaxFactions = 8, MaxUnits = 1024, MaxProjectiles = 512,
                MapSettings = new MapSettings { BaseCount = 14, AsteroidFields = 8 },
                Match = new MatchRules { Mode = MatchMode.Endless }
            };
            // Random orders send ships into the turrets all the time, and some have to live
            foreach (TurretDef turret in config.Data.Turrets) turret.Weapon.Damage *= 0.25f;
            return config;
        }

        // Plays a scripted but messy game: every faction trains, builds, fights and captures.
        private static void Play(World world, int ticks, ulong seed, int from = 0)
        {
            var ids = new EntityId[512];
            for (int k = from; k < from + ticks; k++)
            {
                // Seeded per tick, so a loaded world can pick up the script in the middle.
                var random = new SimRandom(seed * 1000003UL + (ulong)k);
                int faction = 1 + k % 6;
                if (k % 200 < 6) world.SetResources(faction, 900f, 450f);
                int own = world.GetFactionUnits(faction, ids);
                int b = random.NextInt(world.BaseCount);
                world.TryGetBase(World.ServerView, b, out BaseInfo target);
                switch (random.NextInt(8))
                {
                    case 0: world.Submit(faction, Command.Train(b, (UnitType)random.NextInt(6))); break;
                    case 1: world.Submit(faction, Command.BuildTurret(b, random.NextInt(6), (TurretType)random.NextInt(3))); break;
                    case 2: world.Submit(faction, Command.AttackMove(ids, own, target.Position, random.NextInt(3) == 0)); break;
                    case 3: world.Submit(faction, Command.Capture(ids, own, b)); break;
                    case 4: world.Submit(faction, Command.UpgradeBase(b)); break;
                    case 5: world.Submit(faction, Command.Attack(ids, own, EntityId.ForBase(b))); break;
                    case 6: world.Submit(faction, Command.Patrol(ids, own, target.Position, true)); break;
                    case 7:
                        if (random.NextInt(20) == 0) world.SetAlliance(faction, random.NextInt(3));
                        world.SpawnUnit((UnitType)random.NextInt(6), faction, target.Position + random.InCircle(200f));
                        break;
                }
                world.Step();
            }
        }

        [Test]
        public void SameSeedAndCommandsGiveTheSameState()
        {
            var a = new World(BattleConfig());
            var b = new World(BattleConfig());
            for (int k = 0; k < 20; k++)
            {
                Play(a, 100, 3, k * 100);
                Play(b, 100, 3, k * 100);
                Assert.AreEqual(a.ComputeStateHash(), b.ComputeStateHash(), $"after {(k + 1) * 100} ticks");
            }
            Assert.Greater(a.UnitCount, 20);
            Assert.AreNotEqual(new World(BattleConfig(12)).ComputeStateHash(), new World(BattleConfig()).ComputeStateHash());
        }

        [Test]
        public void ReadingTheWorldDoesNotChangeIt()
        {
            var watched = new World(BattleConfig());
            var alone = new World(BattleConfig());
            var ids = new EntityId[2000];
            for (int k = 0; k < 300; k++)
            {
                Play(watched, 1, 3, k);
                Play(alone, 1, 3, k);
                watched.QueryUnits(1, Vec2.Zero, 900f, ids);
                watched.QueryProjectiles(1, Vec2.Zero, 900f, ids);
                watched.ComputeStateHash();
                if (k % 50 == 0) watched.Save();
            }
            Assert.AreEqual(alone.ComputeStateHash(), watched.ComputeStateHash());
        }

        [Test]
        public void ALoadedWorldContinuesIdentically()
        {
            var original = new World(BattleConfig());
            Play(original, 900, 3);
            Assert.Greater(original.UnitCount, 20);
            byte[] save = original.Save();
            Assert.IsTrue(World.TryLoad(save, BattleConfig(), out World loaded, out LoadError error), error.ToString());
            Assert.AreEqual(original.ComputeStateHash(), loaded.ComputeStateHash());
            CollectionAssert.AreEqual(save, loaded.Save());
            int captured = 0;
            for (int k = 0; k < 20; k++)
            {
                Play(original, 100, 3, 900 + k * 100);
                Play(loaded, 100, 3, 900 + k * 100);
                Assert.AreEqual(original.ComputeStateHash(), loaded.ComputeStateHash(), $"{(k + 1) * 100} ticks after the load");
            }
            for (int f = 1; f <= 6; f++)
            {
                FactionInfo a = original.Faction(f), b = loaded.Faction(f);
                Assert.AreEqual(a.Population, b.Population);
                Assert.AreEqual(a.PopulationQueued, b.PopulationQueued);
                Assert.AreEqual(a.PopulationCap, b.PopulationCap);
                Assert.AreEqual(a.Alliance, b.Alliance);
                captured += a.Stats.BasesCaptured;
            }
            TestContext.WriteLine($"{original.UnitCount} units, {original.ProjectileCount} projectiles, {captured} bases captured");
        }

        [Test]
        public void SaveToAStreamEqualsSaveToBytes()
        {
            var world = new World(BattleConfig());
            Play(world, 50, 3);
            var stream = new MemoryStream();
            world.Save(stream);
            CollectionAssert.AreEqual(world.Save(), stream.ToArray());
        }

        [Test]
        public void DamagedSavesAreRefused()
        {
            var world = new World(BattleConfig());
            Play(world, 300, 3);
            byte[] save = world.Save();
            WorldConfig config = BattleConfig();

            Assert.IsFalse(World.TryLoad(null, config, out _, out LoadError error));
            Assert.AreEqual(LoadError.BadHeader, error);
            Assert.IsFalse(World.TryLoad(new byte[100], config, out _, out error));
            Assert.AreEqual(LoadError.BadHeader, error);
            for (int length = 0; length < save.Length; length += 1 + save.Length / 50)
            {
                var part = new byte[length];
                Array.Copy(save, part, length);
                Assert.IsFalse(World.TryLoad(part, config, out World none, out error));
                Assert.IsNull(none);
                Assert.AreEqual(length < 24 ? LoadError.BadHeader : LoadError.Truncated, error);
            }
            var random = new SimRandom(1);
            for (int k = 0; k < 50; k++)
            {
                var bad = (byte[])save.Clone();
                bad[random.NextInt(bad.Length)] ^= (byte)(1 << random.NextInt(8));
                Assert.IsFalse(World.TryLoad(bad, config, out _, out error));
                Assert.AreNotEqual(LoadError.None, error);
            }
            StateStream old = world.WriteSave(4);
            var previous = new byte[old.Position];
            Array.Copy(old.Buffer, previous, previous.Length);
            Assert.Less(previous.Length, save.Length);
            Assert.IsTrue(World.TryLoad(previous, config, out World older, out error), error.ToString());
            // All but what those saves don't have: blocked turret slots and damage to home stations
            Assert.AreEqual(world.Tick, older.Tick);
            Assert.AreEqual(world.UnitCount, older.UnitCount);
            for (int f = 1; f <= 2; f++) Assert.AreEqual(world.Faction(f).Metal, older.Faction(f).Metal);
            for (int b = 0; b < world.BaseCount; b++) Assert.AreEqual(world.Base(b).ShieldHp, older.Base(b).ShieldHp);
            var version = (byte[])save.Clone();
            version[4] = 3;
            Assert.IsFalse(World.TryLoad(version, config, out _, out error));
            Assert.AreEqual(LoadError.UnsupportedVersion, error);
            version[4] = 99;
            Assert.IsFalse(World.TryLoad(version, config, out _, out error));
            Assert.AreEqual(LoadError.UnsupportedVersion, error);

            config.TickRate = 30;
            Assert.IsFalse(World.TryLoad(save, config, out _, out error));
            Assert.AreEqual(LoadError.IncompatibleConfig, error);
            config = BattleConfig();
            config.MaxUnits = 5;
            Assert.IsFalse(World.TryLoad(save, config, out _, out error));
            Assert.AreEqual(LoadError.IncompatibleConfig, error);
            config.MaxUnits = 4096;
            Assert.IsTrue(World.TryLoad(save, config, out _, out _), "limits may grow");
        }

        [Test]
        public void ForgedSavesWithAValidChecksumNeverThrow()
        {
            var world = new World(BattleConfig());
            Play(world, 400, 3);
            byte[] save = world.Save();
            var random = new SimRandom(2);
            int loadedCount = 0;
            for (int k = 0; k < 400; k++)
            {
                var bad = (byte[])save.Clone();
                int edits = 1 + random.NextInt(6);
                // The first few kilobytes hold the counts and base data, where mistakes would hurt most.
                for (int n = 0; n < edits; n++)
                    bad[24 + random.NextInt(k % 2 == 0 ? 3000 : bad.Length - 24)] = (byte)random.NextUInt();
                BitConverter.GetBytes(StateStream.Hash(new ReadOnlySpan<byte>(bad, 24, bad.Length - 24))).CopyTo(bad, 16);
                if (!World.TryLoad(bad, BattleConfig(), out World loaded, out LoadError error))
                {
                    Assert.AreNotEqual(LoadError.None, error);
                    continue;
                }
                loadedCount++;
                for (int t = 0; t < 40; t++) loaded.Step();
            }
            TestContext.WriteLine($"{loadedCount} of 400 forged saves were plausible enough to load");
        }

        [Test]
        public void GarbageCommandsNeverThrowOrBreakTheWorld()
        {
            var world = new World(BattleConfig());
            var random = new SimRandom(99);
            var ids = new EntityId[64];
            float[] odd = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -1e30f, 0f, 1f, 500f };
            int[] oddInts = { int.MinValue, -1, 0, 1, 5, 6, 63, 64, 65, 255, int.MaxValue };
            var real = new EntityId[1024];
            int total = 0, accepted = 0;
            for (int k = 0; k < 60000; k++)
            {
                if (k % 64 == 0) total = world.QueryUnits(World.ServerView, Vec2.Zero, 5000f, real);
                for (int n = 0; n < 8; n++)
                    ids[random.NextInt(64)] = total > 0 && random.NextInt(3) > 0 ? real[random.NextInt(total)] : new EntityId(random.NextUInt());
                var command = new Command
                {
                    Type = (CommandType)random.NextInt(22),
                    Units = random.NextInt(20) == 0 ? null : ids,
                    UnitCount = random.NextInt(3) == 0 ? oddInts[random.NextInt(oddInts.Length)] : random.NextInt(65),
                    Position = random.NextInt(3) == 0
                        ? new Vec2(odd[random.NextInt(odd.Length)], odd[random.NextInt(odd.Length)])
                        : new Vec2(random.Range(-1500f, 1500f), random.Range(-1500f, 1500f)),
                    Target = random.NextInt(3) == 0 ? EntityId.ForBase(random.NextInt(20)) : ids[random.NextInt(64)],
                    BaseIndex = random.NextInt(4) == 0 ? oddInts[random.NextInt(oddInts.Length)] : random.NextInt(16),
                    Slot = random.NextInt(4) == 0 ? oddInts[random.NextInt(oddInts.Length)] : random.NextInt(8),
                    ItemType = random.NextInt(4) == 0 ? oddInts[random.NextInt(oddInts.Length)] : random.NextInt(8),
                    Queued = random.NextInt(2) == 0
                };
                int faction = random.NextInt(5) == 0 ? oddInts[random.NextInt(oddInts.Length)] : 1 + random.NextInt(6);
                if (world.Submit(faction, command) == RejectReason.None) accepted++;
                if (k % 20 == 0) world.Step();
            }
            TestContext.WriteLine($"{accepted} of 60000 garbage commands were valid");
            Assert.Greater(accepted, 1000, "the fuzzer no longer reaches the interesting code");
            Assert.IsTrue(World.TryLoad(world.Save(), BattleConfig(), out _, out LoadError error), "the state became invalid: " + error);
            for (int f = 1; f <= 6; f++)
            {
                Assert.GreaterOrEqual(world.Faction(f).Metal, 0f);
                Assert.GreaterOrEqual(world.Faction(f).Energy, 0f);
            }
        }

        [Test]
        public void EveryRejectReasonIsReportedToTheSender()
        {
            World world = TestWorld.WithNeutralMiddle();
            EntityId[] own = { world.Spawn(UnitType.Fighter, 1, -700f, -700f) };
            EntityId[] foreign = { world.Spawn(UnitType.Fighter, 2, 700f, 700f) };
            var nan = new Vec2(float.NaN, 0f);
            world.Reject(1, default, RejectReason.UnknownCommand);
            world.Reject(1, new Command { Type = (CommandType)200 }, RejectReason.UnknownCommand);
            world.Reject(0, Command.UpgradeBase(0), RejectReason.InvalidFaction);
            world.Reject(9, Command.UpgradeBase(0), RejectReason.InvalidFaction);
            world.Reject(1, Command.Move(null, 1, Vec2.Zero), RejectReason.InvalidUnitList);
            world.Reject(1, Command.Move(own, 0, Vec2.Zero), RejectReason.InvalidUnitList);
            world.Reject(1, Command.Move(own, 2, Vec2.Zero), RejectReason.InvalidUnitList);
            world.Reject(1, Command.Move(own, -1, Vec2.Zero), RejectReason.InvalidUnitList);
            world.Reject(1, Command.Move(new EntityId[world.Config.MaxUnitsPerCommand + 1], world.Config.MaxUnitsPerCommand + 1, Vec2.Zero), RejectReason.TooManyUnits);
            world.Reject(1, Command.Move(own, 1, nan), RejectReason.InvalidPosition);
            world.Reject(1, Command.Move(foreign, 1, Vec2.Zero), RejectReason.NoValidUnits);
            world.Reject(1, Command.Capture(own, 1, 1), RejectReason.InvalidTarget); // Unexplored
            world.Reject(1, Command.Follow(own, 1, own[0]), RejectReason.InvalidTarget);
            world.Reject(1, Command.Follow(own, 1, foreign[0]), RejectReason.InvalidTarget);
            world.Reject(1, Command.Train(-1, UnitType.Scout), RejectReason.InvalidBase);
            world.Reject(1, Command.Train(99, UnitType.Scout), RejectReason.InvalidBase);
            world.Reject(1, Command.Train(1, UnitType.Scout), RejectReason.NotOwner);
            world.Reject(1, Command.Train(2, UnitType.Scout), RejectReason.NotOwner);
            world.Reject(1, Command.Train(0, (UnitType)77), RejectReason.InvalidType);
            world.Reject(1, Command.CancelTraining(0, (UnitType)99), RejectReason.InvalidType);
            world.Reject(1, Command.BuildTurret(0, 6, TurretType.Flak), RejectReason.InvalidSlot);
            world.Reject(1, Command.BuildTurret(0, 0, (TurretType)3), RejectReason.InvalidType);
            world.Reject(1, Command.SetRally(0, nan), RejectReason.InvalidPosition);
            world.SetResources(1, 0f, 0f);
            world.Reject(1, Command.BuildTurret(0, 0, TurretType.Flak), RejectReason.InsufficientResources);
            world.Spawn(UnitType.Scout, 1, 0f, -200f);
            world.Run(0.3f);
            world.Reject(1, Command.Capture(own, 1, 2), RejectReason.WrongUnitType);

            world.Reject(1, Command.UpgradeBase(1), RejectReason.NotOwner);
            world.Step();
            bool reported = false;
            foreach (SimEvent e in world.Events)
                reported |= e.Type == SimEventType.OrderRejected && e.Faction == 1 && e.Reason == RejectReason.NotOwner;
            Assert.IsTrue(reported);
        }

        [Test]
        public void ListedUnitsOfOthersAndDuplicatesAreIgnored()
        {
            World world = TestWorld.Create();
            EntityId own = world.Spawn(UnitType.Fighter, 1, -300f, 0f);
            EntityId foreign = world.Spawn(UnitType.Fighter, 2, 300f, 0f);
            world.Accept(1, Command.Move(new[] { foreign, own, own, own }, 4, new Vec2(-300f, 100f)));
            Assert.AreEqual(OrderType.Idle, world.Unit(foreign).Order);
            Assert.AreEqual(new Vec2(-300f, 100f), world.Unit(own).OrderPosition, "a duplicate took a formation slot");
            world.Accept(1, Command.Move(new[] { own, own }, 2, new Vec2(-300f, 200f), true));
            Assert.AreEqual(1, world.Unit(own).QueuedOrders);
        }

        [Test]
        public void SteppingAndQueryingDoNotAllocate()
        {
            var world = new World(BattleConfig());
            var ids = new EntityId[1024];
            for (int f = 1; f <= 6; f++)
            {
                for (int k = 0; k < 80; k++) world.SpawnUnit((UnitType)(k % 6), f, new Vec2(f * 30f - 100f, k * 6f - 240f));
                int own = world.GetFactionUnits(f, ids);
                world.Submit(f, Command.AttackMove(ids, own, Vec2.Zero));
            }
            // Warm up: the event buffer grows to its peak, and the runtime compiles everything.
            for (int k = 0; k < 200; k++) world.Step();
            for (int f = 1; f <= 6; f++)
                for (int k = 0; k < 40; k++) world.SpawnUnit(UnitType.Frigate, f, new Vec2(f * 30f - 100f, k * 10f - 200f));
            world.QueryUnits(1, Vec2.Zero, 500f, ids);
            world.QueryProjectiles(1, Vec2.Zero, 500f, ids);
            world.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 200; k++)
            {
                world.Step();
                world.QueryUnits(1, Vec2.Zero, 500f, ids);
                world.QueryProjectiles(1, Vec2.Zero, 500f, ids);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated);
        }

        // ------------------------------------------------------------------ Maps

        [Test]
        public void GeneratedMapsAreSpacedAndFair([Values(2, 8, 40, 100)] int factions, [Values(1, 2, 3)] int seed)
        {
            GameData data = GameData.CreateDefault();
            var settings = new MapSettings();
            MapDefinition map = MapGenerator.Generate(settings, 5400f, factions, data, (ulong)seed);
            Assert.AreEqual(settings.BaseCount, map.Bases.Length);
            Assert.Greater(map.Asteroids.Length, 100);

            var starts = new Vec2[factions + 1];
            var tiers = new int[4];
            for (int a = 0; a < map.Bases.Length; a++)
            {
                if (map.Bases[a].Faction > 0)
                {
                    Assert.AreEqual(Vec2.Zero, starts[map.Bases[a].Faction], "a faction has two starts");
                    starts[map.Bases[a].Faction] = map.Bases[a].Position;
                    Assert.AreEqual(1, map.Bases[a].Tier);
                }
                tiers[map.Bases[a].Tier]++;
                for (int b = 0; b < a; b++)
                    Assert.GreaterOrEqual(Vec2.Distance(map.Bases[a].Position, map.Bases[b].Position), settings.MinBaseSpacing);
                foreach (Asteroid rock in map.Asteroids)
                    Assert.GreaterOrEqual(Vec2.Distance(map.Bases[a].Position, rock.Position), data.CaptureRadius + rock.Radius);
            }
            Assert.IsTrue(tiers[1] > 0 && tiers[2] > 0 && tiers[3] > 0);

            // Compare with the spacing of a perfect hexagonal layout of that many points.
            float closest = float.MaxValue;
            for (int f = 1; f <= factions; f++)
                for (int g = 1; g < f; g++) closest = Math.Min(closest, Vec2.Distance(starts[f], starts[g]));
            double ideal = factions == 2 ? 13500 : Math.Sqrt(2.0 / Math.Sqrt(3.0) * 10125.0 * 10125.0 / factions);
            TestContext.WriteLine($"closest starts {closest:0} apart, ideal {ideal:0}, {map.Asteroids.Length} asteroids");
            Assert.Greater(closest, ideal * 0.6);
        }

        [Test]
        public void HomesAreFarApartHoweverManyPlay([Values(2, 4, 8, 16, 32)] int players, [Values(1, 2, 3)] int seed)
        {
            int bases = MapGenerator.BasesFor(20, players);
            MapDefinition map = MapGenerator.Generate(new MapSettings { BaseCount = bases }, MapGenerator.HalfSizeFor(bases), players, GameData.CreateDefault(), (ulong)seed);
            float homes = float.MaxValue, any = float.MaxValue;
            for (int a = 0; a < bases; a++)
                for (int b = 0; b < a; b++)
                {
                    float distance = Vec2.Distance(map.Bases[a].Position, map.Bases[b].Position);
                    any = Math.Min(any, distance);
                    if (map.Bases[a].Faction > 0 && map.Bases[b].Faction > 0) homes = Math.Min(homes, distance);
                }
            TestContext.WriteLine($"{players} players, {bases} bases, half {MapGenerator.HalfSizeFor(bases):0}: homes {homes:0} apart, bases {any:0}");
            Assert.GreaterOrEqual(any, 608f);
            Assert.Greater(homes, 1800f);
        }

        [Test]
        public void MapsDependOnlyOnTheirArguments()
        {
            GameData data = GameData.CreateDefault();
            MapDefinition a = MapGenerator.Generate(new MapSettings(), 2400f, 8, data, 5);
            MapDefinition b = MapGenerator.Generate(new MapSettings(), 2400f, 8, data, 5);
            CollectionAssert.AreEqual(a.Bases, b.Bases);
            CollectionAssert.AreEqual(a.Asteroids, b.Asteroids);
            Assert.AreNotEqual(a.Bases[0].Position, MapGenerator.Generate(new MapSettings(), 2400f, 8, data, 6).Bases[0].Position);
        }

        [Test]
        public void BadConfigsAreRefusedAtTheStart()
        {
            AssertRefused(c => c.TickRate = 0);
            AssertRefused(c => c.MapHalfSize = float.NaN);
            AssertRefused(c => c.MaxUnits = 70000);
            AssertRefused(c => c.Data.Units[0].Speed = -1f);
            AssertRefused(c => c.Data.Units[1].Weapon.Cooldown = 0f);
            AssertRefused(c => c.Data.CaptureRadius = 10f);
            AssertRefused(c => c.Map.Bases[0].Position = new Vec2(5000f, 0f));
            AssertRefused(c => c.Map.Bases[0].Tier = 4);
            AssertRefused(c => c.Map.Bases[0].Faction = 3);
        }

        private static void AssertRefused(Action<WorldConfig> spoil)
        {
            WorldConfig config = TestWorld.Config();
            spoil(config);
            Assert.Throws<ArgumentException>(() => new World(config));
        }

        [Test]
        public void AFullSizeWorldRuns()
        {
            var world = new World(new WorldConfig { FactionCount = 100, Match = new MatchRules { Mode = MatchMode.Endless } });
            Assert.AreEqual(150, world.BaseCount);
            Assert.AreEqual(400, world.UnitCount);
            world.Run(3f);
            for (int f = 1; f <= 100; f++) Assert.AreEqual(FactionState.Alive, world.Faction(f).State);
        }

        // ------------------------------------------------------------------ Ids

        [Test]
        public void SlotsAreReusedWithNewIds()
        {
            World world = TestWorld.Create();
            EntityId old = world.Spawn(UnitType.Scout, 1, 0f, 0f);
            world.KillUnit(old);
            EntityId next = world.Spawn(UnitType.Scout, 1, 0f, 0f);
            Assert.AreEqual(old.Index, next.Index);
            Assert.AreNotEqual(old, next);
            Assert.IsFalse(world.IsAlive(old));
            Assert.IsTrue(world.IsAlive(next));
            Assert.IsTrue(EntityId.None.IsNone);
            Assert.AreEqual(EntityKind.Unit, next.Kind);
            Assert.AreEqual(next, new EntityId(next.Value));
        }
    }
}
