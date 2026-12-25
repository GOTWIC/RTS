using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Rts.Session;

namespace Rts.Net
{
    /// <summary>A server that answered a search on the local network.</summary>
    public sealed class FoundServer
    {
        public ulong Id;
        public string Address, Name;
        public ushort Port;
        public int Players, Slots, Bases;
        /// <summary>False if it runs another version of the game.</summary>
        public bool Matches;
        internal double SeenAt;
    }

    /// <summary>
    /// How games find servers on the local network: the game asks by broadcast, every server answers directly.
    /// Questions are padded to be longer than any answer, so a server can't be used to flood somebody else.
    /// </summary>
    internal static class Discovery
    {
        public const int Port = 47811, QuestionSize = 160;
        public const int MaxName = 40;
        private static readonly byte[] Ask = Encoding.ASCII.GetBytes("RTSFIND1"), Tell = Encoding.ASCII.GetBytes("RTSHERE1");

        public static byte[] Question(ulong nonce)
        {
            var data = new byte[QuestionSize];
            Ask.CopyTo(data, 0);
            Put(data, 8, nonce, 8);
            return data;
        }

        public static bool IsQuestion(byte[] data, int length, out ulong nonce)
        {
            nonce = 0;
            if (length != QuestionSize || !Starts(data, Ask)) { return false; }
            nonce = Get(data, 8, 8);
            return true;
        }

        public static byte[] Answer(ulong nonce, FoundServer server)
        {
            string name = Clean(server.Name);
            byte[] text = Encoding.UTF8.GetBytes(name);
            while (text.Length > QuestionSize - 40) { name = name.Substring(0, name.Length - 1); text = Encoding.UTF8.GetBytes(name); }
            var data = new byte[33 + text.Length];
            Tell.CopyTo(data, 0);
            Put(data, 8, nonce, 8);
            Put(data, 16, server.Id, 8);
            Put(data, 24, (ulong)ProtocolInfo.Version, 2);
            Put(data, 26, server.Port, 2);
            Put(data, 28, (ulong)Math.Min(server.Players, 255), 1);
            Put(data, 29, (ulong)Math.Min(server.Slots, 255), 1);
            Put(data, 30, (ulong)Math.Min(server.Bases, 65535), 2);
            data[32] = (byte)text.Length;
            text.CopyTo(data, 33);
            return data;
        }

        public static bool TryReadAnswer(byte[] data, int length, ulong nonce, out FoundServer server)
        {
            server = null;
            if (length < 33 || !Starts(data, Tell) || Get(data, 8, 8) != nonce || length != 33 + data[32]) { return false; }
            server = new FoundServer
            {
                Id = Get(data, 16, 8), Matches = Get(data, 24, 2) == (ulong)ProtocolInfo.Version, Port = (ushort)Get(data, 26, 2),
                Players = data[28], Slots = data[29], Bases = (int)Get(data, 30, 2), Name = Clean(Encoding.UTF8.GetString(data, 33, data[32]))
            };
            return server.Port != 0;
        }

        private static string Clean(string name)
        {
            var text = new StringBuilder();
            foreach (char c in name ?? "") { if (!char.IsControl(c) && !char.IsSurrogate(c) && text.Length < MaxName) { text.Append(c); } }
            string clean = text.ToString().Trim();
            return clean.Length > 0 ? clean : "Unnamed server";
        }

        private static bool Starts(byte[] data, byte[] with)
        {
            for (int i = 0; i < with.Length; i++) { if (data[i] != with[i]) { return false; } }
            return true;
        }

        private static void Put(byte[] data, int at, ulong value, int bytes) { for (int i = 0; i < bytes; i++) { data[at + i] = (byte)(value >> (8 * i)); } }
        private static ulong Get(byte[] data, int at, int bytes) { ulong v = 0; for (int i = 0; i < bytes; i++) { v |= (ulong)data[at + i] << (8 * i); } return v; }

