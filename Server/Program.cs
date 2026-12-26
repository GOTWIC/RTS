using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Rts.Net;
using Rts.Session;
using Rts.Sim;

internal static class Program
{
    private const string Help = @"RTS dedicated server
  --port 7777          UDP port
  --name Name          what players see when they search the local network, off to stay hidden
  --save world.save    file to keep the world in (loaded if it exists)
  --seed 1             map seed for a new world
  --bases 224          bases on the map; more players get more of them unless this is set
  --ai 12              computer players
  --humans 0           start bases reserved for people; later ones get a neutral base
  --slots 64           most players at the same time
  --difficulty -1      0 easy to 3 brutal, -1 mixed
  --chat Models        folder with the language model for the chat of computer players, off for silence
  --mode endless       endless, last or domination
  --bots 0             load test: connect this many scripted players over the network
  --seconds 0          stop after this time (0 runs until Ctrl+C)";

    private static int Main(string[] args)
    {
        using var done = new ManualResetEventSlim();
        using var saved = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; done.Set(); };
        // Also when the system ends the program: it waits for this handler, and the handler for the last save
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { done.Set(); saved.Wait(10000); } catch (ObjectDisposedException) { } };
        try { return Run(args, done); }
        finally { saved.Set(); }
    }

    private static int Run(string[] args, ManualResetEventSlim done)
    {
        var options = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--help" || !args[i].StartsWith("--") || i + 1 >= args.Length) { Console.WriteLine(Help); return args[i] == "--help" ? 0 : 1; }
            options[args[i].Substring(2)] = args[++i];
        }
        string Text(string name, string fallback) => options.TryGetValue(name, out string v) ? v : fallback;
        int Number(string name, int fallback) => int.Parse(Text(name, fallback.ToString()), CultureInfo.InvariantCulture);

        int ai = Number("ai", 12), humans = Number("humans", 0), slots = Number("slots", 64), bots = Number("bots", 0);
        // A running map cannot grow, so there is room from the start for a quarter of those who may join
        int bases = Number("bases", MapGenerator.BasesFor(150, humans + ai + slots / 4));
        string mode = Text("mode", "endless");
        ushort port = (ushort)Number("port", 7777);
        var host = new HostOptions
        {
            Name = Text("name", "RTS server") is var called && called == "off" ? null : called,
            Port = port, HumanSlots = humans, Difficulty = Number("difficulty", -1), SavePath = Text("save", null),
            Session = new ServerGame.Settings { MaxConnections = slots },
            World = new WorldConfig
            {
                Seed = ulong.Parse(Text("seed", "1"), CultureInfo.InvariantCulture),
                FactionCount = humans + ai, MaxFactions = humans + ai + slots,
                MapHalfSize = MapGenerator.HalfSizeFor(bases),
                MapSettings = new MapSettings { BaseCount = bases, AsteroidFields = bases / 2 },
                Match = new MatchRules { Mode = mode == "last" ? MatchMode.LastStanding : mode == "domination" ? MatchMode.Domination : MatchMode.Endless }
            }
        };
        string chat = Text("chat", "Models");
        if (chat != "off") { host.Extension = Rts.Client.ChatExtension.Create(Directory.Exists(chat) ? Path.GetFullPath(chat) : null, true, line => Console.WriteLine($"{DateTime.Now:HH:mm:ss} chat: {line}")); }
        byte[] save = host.SavePath != null && File.Exists(host.SavePath) ? File.ReadAllBytes(host.SavePath) : null;

        using var server = new ServerHost(host, save, line => Console.WriteLine($"{DateTime.Now:HH:mm:ss} {line}"));
        Console.WriteLine($"{(save != null ? "continuing" : "new")} world on UDP port {port}: {bases} bases, {ai} computer players, {slots} player slots");
        var clients = Enumerable.Range(1, bots).Select(i => new Bot("127.0.0.1", port, i)).ToList();

        int seconds = Number("seconds", 0), passed = 0;
        while (!done.Wait(clients.Count > 0 ? 20 : 1000))
        {
            foreach (Bot bot in clients) { bot.Update(); }
            int now = Environment.TickCount / 1000;
            if (now == passed) { continue; }
            passed = now;
            if (server.Failure != null) { return 2; }
            if (seconds > 0 && --seconds == 0) { break; }
            if (now % (clients.Count > 0 ? 5 : 30) != 0) { continue; }
            ServerHost.Stats s = server.Current;
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} tick {s.Tick}, {s.Players} players, {s.Units} units, {s.MeanTickMs:0.00} ms per tick (worst {s.WorstTickMs:0.0}), {s.KilobytesPerSecond:0} KB/s out" +
                              (clients.Count > 0 ? $", bots ready {clients.Count(b => b.Ready)}, frames/s per bot {clients.Average(b => b.TakeFrames()) / 5:0.0}, errors {clients.Sum(b => b.Errors)}" : ""));
        }
        Console.WriteLine("stopping");
        foreach (Bot bot in clients) { bot.Dispose(); }
        return 0;
    }

    /// <summary>A scripted player for load tests: trains units and sends them around.</summary>
    private sealed class Bot : IDisposable
    {
        private readonly ILink link;
        private readonly ClientGame game;
        private readonly Random random;
        private int nextOrder = Environment.TickCount, frames;

        public bool Ready => game.IsReady && game.Frames.Count > 0;
        public int Errors => game.BadMessages + (link.Error != null ? 1 : 0);

        public Bot(string address, ushort port, int number)
        {
            random = new Random(number);
            link = new NetworkLink(address, port);
            game = new ClientGame(link.Send);
            link.Connected += () => game.SendHello("Bot " + number, "load-test-token-" + number);
            link.Received += game.Receive;
            game.FrameArrived += _ => frames++;
        }

        public int TakeFrames() { int n = frames; frames = 0; return n; }

        public void Update()
        {
            link.Poll();
            if (!Ready || Environment.TickCount < nextOrder) { return; }
            nextOrder = Environment.TickCount + random.Next(1000, 4000);
            foreach (BaseView view in game.Bases)
            {
                if (view.IsOwnedBy(game.Faction) && view.Info.QueueLength < 2) { game.SendCommand(Command.Train(view.Info.Index, (UnitType)random.Next(0, 3))); }
            }
            EntityId[] own = game.Frames[game.Frames.Count - 1].Units.Where(u => u.Owner == game.Faction).Select(u => new EntityId(u.Id)).ToArray();
            float half = game.MapHalfSize;
            if (own.Length > 0) { game.SendCommand(Command.AttackMove(own, own.Length, new Vec2((float)(random.NextDouble() * 2 - 1) * half, (float)(random.NextDouble() * 2 - 1) * half))); }
        }

        public void Dispose() => link.Dispose();
    }
}
