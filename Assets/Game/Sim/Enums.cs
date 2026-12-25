namespace Rts.Sim
{
    /// <summary>Index into <see cref="GameData.Units"/>.</summary>
    public enum UnitType : byte { Scout, Fighter, Frigate, Artillery, Conqueror, Support }

    /// <summary>Index into <see cref="GameData.Turrets"/>.</summary>
    public enum TurretType : byte { Missile, Laser, Flak }

    public enum TurretState : byte { Empty, Building, Active }

    public enum DamageType : byte { Kinetic, Flak, Laser, Explosive, Siege }

    public enum ArmourClass : byte { Light, Medium, Heavy, Structure }

    public enum ProjectileKind : byte
    {
        /// <summary>Hits in the same tick; no projectile exists.</summary>
        Instant,
        /// <summary>Follows its target. Flies on to the last known position if the target dies.</summary>
        Homing,
        /// <summary>Flies to a fixed point and explodes there.</summary>
        Ballistic
    }

    public enum FactionState : byte { Unused, Alive, Eliminated }

    /// <summary>Who drives a faction. The simulation treats all of them the same.</summary>
    public enum FactionController : byte { None, Human, Ai }

    public enum MatchMode : byte { LastStanding, Domination, Endless }

    public enum OrderType : int
    {
        Idle, Move, AttackMove, Attack, HoldPosition, Patrol, Capture, Follow
    }

    public enum CommandType : byte
    {
        None,
        // Unit commands
        Move, AttackMove, Attack, Stop, HoldPosition, Patrol, Capture, Follow,
        // Base commands
        TrainUnit, CancelTraining, SetRally, ClearRally,
        BuildTurret, CancelTurret, UpgradeBase, CancelUpgrade
    }

    /// <summary>Why a command was refused. <see cref="None"/> means it was accepted.</summary>
    public enum RejectReason : byte
    {
        None,
        UnknownCommand,
        InvalidFaction,
        FactionEliminated,
        MatchOver,
        /// <summary>The unit list is missing, empty, or its count does not fit the array.</summary>
        InvalidUnitList,
        TooManyUnits,
        /// <summary>No listed unit is alive and owned by the sender.</summary>
        NoValidUnits,
        /// <summary>None of the units can do this (for example Capture without a Conqueror).</summary>
        WrongUnitType,
        InvalidPosition,
        /// <summary>
        /// The target does not exist, has the wrong side, or is hidden from the sender. These are deliberately
        /// one reason: telling them apart would let a client probe for hidden units.
        /// </summary>
        InvalidTarget,
        OrderQueueFull,
        InvalidBase,
        NotOwner,
        InvalidType,
        InvalidSlot,
        SlotOccupied,
        SlotEmpty,
        QueueFull,
        InsufficientResources,
        PopulationCap,
        MaxTier,
        AlreadyUpgrading,
        NotUpgrading
    }

    public enum LoadError : byte
    {
        None,
        /// <summary>Not a save file, or shorter than its header.</summary>
        BadHeader,
        UnsupportedVersion,
        Truncated,
        ChecksumMismatch,
        /// <summary>The save was made with other structural settings (tick rate, map size, number of factions or types), or does not fit its limits.</summary>
        IncompatibleConfig,
        /// <summary>The checksum is right but the contents make no sense.</summary>
        InvalidData
    }
}
