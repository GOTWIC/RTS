namespace Rts.Sim
{
    /// <summary>
    /// A request from a player or AI. Build one with the static methods. Every field may come straight from an
    /// untrusted client: <see cref="World.Submit"/> checks all of them.
    /// </summary>
    public struct Command
    {
        public CommandType Type;
        /// <summary>Units to order. The world does not keep a reference, so the array can be reused.</summary>
        public EntityId[] Units;
        /// <summary>How many entries of <see cref="Units"/> count.</summary>
        public int UnitCount;
        public Vec2 Position;
        /// <summary>Unit, turret or base, depending on the command.</summary>
        public EntityId Target;
        /// <summary>Base for base commands.</summary>
        public int BaseIndex;
        /// <summary>Turret slot, or the number of ships to build or cancel.</summary>
        public int Slot;
        /// <summary>A <see cref="UnitType"/> or <see cref="TurretType"/>.</summary>
        public int ItemType;
        /// <summary>Shift-queue: run after the orders the units already have.</summary>
        public bool Queued;
        /// <summary>For Move, AttackMove and Patrol: spreads the units evenly along this path instead.</summary>
        public Vec2[] Path;
        /// <summary>How many points of <see cref="Path"/> count. 0 for no path, otherwise 2 to <see cref="World.MaxPathPoints"/>.</summary>
        public int PathCount;

        public static Command Move(EntityId[] units, int count, Vec2 position, bool queued = false) =>
            ForUnits(CommandType.Move, units, count, queued, position);

        public static Command AttackMove(EntityId[] units, int count, Vec2 position, bool queued = false) =>
            ForUnits(CommandType.AttackMove, units, count, queued, position);

        /// <summary>Goes back and forth between where the units are (or their last waypoint) and the position.</summary>
        public static Command Patrol(EntityId[] units, int count, Vec2 position, bool queued = false) =>
            ForUnits(CommandType.Patrol, units, count, queued, position);

        /// <summary>Target may be an enemy unit, turret, or base (all its turrets, nearest first).</summary>
        public static Command Attack(EntityId[] units, int count, EntityId target, bool queued = false) =>
            ForUnits(CommandType.Attack, units, count, queued, default, target);

        public static Command Stop(EntityId[] units, int count) => ForUnits(CommandType.Stop, units, count, false);

        /// <summary>Stay put and shoot what comes in range.</summary>
        public static Command HoldPosition(EntityId[] units, int count, bool queued = false) =>
            ForUnits(CommandType.HoldPosition, units, count, queued);

        /// <summary>Sends the Conquerors in the list to a base; other units in the list keep their orders.</summary>
        public static Command Capture(EntityId[] units, int count, int baseIndex, bool queued = false) =>
            ForUnits(CommandType.Capture, units, count, queued, default, EntityId.ForBase(baseIndex));

        /// <summary>Stay near an own unit or base. Support units repair it first.</summary>
        public static Command Follow(EntityId[] units, int count, EntityId target, bool queued = false) =>
            ForUnits(CommandType.Follow, units, count, queued, default, target);

        /// <summary>
        /// The first ship in the list that is ready opens a wormhole between itself and the position. To send ships
        /// through, order them to move to one of its ends.
        /// </summary>
        public static Command OpenWormhole(EntityId[] units, int count, Vec2 position) =>
            ForUnits(CommandType.OpenWormhole, units, count, false, position);

        /// <summary>Spreads units evenly along a path.</summary>
        /// <param name="type">Move, AttackMove or Patrol.</param>
        public static Command Along(CommandType type, EntityId[] units, int count, Vec2[] path, int points, bool queued = false)
        {
            Command command = ForUnits(type, units, count, queued, path[points - 1]);
            command.Path = path;
            command.PathCount = points;
            return command;
        }

        /// <summary>They are paid for while they are built, so more can wait than there is money for.</summary>
        public static Command Train(int baseIndex, UnitType type, int amount = 1) =>
            new Command { Type = CommandType.TrainUnit, BaseIndex = baseIndex, ItemType = (int)type, Slot = amount };

        /// <summary>Takes ships of a type off the list. The one in production goes last and what it cost so far comes back.</summary>
        public static Command CancelTraining(int baseIndex, UnitType type, int amount = 1) =>
            new Command { Type = CommandType.CancelTraining, BaseIndex = baseIndex, ItemType = (int)type, Slot = amount };

        public static Command SetRally(int baseIndex, Vec2 position) =>
            new Command { Type = CommandType.SetRally, BaseIndex = baseIndex, Position = position };

        public static Command ClearRally(int baseIndex) =>
            new Command { Type = CommandType.ClearRally, BaseIndex = baseIndex };

        public static Command BuildTurret(int baseIndex, int slot, TurretType type) =>
            new Command { Type = CommandType.BuildTurret, BaseIndex = baseIndex, Slot = slot, ItemType = (int)type };

        /// <summary>Stops a turret that is still being built and refunds its full cost.</summary>
        public static Command CancelTurret(int baseIndex, int slot) =>
            new Command { Type = CommandType.CancelTurret, BaseIndex = baseIndex, Slot = slot };

        public static Command UpgradeBase(int baseIndex) =>
            new Command { Type = CommandType.UpgradeBase, BaseIndex = baseIndex };

        public static Command CancelUpgrade(int baseIndex) =>
            new Command { Type = CommandType.CancelUpgrade, BaseIndex = baseIndex };

        public static Command UpgradeStructure(int baseIndex, StructureType type) =>
            new Command { Type = CommandType.UpgradeStructure, BaseIndex = baseIndex, ItemType = (int)type };

        /// <summary>Stops an upgrade of a structure and refunds its full cost.</summary>
        public static Command CancelStructure(int baseIndex, StructureType type) =>
            new Command { Type = CommandType.CancelStructure, BaseIndex = baseIndex, ItemType = (int)type };

        private static Command ForUnits(CommandType type, EntityId[] units, int count, bool queued,
            Vec2 position = default, EntityId target = default) =>
            new Command
            {
                Type = type, Units = units, UnitCount = count, Position = position, Target = target, Queued = queued
            };
    }
}
