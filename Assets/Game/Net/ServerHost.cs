using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using kcp2k;
using Rts.Ai;
using Rts.Session;
using Rts.Sim;

namespace Rts.Net
{
    public sealed class HostOptions
    {
        public WorldConfig World = new WorldConfig();
        /// <summary>0 accepts only local players.</summary>
        public ushort Port;
        /// <summary>What players see when they search the local network. Null stays out of searches.</summary>
        public string Name;
        /// <summary>Factions 1..HumanSlots wait for people, the others get an AI.</summary>
        public int HumanSlots = 1;
        /// <summary>0 easy to 3 brutal, -1 mixed.</summary>
        public int Difficulty = 1;
        /// <summary>An AI looks after a faction while its player is away.</summary>
        public bool SubstituteAi = true;
        public ServerGame.Settings Session = new ServerGame.Settings();
        /// <summary>Null never saves.</summary>
        public string SavePath;
        public float SaveEverySeconds = 60f;
        /// <summary>Creates something that runs along with the match on the server thread, such as the chat of AI players.</summary>
        public Func<ServerGame, IServerExtension> Extension;
    }

    public interface IServerExtension : IDisposable
    {
        /// <summary>After every tick, on the server thread. World.Events still holds what happened in it.</summary>
        void AfterStep();
    }

    /// <summary>
    /// Runs a match on its own thread at a steady rate, whatever the frame rate of the game around it. Used for
    /// solo play, hosting from the game and the dedicated server alike.
    /// </summary>
    public sealed class ServerHost : IDisposable
    {
        public struct Stats
        {
            public int Tick, Players, Units, Bases;
            public double MeanTickMs, WorstTickMs;
            public double KilobytesPerSecond;
        }

        /// <summary>A family or a dormitory behind one address is fine, one computer that fills the server is not.</summary>
        private const int MaxPerAddress = 16;
        /// <summary>New connections of one address per minute. Visitors who leave at once lose their place after two
        /// minutes, so one computer can't keep a world full by coming and going.</summary>
        private const int MaxArrivals = 20;
        /// <summary>Between the goodbye and the end of a connection. Without it the client never learns the reason.</summary>
        private const double GoodbyeSeconds = 0.7;
        private const int LocalIds = 1 << 30; // KCP ids are hashes; collisions are checked on connect

        private readonly HostOptions options;
        private readonly IServerExtension extension;
        private readonly Action<string> log;
        private readonly Thread thread;
        private readonly ConcurrentQueue<Action> actions = new ConcurrentQueue<Action>();
        private readonly ConcurrentQueue<LocalLink> joining = new ConcurrentQueue<LocalLink>();
        private readonly Dictionary<int, LocalLink> locals = new Dictionary<int, LocalLink>();
        private readonly Dictionary<int, IPAddress> remotes = new Dictionary<int, IPAddress>();
        private readonly List<(int Connection, double At)> leaving = new List<(int, double)>();
        private readonly List<(IPAddress Address, double At)> arrivals = new List<(IPAddress, double)>();
        private readonly Stopwatch uptime = Stopwatch.StartNew();
        private double refreshed;
        private readonly ServerGame game;
        private readonly KcpServer network;
        private readonly DiscoveryResponder responder;
        private readonly FoundServer about;
        private volatile bool stopping, paused;
        private volatile float speed = 1f;
        private int nextLocal = LocalIds;
        private Stats stats;
        private readonly object statsLock = new object();

        public bool Paused { get => paused; set => paused = value; }
        /// <summary>1 is normal. Faster is meant for watching and for tests.</summary>
        public float Speed { get => speed; set => speed = Math.Max(0.1f, Math.Min(value, 50f)); }
        public Exception Failure { get; private set; }
        public Stats Current { get { lock (statsLock) { return stats; } } }

