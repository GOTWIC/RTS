using System;

namespace Rts.Sim
{
    // Internal structs and the flat copies of GameData that the per-tick code reads.
    public sealed partial class World
    {
        private const float UnitGridCell = 40f;
        private const float ObstacleLookahead = 80f;
        private const float ObstacleMargin = 3f;
        private const int MaxPendingRejections = 4096;

        private const byte EngageFree = 0;
        private const byte EngageActive = 1;
        private const byte EngageReturning = 2;

        // Only 4-byte fields: orders are saved and hashed as raw bytes, so there must be no padding.
        private struct Order
        {
            public OrderType Type;
            public EntityId Target;
            public Vec2 Position;
            /// <summary>Patrol: the other end.</summary>
            public Vec2 Origin;
            public float SpeedCap;
            /// <summary>The formation to travel in, 0 for none. Negative while a ship that joined it is not in its place yet.</summary>
            public int Formation;
        }

        private struct Goal
        {
            public Vec2 Position;
            /// <summary>Distance from the position at which to stop.</summary>
            public float StopDistance;
            public float Speed;
            public bool Active;
            /// <summary>Slow down on approach. Off for waypoints that are passed through.</summary>
            public bool Brake;
        }

        private struct UnitRuntime
        {
            public float Speed;
            public float SpeedGain; // Per tick
            public float Braking; // Per second squared
            public float TurnCos;
            public float TurnSin;
            public float Radius;
            public float MaxHp;
            public float Vision;
            public float AcquireRange;
            public float EngageRange; // Weapon or repair range, 0 if it has neither
            public float MinRange;
            public float RepairPerTick;
            public float Priority;
            public int Armour;
            public int Population;
            public int FormationRank;
            public int Size;
            public float ShieldRadius;
            public float ShieldReduction;
            public float ShieldHp;
            public float ShieldRecharge;
            public float JamRadius;
            public int CloakTicks; // 0 for ships without a cloak
            public int HangarSize;
            public bool IsCraft;
            public bool HasSecondary;
            public bool OpensWormholes;
            public bool HasWeapon;
            public bool CanRepair;
            public bool CanCapture;
        }

        private struct TurretRuntime
        {
            public float MaxHp;
            public float TurnCos;
            public float TurnSin;
            public int Armour;
            public int Weapon;
        }

        private struct WeaponRuntime
        {
            public ProjectileKind Kind;
            public int DamageRow; // Start of its row in _damageTable
            public int CooldownTicks;
            public float Damage;
            public float Range;
            public float MinRange;
            public float Speed;
            public float Splash;
            public float Scatter;
            public float ArcCos;
            public float VoidCost;
            public int DisableTicks;
            public int SmallestTarget;
            public bool IgnoresShields;
        }

        // Derived from units, bases and queues; rebuilt after a load instead of saved.
        private struct FactionTotals
        {
            public int Units;
            public int Conquerors;
            public int Population;
            public int PopulationQueued;
            public int PopulationCap;
            public int Bases;
            public int Homes; // Those among them that nobody can take
            public float MetalPerSecond;
            public float EnergyPerSecond;
            public int MetalStorage;
            public int EnergyStorage;
            public float VoidPerSecond;
            public int VoidStorage;
            public int VoidBases;
        }

        private UnitRuntime[] _unitStats;
        private float[] _unitRadius;
        private readonly float[] _noRadius = new float[256];
        private TurretRuntime[] _turretStats;
        private WeaponRuntime[] _weapons; // Unit types, then turret types, then the second weapons of unit types
        private float[] _damageTable; // damage type * ArmourClassCount + armour
        private Vec2[] _turretDirections;
        private float _largestUnitRadius;
        private float[] _unitBeyond; // How far bow and stern stick out of the circle
        private float _largestBeyond;
        private float _baseGridReach;

