using System;

namespace Rts.Sim
{
    /// <summary>
    /// The authoritative game simulation. Single-threaded and deterministic: the same config, seed and commands on
    /// the same machine give the same <see cref="ComputeStateHash"/>.
    /// <para>
    /// Use: create it, call <see cref="Submit"/> for incoming commands between ticks, call <see cref="Step"/> at
    /// <see cref="TickRate"/> Hz, then read <see cref="Events"/> and query what each viewer may see.
    /// </para>
    /// <para>
    /// Methods that take a <c>viewer</c> only return what that faction can see. Pass <see cref="ServerView"/> to
    /// see everything. Never forward ServerView results to a client.
    /// </para>
    /// </summary>
    public sealed partial class World
    {
        public const int Neutral = 0;
        public const int ServerView = -1;
        public const int TurretSlots = 6;
        /// <summary>Different ship types that one base can have waiting.</summary>
        public const int QueueTypes = 16;
        /// <summary>Ships of one type that one base can have waiting.</summary>
        public const int MaxQueued = 999;
        public const int MaxPathPoints = 64;
        public const int StructureCount = 6;
        public const int BaseKindCount = 4;
        /// <summary>Limited by the bits in <see cref="BaseInfo.Levels"/>.</summary>
        public const int MaxStructureLevels = 7;

        private readonly WorldConfig _config;
        private readonly GameData _data;
        private readonly float _half;
        private readonly float _dt;
        private readonly int _factionCapacity; // Highest faction id

        private int _tick;
        private SimRandom _random;
        private bool _stepping;

        // Units (struct of arrays, indexed by slot)
        private readonly SlotPool _units;
        private readonly byte[] _uType;
        private readonly ushort[] _uFaction;
        private readonly Vec2[] _uPos;
        private readonly Vec2[] _uFacing;
        private readonly float[] _uSpeed;
        private readonly float[] _uHp;
        private readonly int[] _uNextFire;
        private readonly EntityId[] _uTarget;
        private readonly Order[] _uOrder;
        private readonly Order[] _uQueue; // MaxQueuedOrders per unit
        private readonly byte[] _uQueueCount;
        private readonly Vec2[] _uGuard; // Where the current fight started
        private readonly byte[] _uEngage;
        private readonly Vec2[] _uStuckFrom;
        private readonly byte[] _uStuckStrikes;
        private readonly sbyte[] _uDetour; // Sign: side taken around obstacles. Size: ticks to remember it

        // Movement intent, rewritten every tick
        private readonly Goal[] _goals;
        private readonly Vec2[] _look;

        // Bases
        private int _baseCount;
        private Vec2[] _bPos;
        private Vec2[] _bSpawnDirection;
        private ushort[] _bOwner;
        private int[] _bTier; // 0-based
        private byte[] _bKind;
        private float[] _bUpgrade; // Seconds done, -1 when not upgrading
        private byte[] _bHasRally;
        private Vec2[] _bRally;
        private int[] _bRallyCount;
        private ushort[] _bCapturer;
        private float[] _bCapture; // 0 to 1
        private byte[] _bContested;
        private byte[] _bQueue; // Types in the order they are built, QueueTypes per base
        private int[] _bQueueAmount; // How many of each
        private int[] _bQueueCount; // Types in use
        private byte[] _bBuilding; // A ship of the first type is on the pad and has its population reserved
        private float[] _bProduction; // Seconds done on it; that share of its price is paid
        private int[] _bActiveTurrets;
        private byte[] _bHome; // The base its owner started on
        private int[] _bProtectedUntil; // Tick
        private float[] _bShield; // Hit points left
        private int[] _bShieldDownUntil; // Tick, 0 while the shield works
        private int[] _bShieldHit; // Tick of the last damage
        private float[] _bHull; // Hit points left of a home station
        private int[] _bHullHit; // Tick of the last damage

        // Structures, StructureCount per base
        private byte[] _sLevel; // 1-based, 0 when not built
        private float[] _sUpgrade; // Seconds done, -1 when not upgrading

        // Turrets, TurretSlots per base
        private byte[] _tState;
        private byte[] _tType;
        private ushort[] _tGeneration;
        private Vec2[] _tPos;
        private Vec2[] _tFacing;
        private float[] _tHp;
        private float[] _tProgress; // Seconds built
        private int[] _tBlockedUntil; // Tick from which something can be built in an empty slot, 0 for always
        private EntityId[] _tTarget;
        private int[] _tNextFire;

