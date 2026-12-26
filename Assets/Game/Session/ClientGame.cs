using System;
using System.Collections.Generic;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    /// <summary>What everyone may know about a player.</summary>
    public struct PlayerInfo
    {
        public int Faction;
        public string Name;
        public FactionController Controller;
        public FactionState State;
        public int Alliance;
        public bool Connected;
    }

    public sealed class ClanInfo
    {
        /// <summary>Same as the alliance of its members.</summary>
        public int Id;
        public string Name, Tag;
        /// <summary>Faction id.</summary>
        public int Leader;
        /// <summary>Anyone may join without asking.</summary>
        public bool Open;
        public bool InvitedMe;
        /// <summary>The player asked to join and has no answer yet.</summary>
        public bool AskedByMe;
        public int[] Members = Array.Empty<int>();
        /// <summary>Who asks to join. Only filled in for the leader.</summary>
        public int[] Requests = Array.Empty<int>();
    }

    public struct ChatMessage
    {
        public ChatChannel Channel;
        /// <summary>0 for the server.</summary>
        public int From;
        /// <summary>Private messages: the reader.</summary>
        public int To;
        public string Text;
    }

    /// <summary>
    /// The player's side of a match: turns server messages into state that the view draws, and player input
    /// into messages. Knows nothing about Unity or about how bytes travel.
    /// </summary>
    public sealed class ClientGame
    {
        /// <summary>Unit state at one server tick.</summary>
        public sealed class Frame
        {
            public uint Tick;
            /// <summary>Sorted by id.</summary>
            public readonly List<EntityState> Units = new List<EntityState>();
        }

        // Three frames are enough to interpolate while one packet is missing
        private const int FrameHistory = 8;

        private readonly Action<ArraySegment<byte>, Delivery> send;
        private readonly BitWriter writer = new BitWriter();
        private readonly SnapshotDecoder decoder = new SnapshotDecoder();
        private readonly FragmentAssembler assembler = new FragmentAssembler();
        private readonly List<Frame> frames = new List<Frame>();
        private readonly Stack<Frame> spareFrames = new Stack<Frame>();
        private Quantizer quantizer = new Quantizer(2400);

        public bool IsReady { get; private set; }
        public RefuseReason Refused { get; private set; }
        /// <summary>0 while spectating.</summary>
        public int Faction { get; private set; }
        public bool IsSpectating => IsReady && Faction == 0;
        public float MapHalfSize { get; private set; } = 3600;
        public int TickRate { get; private set; } = 20;
        public MatchMode Mode { get; private set; }
        public Asteroid[] Asteroids { get; private set; } = Array.Empty<Asteroid>();
        public BaseView[] Bases { get; private set; } = Array.Empty<BaseView>();
        public FactionInfo Economy { get; private set; }
        /// <summary>Open wormholes of which the player sees at least one end.</summary>
        public List<WormholeInfo> Wormholes { get; } = new List<WormholeInfo>();
        public Quantizer Quantizer => quantizer;
        public Dictionary<int, PlayerInfo> Players { get; } = new Dictionary<int, PlayerInfo>();

        public Dictionary<int, ClanInfo> Clans { get; } = new Dictionary<int, ClanInfo>();
        public int MaxClanSize { get; private set; }
        /// <summary>The player's own clan, or null.</summary>
        public ClanInfo MyClan => ClanOf(Faction);

        /// <summary>Oldest first. The view interpolates between them.</summary>
        public IReadOnlyList<Frame> Frames => frames;

        public event Action Ready;
        public event Action<Frame> FrameArrived;
        public event Action<int> BaseChanged;
        public event Action EconomyChanged;
        public event Action PlayersChanged;
        public event Action<SimEvent> EventArrived;
        public event Action<ChatMessage> ChatArrived;
        /// <summary>Domination: who holds enough bases to win, or 0, and the seconds until they do.</summary>
        public int GoalLeader { get; private set; }
        public int GoalSeconds { get; private set; }
        /// <summary>How the match ended, or null while it runs.</summary>
        public SimEvent? Ended { get; private set; }
        public event Action ClansChanged;
        public event Action<ClanResult> ClanRefused;

        /// <summary>Messages that could not be read. Stays 0 unless there is a bug or a hostile server.</summary>
        public int BadMessages { get; private set; }

        public ClientGame(Action<ArraySegment<byte>, Delivery> send) { this.send = send; }

        public bool AreAllied(int a, int b)
        {
            if (a == b) { return true; }
            return Players.TryGetValue(a, out PlayerInfo first) && Players.TryGetValue(b, out PlayerInfo second) &&
                   first.Alliance != 0 && first.Alliance == second.Alliance;
        }

        public ClanInfo ClanOf(int faction) =>
            faction != 0 && Players.TryGetValue(faction, out PlayerInfo player) && Clans.TryGetValue(player.Alliance, out ClanInfo clan) ? clan : null;

        // Sending ------------------------------------------------------------------------------

        /// <param name="token">Secret that lets a returning player take their bases back.</param>
        /// <param name="spectate">Watch the whole map without playing, if the server allows it.</param>
        public void SendHello(string name, string token, bool spectate = false)
        {
            Begin(ClientMessage.Hello);
            writer.Write(ProtocolInfo.Version, 16);
            Wire.WriteString(writer, name);
            Wire.WriteString(writer, token);
            writer.WriteBool(spectate);
            End(Delivery.Reliable);
        }

        public void SendCommand(in Command command)
        {
            Begin(ClientMessage.Command);
            Wire.WriteCommand(writer, command);
            End(Delivery.Reliable);
        }

        public void SendChat(ChatChannel channel, string text, int toFaction = 0)
        {
            Begin(ClientMessage.Chat);
            writer.Write((uint)channel, 2);
            writer.WriteVar((uint)toFaction);
            Wire.WriteString(writer, text);
            End(Delivery.Reliable);
        }

        /// <param name="target">A clan or a player, see <see cref="ClanAction"/>.</param>
        public void SendClan(ClanAction action, int target = 0, string name = "", string tag = "")
        {
            Begin(ClientMessage.Clan);
            writer.Write((uint)action, 4);
            writer.WriteVar((uint)target);
            Wire.WriteString(writer, name);
            Wire.WriteString(writer, tag);
            End(Delivery.Reliable);
        }

        private void Begin(ClientMessage type)
        {
            writer.Reset();
            writer.Write((uint)type, 8);
        }

        private void End(Delivery delivery) => send(writer.Finish(), delivery);

        // Receiving ----------------------------------------------------------------------------

        public void Receive(ArraySegment<byte> data)
        {
            if (data.Array == null || data.Count == 0) { BadMessages++; return; }

            var type = (ServerMessage)data.Array[data.Offset];
            if (type == ServerMessage.Snapshot) { ReadSnapshot(data); return; }

            var r = new BitReader(data);
            r.Read(8);
            bool ok;
            switch (type)
            {
                case ServerMessage.Welcome: ok = ReadWelcome(ref r); break;
                case ServerMessage.Refused: Refused = (RefuseReason)r.Read(8); ok = !r.Failed; break;
                case ServerMessage.Bases: ok = ReadBases(ref r); break;
                case ServerMessage.Economy: ok = ReadEconomy(ref r); break;
                case ServerMessage.Events:
                case ServerMessage.Effects: ok = ReadEvents(ref r); break;
                case ServerMessage.Players: ok = ReadPlayers(ref r); break;
                case ServerMessage.Chat: ok = ReadChat(ref r); break;
                case ServerMessage.Goal:
                    int leader = (int)r.ReadVar(), seconds = (int)r.ReadVar();
                    ok = !r.Failed;
                    if (ok) { GoalLeader = leader; GoalSeconds = seconds; }
                    break;
                case ServerMessage.Wormholes: ok = ReadWormholes(ref r); break;
                case ServerMessage.Clans: ok = ReadClans(ref r); break;
                case ServerMessage.ClanRefused:
                    var result = (ClanResult)r.Read(8);
                    ok = !r.Failed;
                    if (ok) { ClanRefused?.Invoke(result); }
                    break;
                default: ok = false; break;
            }
            if (!ok) { BadMessages++; }
        }

        private bool ReadWelcome(ref BitReader r)
        {
            // There is only one per match. Everything the view built rests on the first
            if (IsReady) { return false; }
            int version = (int)r.Read(16);
            int faction = (int)r.ReadVar();
            float half = Wire.ReadFloat(ref r);
            int tickRate = (int)r.Read(8);
            var mode = (MatchMode)r.Read(2);
            if (r.Failed || version != ProtocolInfo.Version || !(half > 0f && half < 1e6f) || tickRate == 0) { return false; }
            var q = new Quantizer(half);

            uint asteroidCount = r.ReadVar();
            if (r.Failed || asteroidCount * 64L > r.BitsLeft) { return false; }
            var asteroids = new Asteroid[asteroidCount];
            for (int i = 0; i < asteroids.Length; i++) { asteroids[i] = new Asteroid(Wire.ReadPosition(ref r, q), Wire.ReadFloat(ref r)); }

            uint baseCount = r.ReadVar();
            if (r.Failed || baseCount * 32L > r.BitsLeft) { return false; }
            var bases = new BaseView[baseCount];
            for (int i = 0; i < bases.Length; i++)
            {
                bases[i] = new BaseView();
                bases[i].Info.Index = i;
                bases[i].Info.Id = EntityId.ForBase(i);
                bases[i].Info.Position = Wire.ReadPosition(ref r, q);
                bases[i].Info.Kind = (BaseKind)Math.Min(r.Read(3), World.BaseKindCount - 1);
            }
            if (r.Failed) { return false; }

            quantizer = q;
            Faction = faction;
            MapHalfSize = half;
            TickRate = tickRate;
            Mode = mode;
            Asteroids = asteroids;
            Bases = bases;
            IsReady = true;
            Ready?.Invoke();
            return true;
        }

        private void ReadSnapshot(ArraySegment<byte> packet)
        {
            // Unreliable packets can overtake the welcome
            if (!IsReady || !assembler.TryAdd(packet, out ArraySegment<byte> data)) { return; }
            if (!decoder.TryDecode(data)) { return; }

            writer.Reset();
            writer.Write((uint)ClientMessage.Ack, 8);
            writer.Write(decoder.Tick, 32);
            End(Delivery.Unreliable);

            if (frames.Count == FrameHistory)
            {
                spareFrames.Push(frames[0]);
                frames.RemoveAt(0);
            }
            Frame frame = spareFrames.Count > 0 ? spareFrames.Pop() : new Frame();
            frame.Tick = decoder.Tick;
            frame.Units.Clear();
            frame.Units.AddRange(decoder.Entities);
            frames.Add(frame);
            FrameArrived?.Invoke(frame);
        }

        private bool ReadBases(ref BitReader r)
        {
            uint count = r.ReadVar();
            for (uint i = 0; i < count; i++)
            {
                if (!BaseView.TryRead(ref r, quantizer, Bases, out int index)) { return false; }
                BaseChanged?.Invoke(index);
            }
            return !r.Failed;
        }

        private bool ReadEconomy(ref BitReader r)
        {
            FactionInfo info = Wire.ReadFaction(ref r);
            if (r.Failed) { return false; }
            Economy = info;
            EconomyChanged?.Invoke();
            return true;
        }

        private bool ReadWormholes(ref BitReader r)
        {
            Wormholes.Clear();
            while (r.ReadBool())
            {
                var hole = new WormholeInfo { Index = (int)r.Read(6), Faction = (int)r.ReadVar(), EndTick = (int)r.ReadVar() };
                hole.SeesNear = r.ReadBool();
                if (hole.SeesNear) { hole.Near = Wire.ReadPosition(ref r, quantizer); }
                hole.SeesFar = r.ReadBool();
                if (hole.SeesFar) { hole.Far = Wire.ReadPosition(ref r, quantizer); }
                if (r.Failed) { return false; }
                Wormholes.Add(hole);
            }
            return !r.Failed;
        }

        private bool ReadEvents(ref BitReader r)
        {
            uint count = r.ReadVar();
            for (uint i = 0; i < count; i++)
            {
                SimEvent e = Wire.ReadEvent(ref r, quantizer);
                if (r.Failed) { return false; }
                if (e.Type == SimEventType.MatchEnded) { Ended = e; }
                EventArrived?.Invoke(e);
            }
            return !r.Failed;
        }

        private bool ReadPlayers(ref BitReader r)
        {
            uint count = r.ReadVar();
            for (uint i = 0; i < count; i++)
            {
                var p = new PlayerInfo
                {
                    Faction = (int)r.ReadVar(),
                    Controller = (FactionController)r.Read(2),
                    State = (FactionState)r.Read(2),
                    Alliance = (int)r.ReadVar(),
                    Connected = r.ReadBool(),
                    Name = Wire.ReadString(ref r)
                };
                if (r.Failed) { return false; }
                Players[p.Faction] = p;
            }
            if (r.Failed) { return false; }
            PlayersChanged?.Invoke();
            return true;
        }

        private bool ReadClans(ref BitReader r)
        {
            int limit = (int)r.ReadVar();
            uint count = r.ReadVar();
            var read = new List<ClanInfo>();
            for (uint i = 0; i < count; i++)
            {
                var clan = new ClanInfo
                {
                    Id = (int)r.ReadVar(), Name = Wire.ReadString(ref r), Tag = Wire.ReadString(ref r), Leader = (int)r.ReadVar(), Open = r.ReadBool(),
                    InvitedMe = r.ReadBool(), AskedByMe = r.ReadBool(), Members = ReadFactions(ref r), Requests = ReadFactions(ref r)
                };
                if (r.Failed || clan.Members == null || clan.Requests == null) { return false; }
                read.Add(clan);
            }
            if (r.Failed) { return false; }
            MaxClanSize = limit;
            Clans.Clear();
            foreach (ClanInfo clan in read) { Clans[clan.Id] = clan; }
            ClansChanged?.Invoke();
            return true;
        }

        private static int[] ReadFactions(ref BitReader r)
        {
            uint count = r.ReadVar();
            // More entries than bits can't be true; reading them would only waste memory
            if (r.Failed || count > r.BitsLeft) { return null; }
            var factions = new int[count];
            for (int i = 0; i < factions.Length; i++) { factions[i] = (int)r.ReadVar(); }
            return factions;
        }

        private bool ReadChat(ref BitReader r)
        {
            var message = new ChatMessage
            {
                Channel = (ChatChannel)r.Read(2), From = (int)r.ReadVar()
            };
            if (message.Channel == ChatChannel.Private) { message.To = (int)r.ReadVar(); }
            message.Text = Wire.ReadString(ref r);
            if (r.Failed) { return false; }
            ChatArrived?.Invoke(message);
            return true;
        }
    }
}
