using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Rts.Ai;
using Rts.Session;
using Rts.Sim;

// AI against AI without graphics.
//   dotnet run -c Release -- timeline [seed] [players] [bases] [minutes]
//   dotnet run -c Release -- alone <difficulty> [maps]  when an AI takes its first three bases from nobody
//   dotnet run -c Release -- duel [metal]        armies of the same price against each other
//   dotnet run -c Release -- versus <difficulty>[,ability=value...] <difficulty>[,...] [matches]
internal static class Program
{
    private static World Create(ulong seed, int players, int bases)
    {
        return new World(new WorldConfig
        {
            Seed = seed, FactionCount = players, MapHalfSize = MapGenerator.HalfSizeFor(bases), MaxUnits = 8192,
            MapSettings = new MapSettings { BaseCount = bases, AsteroidFields = bases / 2 },
            Controllers = Enumerable.Repeat(FactionController.Ai, players).ToArray()
        });
    }

    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "versus") { Versus(args); return; }
        if (args.Length > 0 && args[0] == "alone") { Alone(args[1], args.Length > 2 ? int.Parse(args[2]) : 20); return; }
        if (args.Length > 0 && args[0] == "special") { Special(); return; }
        if (args.Length > 0 && args[0] == "duel") { Duel(args.Length > 1 ? int.Parse(args[1]) : 1700); return; }
        ulong seed = args.Length > 1 ? ulong.Parse(args[1]) : 1;
        int players = args.Length > 2 ? int.Parse(args[2]) : 4;
        int bases = args.Length > 3 ? int.Parse(args[3]) : 30;
        int minutes = args.Length > 4 ? int.Parse(args[4]) : 40;

        World world = Create(seed, players, bases);
        var difficulties = new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard, Difficulty.Brutal };
        if (Enum.TryParse(Environment.GetEnvironmentVariable("ARENA_DIFFICULTY"), true, out Difficulty all)) { Array.Fill(difficulties, all); }
        var brains = new CommanderBrain[players + 1];
        for (int f = 1; f <= players; f++)
        {
            brains[f] = new CommanderBrain(difficulties[(f - 1) % 4], Personality.Create(seed, f), seed * 100 + (ulong)f);
            Console.WriteLine($"faction {f}: {brains[f].Name}, {difficulties[(f - 1) % 4]}, aggression {brains[f].Style.Aggression:0.00}");
        }

        var rejected = new SortedDictionary<string, int>();
        var built = new SortedDictionary<string, int>();
        int wormholes = 0, warps = 0;
        var clock = Stopwatch.StartNew();
        double worst = 0;
        for (int tick = 0; tick < minutes * 60 * world.TickRate && !world.GetMatch().IsOver; tick++)
        {
            double before = clock.Elapsed.TotalMilliseconds;
            for (int f = 1; f <= players; f++) { brains[f].Think(world, f); }
            world.Step();
            worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds - before);
            foreach (SimEvent e in world.Events)
            {
                if (e.Type == SimEventType.OrderRejected)
                {
                    string key = $"{(CommandType)e.Item} {e.Reason}";
                    rejected[key] = rejected.TryGetValue(key, out int n) ? n + 1 : 1;
                }
                if (e.Type == SimEventType.WormholeOpened) { wormholes++; }
                if (e.Type == SimEventType.UnitWarped) { warps++; }
                if (e.Type == SimEventType.ProductionComplete && world.Data.Units[e.Item].BuiltAt != BaseKind.Standard)
                {
                    string name = world.Data.Units[e.Item].Name;
                    built[name] = built.TryGetValue(name, out int n) ? n + 1 : 1;
                }
                if (e.Type == SimEventType.BaseCaptured && world.TryGetBase(World.ServerView, e.Source.Index, out BaseInfo taken) && taken.Kind != BaseKind.Standard)
                {
                    Console.WriteLine($"  {world.Time / 60:0.0} min: faction {e.Faction} took a {taken.Kind} base from {e.OtherFaction}");
                }
                if (e.Type == SimEventType.UnitDied && args.Length > 5 && e.Faction == int.Parse(args[5]))
                {
                    int near = Enumerable.Range(0, world.BaseCount).OrderBy(b => { world.TryGetBase(World.ServerView, b, out BaseInfo i); return Vec2.Distance(i.Position, e.Position); }).First();
                    world.TryGetBase(World.ServerView, near, out BaseInfo at);
                    Console.WriteLine($"  {world.Time,5:0} s: lost {(UnitType)e.Item} to {e.OtherFaction}, {Vec2.Distance(at.Position, e.Position):0} from base {near} of {at.Owner} tier {at.Tier}");
                }
                if (e.Type == SimEventType.FactionEliminated) { Console.WriteLine($"  {world.Time / 60:0.0} min: faction {e.Faction} is out"); }
            }
            if (world.Tick % (world.TickRate * 60 * Math.Max(1, minutes / 10)) != 0) { continue; }
            Console.WriteLine($"{world.Time / 60,4:0} min | " + string.Join(" | ", Enumerable.Range(1, players).Select(f =>
            {
                world.TryGetFaction(f, out FactionInfo i);
                return $"{i.BaseCount,2}b {i.UnitCount,3}u {i.Population,3}/{i.PopulationCap,-3} {i.Metal,4:0}m {i.Energy,4:0}e k{i.Stats.UnitsKilled} l{i.Stats.UnitsLost} c{i.Stats.BasesCaptured}";
            })));
        }
        MatchInfo match = world.GetMatch();
        Console.WriteLine($"{(match.IsOver ? "winner " + match.Winner : "no winner")} after {world.Time / 60:0.0} min; {clock.Elapsed.TotalSeconds:0.0} s, worst tick {worst:0.0} ms");
        Console.WriteLine($"special: {string.Join(", ", built.Select(b => b.Key + " " + b.Value))}; {wormholes} wormholes, {warps} ships went through");
        Console.WriteLine("rejected: " + string.Join(", ", rejected.Select(r => r.Key + " " + r.Value)));
    }

    private static void Alone(string who, int maps)
    {
        var lines = new string[maps];
        Parallel.For(0, maps, new ParallelOptions { MaxDegreeOfParallelism = 3 }, m =>
        {
            World world = Create((ulong)m + 1, 2, 10);
            CommanderBrain brain = Parse(who, (ulong)m * 10 + 1);
            var times = new List<string>();
            int bases = 1;
            FactionInfo info = default;
            while (world.Time < 25 * 60 && bases < 4)
            {
                brain.Think(world, 1);
                world.Step();
                world.TryGetFaction(1, out info);
                if (info.BaseCount > bases) { times.Add($"{world.Time / 60:0.0}"); }
                bases = Math.Max(bases, info.BaseCount);
            }
            lines[m] = $"map {m + 1,2}: bases after {string.Join(", ", times)} min; {info.UnitCount} units, {info.ConquerorCount} conquerors, metal {info.Metal:0}, energy {info.Energy:0}, lost {info.Stats.UnitsLost}";
        });
        foreach (string line in lines) { Console.WriteLine(line); }
    }

    // Rows against columns: the share of its price an army keeps, minus what the other one keeps. +100 is a flawless win.
    private static void Duel(int budget)
    {
        var armies = new (string Name, (UnitType Type, float Share)[] Mix)[]
        {
            ("Scout", new[] { (UnitType.Scout, 1f) }), ("Fighter", new[] { (UnitType.Fighter, 1f) }),
            ("Frigate", new[] { (UnitType.Frigate, 1f) }), ("Artillery", new[] { (UnitType.Artillery, 1f) }),
            ("Fig+Sup", new[] { (UnitType.Fighter, 0.8f), (UnitType.Support, 0.2f) }),
            ("Fri+Sup", new[] { (UnitType.Frigate, 0.8f), (UnitType.Support, 0.2f) }),
            ("Fri+Art", new[] { (UnitType.Frigate, 0.5f), (UnitType.Artillery, 0.5f) }),
            ("Mixed", new[] { (UnitType.Fighter, 0.35f), (UnitType.Frigate, 0.3f), (UnitType.Artillery, 0.25f), (UnitType.Support, 0.1f) })
        };
        Console.WriteLine("          " + string.Join("", armies.Select(a => $"{a.Name,10}")));
        var table = new float[armies.Length, armies.Length];
        Parallel.For(0, armies.Length * armies.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            int a = k / armies.Length, b = k % armies.Length;
            if (a >= b) { return; }
            float sum = 0f;
            const int rounds = 4;
            for (int r = 0; r < rounds; r++) { sum += Fight(armies[a].Mix, armies[b].Mix, budget, (ulong)r + 1, r % 2 == 1); }
            table[a, b] = sum / rounds;
            table[b, a] = -sum / rounds;
        });
        for (int a = 0; a < armies.Length; a++)
        {
            Console.WriteLine($"{armies[a].Name,-10}" + string.Join("", Enumerable.Range(0, armies.Length).Select(b => a == b ? "         ." : $"{table[a, b] * 100,10:+0;-0;0}")));
        }
    }

    // Every special warship against a mixed standard army of the same price. Above 0 the special ship is ahead.
    private static void Special()
    {
        var army = new[] { (UnitType.Fighter, 0.3f), (UnitType.Frigate, 0.45f), (UnitType.Artillery, 0.25f) };
        var fighters = new[] { (UnitType.Fighter, 1f) };
        var frigates = new[] { (UnitType.Frigate, 1f) };
        var artillery = new[] { (UnitType.Artillery, 1f) };
        var screened = new Dictionary<string, (UnitType, float)[]>
        {
            ["Dreadnought"] = new[] { (UnitType.Dreadnought, 1f) }, ["Super+escort"] = new[] { (UnitType.SuperDreadnought, 0.7f), (UnitType.Frigate, 0.3f) },
            ["Carrier"] = new[] { (UnitType.Carrier, 1f) }, ["Heavy carrier"] = new[] { (UnitType.HeavyCarrier, 1f) },
            ["Void fighter"] = new[] { (UnitType.VoidFighter, 1f) }, ["Void artillery"] = new[] { (UnitType.VoidArtillery, 1f) },
            ["Void destroyer"] = new[] { (UnitType.VoidDestroyer, 1f) }, ["Stealth"] = new[] { (UnitType.Stealth, 1f) },
            ["Mixed+shield"] = new[] { (UnitType.Fighter, 0.25f), (UnitType.Frigate, 0.4f), (UnitType.Artillery, 0.2f), (UnitType.ShieldShip, 0.15f) }
        };
        var lines = new string[screened.Count];
        KeyValuePair<string, (UnitType, float)[]>[] all = screened.ToArray();
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, k =>
        {
            float Mean((UnitType, float)[] other) => (Fight(all[k].Value, other, byPopulation ? 48 : 7500, 1, false) + Fight(all[k].Value, other, byPopulation ? 48 : 7500, 2, true)) * 50f;
            lines[k] = $"{all[k].Key,-15} mixed {Mean(army),5:+0;-0}  fighters {Mean(fighters),5:+0;-0}  frigates {Mean(frigates),5:+0;-0}  artillery {Mean(artillery),5:+0;-0}";
        });
        foreach (string line in lines) { Console.WriteLine(line); }
        if (byPopulation) { return; }
        Console.WriteLine("of the same population:");
        byPopulation = true;
        Special();
    }

    // Energy is scarcer than metal: a base earns about 2.5 times as much metal
    private static bool byPopulation;
    private static float Price(UnitDef unit) => byPopulation ? unit.Population : unit.Cost.Metal + 2.5f * unit.Cost.Energy;

    private static float Fight((UnitType Type, float Share)[] a, (UnitType Type, float Share)[] b, int budget, ulong seed, bool swap)
    {
        GameData data = GameData.CreateDefault();
        data.StartTurrets = Array.Empty<TurretType>();
        var world = new World(new WorldConfig
        {
            Seed = seed, MapHalfSize = 1500f, FactionCount = 2, MaxUnits = 1024, SkipStartUnits = true, SkipGarrisons = true, Data = data,
            Map = new MapDefinition { Bases = new[] { new BaseSpawn(new Vec2(-1400f, -1400f), 1, 1), new BaseSpawn(new Vec2(1400f, 1400f), 1, 2),
                new BaseSpawn(new Vec2(-1400f, 1400f), 1, 0, BaseKind.Void), new BaseSpawn(new Vec2(1400f, -1400f), 1, 0, BaseKind.Void) } }
        });
        // Void ships need their energy: what two well developed void bases would have stored
        for (int f = 1; f <= 2; f++)
        {
            world.SetBaseOwner(f + 1, f);
            world.SetStructureLevel(f + 1, StructureType.Storage, 4);
            world.SetStructureLevel(f + 1, StructureType.Reactor, 4);
            world.SetVoid(f, 1000f);
        }
        var random = new SimRandom(seed, 3);
        var start = new float[3];
        for (int f = 1; f <= 2; f++)
        {
            float x = f == 1 ? -230f : 230f;
            var ids = new List<EntityId>();
            foreach ((UnitType type, float share) in (f == 1) != swap ? a : b)
            {
                float price = Price(data.Units[(int)type]);
                int count = Math.Max(1, (int)MathF.Round(budget * share / price));
                for (int i = 0; i < count; i++)
                {
                    ids.Add(world.SpawnUnit(type, f, new Vec2(x + random.Range(-60f, 60f), random.Range(-90f, 90f))));
                    start[f] += price;
                }
            }
            world.Submit(f, Command.AttackMove(ids.ToArray(), ids.Count, new Vec2(-x, 0f)));
        }
        var left = new float[3];
        var buffer = new EntityId[1024];
        for (int tick = 0; tick < 150 * world.TickRate; tick++)
        {
            world.Step();
            if (tick % world.TickRate != 0) { continue; }
            for (int f = 1; f <= 2; f++)
            {
                left[f] = 0f;
                int n = world.GetFactionUnits(f, buffer);
                for (int i = 0; i < n; i++)
                {
                    world.TryGetUnit(World.ServerView, buffer[i], out UnitInfo u);
                    if (data.Units[(int)u.Type].IsCraft) { continue; }
                    left[f] += Price(data.Units[(int)u.Type]) * u.Hp / u.MaxHp;
                    // Whoever wandered off comes back to the fight
                    if (u.Order == OrderType.Idle && tick > 20 * world.TickRate) { world.Submit(f, Command.AttackMove(new[] { u.Id }, 1, new Vec2(random.Range(-150f, 150f), random.Range(-90f, 90f)))); }
                }
            }
            if (left[1] <= 0f || left[2] <= 0f) { break; }
        }
        float result = left[1] / start[1] - left[2] / start[2];
        return swap ? -result : result;
    }

    // "hard,retreats=false,caution=1.6": a difficulty with changed abilities, to find out what each is worth
    private static CommanderBrain Parse(string text, ulong seed)
    {
        string[] parts = text.Split(',');
        var style = new Personality();
        Skill skill = Skill.For(Enum.Parse<Difficulty>(parts[0], true));
        foreach (string change in parts.Skip(1))
        {
            string[] pair = change.Split('=');
            if (pair[0] == "mix") { style.Mix = pair[1].Split('/').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); continue; }
            System.Reflection.FieldInfo trait = typeof(Personality).GetField(pair[0]);
            if (trait != null) { trait.SetValue(style, float.Parse(pair[1], System.Globalization.CultureInfo.InvariantCulture)); continue; }
            System.Reflection.FieldInfo field = typeof(Skill).GetFields().First(f => f.Name.StartsWith(pair[0], StringComparison.OrdinalIgnoreCase));
            field.SetValue(skill, Convert.ChangeType(pair[1], field.FieldType, System.Globalization.CultureInfo.InvariantCulture));
        }
        return new CommanderBrain(skill, style, seed);
    }

    private static void Versus(string[] args)
    {
        string a = args[1], b = args[2];
        int matches = args.Length > 3 ? int.Parse(args[3]) : 16;
        int aWins = 0, bWins = 0, open = 0;
        double time = 0;
        var gate = new object();
        Parallel.For(0, matches, new ParallelOptions { MaxDegreeOfParallelism = 3 }, m =>
        {
            ulong seed = (ulong)(m / 2 + 1);
            bool swap = m % 2 == 1;
            World world = Create(seed, 2, 10);
            var first = Parse(swap ? b : a, seed * 10 + 1);
            var second = Parse(swap ? a : b, seed * 10 + 2);
            while (!world.GetMatch().IsOver && world.Time < 60 * 60)
            {
                first.Think(world, 1);
                second.Think(world, 2);
                world.Step();
            }
            int winner = world.GetMatch().Winner;
            if (winner == 0)
            {
                world.TryGetFaction(1, out FactionInfo one);
                world.TryGetFaction(2, out FactionInfo two);
                lock (gate) { open++; Console.WriteLine($"  seed {seed}: undecided, bases {one.BaseCount}:{two.BaseCount}"); }
                return;
            }
            lock (gate) { time += world.Time / 60; if (winner == 1 != swap) { aWins++; } else { bWins++; } }
        });
        Console.WriteLine($"{a} {aWins} : {bWins} {b}, undecided {open}, mean length {time / Math.Max(1, aWins + bWins):0.0} min");
    }
}
