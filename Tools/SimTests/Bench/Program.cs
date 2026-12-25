using System;
using System.Diagnostics;
using Rts.Sim;

/// <summary>
/// Measures the average and worst time per tick. Run with: dotnet run -c Release --project Tools/SimTests/Bench
/// </summary>
internal static class Program
{
    private const int Factions = 10;

    private static void Main()
    {
        Console.WriteLine($".NET {Environment.Version}, {Environment.ProcessorCount} threads (the simulation uses one)");
        Console.WriteLine($"{"scenario",-26}{"units",7}{"avg ms",9}{"p99 ms",9}{"max ms",9}{"events",9}{"shots",7}{"left",7}");
        Run("warm-up", 1000, true, 200);
        foreach (int units in new[] { 1000, 5000, 10000 })
        {
            Run("marching", units, false, 400);
            Run("combat", units, true, 400);
        }
        Snapshots();
        SaveAndHash();
    }

    private static World Create(int factions)
    {
        var config = new WorldConfig { Seed = 3, FactionCount = factions, Match = new MatchRules { Mode = MatchMode.Endless } };
        return new World(config);
    }

    // Combat: all armies start around the map centre and fight their way through each other. The hit points of
    // the units are restored every tick, so the number of fighting units stays the same through the whole run.
    private static World Setup(int units, bool combat, out EntityId[][] armies)
    {
        World world = Create(Factions);
        var random = new SimRandom(5);
        armies = new EntityId[Factions][];
        int perFaction = units / Factions;
        for (int f = 0; f < Factions; f++)
        {
            armies[f] = new EntityId[perFaction];
            float angle = MathF.PI * 2f * f / Factions;
            float distance = combat ? 200f + MathF.Sqrt(units) * 6f : 1800f;
            var center = new Vec2(MathF.Sin(angle), MathF.Cos(angle)) * distance;
            for (int k = 0; k < perFaction; k++)
            {
                // A typical mix: half fighters, a quarter frigates, and some of everything else.
                int roll = random.NextInt(20);
                UnitType type = roll < 1 ? UnitType.Scout : roll < 11 ? UnitType.Fighter : roll < 16 ? UnitType.Frigate
                    : roll < 18 ? UnitType.Artillery : roll < 19 ? UnitType.Support : UnitType.Conqueror;
                armies[f][k] = world.SpawnUnit(type, f + 1, center + random.InCircle(MathF.Sqrt(perFaction) * 9f));
            }
            Vec2 goal = combat ? Vec2.Zero : -center;
            Command order = combat ? Command.AttackMove(armies[f], perFaction, goal) : Command.Move(armies[f], perFaction, goal);
            if (world.Submit(f + 1, order) != RejectReason.None) throw new InvalidOperationException("order refused");
        }
        return world;
    }

    private static void Run(string name, int units, bool combat, int ticks)
    {
        World world = Setup(units, combat, out EntityId[][] armies);
        for (int k = 0; k < 160; k++)
        {
            world.Step();
            if (combat) Heal(world, armies);
        }
        int start = world.UnitCount;
        var times = new double[ticks];
        long events = 0, shots = 0;
        var watch = new Stopwatch();
        for (int k = 0; k < ticks; k++)
        {
            watch.Restart();
            world.Step();
            times[k] = watch.Elapsed.TotalMilliseconds;
            events += world.Events.Length;
            foreach (ref readonly SimEvent e in world.Events)
                if (e.Type == SimEventType.ShotFired) shots++;
            if (combat) Heal(world, armies);
        }
        double sum = 0;
        foreach (double t in times) sum += t;
        Array.Sort(times);
        Console.WriteLine($"{name,-26}{start,7}{sum / ticks,9:0.00}{times[ticks * 99 / 100],9:0.00}{times[ticks - 1],9:0.00}" +
                          $"{events / ticks,9}{shots / ticks,7}{world.UnitCount,7}");
    }

    private static void Heal(World world, EntityId[][] armies)
    {
        foreach (EntityId[] army in armies)
            foreach (EntityId id in army) world.SetUnitHp(id, 1e6f);
    }

    // What the server does on top of the simulation: read everything each of 100 factions can see.
    private static void Snapshots()
    {
        World world = Create(100);
        var random = new SimRandom(9);
        for (int k = 0; k < 5000; k++)
            world.SpawnUnit(UnitType.Fighter, 1 + k % 100, new Vec2(random.Range(-2300f, 2300f), random.Range(-2300f, 2300f)));
        world.Step();
        var ids = new EntityId[16384];
        var all = new Rect2(new Vec2(-2400f, -2400f), new Vec2(2400f, 2400f));
        var watch = Stopwatch.StartNew();
        long read = 0;
        const int rounds = 50;
        for (int r = 0; r < rounds; r++)
        {
            for (int f = 1; f <= 100; f++)
            {
                int count = world.QueryUnits(f, all, ids);
                for (int k = 0; k < count; k++)
                    if (world.TryGetUnit(f, ids[k], out _)) read++;
            }
        }
        Console.WriteLine($"\nReading full-map views for 100 factions: {watch.Elapsed.TotalMilliseconds / rounds:0.00} ms, {read / rounds} units");
    }

    private static void SaveAndHash()
    {
        World world = Setup(10000, true, out _);
        for (int k = 0; k < 200; k++) world.Step();
        world.ComputeStateHash();
        var watch = Stopwatch.StartNew();
        world.ComputeStateHash();
        double hash = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        byte[] save = world.Save();
        double saving = watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        if (!World.TryLoad(save, world.Config, out _, out LoadError error)) throw new InvalidOperationException(error.ToString());
        Console.WriteLine($"{world.UnitCount} units: hash {hash:0.0} ms, save {saving:0.0} ms, load {watch.Elapsed.TotalMilliseconds:0.0} ms, {save.Length / 1024} KB");
    }
}
