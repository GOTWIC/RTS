using System;

namespace Rts.Sim
{
    public sealed class MatchRules
    {
        public MatchMode Mode = MatchMode.LastStanding;
        /// <summary>Domination: share of all bases a faction must hold, 0 to 1.</summary>
        public float DominationShare = 0.6f;
        /// <summary>Domination: seconds the share must be held without a break.</summary>
        public float DominationSeconds = 120f;
        /// <summary>LastStanding with safe home bases: share of all other bases a side must hold.</summary>
        public float ConquestShare = 0.9f;
    }

    /// <summary>One base on a map.</summary>
    public struct BaseSpawn
    {
        public Vec2 Position;
        /// <summary>1-based.</summary>
        public int Tier;
        /// <summary>Faction that starts here, or 0 for a neutral base with a garrison.</summary>
        public int Faction;
        public BaseKind Kind;

        public BaseSpawn(Vec2 position, int tier = 1, int faction = 0, BaseKind kind = BaseKind.Standard)
        {
            Kind = kind;
            Position = position;
            Tier = tier;
            Faction = faction;
        }
    }

    public struct Asteroid
    {
        public Vec2 Position;
        public float Radius;

        public Asteroid(Vec2 position, float radius)
        {
            Position = position;
            Radius = radius;
        }
    }

    /// <summary>A hand-made or generated layout. See <see cref="MapGenerator"/>.</summary>
    public sealed class MapDefinition
    {
        public BaseSpawn[] Bases = Array.Empty<BaseSpawn>();
        public Asteroid[] Asteroids = Array.Empty<Asteroid>();
    }

    public sealed class WorldConfig
    {
        public ulong Seed = 1;
        /// <summary>The map spans -MapHalfSize..MapHalfSize on both axes.</summary>
        public float MapHalfSize = 5400f;
        /// <summary>Simulation steps per second.</summary>
        public int TickRate = 20;

        /// <summary>Factions 1..FactionCount start alive (if the map gives them a base).</summary>
        public int FactionCount = 2;
        /// <summary>Highest faction id that can ever exist; room for late joiners in an endless world. 0 means FactionCount.</summary>
        public int MaxFactions;
        /// <summary>Controller per faction, index 0 = faction 1. Missing entries count as Human.</summary>
        public FactionController[] Controllers = Array.Empty<FactionController>();

        public int MaxUnits = 32768;
        public int MaxProjectiles = 16384;
        /// <summary>Longest unit list accepted in one command.</summary>
        public int MaxUnitsPerCommand = 2048;
        /// <summary>Orders that can wait behind the current one (shift-queue).</summary>
        public int MaxQueuedOrders = 8;

        /// <summary>Size of a fog-of-war cell.</summary>
        public float VisionCellSize = 50f;
        /// <summary>Each faction's fog is refreshed once in this many ticks; factions take turns.</summary>
        public int VisionInterval = 5;

        /// <summary>Factions start without units. For tests and custom scenarios.</summary>
        public bool SkipStartUnits;
        /// <summary>Neutral bases start without turrets, so anyone can take them at once.</summary>
        public bool SkipGarrisons;

        public MatchRules Match = new MatchRules();
        public GameData Data = GameData.CreateDefault();

        /// <summary>Null to generate one from <see cref="MapSettings"/> and <see cref="Seed"/>.</summary>
        public MapDefinition Map;
        public MapSettings MapSettings = new MapSettings();

        internal int FactionCapacity => Math.Max(FactionCount, MaxFactions);

        /// <summary>Throws <see cref="ArgumentException"/> for settings the simulation cannot run with.</summary>
        public void Validate()
        {
            GameData.Require(SimMath.IsFinite(MapHalfSize) && MapHalfSize >= 100f && MapHalfSize <= 50000f, "MapHalfSize must be 100 to 50000");
            GameData.Require(TickRate >= 1 && TickRate <= 120, "TickRate must be 1 to 120");
            GameData.Require(FactionCount >= 0 && FactionCapacity <= 4096, "at most 4096 factions are supported");
            GameData.Require(MaxUnits >= 1 && MaxUnits <= EntityId.MaxIndex, "MaxUnits must be 1 to 65535");
            GameData.Require(MaxProjectiles >= 1 && MaxProjectiles <= EntityId.MaxIndex, "MaxProjectiles must be 1 to 65535");
            GameData.Require(MaxUnitsPerCommand >= 1, "MaxUnitsPerCommand must be positive");
            GameData.Require(MaxQueuedOrders >= 0 && MaxQueuedOrders <= 255, "MaxQueuedOrders must be 0 to 255");
            GameData.Require(SimMath.IsFinite(VisionCellSize) && VisionCellSize >= 5f, "VisionCellSize must be at least 5");
            GameData.Require(VisionInterval >= 1, "VisionInterval must be positive");
            GameData.Require(Data != null && Match != null && Controllers != null, "Data, Match and Controllers must be set");
            GameData.Require(Match.Mode <= MatchMode.Endless, "unknown match mode");
            GameData.Require(Match.DominationShare > 0f && Match.DominationShare <= 1f, "DominationShare must be above 0 and at most 1");
            GameData.Require(Match.ConquestShare > 0f && Match.ConquestShare <= 1f, "ConquestShare must be above 0 and at most 1");
            GameData.Require(SimMath.IsFinite(Match.DominationSeconds) && Match.DominationSeconds >= 0f, "DominationSeconds must not be negative");
            Data.Validate();
        }
    }
}