        // Projectiles
        private readonly SlotPool _projectiles;
        private readonly Vec2[] _pPos;
        private readonly Vec2[] _pVelocity;
        private readonly Vec2[] _pTargetPos;
        private readonly EntityId[] _pTarget;
        private readonly EntityId[] _pSource;
        private readonly ushort[] _pFaction;
        private readonly byte[] _pWeapon;
        private readonly int[] _pStart;
        private readonly int[] _pEnd;

        // Factions, index 0 is neutral
        private readonly byte[] _fState;
        private readonly byte[] _fController;
        private readonly int[] _fAlliance; // 0 for none
        private readonly double[] _fMetal;
        private readonly double[] _fEnergy;
        private readonly double[] _fVoid;
        private readonly FactionStats[] _fStats;
        private readonly FactionTotals[] _fTotals;

        // Asteroids and other fixed geometry
        private Vec2[] _asteroidPos = Array.Empty<Vec2>();
        private float[] _asteroidRadius = Array.Empty<float>();
        private Vec2[] _obstaclePos;
        private float[] _obstacleRadius;
        private StaticCircleGrid _obstacleGrid;
        private StaticCircleGrid _baseGrid;

        private readonly SpatialGrid _grid;
        private bool _gridDirty = true;
        private readonly SpatialGrid _projectileGrid;
        private bool _projectileGridDirty = true;

        // Deaths are collected and carried out together, so two units can kill each other in the same tick.
        private readonly int[] _dying;
        private readonly ushort[] _dyingBy;
        private int _dyingCount;
        private int[] _dyingTurrets;
        private ushort[] _dyingTurretsBy;
        private int _dyingTurretCount;

        private readonly int[] _scratch;

        private SimEvent[] _events = new SimEvent[256];
        private int _eventCount;
        private SimEvent[] _pendingEvents = new SimEvent[64];
        private int _pendingEventCount;

        /// <summary>Creates a new match. Throws <see cref="ArgumentException"/> if the config is invalid.</summary>
        public World(WorldConfig config) : this(config, true)
        {
            _random = new SimRandom(config.Seed);
            MapDefinition map = config.Map ?? MapGenerator.Generate(config.MapSettings, config.MapHalfSize,
                config.FactionCount, config.Data, config.Seed);
            LoadMap(map);
            BuildStaticGrids();
            StartMatch(map);
            EnsureGrid();
            RefreshAllVision();
        }

        // Allocates everything that does not depend on the map.
        private World(WorldConfig config, bool _)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            config.Validate();
            _config = config;
            _data = config.Data;
            _half = config.MapHalfSize;
            _dt = 1f / config.TickRate;
            _factionCapacity = config.FactionCapacity;

            int units = config.MaxUnits;
            _units = new SlotPool(EntityKind.Unit, units);
            _uType = new byte[units];
            _uFaction = new ushort[units];
            _uPos = new Vec2[units];
            _uFacing = new Vec2[units];
            _uSpeed = new float[units];
            _uHp = new float[units];
            _uNextFire = new int[units];
            _uTarget = new EntityId[units];
            _uOrder = new Order[units];
            _uQueue = new Order[units * config.MaxQueuedOrders];
            _uQueueCount = new byte[units];
            _uGuard = new Vec2[units];
            _uEngage = new byte[units];
            _uStuckFrom = new Vec2[units];
            _uStuckStrikes = new byte[units];
            _uDetour = new sbyte[units];
            _goals = new Goal[units];
            _look = new Vec2[units];
            _dying = new int[units];
            _dyingBy = new ushort[units];
            _commandStamp = new int[units];
            _uDisabledUntil = new int[units];
            _uVisibleUntil = new int[units];
            _uShield = new float[units];
            _uShieldDownUntil = new int[units];
            _uShieldHit = new int[units];
            _uCarrier = new EntityId[units];
            _uAboard = new byte[units];
            _uAway = new byte[units];
            _uHangarWork = new float[units];
            _uTarget2 = new EntityId[units];
            _uNextFire2 = new int[units];
            _uReadyAt = new int[units];
            _cover = new int[units];
            Array.Fill(_cover, -1);

            int projectiles = config.MaxProjectiles;
            _projectiles = new SlotPool(EntityKind.Projectile, projectiles);
            _pPos = new Vec2[projectiles];
            _pVelocity = new Vec2[projectiles];
            _pTargetPos = new Vec2[projectiles];
            _pTarget = new EntityId[projectiles];
            _pSource = new EntityId[projectiles];
            _pFaction = new ushort[projectiles];
            _pWeapon = new byte[projectiles];
            _pStart = new int[projectiles];
            _pEnd = new int[projectiles];
            _scratch = new int[Math.Max(units, projectiles)];

