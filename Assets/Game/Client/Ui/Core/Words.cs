using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;

namespace Rts.Client.Ui
{
    /// <summary>Everything the interface calls things. One place, so wording stays consistent.</summary>
    public static class Words
    {
        private static readonly string[] Stations =
        {
            "Halcyon", "Meridian", "Tycho", "Vantage", "Corvus", "Lodestar", "Ashfall", "Perihelion", "Kestrel", "Anvil",
            "Solace", "Threshold", "Orison", "Cinder", "Palisade", "Zenith", "Calder", "Outrider", "Nadir", "Sentinel",
            "Verge", "Harrow", "Lumen", "Bastion", "Aphelion", "Drift", "Mirador", "Sable", "Keystone", "Vesper",
            "Tarn", "Farpoint", "Ember", "Citadel", "Requiem", "Longwatch", "Isthmus", "Marrow", "Pinnacle", "Rook",
            "Saltmarsh", "Tether", "Umbra", "Waypoint", "Yarrow", "Beacon", "Gallows", "Hollow", "Ironwood", "Juniper",
            "Knell", "Lantern", "Moraine", "Northlight", "Obelisk", "Parallax", "Quarry", "Redoubt", "Spindle", "Trident"
        };

        private static readonly Dictionary<int, string> baseNames = new Dictionary<int, string>();

        /// <summary>The name of a base. Follows from its index, so every player sees the same one.</summary>
        public static string BaseName(int index)
        {
            if (index < 0) { return ""; }
            if (baseNames.TryGetValue(index, out string name)) { return name; }
            // A step without common factor with the list length, so neighbours don't follow the list
            name = Stations[index * 23 % Stations.Length];
            int round = index / Stations.Length;
            if (round > 0) { name += " " + (round + 1); }
            baseNames[index] = name;
            return name;
        }

        public static string Role(UnitType type)
        {
            switch (type)
            {
                case UnitType.Scout: return "Fast eyes";
                case UnitType.Fighter: return "Swarm attacker";
                case UnitType.Frigate: return "Armoured screen";
                case UnitType.Artillery: return "Long-range siege";
                case UnitType.Conqueror: return "Takes bases";
                case UnitType.Support: return "Repairs the fleet";
                default: return "";
            }
        }

        public static string About(UnitType type)
        {
            switch (type)
            {
                case UnitType.Scout: return "Cheap, quick and far-sighted. Finds bases and fleets, loses most fights.";
                case UnitType.Fighter: return "Good value in numbers. Beats artillery, struggles against frigates.";
                case UnitType.Frigate: return "Heavy hull with flak guns. Beats fighters, weak against artillery.";
                case UnitType.Artillery: return "Outranges every turret and breaks bases open. Can't fire at close range.";
                case UnitType.Conqueror: return "Takes a base once all its turrets are destroyed. Unarmed, and used up in the process.";
                case UnitType.Support: return "Repairs ships and turrets nearby. Unarmed.";
                default: return "";
            }
        }

        public static string About(TurretType type)
        {
            switch (type)
            {
                case TurretType.Missile: return "Long range, heavy hits with splash. Slow to reload.";
                case TurretType.Laser: return "Steady damage against every hull. Never misses.";
                case TurretType.Flak: return "Shreds light ships that come close.";
                default: return "";
            }
        }

        public static string Name(ArmourClass armour)
        {
            switch (armour)
            {
                case ArmourClass.Light: return "Light";
                case ArmourClass.Medium: return "Medium";
                case ArmourClass.Heavy: return "Heavy";
                default: return "Structure";
            }
        }

        /// <summary>The same in the middle of a sentence.</summary>
        public static string Doing(OrderType order)
        {
            switch (order)
            {
                case OrderType.Idle: return "idle";
                case OrderType.Move: return "moving";
                case OrderType.AttackMove: return "attack-moving";
                case OrderType.Attack: return "attacking";
                case OrderType.HoldPosition: return "holding";
                case OrderType.Patrol: return "patrolling";
                case OrderType.Capture: return "capturing";
                case OrderType.Follow: return "following";
                default: return "";
            }
        }