        /// <param name="save">A saved match to continue, or null for a new one.</param>
        public ServerHost(HostOptions options, byte[] save = null, Action<string> log = null)
        {
            this.options = options;
            this.log = log ?? (_ => { });
            if (options.SubstituteAi) { options.Session.SubstituteBrain = CreateBrain; }

            if (save != null)
            {
                if (!ServerGame.TryLoad(save, options.World, Send, options.Session, CreateBrain, out game))
                {
                    throw new InvalidDataException("This saved match can't be read.");
                }
            }
            else
            {
                game = new ServerGame(new World(options.World), Send, options.Session);
                for (int f = options.HumanSlots + 1; f <= options.World.FactionCount; f++) { game.SetBrain(f, CreateBrain(f)); }
            }
            game.Disconnect += Kick;

            if (options.Port != 0)
            {
                KcpLog.Quiet();
                network = new GuardedServer(
                    (id, from) =>
                    {
                        IPAddress address = from.Address.IsIPv4MappedToIPv6 ? from.Address.MapToIPv4() : from.Address;
                        bool welcome = IsWelcome(address);
                        remotes[id] = address;
                        game.OnConnected(id, welcome);
                    },
                    (id, data, _) => game.Receive(id, data),
                    id => { if (remotes.Remove(id)) { game.OnDisconnected(id); } },
                    (id, code, reason) => this.log($"connection {id}: {code} {reason}"),
                    Kcp.Config(), options.Session.MaxConnections + 32);
                network.Start(options.Port);
                if (options.Name != null)
                {
                    about = new FoundServer { Id = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0), Name = options.Name, Port = options.Port, Slots = options.Session.MaxConnections, Bases = game.World.BaseCount };
                    try { responder = new DiscoveryResponder(); }
                    catch (System.Net.Sockets.SocketException e) { this.log("not visible in searches on the local network: " + e.Message); }
                }
            }
            extension = options.Extension?.Invoke(game);
            thread = new Thread(Run) { Name = "RTS server", IsBackground = true, Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        private IBrain CreateBrain(int faction)
        {
            ulong seed = options.World.Seed;
            int level = options.Difficulty >= 0 ? options.Difficulty : (int)((seed + (ulong)faction * 31) % 4);
            return new CommanderBrain((Difficulty)Math.Min(level, 3), Personality.Create(seed, faction), seed * 1000 + (ulong)faction);
        }

        /// <summary>A connection for a player in this process.</summary>
        public ILink ConnectLocally()
        {
            var link = new LocalLink();
            joining.Enqueue(link);
            return link;
        }

        /// <summary>Runs something on the server thread between two ticks.</summary>
        public void Post(Action<ServerGame> action) => actions.Enqueue(() => action(game));

        private void Run()
        {
            try { Loop(); }
            catch (Exception e)
            {
                Failure = e;
                log("server stopped: " + e);
                foreach (LocalLink link in locals.Values) { link.Error = "The match stopped because of an internal error."; link.Closed = true; }
            }
            finally { network?.Stop(); responder?.Dispose(); extension?.Dispose(); }
        }

        private void Loop()
        {
            var clock = Stopwatch.StartNew();
            double tickLength = 1000.0 / options.World.TickRate, next = 0, nextSave = options.SaveEverySeconds * 1000.0;
            double sum = 0, worst = 0, statsFrom = 0;
            int ticks = 0;
            long bytes = 0;

            while (!stopping)
            {
                Pump();
                double now = clock.Elapsed.TotalMilliseconds;
                if (now < next)
                {
                    Thread.Sleep(Math.Max(1, Math.Min(5, (int)(next - now))));
                    continue;
                }
                next += tickLength / speed;
                // After a long stall, carry on from here instead of racing to catch up
                if (now - next > 500) { next = now; }
                if (paused) { network?.TickOutgoing(); continue; }

                double before = clock.Elapsed.TotalMilliseconds;
                game.Step();
                extension?.AfterStep();
                network?.TickOutgoing();
                double took = clock.Elapsed.TotalMilliseconds - before;
                sum += took;
                worst = Math.Max(worst, took);
                ticks++;

                if (now - statsFrom >= 1000)
                {
                    lock (statsLock)
                    {
                        stats = new Stats
                        {
                            Tick = game.World.Tick, Players = game.ConnectedPlayers, Units = game.World.UnitCount, Bases = game.World.BaseCount,
                            MeanTickMs = sum / ticks, WorstTickMs = worst, KilobytesPerSecond = (game.BytesSent - bytes) / 1.024 / (now - statsFrom)
                        };
                    }
                    bytes = game.BytesSent;
                    sum = worst = 0;
                    ticks = 0;
                    statsFrom = now;
                }

                if (options.SavePath != null && now >= nextSave)
                {
                    nextSave = now + options.SaveEverySeconds * 1000.0;
                    Save(true);
                }
            }
            if (options.SavePath != null) { Save(false); }
        }

        private void Pump()
        {
            while (joining.TryDequeue(out LocalLink link))
            {
                int id = nextLocal++;
                while (remotes.ContainsKey(id)) { id = nextLocal++; }
                locals.Add(id, link);
                game.OnConnected(id);
            }
            double time = uptime.Elapsed.TotalSeconds;
            game.Refresh((float)(time - refreshed));
            refreshed = time;
            network?.TickIncoming();
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                if (time < leaving[i].At) { continue; }
                int id = leaving[i].Connection;
                leaving.RemoveAt(i);
                if (remotes.ContainsKey(id)) { network.Disconnect(id); }
            }
            if (responder != null) { about.Players = game.ConnectedPlayers; responder.Update(about); }
            gone.Clear();
            foreach (KeyValuePair<int, LocalLink> pair in locals)
            {
                while (pair.Value.ToServer.TryDequeue(out byte[] data)) { game.Receive(pair.Key, new ArraySegment<byte>(data)); }
                if (pair.Value.Closed) { gone.Add(pair.Key); }
            }
            foreach (int id in gone) { locals.Remove(id); game.OnDisconnected(id); }
            while (actions.TryDequeue(out Action action)) { action(); }
        }

