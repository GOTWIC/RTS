using System;
using System.Diagnostics;
using System.Net;
using kcp2k;

namespace Rts.Net
{
    /// <summary>
    /// The UDP server with a doorman. The library builds a connection with large buffers for every packet from an
    /// unknown address; here only a real hello gets that far, and only so many per second.
    /// </summary>
    internal sealed class GuardedServer : KcpServer
    {
        private const int PacketsPerTick = 8192;
        private const float NewPerSecond = 40f, NewBurst = 120f;

        private readonly int maxConnections;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private double before;
        private float allowance = NewBurst;
        private int packets;

        public GuardedServer(Action<int, IPEndPoint> connected, Action<int, ArraySegment<byte>, KcpChannel> data, Action<int> disconnected,
            Action<int, ErrorCode, string> error, KcpConfig config, int maxConnections) : base(connected, data, disconnected, error, config)
        {
            this.maxConnections = maxConnections;
        }

        public override void TickIncoming()
        {
            double now = clock.Elapsed.TotalSeconds;
            allowance = Math.Min(NewBurst, allowance + (float)(now - before) * NewPerSecond);
            before = now;
            packets = 0;
            base.TickIncoming();
        }

        protected override bool RawReceiveFrom(out ArraySegment<byte> segment, out int connectionId)
        {
            // What is left waits in the socket until the next call, so a flood can't hold up the match
            while (packets++ < PacketsPerTick && base.RawReceiveFrom(out segment, out connectionId))
            {
                if (connections.ContainsKey(connectionId)) { return true; }
                if (!IsHello(segment) || allowance < 1f || connections.Count >= maxConnections) { continue; }
                allowance -= 1f;
                return true;
            }
            segment = default;
            connectionId = 0;
            return false;
        }

        /// <summary>
        /// The first packet of a client: reliable channel (1 byte), no cookie yet (4), then the KCP segment number 0
        /// (24 bytes header, command 81 is "data") that carries the hello byte.
        /// </summary>
        internal static bool IsHello(ArraySegment<byte> packet)
        {
            const int segment = KcpPeer.METADATA_SIZE, header = 24;
            if (packet.Count < segment + header + 1) { return false; }
            byte[] a = packet.Array;
            int o = packet.Offset;
            return a[o] == (byte)KcpChannel.Reliable && Zero(a, o + segment, 4) && a[o + segment + 4] == 81 &&
                   Zero(a, o + segment + 12, 4) && a[o + segment + header] == (byte)KcpHeaderReliable.Hello;
        }

        private static bool Zero(byte[] data, int from, int count)
        {
            for (int i = from; i < from + count; i++) { if (data[i] != 0) { return false; } }
            return true;
        }
    }
}
