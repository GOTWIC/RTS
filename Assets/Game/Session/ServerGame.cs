using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>Plays a faction from inside the server.</summary>
    public interface IBrain
    {
        /// <summary>Called every tick. Spread expensive work over several ticks.</summary>
        void Think(World world, int faction);
        string Name { get; }
    }

    /// <summary>
    /// The server's side of a match: who is connected, what each of them may see, and what they are allowed to do.
    /// Knows nothing about Unity or how bytes travel. Single-threaded, like the world it owns.
    /// </summary>
    public sealed partial class ServerGame
    {
        public sealed class Settings
        {
            /// <summary>Ticks between unit snapshots. 2 is 10 a second.</summary>
            public int SnapshotInterval = 2;
            /// <summary>Ticks between checks for changed bases.</summary>
            public int BaseInterval = 4;
            public int EconomyInterval = 5;
            /// <summary>Players and spectators at the same time.</summary>
            public int MaxConnections = 200;
            /// <summary>Lets players join a running world that has no free human slot, if a neutral base is left.</summary>
            public bool AllowLateJoin = true;
            /// <summary>Lets clients watch without playing. They see the whole map, so only for matches of AIs or friends.</summary>
            public bool AllowSpectators;
            public bool AllowClans = true;
            /// <summary>A match on this computer only: whoever connects is its one player, whatever the token.</summary>
            public bool SinglePlayer;
            /// <summary>Computer players found and join clans among themselves.</summary>
            public bool AiClans = true;
            /// <summary>0 allows a third of all players, so a clan can't win just by inviting everyone.</summary>
            public int MaxClanSize;
            /// <summary>Takes over from a player who left. Null leaves their faction idle.</summary>
            public Func<int, IBrain> SubstituteBrain;
            /// <summary>How long a connection may stay silent before it is closed.</summary>
            public float HelloSeconds = 10f;
            /// <summary>When a world is full, a newcomer gets the place of whoever has been away longer than this.</summary>
            public float KeepAbsentHours = 72f;
        }

        private sealed class Player
        {
            public int Faction;
            public string Name = "";
            /// <summary>Hash of the secret that proves a returning player is the same person.</summary>
            public string TokenHash = "";
            public Client Client;
            public IBrain Brain;
            /// <summary>Ticks: when they first joined, and when they were last here.</summary>
            public int JoinedAt, LeftAt;
        }

        private sealed class Client
        {
            public int Connection;
            public Player Player;
            public int Since;
            public bool Spectates => Player.Faction == 0;
            /// <summary>Whose eyes this client sees through. Spectators see everything.</summary>
            public int Viewer => Spectates ? World.ServerView : Player.Faction;
            public readonly SnapshotEncoder Snapshots = new SnapshotEncoder();
            public ulong[] BaseHashes;
            public ulong EconomyHash, WormholeHash;
            public uint Sequence;
            public float CommandBudget = CommandBurst;
            public float ChatBudget = ChatBurst;
            public readonly List<SimEvent> Effects = new List<SimEvent>();
            public readonly List<SimEvent> Important = new List<SimEvent>();
        }

        private const float CommandsPerSecond = 40f, CommandBurst = 80f;
        private const float ChatPerSecond = 0.7f, ChatBurst = 5f;
        private const int MaxMessage = 16 * 1024;
        private const int MaxEffectsPerTick = 160;
        /// <summary>Lines beyond the limit that may say hello: a player who lost theirs can come back to a full server.</summary>
        private const int DoorSpace = 8;
        private const uint SaveMagic = 0x53535452; // "RTSS"
        private const int SaveVersion = 3;
        // Who played less than the first and has been away longer than the second was only passing through
        private const int VisitSeconds = 300, VisitorAwaySeconds = 120;

        private readonly Settings settings;
        private readonly Action<int, ArraySegment<byte>, Delivery> send;
        private readonly Quantizer quantizer;
        private readonly Dictionary<int, Client> clients = new Dictionary<int, Client>();
        /// <summary>Connections that have not said hello yet, and for how many seconds.</summary>
        private readonly Dictionary<int, float> waiting = new Dictionary<int, float>();
        private readonly Player[] players;
        private readonly BitWriter writer = new BitWriter();
        private readonly BitWriter baseWriter = new BitWriter();
        private readonly BaseView baseView = new BaseView();
        private readonly byte[] packet = new byte[ProtocolInfo.MaxPacket];
        private readonly EntityId[] unitBuffer = new EntityId[SnapshotFormat.MaxEntities];
        private readonly List<EntityState> visible = new List<EntityState>();
        private readonly List<int> dropped = new List<int>();
        private bool playersChanged = true;

        public World World { get; }
        public int ConnectedPlayers => clients.Count;
        public long BytesSent { get; private set; }
        /// <summary>Unreadable or forbidden messages.</summary>
        public int BadMessages { get; private set; }

        private int goalLeader;

        /// <summary>The host should close this connection.</summary>
        public event Action<int> Disconnect;
        /// <summary>Faction, channel, text. For AI players that answer.</summary>
        public event Action<int, ChatChannel, string, int> ChatReceived;

        public ServerGame(World world, Action<int, ArraySegment<byte>, Delivery> send, Settings settings = null)
        {
            World = world;
            this.send = send;
            this.settings = settings ?? new Settings();
            quantizer = new Quantizer(world.MapHalfSize);
            players = new Player[world.MaxFactionId + 1];
        }

        // Players ------------------------------------------------------------------------------

        public void SetBrain(int faction, IBrain brain)
        {
            Player player = GetPlayer(faction);
            player.Brain = brain;
            if (brain != null)
            {
                if (player.Name.Length == 0) { player.Name = UniqueName(brain.Name, faction); }
                World.SetController(faction, FactionController.Ai);
            }
            playersChanged = true;
        }

        public string NameOf(int faction) =>
            faction > 0 && faction < players.Length && players[faction] != null ? players[faction].Name : "";

        public bool IsConnected(int faction) => faction > 0 && faction < players.Length && players[faction]?.Client != null;

        private Player GetPlayer(int faction) => players[faction] ??= new Player { Faction = faction };

        /// <param name="welcome">False turns the connection away because the host has too many of its kind.</param>
        public void OnConnected(int connection, bool welcome = true)
        {
            if (!welcome || clients.Count + waiting.Count >= settings.MaxConnections + DoorSpace) { Refuse(connection, RefuseReason.ServerFull); return; }
            waiting[connection] = 0f;
        }

        /// <summary>Call regularly with the real time that has passed, also while the match is paused.</summary>
        public void Refresh(float seconds)
        {
            foreach (Client client in clients.Values)
            {
                client.CommandBudget = Math.Min(CommandBurst, client.CommandBudget + CommandsPerSecond * seconds);
                client.ChatBudget = Math.Min(ChatBurst, client.ChatBudget + ChatPerSecond * seconds);
            }
            if (waiting.Count == 0) { return; }
            foreach (int connection in waiting.Keys.ToArray())
            {
                float silent = waiting[connection] + seconds;
                waiting[connection] = silent;
                if (silent > settings.HelloSeconds) { Refuse(connection, RefuseReason.BadHello); }
            }
        }

        public void OnDisconnected(int connection)
        {
            waiting.Remove(connection);
            if (!clients.TryGetValue(connection, out Client client)) { return; }
            clients.Remove(connection);
            if (client.Spectates) { return; }
            Player player = client.Player;
            // Someone else may have this faction by now
            if (player.Client != client || players[player.Faction] != player) { return; }
            player.Client = null;
            player.LeftAt = World.Tick;
            player.Brain = settings.SubstituteBrain?.Invoke(player.Faction);
            World.SetController(player.Faction, player.Brain != null ? FactionController.Ai : FactionController.None);
            playersChanged = true;
            SystemMessage(player.Name + " left");
        }

        private void Refuse(int connection, RefuseReason reason)
        {
            waiting.Remove(connection);
            Begin(ServerMessage.Refused);
            writer.Write((uint)reason, 8);
            End(connection, Delivery.Reliable);
            Disconnect?.Invoke(connection);
        }

        /// <summary>Ends the connection of someone who was already playing.</summary>
        private void Dismiss(Player player, RefuseReason reason)
        {
            if (player.Client == null) { return; }
            int connection = player.Client.Connection;
            clients.Remove(connection);
            player.Client = null;
            Refuse(connection, reason);
        }

        private void Join(int connection, ref BitReader r)
        {
            int version = (int)r.Read(16);
            if (version != ProtocolInfo.Version) { Refuse(connection, RefuseReason.WrongVersion); return; }
            string name = CleanName(Wire.ReadString(ref r));
            string token = Wire.ReadString(ref r);
            bool spectate = r.ReadBool();
            if (r.Failed || name.Length == 0 || token.Length < 8) { Refuse(connection, RefuseReason.BadHello); return; }

            if (spectate)
            {
                if (!settings.AllowSpectators) { Refuse(connection, RefuseReason.NoSpectators); return; }
                if (clients.Count >= settings.MaxConnections) { Refuse(connection, RefuseReason.ServerFull); return; }
                waiting.Remove(connection);
                var viewer = new Client { Connection = connection, Player = new Player { Name = name }, BaseHashes = new ulong[World.BaseCount] };
                clients.Add(connection, viewer);
                playersChanged = true;
                SendWelcome(viewer);
                SendClans(viewer);
                return;
            }

            string hash = HashToken(token);
            Player known = null;
            foreach (Player p in players)
            {
                if (p != null && (p.TokenHash == hash || settings.SinglePlayer && p.TokenHash.Length > 0)) { known = p; break; }
            }
            if (known != null) { known.TokenHash = hash; }
            // The same person from a second window or after a dropped line: the new connection wins
            if (known != null) { Dismiss(known, RefuseReason.Replaced); }
            if (clients.Count >= settings.MaxConnections) { Refuse(connection, RefuseReason.ServerFull); return; }

            Player player = known;
            // In an endless world, a defeated player may start over
            bool fresh = known == null || World.Config.Match.Mode == MatchMode.Endless && !IsAlive(known.Faction);
            if (fresh)
            {
                if (IsNameTaken(name, known)) { Refuse(connection, RefuseReason.NameTaken); return; }
                int faction = FreeFaction();
                if (faction != 0)
                {
                    if (known != null) { known.TokenHash = ""; }
                    player = players[faction] = new Player { Faction = faction, Name = name, TokenHash = hash, JoinedAt = World.Tick };
                }
                else if (known == null) { Refuse(connection, RefuseReason.ServerFull); return; }
                else { fresh = false; }
            }

            waiting.Remove(connection);
            player.Brain = null;
            player.Client = new Client { Connection = connection, Player = player, Since = World.Tick, BaseHashes = new ulong[World.BaseCount] };
            clients.Add(connection, player.Client);
            World.SetController(player.Faction, FactionController.Human);
            playersChanged = true;
            SendWelcome(player.Client);
            SendClans(player.Client);
            MatchInfo match = World.GetMatch();
            if (match.IsOver) { player.Client.Important.Add(new SimEvent { Type = SimEventType.MatchEnded, Faction = (ushort)match.Winner, Item = match.WinnerAlliance }); }
            SystemMessage(player.Name + (fresh ? " joined" : " is back"));
        }

        private bool IsNameTaken(string name, Player except)
        {
            foreach (Player p in players)
            {
                // Names of the defeated are free again once they have left
                if (p != null && p != except && p.TokenHash.Length > 0 && (p.Client != null || IsAlive(p.Faction)) &&
                    string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { return true; }
            }
            return false;
        }

        private int FreeFaction()
        {
            for (int f = 1; f <= World.MaxFactionId; f++)
            {
                if (players[f] != null && (players[f].TokenHash.Length > 0 || players[f].Brain != null)) { continue; }
                if (World.TryGetFaction(f, out FactionInfo info) && info.State == FactionState.Alive &&
                    info.Controller != FactionController.Ai) { return f; }
            }
            if (!settings.AllowLateJoin) { return 0; }
            int added = AddFaction();
            if (added != 0 || World.GetMatch().IsOver) { return added; }

            Player gone = LongestAway();
            if (gone == null) { return 0; }
            SystemMessage(gone.Name + " has not been seen for long and lost their place");
            World.RemoveFaction(gone.Faction);
            Vacate(gone.Faction);
            return AddFaction();
        }

        private int AddFaction()
        {
            if (!World.TryAddFaction(FactionController.Human, out int faction)) { return 0; }
            Vacate(faction);
            return faction;
        }

        /// <summary>Clears everything that belonged to the previous owner of a faction id.</summary>
        private void Vacate(int faction)
        {
            Player old = players[faction];
            players[faction] = null;
            if (old != null) { Dismiss(old, RefuseReason.Defeated); }
            ForgetInClans(faction);
            playersChanged = true;
        }

        /// <summary>Whose place a newcomer may take: first visitors who left at once, then whoever is away longest.</summary>
        private Player LongestAway()
        {
            Player best = null;
            bool bestVisitor = false;
            foreach (Player p in players)
            {
                if (p == null || p.TokenHash.Length == 0 || p.Client != null || !IsAlive(p.Faction)) { continue; }
                float away = (World.Tick - p.LeftAt) / (float)World.TickRate;
                bool visitor = p.LeftAt - p.JoinedAt < VisitSeconds * World.TickRate;
                if (away < (visitor ? VisitorAwaySeconds : settings.KeepAbsentHours * 3600f)) { continue; }
                if (best != null && (bestVisitor && !visitor || bestVisitor == visitor && p.LeftAt >= best.LeftAt)) { continue; }
                best = p;
                bestVisitor = visitor;
            }
            return best;
        }

        private static string HashToken(string token)
        {
            using (SHA256 sha = SHA256.Create()) { return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(token))); }
        }

        private static string CleanName(string name)
        {
            string clean = CleanText(name);
            return clean.Length > ProtocolInfo.MaxNameLength ? clean.Substring(0, ProtocolInfo.MaxNameLength).Trim() : clean;
        }

        /// <summary>One line of plain text: no control characters, no invisible or direction-changing ones.</summary>
        private static string CleanText(string text)
        {
            var result = new StringBuilder(text.Length);
            bool space = false;
            foreach (char c in text)
            {
                System.Globalization.UnicodeCategory category = char.GetUnicodeCategory(c);
                if (category == System.Globalization.UnicodeCategory.Format ||
                    category == System.Globalization.UnicodeCategory.PrivateUse) { continue; }
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { space = result.Length > 0; continue; }
                if (space) { result.Append(' '); space = false; }
                result.Append(c);
            }
            return result.ToString();
        }

        private string UniqueName(string name, int faction)
        {
            foreach (Player p in players)
            {
                if (p != null && p.Faction != faction && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { return name + " " + faction; }
            }
            return name;
        }

        // Receiving ----------------------------------------------------------------------------

        public void Receive(int connection, ArraySegment<byte> data)
        {
            if (data.Array == null || data.Count == 0 || data.Count > MaxMessage) { BadMessages++; return; }
            var r = new BitReader(data);
            var type = (ClientMessage)r.Read(8);

            if (!clients.TryGetValue(connection, out Client client))
            {
                if (type == ClientMessage.Hello && waiting.ContainsKey(connection)) { Join(connection, ref r); }
                else { BadMessages++; }
                return;
            }

            switch (type)
            {
                case ClientMessage.Ack:
                    uint tick = r.Read(32);
                    if (!r.Failed) { client.Snapshots.Acknowledge(tick); }
                    break;
                case ClientMessage.Command:
                    if (client.Spectates || client.CommandBudget < 1f) { break; }
                    client.CommandBudget -= 1f;
                    if (Wire.TryReadCommand(ref r, World.Config.MaxUnitsPerCommand, out Command command))
                    {
                        World.Submit(client.Player.Faction, command);
                    }
                    else { BadMessages++; }
                    break;
                case ClientMessage.Chat: ReceiveChat(client, ref r); break;
                case ClientMessage.Clan: ReceiveClan(client, ref r); break;
                default: BadMessages++; break;
            }
        }

        private void ReceiveChat(Client client, ref BitReader r)
        {
            var channel = (ChatChannel)r.Read(2);
            int to = (int)r.ReadVar();
            string text = CleanText(Wire.ReadString(ref r));
            if (r.Failed || channel == ChatChannel.System) { BadMessages++; return; }
            if (text.Length == 0 || client.Spectates || client.ChatBudget < 1f) { return; }
            client.ChatBudget -= 1f;
            Say(client.Player.Faction, channel, text, to);
        }

        /// <summary>Delivers a chat message from a player or an AI.</summary>
        public void Say(int from, ChatChannel channel, string text, int to = 0)
        {
            text = CleanText(text);
            if (text.Length == 0) { return; }
            if (text.Length > ProtocolInfo.MaxChatLength) { text = text.Substring(0, ProtocolInfo.MaxChatLength); }
            foreach (Client client in clients.Values)
            {
                int faction = client.Player.Faction;
                bool hears = channel == ChatChannel.All || faction == from ||
                             channel == ChatChannel.Team && World.AreAllied(from, faction) ||
                             channel == ChatChannel.Private && faction == to;
                if (hears) { SendChat(client, channel, from, text, to); }
            }
            ChatReceived?.Invoke(from, channel, text, to);
        }

        public void SystemMessage(string text)
        {
            foreach (Client client in clients.Values) { SendChat(client, ChatChannel.System, 0, text); }
        }

        private void SendChat(Client client, ChatChannel channel, int from, string text, int to = 0)
        {
            Begin(ServerMessage.Chat);
            writer.Write((uint)channel, 2);
            writer.WriteVar((uint)from);
            if (channel == ChatChannel.Private) { writer.WriteVar((uint)Math.Max(0, to)); }
            Wire.WriteString(writer, text);
            End(client.Connection, Delivery.Reliable);
        }

        // Ticking ------------------------------------------------------------------------------

        /// <summary>Advances the match by one tick and sends everyone their news.</summary>
        public void Step()
        {
            for (int f = 1; f < players.Length; f++) { players[f]?.Brain?.Think(World, f); }
            World.Step();

            CollectEvents();
            UpdateClans();
            if (playersChanged) { playersChanged = false; SendPlayers(); }
            if (World.Tick % World.TickRate == 0) { SendGoal(); }

            int offset = 0;
            dropped.Clear();
            dropped.AddRange(clients.Keys);
            foreach (int connection in dropped)
            {
                // Sending can end a connection
                if (!clients.TryGetValue(connection, out Client client)) { continue; }
                // Clients take turns, so the work is spread evenly over the ticks
                int tick = World.Tick + offset++;
                SendEvents(client);
                if (tick % settings.BaseInterval == 0) { SendBases(client); }
                if (tick % settings.EconomyInterval == 0) { SendEconomy(client); SendWormholes(client); }
                if (tick % settings.SnapshotInterval == 0) { SendSnapshot(client); }
            }
        }

        private void CollectEvents()
        {
            foreach (SimEvent original in World.Events)
            {
                if (original.Type == SimEventType.FactionJoined || original.Type == SimEventType.FactionEliminated) { playersChanged = true; }
                foreach (Client client in clients.Values)
                {
                    SimEvent e = original;
                    if (!World.FilterEvent(client.Viewer, ref e)) { continue; }
                    // The previous owner of this faction id
                    if (e.Type == SimEventType.FactionEliminated && e.Faction == client.Player.Faction && World.Tick <= client.Since + 1) { continue; }
                    if (!Wire.IsEffect(e.Type)) { client.Important.Add(e); }
                    else if (client.Effects.Count < MaxEffectsPerTick) { client.Effects.Add(e); }
                }
            }
        }

        private void SendEvents(Client client)
        {
            SendEventList(client, client.Important, ServerMessage.Events, Delivery.Reliable);
            SendEventList(client, client.Effects, ServerMessage.Effects, Delivery.Unreliable);
        }

        private void SendEventList(Client client, List<SimEvent> events, ServerMessage type, Delivery delivery)
        {
            // An event takes at most 36 bytes, so this many always fit in a packet
            const int perPacket = (ProtocolInfo.MaxPacket - 8) / 36;
            for (int start = 0; start < events.Count; start += perPacket)
            {
                int count = Math.Min(perPacket, events.Count - start);
                Begin(type);
                writer.WriteVar((uint)count);
                for (int i = 0; i < count; i++) { Wire.WriteEvent(writer, quantizer, events[start + i]); }
                End(client.Connection, delivery);
            }
            events.Clear();
        }

        private void SendWelcome(Client client)
        {
            Begin(ServerMessage.Welcome);
            writer.Write(ProtocolInfo.Version, 16);
            writer.WriteVar((uint)client.Player.Faction);
            Wire.WriteFloat(writer, World.MapHalfSize);
            writer.Write((uint)World.TickRate, 8);
            writer.Write((uint)World.Config.Match.Mode, 2);
            writer.WriteVar((uint)World.AsteroidCount);
            for (int i = 0; i < World.AsteroidCount; i++)
            {
                Asteroid asteroid = World.GetAsteroid(i);
                Wire.WritePosition(writer, quantizer, asteroid.Position);
                Wire.WriteFloat(writer, asteroid.Radius);
            }
            writer.WriteVar((uint)World.BaseCount);
            for (int i = 0; i < World.BaseCount; i++)
            {
                World.TryGetBase(World.ServerView, i, out BaseInfo info);
                Wire.WritePosition(writer, quantizer, info.Position);
                writer.Write((uint)info.Kind, 3);
            }
            End(client.Connection, Delivery.Reliable);
        }

        private void SendPlayers()
        {
            Begin(ServerMessage.Players);
            int countAt = 0;
            for (int f = 1; f < players.Length; f++) { if (IsInPlay(f)) { countAt++; } }
            writer.WriteVar((uint)countAt);
            for (int f = 1; f < players.Length; f++)
            {
                if (!IsInPlay(f)) { continue; }
                World.TryGetFaction(f, out FactionInfo info);
                writer.WriteVar((uint)f);
                writer.Write((uint)info.Controller, 2);
                writer.Write((uint)info.State, 2);
                writer.WriteVar((uint)World.GetAlliance(f));
                writer.WriteBool(IsConnected(f));
                Wire.WriteString(writer, NameOf(f));
            }
            ArraySegment<byte> data = writer.Finish();
            foreach (Client client in clients.Values) { Send(client.Connection, data, Delivery.Reliable); }
        }

        private void SendGoal()
        {
            MatchInfo match = World.GetMatch();
            if (match.Mode != MatchMode.Domination || match.DominationLeader == 0 && goalLeader == 0) { return; }
            goalLeader = match.DominationLeader;
            Begin(ServerMessage.Goal);
            writer.WriteVar((uint)goalLeader);
            writer.WriteVar((uint)Math.Ceiling(match.DominationSecondsLeft));
            ArraySegment<byte> data = writer.Finish();
            foreach (Client client in clients.Values.ToArray()) { Send(client.Connection, data, Delivery.Reliable); }
        }

        private bool IsInPlay(int faction) => World.TryGetFaction(faction, out FactionInfo info) && info.State != FactionState.Unused;

        private void SendBases(Client client)
        {
            int faction = client.Viewer, changed = 0;
            Begin(ServerMessage.Bases);
            // The count comes first, so collect the changed bases before writing it
            baseWriter.Reset();
            changedBases.Clear();
            for (int i = 0; i < World.BaseCount; i++)
            {
                LoadBase(faction, i);
                baseWriter.Reset();
                baseView.Write(baseWriter, quantizer);
                ulong hash = Hash(baseWriter.Finish());
                if (client.BaseHashes[i] == hash) { continue; }
                client.BaseHashes[i] = hash;
                changedBases.Add(i);
                changed++;
            }
            if (changed == 0) { return; }
            writer.WriteVar((uint)changed);
            foreach (int i in changedBases)
            {
                LoadBase(faction, i);
                baseView.Write(writer, quantizer);
            }
            End(client.Connection, Delivery.Reliable);
        }

        private readonly List<int> changedBases = new List<int>();

        private void LoadBase(int faction, int index)
        {
            World.TryGetBase(faction, index, out baseView.Info);
            Array.Clear(baseView.Turrets, 0, baseView.Turrets.Length);
            for (int slot = 0; slot < World.TurretSlots; slot++)
            {
                World.TryGetTurret(faction, index, slot, out baseView.Turrets[slot]);
            }
            World.GetProductionQueue(faction, index, baseView.Queue);
        }

        private void SendEconomy(Client client)
        {
            if (!World.TryGetFaction(client.Player.Faction, out FactionInfo info)) { return; }
            Begin(ServerMessage.Economy);
            Wire.WriteFaction(writer, info);
            ArraySegment<byte> data = writer.Finish();
            ulong hash = Hash(data);
            if (hash == client.EconomyHash) { return; }
            client.EconomyHash = hash;
            Send(client.Connection, data, Delivery.Reliable);
        }

        private void SendWormholes(Client client)
        {
            Begin(ServerMessage.Wormholes);
            for (int i = 0; i < World.MaxWormholes; i++)
            {
                if (!World.TryGetWormhole(client.Viewer, i, out WormholeInfo hole)) { continue; }
                writer.WriteBool(true);
                writer.Write((uint)i, 6);
                writer.WriteVar((uint)hole.Faction);
                writer.WriteVar((uint)hole.EndTick);
                writer.WriteBool(hole.SeesNear);
                if (hole.SeesNear) { Wire.WritePosition(writer, quantizer, hole.Near); }
                writer.WriteBool(hole.SeesFar);
                if (hole.SeesFar) { Wire.WritePosition(writer, quantizer, hole.Far); }
            }
            writer.WriteBool(false);
            ArraySegment<byte> data = writer.Finish();
            // Nothing yet, nothing to tell
            ulong hash = data.Count <= 2 ? 0UL : Hash(data);
            if (hash == client.WormholeHash) { return; }
            client.WormholeHash = hash;
            Send(client.Connection, data, Delivery.Reliable);
        }

        private void SendSnapshot(Client client)
        {
            int faction = client.Viewer;
            float half = World.MapHalfSize;
            int count = World.QueryUnits(faction, new Rect2(new Vec2(-half, -half), new Vec2(half, half)), unitBuffer);
            visible.Clear();
            for (int i = 0; i < count; i++)
            {
                if (World.TryGetUnit(faction, unitBuffer[i], out UnitInfo unit)) { visible.Add(ToState(unit)); }
            }
            ArraySegment<byte> data = client.Snapshots.Encode((uint)World.Tick, visible);
            int connection = client.Connection;
            Fragments.Send(++client.Sequence, data, packet, part => Send(connection, part, Delivery.Unreliable));
        }

        private EntityState ToState(in UnitInfo u) => new EntityState
        {
            Id = u.Id.Value,
            Kind = (byte)u.Type,
            Owner = (ushort)u.Faction,
            X = quantizer.Position(u.Position.X),
            Z = quantizer.Position(u.Position.Z),
            Heading = Quantizer.Angle(MathF.Atan2(u.Facing.X, u.Facing.Z)),
            Hp = Quantizer.Fraction(u.Hp / u.MaxHp),
            Flags = UnitBits.Flags(u),
            Extra = UnitBits.Extra(World.Data.Units[(int)u.Type], u)
        };

        private void Begin(ServerMessage type)
        {
            writer.Reset();
            writer.Write((uint)type, 8);
        }

        private void End(int connection, Delivery delivery) => Send(connection, writer.Finish(), delivery);

        private void Send(int connection, ArraySegment<byte> data, Delivery delivery)
        {
            BytesSent += data.Count;
            send(connection, data, delivery);
        }

        private static ulong Hash(ArraySegment<byte> data)
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < data.Count; i++) { hash = (hash ^ data.Array[data.Offset + i]) * 1099511628211UL; }
            return hash;
        }

        // Saving -------------------------------------------------------------------------------

        /// <summary>The world plus who owns what in it.</summary>
        public byte[] Save()
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(SaveMagic);
                w.Write(SaveVersion);
                int count = 0;
                foreach (Player p in players) { if (p != null) { count++; } }
                w.Write(count);
                foreach (Player p in players)
                {
                    if (p == null) { continue; }
                    w.Write(p.Faction);
                    w.Write(p.Name);
                    w.Write(p.TokenHash);
                    w.Write(p.Brain != null);
                    w.Write(p.JoinedAt);
                    w.Write(p.Client != null ? World.Tick : p.LeftAt);
                }
                SaveClans(w);
                byte[] world = World.Save();
                w.Write(world.Length);
                w.Write(world);
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Restores a saved match. Players get their factions back when they connect again.</summary>
        /// <param name="brains">Creates the AI for factions that had one, or that wait for their player.</param>
        public static bool TryLoad(byte[] data, WorldConfig config, Action<int, ArraySegment<byte>, Delivery> send,
            Settings settings, Func<int, IBrain> brains, out ServerGame game)
        {
            game = null;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data)))
                {
                    if (r.ReadUInt32() != SaveMagic) { return false; }
                    int version = r.ReadInt32();
                    if (version < 2 || version > SaveVersion) { return false; }
                    int count = r.ReadInt32();
                    if (count < 0 || count > 4096) { return false; }
                    var loaded = new List<(Player Player, bool Ai)>();
                    for (int i = 0; i < count; i++)
                    {
                        var player = new Player { Faction = r.ReadInt32(), Name = r.ReadString(), TokenHash = r.ReadString() };
                        bool ai = r.ReadBoolean();
                        if (version >= 3) { player.JoinedAt = r.ReadInt32(); player.LeftAt = r.ReadInt32(); }
                        loaded.Add((player, ai));
                    }
                    List<Clan> savedClans = ReadClans(r, out int nextClan);
                    int length = r.ReadInt32();
                    if (length < 0 || length > data.Length) { return false; }
                    if (!World.TryLoad(r.ReadBytes(length), config, out World world, out _)) { return false; }

                    var result = new ServerGame(world, send, settings);
                    foreach ((Player player, bool _) in loaded)
                    {
                        if (player.Faction < 1 || player.Faction >= result.players.Length) { return false; }
                        result.players[player.Faction] = player;
                        bool alive = world.TryGetFaction(player.Faction, out FactionInfo info) && info.State == FactionState.Alive;
                        if (!alive) { continue; }
                        if (brains != null) { player.Brain = brains(player.Faction); }
                        world.SetController(player.Faction, player.Brain != null ? FactionController.Ai : FactionController.None);
                    }
                    result.RestoreClans(savedClans, nextClan);
                    game = result;
                    return true;
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException)
            {
                return false;
            }
        }
    }
}
