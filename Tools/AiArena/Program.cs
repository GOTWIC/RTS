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
//   dotnet run -c Release -- versus <difficulty>[,ability=value...] <difficulty>[,...] [matches]
internal static class Program
{
    private static World Create(ulong seed, int players, int bases)
    {
        // The same density of bases as the full map
        float half = 2400f * MathF.Sqrt(bases / 150f);
        return new World(new WorldConfig
        {
            Seed = seed, FactionCount = players, MapHalfSize = MathF.Max(700f, half), MaxUnits = 8192,
            MapSettings = new MapSettings { BaseCount = bases, AsteroidFields = bases / 4 }
        });
    }

    private static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "versus") { Versus(args); return; }
        ulong seed = args.Length > 1 ? ulong.Parse(args[1]) : 1;
        int players = args.Length > 2 ? int.Parse(args[2]) : 4;
        int bases = args.Length > 3 ? int.Parse(args[3]) : 30;
        int minutes = args.Length > 4 ? int.Parse(args[4]) : 40;

        World world = Create(seed, players, bases);
        var difficulties = new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard, Difficulty.Brutal };
        var brains = new CommanderBrain[players + 1];
        for (int f = 1; f <= players; f++)
        {
            brains[f] = new CommanderBrain(difficulties[(f - 1) % 4], Personality.Create(seed, f), seed * 100 + (ulong)f);
            Console.WriteLine($"faction {f}: {brains[f].Name}, {difficulties[(f - 1) % 4]}, aggression {brains[f].Style.Aggression:0.00}");
        }

        var rejected = new SortedDictionary<string, int>();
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
                return $"{i.BaseCount,2}b {i.UnitCount,3}u {i.Metal,4:0}m {i.Energy,4:0}e k{i.Stats.UnitsKilled} l{i.Stats.UnitsLost} c{i.Stats.BasesCaptured}";
            })));
        }
        MatchInfo match = world.GetMatch();
        Console.WriteLine($"{(match.IsOver ? "winner " + match.Winner : "no winner")} after {world.Time / 60:0.0} min; {clock.Elapsed.TotalSeconds:0.0} s, worst tick {worst:0.0} ms");
        Console.WriteLine("rejected: " + string.Join(", ", rejected.Select(r => r.Key + " " + r.Value)));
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