        private void BuildTables()
        {
            int unitTypes = _data.Units.Length, turretTypes = _data.Turrets.Length;
            _unitStats = new UnitRuntime[unitTypes];
            _unitRadius = new float[unitTypes];
            _unitBeyond = new float[unitTypes];
            _turretStats = new TurretRuntime[turretTypes];
            _weapons = new WeaponRuntime[unitTypes * 2 + turretTypes];
            float longestReach = 0f;

            for (int t = 0; t < unitTypes; t++)
            {
                UnitDef def = _data.Units[t];
                float turn = TurnPerTick(def.TurnRateDegrees);
                bool armed = def.Weapon != null;
                bool repairs = !armed && def.RepairPerSecond > 0f && def.RepairRange > 0f;
                float engage = armed ? def.Weapon.Range : repairs ? def.RepairRange : def.Hangar != null ? def.Hangar.Range : 0f;
                _unitStats[t] = new UnitRuntime
                {
                    Speed = def.Speed,
                    SpeedGain = def.Acceleration * _dt,
                    Braking = def.Acceleration * 2f,
                    TurnCos = MathF.Cos(turn),
                    TurnSin = MathF.Sin(turn),
                    Radius = def.Radius,
                    MaxHp = def.MaxHp,
                    Vision = def.Vision,
                    AcquireRange = MathF.Max(def.AcquireRange, engage),
                    EngageRange = engage,
                    MinRange = armed ? def.Weapon.MinRange : 0f,
                    RepairPerTick = repairs ? def.RepairPerSecond * _dt : 0f,
                    Priority = def.TargetPriority,
                    Armour = (int)def.Armour,
                    Population = def.Population,
                    FormationRank = def.FormationRank,
                    Size = (int)def.Size,
                    ShieldRadius = def.Shield != null ? def.Shield.Radius : 0f,
                    ShieldReduction = def.Shield != null ? def.Shield.Reduction : 0f,
                    ShieldHp = def.Shield != null ? def.Shield.Hp : 0f,
                    ShieldRecharge = def.Shield != null ? def.Shield.Recharge : 0f,
                    JamRadius = def.JamRadius,
                    CloakTicks = (int)MathF.Ceiling(def.CloakDelay * _config.TickRate),
                    HangarSize = def.Hangar != null ? def.Hangar.Capacity : 0,
                    IsCraft = def.IsCraft,
                    HasSecondary = def.Secondary != null,
                    OpensWormholes = def.OpensWormholes,
                    HasWeapon = armed,
                    CanRepair = repairs,
                    CanCapture = def.CanCapture
                };
                _unitRadius[t] = def.Radius;
                _largestUnitRadius = MathF.Max(_largestUnitRadius, def.Radius);
                _unitBeyond[t] = def.HalfLength > def.Radius ? def.HalfLength - def.Radius + 3f : 0f; // Bow and stern do not touch either
                _largestBeyond = MathF.Max(_largestBeyond, _unitBeyond[t]);
                longestReach = MathF.Max(longestReach, _unitStats[t].AcquireRange);
                if (armed)
                {
                    _weapons[t] = ToRuntime(def.Weapon);
                    longestReach = MathF.Max(longestReach, def.Weapon.SplashRadius);
                }
                if (def.Secondary == null) continue;
                _weapons[SecondaryWeapon(t)] = ToRuntime(def.Secondary);
                longestReach = MathF.Max(longestReach, MathF.Max(def.Secondary.Range, def.Secondary.SplashRadius));
            }
            for (int t = 0; t < turretTypes; t++)
            {
                TurretDef def = _data.Turrets[t];
                float turn = TurnPerTick(def.TurnRateDegrees);
                _turretStats[t] = new TurretRuntime
                {
                    MaxHp = def.MaxHp, TurnCos = MathF.Cos(turn), TurnSin = MathF.Sin(turn),
                    Armour = (int)def.Armour, Weapon = unitTypes + t
                };
                _weapons[unitTypes + t] = ToRuntime(def.Weapon);
                longestReach = MathF.Max(longestReach, def.Weapon.SplashRadius);
            }

            _damageTable = new float[GameData.DamageTypeCount * GameData.ArmourClassCount];
            for (int d = 0; d < GameData.DamageTypeCount; d++)
                for (int a = 0; a < GameData.ArmourClassCount; a++)
                    _damageTable[d * GameData.ArmourClassCount + a] = _data.DamageTable[d, a];

            _turretDirections = new Vec2[TurretSlots];
            for (int s = 0; s < TurretSlots; s++)
            {
                float angle = MathF.PI * 2f * s / TurretSlots;
                _turretDirections[s] = new Vec2(MathF.Sin(angle), MathF.Cos(angle));
            }
            // Anything a weapon can touch at a base must be found from the shooter's cell.
            float beyond = 0f;
            for (int k = 0; k < BaseKindCount; k++)
                beyond = MathF.Max(beyond, _data.RingOf((BaseKind)k) + _data.TurretRadius - _data.RadiusOf((BaseKind)k));
            _baseGridReach = longestReach + beyond + 1f;
        }

        private float TurnPerTick(float degreesPerSecond) =>
            MathF.Min(degreesPerSecond * SimMath.DegToRad * _dt, MathF.PI * 0.5f);

        private WeaponRuntime ToRuntime(WeaponDef def) => new WeaponRuntime
        {
            Kind = def.Kind,
            DamageRow = (int)def.DamageType * GameData.ArmourClassCount,
            CooldownTicks = Math.Max(1, (int)MathF.Round(def.Cooldown * _config.TickRate)),
            Damage = def.Damage,
            Range = def.Range,
            MinRange = def.MinRange,
            Speed = def.ProjectileSpeed,
            Splash = def.SplashRadius,
            Scatter = def.Scatter,
            VoidCost = def.VoidCost,
            DisableTicks = (int)MathF.Round(def.DisableSeconds * _config.TickRate),
            SmallestTarget = (int)def.SmallestTarget,
            IgnoresShields = def.IgnoresShields,
            ArcCos = def.FireArcDegrees >= 360f ? -2f : MathF.Cos(def.FireArcDegrees * 0.5f * SimMath.DegToRad)
        };

        /// <summary>Definition behind a weapon index from an event or projectile. Null for an unknown index.</summary>
        public WeaponDef GetWeapon(int weaponIndex)
        {
            if (weaponIndex < 0 || weaponIndex >= _weapons.Length) return null;
            return _data.WeaponAt(weaponIndex);
        }

        private int SecondaryWeapon(int type) => _data.Units.Length + _data.Turrets.Length + type;
    }
}