        /// <summary>Windows reports an unreachable receiver as an error of the next read, which is not one.</summary>
        public static int Read(Socket socket, byte[] buffer, ref EndPoint from)
        {
            try { return socket.Available > 0 ? socket.ReceiveFrom(buffer, ref from) : -1; }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset || e.SocketErrorCode == SocketError.MessageSize) { return 0; }
            catch (SocketException) { return -1; }
        }
    }

    /// <summary>Makes a server show up in searches. Lives on the server thread.</summary>
    internal sealed class DiscoveryResponder : IDisposable
    {
        private readonly Socket socket;
        private readonly byte[] buffer = new byte[Discovery.QuestionSize + 1];
        private EndPoint from = new IPEndPoint(IPAddress.Any, 0);

        public DiscoveryResponder()
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                // Several servers on one machine share the port; a broadcast reaches all of them
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.Bind(new IPEndPoint(IPAddress.Any, Discovery.Port));
            }
            catch { socket.Dispose(); throw; }
        }

        public void Update(FoundServer about)
        {
            for (int i = 0; i < 8; i++)
            {
                int length = Discovery.Read(socket, buffer, ref from);
                if (length < 0) { return; }
                if (!Discovery.IsQuestion(buffer, length, out ulong nonce)) { continue; }
                try { socket.SendTo(Discovery.Answer(nonce, about), from); }
                catch (SocketException) { }
            }
        }

        public void Dispose() => socket.Dispose();
    }

    /// <summary>Looks for servers on the local network. Call <see cref="Update"/> regularly while the list is on screen.</summary>
    public sealed class ServerSearch : IDisposable
    {
        private const double AskEvery = 2, ForgetAfter = 6.5;

        private readonly Socket socket;
        private readonly byte[] buffer = new byte[512];
        private readonly byte[] question;
        private readonly ulong nonce;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly List<FoundServer> found = new List<FoundServer>();
        private readonly List<IPEndPoint> targets = new List<IPEndPoint>();
        private double askAt;
        private EndPoint from = new IPEndPoint(IPAddress.Any, 0);

        public IReadOnlyList<FoundServer> Found => found;

        public ServerSearch()
        {
            nonce = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
            question = Discovery.Question(nonce);
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { EnableBroadcast = true, Blocking = false };
            socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            targets.Add(new IPEndPoint(IPAddress.Loopback, Discovery.Port));
            targets.Add(new IPEndPoint(IPAddress.Broadcast, Discovery.Port));
            // The general broadcast only leaves through one network card
            try
            {
                foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) { continue; }
                    foreach (UnicastIPAddressInformation own in card.GetIPProperties().UnicastAddresses)
                    {
                        if (own.Address.AddressFamily != AddressFamily.InterNetwork || own.IPv4Mask == null) { continue; }
                        byte[] address = own.Address.GetAddressBytes(), mask = own.IPv4Mask.GetAddressBytes();
                        if (mask[0] == 0) { continue; }
                        for (int i = 0; i < 4; i++) { address[i] |= (byte)~mask[i]; }
                        var target = new IPEndPoint(new IPAddress(address), Discovery.Port);
                        if (!targets.Contains(target)) { targets.Add(target); }
                    }
                }
            }
            catch (Exception e) when (e is NetworkInformationException || e is NotImplementedException || e is NotSupportedException) { }
        }

        /// <returns>True if the list changed.</returns>
        public bool Update()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (now >= askAt)
            {
                askAt = now + AskEvery;
                foreach (IPEndPoint target in targets)
                {
                    try { socket.SendTo(question, target); }
                    catch (SocketException) { }
                }
            }
            bool changed = found.RemoveAll(s => now - s.SeenAt > ForgetAfter) > 0;
            for (int i = 0; i < 64; i++)
            {
                int length = Discovery.Read(socket, buffer, ref from);
                if (length < 0) { break; }
                if (!Discovery.TryReadAnswer(buffer, length, nonce, out FoundServer server)) { continue; }
                server.Address = ((IPEndPoint)from).Address.ToString();
                server.SeenAt = now;
                int known = found.FindIndex(s => s.Id == server.Id);
                if (known < 0)
                {
                    if (found.Count >= 50) { continue; }
                    found.Add(server);
                    changed = true;
                    continue;
                }
                // The same server can answer through several network cards. The first address stays
                FoundServer old = found[known];
                server.Address = old.Address;
                changed |= old.Players != server.Players || old.Slots != server.Slots || old.Bases != server.Bases || old.Name != server.Name;
                found[known] = server;
            }
            return changed;
        }

        public void Dispose() => socket.Dispose();
    }
}