            int factions = _factionCapacity + 1;
            _fState = new byte[factions];
            _fController = new byte[factions];
            _fAlliance = new int[factions];
            _fMetal = new double[factions];
            _fEnergy = new double[factions];
            _fVoid = new double[factions];
            _fStats = new FactionStats[factions];
            _fTotals = new FactionTotals[factions];

            int perCommand = Math.Min(config.MaxUnitsPerCommand, units);
            _commandUnits = new int[perCommand];
            _commandKeys = new float[perCommand];
            AllocateFormations(units, perCommand);

            BuildTables();
            _grid = new SpatialGrid(_half, UnitGridCell, units);
            _projectileGrid = new SpatialGrid(_half, 100f, projectiles);
            AllocateVision();
        }

        // ------------------------------------------------------------------ Public state

        public WorldConfig Config => _config;
        public GameData Data => _data;
        public int Tick => _tick;
        public int TickRate => _config.TickRate;
        /// <summary>Simulated seconds since the start.</summary>
        public double Time => (double)_tick / _config.TickRate;
        public float MapHalfSize => _half;
        public int UnitCount => _units.Count;
        public int ProjectileCount => _projectiles.Count;
        public int BaseCount => _baseCount;
        public int AsteroidCount => _asteroidPos.Length;
        /// <summary>Highest faction id that can exist.</summary>
        public int MaxFactionId => _factionCapacity;

        /// <summary>
        /// What happened in the last <see cref="Step"/>, plus anything caused by calls made just before it. Valid
        /// until the next Step. Unfiltered: see <see cref="FilterEvent"/>.
        /// </summary>
        public ReadOnlySpan<SimEvent> Events => new ReadOnlySpan<SimEvent>(_events, 0, _eventCount);

        public Asteroid GetAsteroid(int index) => new Asteroid(_asteroidPos[index], _asteroidRadius[index]);

        // ------------------------------------------------------------------ Tick

        /// <summary>Advances the simulation by one tick.</summary>
        public void Step()
        {
            SwapEvents();
            EnsureGrid();
            _stepping = true;
            _tick++;

            UpdateEconomy();
            UpdateBases();
            // From here to MoveUnits the grid holds where everything was at the end of the last tick.
            UpdateShipShields();
            UpdateUnits();
            UpdateTurrets();
            UpdateProjectiles();
            RemoveDead();
            UpdateCaptures();
            MoveUnits();
            UpdateHangars();
            UpdateWormholes();

            _gridDirty = true;
            _projectileGridDirty = true;
            EnsureGrid();
            UpdateVision();
            UpdateMatch();
            _stepping = false;
            // Eliminating a faction in UpdateMatch removes units after the rebuild above.
            EnsureGrid();
        }

        private void EnsureGrid()
        {
            if (!_gridDirty) return;
            _grid.Build(_units.Alive, _uPos, _uFaction, _uType, _unitRadius, _units.High);
            _gridDirty = false;
        }

        // ------------------------------------------------------------------ Events

        private void SwapEvents()
        {
            if (_pendingEventCount > _events.Length) Array.Resize(ref _events, _pendingEventCount * 2);
            Array.Copy(_pendingEvents, _events, _pendingEventCount);
            _eventCount = _pendingEventCount;
            _pendingEventCount = 0;
        }

        private void Emit(in SimEvent e)
        {
            if (_stepping)
            {
                if (_eventCount == _events.Length) Array.Resize(ref _events, _events.Length * 2);
                _events[_eventCount++] = e;
                return;
            }
            // A client that floods bad commands must not be able to grow this without limit.
            if (e.Type == SimEventType.OrderRejected && _pendingEventCount >= MaxPendingRejections) return;
            if (_pendingEventCount == _pendingEvents.Length) Array.Resize(ref _pendingEvents, _pendingEvents.Length * 2);
            _pendingEvents[_pendingEventCount++] = e;
        }

        // ------------------------------------------------------------------ Units

        // Returns the slot, or -1 when the world is full.
        private int CreateUnit(int type, int faction, Vec2 position, Vec2 facing)
        {
            int i = _units.Allocate();
            if (i < 0) return -1;
            _uType[i] = (byte)type;
            _uFaction[i] = (ushort)faction;
            _uPos[i] = ClampToMap(position, _unitRadius[type]);
            _uFacing[i] = facing;
            _uSpeed[i] = 0f;
            _uHp[i] = _unitStats[type].MaxHp;
            _uNextFire[i] = _tick;
            _uTarget[i] = EntityId.None;
            _uOrder[i] = default;
            _uFormation[i] = 0;
            _uQueueCount[i] = 0;
            _uGuard[i] = _uPos[i];
            _uEngage[i] = EngageFree;
            _uStuckFrom[i] = _uPos[i];
            _uStuckStrikes[i] = 0;
            _uDetour[i] = 0;
            ResetSpecials(i, type);

            ref FactionTotals totals = ref _fTotals[faction];
            totals.Units++;
            totals.Population += _unitStats[type].Population;
            if (_unitStats[type].CanCapture) totals.Conquerors++;
            _gridDirty = true;

            Emit(new SimEvent
            {
                Type = SimEventType.UnitSpawned, Faction = (ushort)faction, Source = _units.IdOf(i),
                Position = _uPos[i], Item = type
            });
            return i;
        }

