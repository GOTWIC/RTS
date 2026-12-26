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

        public static string Name(ShipClass type)
        {
            switch (type)
            {
                case ShipClass.LightCraft: return "Light";
                case ShipClass.HeavyCraft: return "Heavy";
                case ShipClass.Corvette: return "Corvette";
                case ShipClass.Frigate: return "Frigate";
                case ShipClass.Destroyer: return "Destroyer";
                case ShipClass.Dreadnought: return "Dreadnought";
                default: return "Capital";
            }
        }

        public static string Name(ShipSize size) => size == ShipSize.Small ? "S" : size == ShipSize.Medium ? "M" : size == ShipSize.Large ? "L" : "XL";

        /// <summary>Empty for ordinary bases.</summary>
        public static string Name(BaseKind kind) => kind == BaseKind.Capital ? "Capital base" : kind == BaseKind.Void ? "Void base" : kind == BaseKind.Support ? "Support base" : "";

        /// <summary>What no picture tells about a ship, in a few words.</summary>
        public static string About(UnitType type)
        {
            switch (type)
            {
                case UnitType.Scout: return "Sees far";
                case UnitType.Frigate: return "Beats light ships";
                case UnitType.Artillery: return "Outranges turrets";
                case UnitType.Conqueror: return "Takes bases without turrets";
                case UnitType.Support: return "Repairs";
                case UnitType.SuperDreadnought: return "One great shot a minute";
                case UnitType.Carrier: return "12 interceptors";
                case UnitType.HeavyCarrier: return "6 heavy fighters";
                case UnitType.Wormhole: return "Opens wormholes";
                case UnitType.VoidFighter:
                case UnitType.VoidArtillery:
                case UnitType.VoidDestroyer: return "Ignores shields, disables ships";
                case UnitType.Jammer: return "Blinds enemies around it";
                case UnitType.RadarShip: return "Sees very far";
                case UnitType.ShieldShip: return "Shields ships around it";
                case UnitType.Stealth: return "Unseen until it fires";
                default: return null;
            }
        }

        public static string Name(StructureType type)
        {
            switch (type)
            {
                case StructureType.Refinery: return "Refinery";
                case StructureType.Reactor: return "Reactor";
                case StructureType.Storage: return "Storage";
                case StructureType.Shield: return "Shield";
                case StructureType.Shipyard: return "Shipyard";
                default: return "Radar";
            }
        }

        /// <summary>What a level of a structure gives.</summary>
        public static string Effect(StructureType type, StructureLevelDef level, BaseTierDef tier, BaseKind kind = BaseKind.Standard)
        {
            var text = new TextBuffer();
            switch (type)
            {
                case StructureType.Refinery: return text.Add('+').AddShort(level.MetalPerSecond, 1).Add(" metal").ToString();
                case StructureType.Reactor:
                    text.Add('+').AddShort(level.EnergyPerSecond, 1).Add(" energy");
                    if (kind == BaseKind.Void) { text.Add(", +").AddShort(level.VoidPerSecond, 1).Add(" void"); }
                    return text.ToString();
                case StructureType.Storage:
                    text.Add(level.MetalStorage).Add(" metal, ").Add(level.EnergyStorage).Add(" energy");
                    if (kind == BaseKind.Void) { text.Add(", ").AddShort(level.VoidStorage, 0).Add(" void"); }
                    return text.ToString();
                case StructureType.Shield: return text.Add((int)(level.ShieldReduction * 100f + 0.5f)).Add("%, ").Add((int)level.ShieldHp).Add(" hp").ToString();
                case StructureType.Shipyard: return text.Add((int)(level.BuildSpeed * 100f + 0.5f)).Add("% speed").ToString();
                default: return text.Add("Range ").AddShort(System.Math.Max(level.Vision, tier.Vision), 0).ToString();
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

        public static string Name(OrderType order)
        {
            switch (order)
            {
                case OrderType.Idle: return "Idle";
                case OrderType.Move: return "Moving";
                case OrderType.AttackMove: return "Attacking";
                case OrderType.Attack: return "Attacking";
                case OrderType.HoldPosition: return "Holding";
                case OrderType.Patrol: return "Patrolling";
                case OrderType.Capture: return "Capturing";
                case OrderType.Follow: return "Following";
                case OrderType.Enter: return "To wormhole";
                default: return "";
            }
        }

        public static string Name(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.LastStanding: return "Conquest";
                case MatchMode.Domination: return "Domination";
                default: return "Endless";
            }
        }

        public static string About(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.LastStanding: return "Take 90% of the bases";
                case MatchMode.Domination: return "Hold 60% of the bases for 2 minutes";
                default: return "No end";
            }
        }

        /// <summary>Why the server said no. Null when the player doesn't need to know.</summary>
        public static string Rejection(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return null;
                case RejectReason.FactionEliminated: return "You are out";
                case RejectReason.MatchOver: return "Match over";
                case RejectReason.TooManyUnits: return "Too many ships";
                case RejectReason.NoValidUnits: return "Ships gone";
                case RejectReason.WrongUnitType: return "Can't do that";
                case RejectReason.InvalidPosition: return "Can't go there";
                case RejectReason.InvalidTarget: return "Can't target that";
                case RejectReason.OrderQueueFull: return "Queue full";
                case RejectReason.InvalidBase:
                case RejectReason.NotOwner: return "Not your base";
                case RejectReason.SlotOccupied: return "Slot taken";
                case RejectReason.SlotEmpty: return "Nothing to cancel";
                case RejectReason.QueueFull: return "Queue full";
                case RejectReason.InsufficientResources: return "Not enough resources";
                case RejectReason.PopulationCap: return "Population full";
                case RejectReason.MaxTier: return "Highest level";
                case RejectReason.AlreadyUpgrading: return "Already upgrading";
                case RejectReason.NotUpgrading: return "Nothing to cancel";
                case RejectReason.TierTooLow: return "Station level too low";
                case RejectReason.HomeBase: return "Home bases are safe";
                case RejectReason.Protected: return "Still protected";
                case RejectReason.NotReady: return "Not ready";
                case RejectReason.WrongBase: return "Wrong base";
                default: return "Can't do that";
            }
        }

        /// <summary>Why a clan action didn't work. Null when it did.</summary>
        public static string Refusal(ClanResult result)
        {
            switch (result)
            {
                case ClanResult.Done: return null;
                case ClanResult.NotAllowed: return "Not in this match.";
                case ClanResult.AlreadyInClan: return "Leave your clan first.";
                case ClanResult.NotInClan: return "No clan.";
                case ClanResult.NotLeader: return "Leader only.";
                case ClanResult.NoSuchClan: return "Clan gone.";
                case ClanResult.NoSuchPlayer: return "Player gone.";
                case ClanResult.PlayerHasClan: return "Already in a clan.";
                case ClanResult.ClanFull: return "Clan full.";
                case ClanResult.BadName: return "Name 3-24, tag 2-4 letters.";
                case ClanResult.NameTaken: return "Name or tag taken.";
                case ClanResult.TooSoon: return "Wait a minute.";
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
