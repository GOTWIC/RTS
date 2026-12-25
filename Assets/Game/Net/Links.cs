using System;
using System.Collections.Concurrent;
using kcp2k;
using Rts.Session;

namespace Rts.Net
{
    /// <summary>The client's end of a connection, over the network or to a server in the same process.</summary>
    public interface ILink : IDisposable
    {
        bool IsConnected { get; }
        /// <summary>Why the link ended, or null.</summary>
        string Error { get; }
        event Action Connected;
        event Action Disconnected;
        event Action<ArraySegment<byte>> Received;
        void Send(ArraySegment<byte> data, Delivery delivery);
        /// <summary>Delivers what has arrived. Call once per frame.</summary>
        void Poll();
    }

    internal static class Kcp
    {
        public static KcpConfig Config() => new KcpConfig(
            DualMode: true, NoDelay: true, Interval: 10, FastResend: 2, CongestionWindow: false,
            SendWindowSize: 4096, ReceiveWindowSize: 4096, Timeout: 12000, Mtu: 1200);

        public static KcpChannel Channel(Delivery delivery) => delivery == Delivery.Reliable ? KcpChannel.Reliable : KcpChannel.Unreliable;
    }

    public sealed class NetworkLink : ILink
    {
        private readonly KcpClient client;
        private bool ended, told;

        public bool IsConnected { get; private set; }
        public string Error { get; private set; }
        public event Action Connected;
        public event Action Disconnected;
        public event Action<ArraySegment<byte>> Received;

        public NetworkLink(string address, ushort port)
        {
            KcpLog.Quiet();
            client = new KcpClient(
                () => { IsConnected = true; Connected?.Invoke(); },
                (data, _) => Received?.Invoke(data),
                End,
                (code, reason) => Error = Describe(code),
                Kcp.Config());
            client.Connect(address, port);
        }

        public void Send(ArraySegment<byte> data, Delivery delivery)
        {
            if (IsConnected) { client.Send(data, Kcp.Channel(delivery)); }
        }

        public void Poll()
        {
            if (!ended) { client.Tick(); }
            // Always from here: a wrong address already fails while this link is being created, before anyone listens
            if (ended && !told) { told = true; Disconnected?.Invoke(); }
        }

        public void Dispose()
        {
            if (ended) { return; }
            client.Disconnect();
            End();
        }

        private void End()
        {
            if (ended) { return; }
            ended = true;
            IsConnected = false;
            Error = Error ?? "The connection to the server was closed.";
        }

        private static string Describe(ErrorCode code)
        {
            switch (code)
            {
                case ErrorCode.DnsResolve: return "This address was not found.";
                case ErrorCode.Timeout: return "The server does not answer.";
                case ErrorCode.Congestion: return "The connection is too slow for this match.";
                default: return "The connection to the server was lost.";
            }
        }
    }

    /// <summary>Connects a client to a server on another thread of the same process.</summary>
    internal sealed class LocalLink : ILink
    {
        public readonly ConcurrentQueue<byte[]> ToServer = new ConcurrentQueue<byte[]>();
        public readonly ConcurrentQueue<byte[]> ToClient = new ConcurrentQueue<byte[]>();
        public volatile bool Closed;
        private bool started, ended;

        public bool IsConnected => started && !Closed;
        public string Error { get; set; }
        public event Action Connected;
        public event Action Disconnected;
        public event Action<ArraySegment<byte>> Received;

        public void Send(ArraySegment<byte> data, Delivery delivery) => ToServer.Enqueue(data.ToArray());

        public void Poll()
        {
            if (!started) { started = true; Connected?.Invoke(); }
            while (ToClient.TryDequeue(out byte[] data)) { Received?.Invoke(new ArraySegment<byte>(data)); }
            if (Closed && !ended) { ended = true; Disconnected?.Invoke(); }
        }

        public void Dispose() => Closed = true;
    }
}