        private void RemoveUnit(int i, int killer, bool landed = false)
        {
            int faction = _uFaction[i], type = _uType[i];
            if (!landed)
            {
                Emit(new SimEvent
                {
                    Type = SimEventType.UnitDied, Faction = (ushort)faction, OtherFaction = (ushort)killer,
                    Source = _units.IdOf(i), Position = _uPos[i], Item = type
                });
            }
            int carrier = _unitStats[type].IsCraft ? _units.Resolve(_uCarrier[i]) : -1;
            if (carrier >= 0) _uAway[carrier]--;
            ref FactionTotals totals = ref _fTotals[faction];
            totals.Units--;
            totals.Population -= _unitStats[type].Population;
            if (_unitStats[type].CanCapture) totals.Conquerors--;
            _uQueueCount[i] = 0;
            _units.Free(i);
            // Between RemoveDead and MoveUnits the grid keeps the dead entry, and every reader checks for it.
            _gridDirty = true;
        }

        private void RemoveDead()
        {
            for (int k = 0; k < _dyingCount; k++)
            {
                int i = _dying[k], killer = _dyingBy[k];
                _fStats[_uFaction[i]].UnitsLost++;
                _fStats[killer].UnitsKilled++;
                RemoveUnit(i, killer);
            }
            _dyingCount = 0;
            for (int k = 0; k < _dyingTurretCount; k++) DestroyTurret(_dyingTurrets[k], _dyingTurretsBy[k]);
            _dyingTurretCount = 0;
        }

        private Vec2 ClampToMap(Vec2 p, float margin)
        {
            float limit = _half - margin;
            return new Vec2(SimMath.Clamp(p.X, -limit, limit), SimMath.Clamp(p.Z, -limit, limit));
        }

        // ------------------------------------------------------------------ Trusted server calls

        /// <summary>Server only: puts a unit on the map for free. Returns None when the arguments are bad or the world is full.</summary>
        public EntityId SpawnUnit(UnitType type, int faction, Vec2 position)
        {
            if ((int)type >= _unitStats.Length || !IsFactionId(faction) || !position.IsFinite) return EntityId.None;
            if (faction != Neutral && _fState[faction] != (byte)FactionState.Alive) return EntityId.None;
            int i = CreateUnit((int)type, faction, position, new Vec2(0f, 1f));
            return i < 0 ? EntityId.None : _units.IdOf(i);
        }

        /// <summary>Server only: removes a unit. Returns false if it does not exist.</summary>
        public bool KillUnit(EntityId id)
        {
            int i = _units.Resolve(id);
            if (i < 0) return false;
            _fStats[_uFaction[i]].UnitsLost++;
            RemoveUnit(i, Neutral);
            return true;
        }

        /// <summary>Server only: sets hit points, clamped to 1..max.</summary>
        public bool SetUnitHp(EntityId id, float hp)
        {
            int i = _units.Resolve(id);
            if (i < 0 || !SimMath.IsFinite(hp)) return false;
            _uHp[i] = SimMath.Clamp(hp, 1f, _unitStats[_uType[i]].MaxHp);
            return true;
        }

        /// <summary>Server only: overwrites a faction's stored resources.</summary>
        public bool SetResources(int faction, float metal, float energy)
        {
            if (faction <= Neutral || faction > _factionCapacity) return false;
            if (!SimMath.IsFinite(metal) || !SimMath.IsFinite(energy)) return false;
            _fMetal[faction] = MathF.Max(0f, metal);
            _fEnergy[faction] = MathF.Max(0f, energy);
            return true;
        }

        /// <summary>Server only: overwrites a faction's stored void energy. More than its void bases hold is lost at the next tick.</summary>
        public bool SetVoid(int faction, float amount)
        {
            if (faction <= Neutral || faction > _factionCapacity || !SimMath.IsFinite(amount)) return false;
            _fVoid[faction] = MathF.Max(0f, amount);
            return true;
        }

        private bool IsFactionId(int faction) => faction >= 0 && faction <= _factionCapacity;

        private bool IsAliveFaction(int faction) =>
            faction > Neutral && faction <= _factionCapacity && _fState[faction] == (byte)FactionState.Alive;
    }
}
