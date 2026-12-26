namespace Rts.Sim
{
    public enum SimEventType : byte
    {
        /// <summary>Source: the unit. Faction: owner. Item: unit type.</summary>
        UnitSpawned,
        /// <summary>Source: the unit. Faction: owner. OtherFaction: killer. Item: unit type.</summary>
        UnitDied,
        /// <summary>Source: shooter. Target: what it aims at. Position: muzzle. TargetPosition: aim point. Item: weapon index.</summary>
        ShotFired,
        /// <summary>Target: what was hit. Source: shooter. Faction: victim. OtherFaction: shooter's side. Value: damage dealt.
        /// Item: damage that a shield took instead.</summary>
        Hit,
        /// <summary>A splash weapon went off. Faction: shooter's side. Value: radius. Item: weapon index.</summary>
        Explosion,
        /// <summary>Source: the base. Faction: owner. The last working turret is gone.</summary>
        BaseConquerable,
        /// <summary>Source: the base. Faction: new owner. OtherFaction: old owner.</summary>
        BaseCaptured,
        /// <summary>Source: the turret. Faction: owner. Item: turret type.</summary>
        TurretBuilt,
        /// <summary>Source: the turret. Faction: owner. OtherFaction: destroyer. Item: turret type.</summary>
        TurretDestroyed,
        /// <summary>Source: the base. Target: the new unit. Faction: owner. Item: unit type.</summary>
        ProductionComplete,
        /// <summary>Source: the base. Faction: owner. Item: new tier.</summary>
        BaseUpgraded,
        /// <summary>Faction: sender. Item: <see cref="CommandType"/>. Reason says why.</summary>
        OrderRejected,
        /// <summary>Faction: who joined.</summary>
        FactionJoined,
        /// <summary>Faction: who is out. Item: 1 if it left (or was removed), 0 if it was beaten.</summary>
        FactionEliminated,
        /// <summary>Faction: whose alliance changed. Item: new alliance id, 0 for none.</summary>
        AllianceChanged,
        /// <summary>Faction: winner, or 0 for a draw. Item: the winner's alliance id, or 0.</summary>
        MatchEnded,
        /// <summary>
        /// Repeats every <see cref="World.RepairEventTicks"/> while a repair goes on. Source: who repairs. Target: what.
        /// Faction: owner of the source. Position and TargetPosition: where they are.
        /// </summary>
        Repairing,
        /// <summary>Source: the base. Faction: owner. Item: structure type. Value: new level.</summary>
        StructureUpgraded,
        /// <summary>Source: the base or shield ship. Faction: owner. OtherFaction: who broke it. The shield is off for a while.</summary>
        ShieldDown,
        /// <summary>Source: the base or shield ship. Faction: owner. The shield works again.</summary>
        ShieldUp,
        /// <summary>Faction: who opened it. Position and TargetPosition: its two ends. Value: seconds it stays open.</summary>
        WormholeOpened,
        /// <summary>Source: the unit. Faction: owner. Position: where it went in. TargetPosition: where it came out.</summary>
        UnitWarped,
        /// <summary>Source: the new unit, on its way to a group. Target: a member of that. Faction: owner. Item: unit type.</summary>
        UnitJoined
    }

    /// <summary>
    /// Something that happened in a tick, for effects, sound and alerts. Which fields are set depends on the type.
    /// Run events through <see cref="World.FilterEvent"/> before sending them to a client.
    /// </summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public RejectReason Reason;
        public ushort Faction;
        public ushort OtherFaction;
        public int Item;
        public EntityId Source;
        public EntityId Target;
        public Vec2 Position;
        public Vec2 TargetPosition;
        public float Value;

        public override string ToString() => $"{Type} f{Faction}/{OtherFaction} {Source}->{Target} at {Position} {Reason}";
    }
}