        public static string Name(OrderType order)
        {
            switch (order)
            {
                case OrderType.Idle: return "Idle";
                case OrderType.Move: return "Moving";
                case OrderType.AttackMove: return "Attack-moving";
                case OrderType.Attack: return "Attacking";
                case OrderType.HoldPosition: return "Holding position";
                case OrderType.Patrol: return "Patrolling";
                case OrderType.Capture: return "Capturing a base";
                case OrderType.Follow: return "Following";
                default: return "";
            }
        }

        public static string Name(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.LastStanding: return "Last one standing";
                case MatchMode.Domination: return "Domination";
                default: return "Endless";
            }
        }

        public static string About(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.LastStanding: return "The last player or clan with a base wins.";
                case MatchMode.Domination: return "Hold 60% of all bases for two minutes to win.";
                default: return "Nobody wins. The world keeps going.";
            }
        }

        /// <summary>Why the server said no. Null when the player doesn't need to know.</summary>
        public static string Rejection(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return null;
                case RejectReason.FactionEliminated: return "You are out of the match";
                case RejectReason.MatchOver: return "The match is over";
                case RejectReason.TooManyUnits: return "Too many units in one order";
                case RejectReason.NoValidUnits: return "Those units are gone";
                case RejectReason.WrongUnitType: return "These units can't do that";
                case RejectReason.InvalidPosition: return "Can't go there";
                case RejectReason.InvalidTarget: return "Can't target that";
                case RejectReason.OrderQueueFull: return "Order queue is full";
                case RejectReason.InvalidBase:
                case RejectReason.NotOwner: return "This base isn't yours";
                case RejectReason.SlotOccupied: return "This slot is taken";
                case RejectReason.SlotEmpty: return "Nothing to cancel here";
                case RejectReason.QueueFull: return "Production queue is full";
                case RejectReason.InsufficientResources: return "Not enough resources";
                case RejectReason.PopulationCap: return "Population limit reached";
                case RejectReason.MaxTier: return "Already at the highest tier";
                case RejectReason.AlreadyUpgrading: return "Already upgrading";
                case RejectReason.NotUpgrading: return "No upgrade to cancel";
                default: return "That order didn't work";
            }
        }

        /// <summary>Why a clan action didn't work. Null when it did.</summary>
        public static string Refusal(ClanResult result)
        {
            switch (result)
            {
                case ClanResult.Done: return null;
                case ClanResult.NotAllowed: return "That isn't possible in this match.";
                case ClanResult.AlreadyInClan: return "You are in a clan already. Leave it first.";
                case ClanResult.NotInClan: return "You are not in a clan.";
                case ClanResult.NotLeader: return "Only the leader can do that.";
                case ClanResult.NoSuchClan: return "That clan no longer exists.";
                case ClanResult.NoSuchPlayer: return "That player is no longer available.";
                case ClanResult.PlayerHasClan: return "That player joined another clan.";
                case ClanResult.ClanFull: return "The clan is full.";
                case ClanResult.BadName: return "Use 3 to 24 letters for the name and 2 to 4 letters or digits for the tag.";
                case ClanResult.NameTaken: return "Another clan has this name or tag.";
                case ClanResult.TooSoon: return "You just left a clan. Wait a minute before joining another.";
                default: return "That didn't work.";
            }
        }

        public static string Name(ChatChannel channel)
        {
            switch (channel)
            {
                case ChatChannel.All: return "All";
                case ChatChannel.Team: return "Clan";
                case ChatChannel.Private: return "Private";
                default: return "Game";
            }
        }

        /// <summary>"unit" or "units".</summary>
        public static string Plural(int count, string one, string many = null) => count == 1 ? one : many ?? one + "s";
    }
}
