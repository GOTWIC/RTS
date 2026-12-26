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
        /// <summary>Hit by a weapon that switches ships off for a while.</summary>
        public bool IsDisabled;
        /// <summary>Hidden from enemies at the moment. Only its own side ever reads this.</summary>
        public bool IsCloaked;
        /// <summary>Shield ships: what is left of the shield, 0 to 1. 0 while it is broken.</summary>
        public float ShieldShare;
        /// <summary>Carriers: craft in the hangar, and those outside.</summary>
        public int CraftAboard;
        public int CraftAway;
        /// <summary>Wormhole ships: 1 when the next wormhole can be opened, less while they recover.</summary>
        public float Readiness;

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
        /// <summary>An empty slot of an own base after its turret was destroyed: the tick from which it can be used again, otherwise 0.</summary>
        public int BlockedUntil;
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
        /// <summary>Known to everyone, like the position.</summary>
        public BaseKind Kind;
        /// <summary>The viewer has seen this base at some point. If false, everything below is unset.</summary>
        public bool IsExplored;
        /// <summary>The viewer sees it now. If false, Owner and Tier are what it last saw.</summary>
        public bool IsVisible;
        public int Owner;
        public int Tier;
        /// <summary>Where its owner started.</summary>
        public bool IsHome;
        /// <summary>Nobody else can take it or hurt its turrets.</summary>
        public bool IsSafe;
        /// <summary>Levels of all structures, packed. See <see cref="LevelOf"/>.</summary>
        public uint Levels;

        // Visible only
        /// <summary>Tick until which the turrets cannot be hurt after a capture, or 0.</summary>
        public int ProtectedUntil;
        public float ShieldHp;
        /// <summary>What is left of a home station that can be defeated, up to <see cref="GameData.HomeBaseHp"/>.</summary>
        public float HullHp;
        /// <summary>Tick at which a broken shield comes back, or 0 while it works.</summary>
        public int ShieldDownUntil;
        public bool IsConquerable;
        public int CapturingFaction;
        /// <summary>0 to 1.</summary>
        public float CaptureProgress;
        public bool IsContested;
        public int TurretCount;
        /// <summary>The ship on the building pad is there for everyone to see. Only its owner knows the rest of the queue.</summary>
        public bool IsBuilding;
        public UnitType Building;
        /// <summary>Progress of the ship on the pad, 0 to 1.</summary>
        public float ProductionProgress;

        // Owner and server only
        public bool HasPrivateInfo;
        public bool HasRally;
        public Vec2 RallyPoint;
        public Vec2 SpawnPoint;
        public bool IsUpgrading;
        public float UpgradeProgress;
        /// <summary>One bit per structure that is being upgraded.</summary>
        public byte StructuresUpgrading;
        public StructureProgress StructureProgress;
        /// <summary>Ships that wait or are being built.</summary>
        public int QueueLength;
        /// <summary>How many different ones.</summary>
        public int QueueTypes;

        public const int LevelBits = 3;

        /// <summary>1 or more, or 0 if it is not built or the viewer has not explored the base.</summary>
        public int LevelOf(StructureType type) => (int)Levels >> (int)type * LevelBits & (1 << LevelBits) - 1;

        public bool IsUpgradingStructure(StructureType type) => (StructuresUpgrading >> (int)type & 1) != 0;

        /// <summary>True while nothing can hurt the turrets: a safe home base, or one that was just captured.</summary>
        public bool IsUntouchable(int tick) => IsSafe || tick < ProtectedUntil;
    }

    /// <summary>0 to 1 for each structure.</summary>
    public struct StructureProgress
    {
        private float _a, _b, _c, _d, _e, _f;

        public float this[StructureType type]
        {
            get => type == StructureType.Refinery ? _a : type == StructureType.Reactor ? _b : type == StructureType.Storage ? _c
                : type == StructureType.Shield ? _d : type == StructureType.Shipyard ? _e : _f;
            set
            {
                switch (type)
                {
                    case StructureType.Refinery: _a = value; break;
                    case StructureType.Reactor: _b = value; break;
                    case StructureType.Storage: _c = value; break;
                    case StructureType.Shield: _d = value; break;
                    case StructureType.Shipyard: _e = value; break;
                    default: _f = value; break;
                }
            }
        }
    }

    public struct WormholeInfo
    {
        public int Index;
        public int Faction;
        public int EndTick;
        /// <summary>Whether the viewer sees that end. If not, its position is unset.</summary>
        public bool SeesNear;
        public bool SeesFar;
        public Vec2 Near;
        public Vec2 Far;
    }

    /// <summary>Ships of one type that a base is going to build.</summary>
    public readonly struct QueueEntry
    {
        public readonly UnitType Type;
        public readonly int Count;

        public QueueEntry(UnitType type, int count)
        {
            Type = type;
            Count = count;
        }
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
        public float MetalSpent;
        public float EnergySpent;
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
        /// <summary>Void energy. Only void bases make and store it.</summary>
        public float Void;
        public float MetalPerSecond;
        public float EnergyPerSecond;
        public float VoidPerSecond;
        public int MetalStorage;
        public int EnergyStorage;
        public int VoidStorage;
        /// <summary>What opening a wormhole costs in void energy.</summary>
        public float WormholePrice;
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
