namespace Rts.Session
{
    public static class ProtocolInfo
    {
        /// <summary>Raise this whenever a message format changes. Server and client have to match.</summary>
        public const int Version = 11;

        /// <summary>Largest unreliable packet. Below the limit of the KCP transport and of common networks.</summary>
        public const int MaxPacket = 1100;

        public const int MaxNameLength = 20;
        public const int MaxChatLength = 240;
        public const int MaxClanName = 24;
        public const int MaxClanTag = 4;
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
        Chat,
        /// <summary>All clans, with what only this player may know about them.</summary>
        Clans,
        /// <summary>Why the last clan action did not work.</summary>
        ClanRefused,
        /// <summary>Domination: who is about to win and in how many seconds. Every second while someone is.</summary>
        Goal,
        /// <summary>All open wormholes of which the player sees an end.</summary>
        Wormholes
    }

    public enum ClientMessage : byte
    {
        None,
        Hello,
        Command,
        /// <summary>Newest complete snapshot. Unreliable.</summary>
        Ack,
        Chat,
        Clan
    }

    public enum RefuseReason : byte
    {
        None, WrongVersion, ServerFull, NameTaken, BadHello, NoSpectators,
        /// <summary>The same player connected again from somewhere else.</summary>
        Replaced,
        /// <summary>The player was defeated and someone new got the place. Joining again starts over.</summary>
        Defeated
    }

    public enum ClanAction : byte
    {
        /// <summary>With a name and a tag of 2 to 4 letters or digits.</summary>
        Create,
        /// <summary>Target: clan. Joins an open or inviting clan, otherwise asks its leader.</summary>
        Join,
        Leave,
        /// <summary>Target: player. Leader only. Also accepts a player who asked to join.</summary>
        Invite,
        /// <summary>Target: the clan whose invitation is declined, or for leaders the player whose request is.</summary>
        Decline,
        Kick,
        Promote,
        /// <summary>Target: 1 lets anyone join, 0 makes players ask first.</summary>
        SetOpen
    }

    public enum ClanResult : byte
    {
        Done, NotAllowed, AlreadyInClan, NotInClan, NotLeader, NoSuchClan, NoSuchPlayer, PlayerHasClan, ClanFull, BadName, NameTaken,
        /// <summary>Shortly after leaving a clan.</summary>
        TooSoon
    }

    public enum ChatChannel : byte { All, Team, Private, System }

    /// <summary>How a message travels. Transports map these to their own channels.</summary>
    public enum Delivery : byte { Reliable, Unreliable }
}
