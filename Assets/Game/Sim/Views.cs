namespace Rts.Sim
{
    /// <summary>What a viewer may know about a unit. The order fields are only filled in for the owner and the server.</summary>
    public struct UnitInfo
    {
        public EntityId Id;
        public UnitType Type;
        public int Faction;
        public Vec2 Position;
        public Vec2 Velocity;
        /// <summary>Unit-length heading. Yaw in Unity degrees is atan2(X, Z).</summary>
        public Vec2 Facing;
        public float Hp;
        public float MaxHp;

        /// <summary>True when the fields below were filled in.</summary>
        public bool HasOrders;
        public OrderType Order;
        public Vec2 OrderPosition;
        public EntityId OrderTarget;
        public int QueuedOrders;
        /// <summary>What it is shooting at or repairing right now.</summary>
        public EntityId Target;
    }

    public struct ProjectileInfo
    {
        public EntityId Id;
        public ProjectileKind Kind;
        /// <summary>Index into the weapon table, see <see cref="World.GetWeapon"/>.</summary>
        public int Weapon;
        public int Faction;
        public Vec2 Position;
        public Vec2 Velocity;
        /// <summary>0 at launch, 1 on impact. Ballistic only; use it to draw the arc.</summary>
        public float Progress;
        /// <summary>False when the point the shot flies to is hidden from the viewer.</summary>
        public bool HasTargetPosition;
        public Vec2 TargetPosition;
    }

    public struct TurretInfo
    {
        public EntityId Id;
        public TurretType Type;
        public TurretState State;
        public Vec2 Position;
        public Vec2 Facing;
        public float Hp;
        public float MaxHp;
        /// <summary>Construction progress, 0 to 1.</summary>
        public float Progress;
    }

    /// <summary>
    /// A base as a viewer knows it. Position is always filled in; the rest depends on <see cref="IsVisible"/>,
    /// <see cref="IsExplored"/> and ownership.
    /// </summary>
    public struct BaseInfo
    {
        public int Index;
        public EntityId Id;
        public Vec2 Position;
        /// <summary>The viewer has seen this base at some point. If false, everything below is unset.</summary>
        public bool IsExplored;
        /// <summary>The viewer sees it now. If false, Owner and Tier are what it last saw.</summary>
        public bool IsVisible;
        public int Owner;
        public int Tier;

        // Visible only
        public bool IsConquerable;
        public int CapturingFaction;
        /// <summary>0 to 1.</summary>
        public float CaptureProgress;
        public bool IsContested;
        public int TurretCount;

        // Owner and server only
        public bool HasPrivateInfo;
        public bool HasRally;
        public Vec2 RallyPoint;
        public Vec2 SpawnPoint;
        public bool IsUpgrading;
        public float UpgradeProgress;
        public int QueueLength;
        /// <summary>Progress of the first queue entry, 0 to 1.</summary>
        public float ProductionProgress;
    }

    public struct FactionStats
    {
        public int UnitsBuilt;
        public int UnitsLost;
        public int UnitsKilled;
        public int TurretsBuilt;
        public int TurretsLost;
        public int TurretsDestroyed;
        public int BasesCaptured;
        public int BasesLost;
        public float DamageDealt;
        public float DamageTaken;
        public float DamageRepaired;
        public float MetalEarned;
        public float EnergyEarned;
        public int MetalSpent;
        public int EnergySpent;
    }

    /// <summary>Full state of a faction. Not filtered: send it only to that faction.</summary>
    public struct FactionInfo
    {
        public int Id;
        public FactionState State;
        public FactionController Controller;
        /// <summary>0 for none.</summary>
        public int Alliance;
        public float Metal;
        public float Energy;
        public float MetalPerSecond;
        public float EnergyPerSecond;
        public int MetalStorage;
        public int EnergyStorage;
        public int Population;
        /// <summary>Population of units still in production queues; it already counts against the cap.</summary>
        public int PopulationQueued;
        public int PopulationCap;
        public int BaseCount;
        public int UnitCount;
        public int ConquerorCount;
        public FactionStats Stats;
    }

    public enum FogState : byte { Unexplored, Explored, Visible }

    public enum QueryFilter : byte
    {
        All,
        /// <summary>The viewer's own units.</summary>
        Own,
        /// <summary>Own units and those of allies.</summary>
        Allied,
        /// <summary>Everyone else, neutral included.</summary>
        Enemies
    }

    public struct MatchInfo
    {
        public MatchMode Mode;
        public bool IsOver;
        /// <summary>0 while running and after a draw. With an alliance this is its lowest faction id.</summary>
        public int Winner;
        /// <summary>0 if the winner has no alliance. All its living members won.</summary>
        public int WinnerAlliance;
        /// <summary>Domination: who holds enough bases right now (0 for nobody), and for how long, 0 to 1.</summary>
        public int DominationLeader;
        public float DominationProgress;
        public float DominationSecondsLeft;
    }
}
