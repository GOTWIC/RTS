namespace Rts.Session
{
    public static class ProtocolInfo
    {
        /// <summary>Raise this whenever a message format changes. Server and client have to match.</summary>
        public const int Version = 2;

        /// <summary>Largest unreliable packet. Below the limit of the KCP transport and of common networks.</summary>
        public const int MaxPacket = 1100;

        public const int MaxNameLength = 20;
        public const int MaxChatLength = 240;
    }

    public enum ServerMessage : byte
    {
        None,
        /// <summary>Everything that never changes during a match. Always first.</summary>
        Welcome,
        /// <summary>The client can't join. Followed by a disconnect.</summary>
        Refused,
        /// <summary>One part of a unit snapshot. Unreliable.</summary>
        Snapshot,
        /// <summary>Bases whose known state changed.</summary>
        Bases,
        /// <summary>The player's own resources, limits and statistics.</summary>
        Economy,
        /// <summary>Events that must arrive: captures, losses, finished production, match end.</summary>
        Events,
        /// <summary>Events that only matter now: shots, hits, explosions. Unreliable.</summary>
        Effects,
        /// <summary>Names, controllers and alliances.</summary>
        Players,
        Chat
    }

    public enum ClientMessage : byte
    {
        None,
        Hello,
        Command,
        /// <summary>Newest complete snapshot. Unreliable.</summary>
        Ack,
        Chat
    }

    public enum RefuseReason : byte { None, WrongVersion, ServerFull, NameTaken, BadHello, NoSpectators }

    public enum ChatChannel : byte { All, Team, Private, System }

    /// <summary>How a message travels. Transports map these to their own channels.</summary>
    public enum Delivery : byte { Reliable, Unreliable }
}