        private readonly List<int> gone = new List<int>();

        private void Send(int connection, ArraySegment<byte> data, Delivery delivery)
        {
            if (locals.TryGetValue(connection, out LocalLink link)) { link.ToClient.Enqueue(data.ToArray()); }
            else { network?.Send(connection, data, Kcp.Channel(delivery)); }
        }

        private void Kick(int connection)
        {
            if (locals.TryGetValue(connection, out LocalLink link)) { link.Closed = true; return; }
            // The goodbye message has to arrive first. A client that reads it hangs up by itself
            leaving.Add((connection, uptime.Elapsed.TotalSeconds + GoodbyeSeconds));
        }

        /// <summary>One household for the limits. A single IPv6 connection comes with a whole block of 2^64 addresses.</summary>
        internal static IPAddress HouseholdOf(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6) { return address.MapToIPv4(); }
            if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6 || IPAddress.IsLoopback(address)) { return address; }
            byte[] bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            return new IPAddress(bytes);
        }

        private bool IsWelcome(IPAddress address)
        {
            address = HouseholdOf(address);
            if (IPAddress.IsLoopback(address)) { return true; }
            double now = uptime.Elapsed.TotalSeconds;
            arrivals.RemoveAll(a => now - a.At > 60);
            int same = 0, recent = 0;
            foreach (IPAddress other in remotes.Values) { if (address.Equals(HouseholdOf(other))) { same++; } }
            foreach ((IPAddress other, double _) in arrivals) { if (address.Equals(other)) { recent++; } }
            if (recent >= MaxArrivals) { return false; }
            arrivals.Add((address, now));
            return same < MaxPerAddress;
        }

        /// <summary>Writes next to the old file first, so a crash never leaves a broken save.</summary>
        private void Save(bool inBackground)
        {
            // Nobody wants to continue a match that is decided
            if (game.World.GetMatch().IsOver)
            {
                lock (options)
                {
                    try { File.Delete(options.SavePath); }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { log("removing the save failed: " + e.Message); }
                }
                return;
            }
            byte[] data = game.Save();
            if (inBackground) { ThreadPool.QueueUserWorkItem(_ => Write(data)); } else { Write(data); }
        }

        private void Write(byte[] data)
        {
            lock (options)
            {
                try
                {
                    string directory = Path.GetDirectoryName(Path.GetFullPath(options.SavePath));
                    Directory.CreateDirectory(directory);
                    string temporary = options.SavePath + ".new";
                    File.WriteAllBytes(temporary, data);
                    if (File.Exists(options.SavePath)) { File.Replace(temporary, options.SavePath, options.SavePath + ".old"); }
                    else { File.Move(temporary, options.SavePath); }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { log("saving failed: " + e.Message); }
            }
        }

        /// <summary>Saves and stops. Returns when the thread has ended.</summary>
        public void Dispose()
        {
            stopping = true;
            if (Thread.CurrentThread != thread) { thread.Join(5000); }
        }
    }
}
