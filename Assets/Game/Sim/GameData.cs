using System;

namespace Rts.Sim
{
    /// <summary>An amount of both resources.</summary>
    public readonly struct Cost
    {
        public readonly int Metal;
        public readonly int Energy;

        public Cost(int metal, int energy)
        {
            Metal = metal;
            Energy = energy;
        }

        public override string ToString() => $"{Metal}M {Energy}E";
    }

    public sealed class WeaponDef
    {
        public ProjectileKind Kind = ProjectileKind.Instant;
        public DamageType DamageType = DamageType.Kinetic;
        public float Damage = 10f;
        /// <summary>Measured from the shooter's centre to the target's edge.</summary>
        public float Range = 80f;
        /// <summary>Targets closer than this cannot be hit.</summary>
        public float MinRange;
        /// <summary>Seconds between shots.</summary>
        public float Cooldown = 1f;
        /// <summary>Units per second. Ignored for instant weapons.</summary>
        public float ProjectileSpeed = 150f;
        /// <summary>0 for no splash. Damage falls off to half at the edge. Never hurts the shooter's own side.</summary>
        public float SplashRadius;
        /// <summary>Ballistic shots land up to this far from the aim point.</summary>
        public float Scatter;
        /// <summary>Total width of the arc in front of the shooter in which it can fire. 360 for a full turret.</summary>
        public float FireArcDegrees = 360f;
    }

    public sealed class UnitDef
    {
        public string Name = "";
        public Cost Cost;
        /// <summary>Seconds at a tier 1 base.</summary>
        public float BuildTime = 10f;
        public float MaxHp = 100f;
        public ArmourClass Armour = ArmourClass.Light;
        public float Speed = 40f;
        public float Acceleration = 40f;
        public float TurnRateDegrees = 180f;
        public float Radius = 4f;
        public float Vision = 200f;
        /// <summary>How far an idle or attack-moving unit looks for something to do. At least the weapon range is used.</summary>
        public float AcquireRange = 140f;
        /// <summary>Null for unarmed units.</summary>
        public WeaponDef Weapon;
        public float RepairPerSecond;
        public float RepairRange;
        public bool CanCapture;
        public int Population = 1;
        /// <summary>Multiplier on how attractive this unit is to enemies choosing a target.</summary>
        public float TargetPriority = 1f;
        /// <summary>Lower ranks stand further forward in a formation.</summary>
        public int FormationRank;
    }

    public sealed class TurretDef
    {
        public string Name = "";
        public Cost Cost;
        public float BuildTime = 15f;
        public float MaxHp = 500f;
        public ArmourClass Armour = ArmourClass.Structure;
        public float TurnRateDegrees = 180f;
        public WeaponDef Weapon = new WeaponDef();
    }

    public sealed class BaseTierDef
    {
        public float MetalPerSecond = 4f;
        public float EnergyPerSecond = 2f;
        public int MetalStorage = 1000;
        public int EnergyStorage = 500;
        public int Population = 20;
        /// <summary>Multiplier on unit and turret build speed.</summary>
        public float BuildSpeed = 1f;
        public float Vision = 300f;
        /// <summary>Price and duration of going from this tier to the next one. Unused for the last tier.</summary>
        public Cost UpgradeCost;
        public float UpgradeTime = 30f;
        /// <summary>Turrets a neutral base of this tier starts with.</summary>
        public TurretType[] NeutralGarrison = Array.Empty<TurretType>();
    }

    /// <summary>
    /// Every gameplay number. Fill it in code (or from ScriptableObjects on the Unity side) before creating a world,
    /// and do not change it afterwards: the world copies the values into flat tables at start-up.
    /// </summary>
    public sealed class GameData
    {
        public const int ArmourClassCount = 4;
        public const int DamageTypeCount = 5;

        /// <summary>Indexed by <see cref="UnitType"/>.</summary>
        public UnitDef[] Units = Array.Empty<UnitDef>();
        /// <summary>Indexed by <see cref="TurretType"/>.</summary>
        public TurretDef[] Turrets = Array.Empty<TurretDef>();
        /// <summary>Tier 1 is index 0.</summary>
        public BaseTierDef[] BaseTiers = Array.Empty<BaseTierDef>();
        /// <summary>Damage multiplier, [damage type, armour class].</summary>
        public float[,] DamageTable = new float[DamageTypeCount, ArmourClassCount];

        // Bases and capture
        public float BaseRadius = 40f;
        /// <summary>Distance of the six turrets from the base centre.</summary>
        public float TurretRingRadius = 30f;
        public float TurretRadius = 6f;
        public float CaptureRadius = 95f;
        public float CaptureTime = 8f;
        /// <summary>Capture progress lost per second while nobody is capturing, as a multiple of the gain rate.</summary>
        public float CaptureDecayRate = 1.5f;
        /// <summary>Built instantly for the new owner of a captured base.</summary>
        public TurretType CaptureTurret = TurretType.Laser;

        // Faction start
        public Cost StartResources = new Cost(600, 300);
        public TurretType[] StartTurrets = { TurretType.Laser, TurretType.Flak };
        public UnitType[] StartUnits = { UnitType.Scout, UnitType.Fighter, UnitType.Fighter, UnitType.Fighter };
        /// <summary>Hard limit per faction, whatever its bases allow.</summary>
        public int MaxPopulation = 400;

        // Unit behaviour
        /// <summary>How far an idle or attack-moving unit may be lured from where the fight started.</summary>
        public float LeashDistance = 180f;

        public static GameData CreateDefault()
        {
            var data = new GameData
            {
                Units = new[]
                {
                    new UnitDef
                    {
                        Name = "Scout", Cost = new Cost(40, 0), BuildTime = 5f, MaxHp = 60f, Armour = ArmourClass.Light,
                        Speed = 75f, Acceleration = 90f, TurnRateDegrees = 300f, Radius = 3f, Vision = 380f,
                        AcquireRange = 90f, TargetPriority = 0.8f, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Kinetic, Damage = 4f, Range = 65f,
                            Cooldown = 0.6f, FireArcDegrees = 60f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Fighter", Cost = new Cost(60, 0), BuildTime = 7f, MaxHp = 110f,
                        Armour = ArmourClass.Light, Speed = 52f, Acceleration = 60f, TurnRateDegrees = 240f,
                        Radius = 3.5f, Vision = 200f, AcquireRange = 130f, FormationRank = 1,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Kinetic, Damage = 9f, Range = 75f,
                            Cooldown = 0.6f, FireArcDegrees = 50f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Frigate", Cost = new Cost(140, 30), BuildTime = 14f, MaxHp = 360f,
                        Armour = ArmourClass.Heavy, Speed = 34f, Acceleration = 25f, TurnRateDegrees = 100f,
                        Radius = 6f, Vision = 200f, AcquireRange = 140f, Population = 2, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Flak, Damage = 20f, Range = 85f,
                            Cooldown = 0.8f, ProjectileSpeed = 180f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Artillery", Cost = new Cost(170, 60), BuildTime = 18f, MaxHp = 150f,
                        Armour = ArmourClass.Medium, Speed = 24f, Acceleration = 15f, TurnRateDegrees = 60f,
                        Radius = 6f, Vision = 170f, AcquireRange = 260f, Population = 3, TargetPriority = 1.3f,
                        FormationRank = 4,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Ballistic, DamageType = DamageType.Siege, Damage = 85f, Range = 260f,
                            MinRange = 70f, Cooldown = 4f, ProjectileSpeed = 130f, SplashRadius = 24f, Scatter = 5f,
                            FireArcDegrees = 30f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Conqueror", Cost = new Cost(220, 100), BuildTime = 25f, MaxHp = 450f,
                        Armour = ArmourClass.Heavy, Speed = 30f, Acceleration = 20f, TurnRateDegrees = 90f,
                        Radius = 7f, Vision = 180f, CanCapture = true, Population = 3, TargetPriority = 1.5f,
                        FormationRank = 3
                    },
                    new UnitDef
                    {
                        Name = "Support", Cost = new Cost(110, 70), BuildTime = 15f, MaxHp = 200f,
                        Armour = ArmourClass.Medium, Speed = 38f, Acceleration = 35f, TurnRateDegrees = 160f,
                        Radius = 5f, Vision = 200f, AcquireRange = 150f, RepairPerSecond = 14f, RepairRange = 70f,
                        Population = 2, TargetPriority = 1.3f, FormationRank = 2
                    }
                },
                Turrets = new[]
                {
                    new TurretDef
                    {
                        Name = "Missile", Cost = new Cost(180, 80), BuildTime = 20f, MaxHp = 600f, TurnRateDegrees = 120f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 55f, Range = 210f,
                            Cooldown = 2.5f, ProjectileSpeed = 130f, SplashRadius = 16f, FireArcDegrees = 30f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Laser", Cost = new Cost(140, 60), BuildTime = 15f, MaxHp = 550f, TurnRateDegrees = 240f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Laser, Damage = 12f, Range = 170f,
                            Cooldown = 0.35f, FireArcDegrees = 20f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Flak", Cost = new Cost(120, 30), BuildTime = 12f, MaxHp = 550f, TurnRateDegrees = 300f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Flak, Damage = 9f, Range = 140f,
                            Cooldown = 0.25f, FireArcDegrees = 40f
                        }
                    }
                },
                BaseTiers = new[]
                {
                    new BaseTierDef
                    {
                        MetalPerSecond = 9f, EnergyPerSecond = 3.5f, MetalStorage = 1000, EnergyStorage = 500,
                        Population = 25, BuildSpeed = 1f, Vision = 300f, UpgradeCost = new Cost(400, 200),
                        UpgradeTime = 40f,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak }
                    },
                    new BaseTierDef
                    {
                        MetalPerSecond = 15f, EnergyPerSecond = 6.5f, MetalStorage = 2000, EnergyStorage = 1000,
                        Population = 40, BuildSpeed = 1.25f, Vision = 340f, UpgradeCost = new Cost(900, 500),
                        UpgradeTime = 70f,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak, TurretType.Missile }
                    },
                    new BaseTierDef
                    {
                        MetalPerSecond = 24f, EnergyPerSecond = 11f, MetalStorage = 3500, EnergyStorage = 1800,
                        Population = 60, BuildSpeed = 1.5f, Vision = 380f,
                        NeutralGarrison = new[]
                        {
                            TurretType.Laser, TurretType.Missile, TurretType.Flak, TurretType.Laser, TurretType.Missile
                        }
                    }
                },
                // Rows: damage type. Columns: Light, Medium, Heavy, Structure.
                // Frigates (Flak) beat fighters, fighters (Kinetic) beat artillery, artillery (Siege) beats
                // frigates and turrets.
                DamageTable = new[,]
                {
                    { 1.00f, 1.50f, 0.55f, 0.45f }, // Kinetic
                    { 1.60f, 0.90f, 0.60f, 0.35f }, // Flak
                    { 1.00f, 1.00f, 1.00f, 0.75f }, // Laser
                    { 0.80f, 1.10f, 1.25f, 1.00f }, // Explosive
                    { 0.50f, 0.90f, 1.60f, 2.00f }  // Siege
                }
            };
            return data;
        }

        /// <summary>Throws <see cref="ArgumentException"/> when a value would break the simulation.</summary>
        public void Validate()
        {
            Require(Units != null && Units.Length > 0 && Units.Length <= 64, "1 to 64 unit types are needed");
            Require(Turrets != null && Turrets.Length > 0 && Turrets.Length <= 64, "1 to 64 turret types are needed");
            Require(BaseTiers != null && BaseTiers.Length > 0 && BaseTiers.Length <= 16, "1 to 16 base tiers are needed");
            Require(DamageTable != null && DamageTable.GetLength(0) == DamageTypeCount &&
                    DamageTable.GetLength(1) == ArmourClassCount, "the damage table has the wrong size");
            foreach (float multiplier in DamageTable) NotNegative(multiplier, nameof(DamageTable));

            foreach (UnitDef unit in Units)
            {
                Require(unit != null, "a unit type is null");
                Positive(unit.MaxHp, "unit MaxHp");
                Positive(unit.Speed, "unit Speed");
                Positive(unit.Acceleration, "unit Acceleration");
                Positive(unit.TurnRateDegrees, "unit TurnRateDegrees");
                Positive(unit.Radius, "unit Radius");
                NotNegative(unit.Vision, "unit Vision");
                NotNegative(unit.AcquireRange, "unit AcquireRange");
                NotNegative(unit.BuildTime, "unit BuildTime");
                NotNegative(unit.RepairPerSecond, "unit RepairPerSecond");
                NotNegative(unit.RepairRange, "unit RepairRange");
                NotNegative(unit.TargetPriority, "unit TargetPriority");
                Require(unit.Population >= 0, "unit Population is negative");
                Require((int)unit.Armour < ArmourClassCount, "unit Armour is unknown");
                CheckCost(unit.Cost);
                if (unit.Weapon != null) CheckWeapon(unit.Weapon);
            }
            foreach (TurretDef turret in Turrets)
            {
                Require(turret != null && turret.Weapon != null, "a turret type or its weapon is null");
                Positive(turret.MaxHp, "turret MaxHp");
                Positive(turret.TurnRateDegrees, "turret TurnRateDegrees");
                NotNegative(turret.BuildTime, "turret BuildTime");
                Require((int)turret.Armour < ArmourClassCount, "turret Armour is unknown");
                CheckCost(turret.Cost);
                CheckWeapon(turret.Weapon);
            }
            foreach (BaseTierDef tier in BaseTiers)
            {
                Require(tier != null && tier.NeutralGarrison != null, "a base tier is incomplete");
                NotNegative(tier.MetalPerSecond, "tier MetalPerSecond");
                NotNegative(tier.EnergyPerSecond, "tier EnergyPerSecond");
                Require(tier.MetalStorage >= 0 && tier.EnergyStorage >= 0 && tier.Population >= 0, "a tier limit is negative");
                Positive(tier.BuildSpeed, "tier BuildSpeed");
                NotNegative(tier.Vision, "tier Vision");
                NotNegative(tier.UpgradeTime, "tier UpgradeTime");
                CheckCost(tier.UpgradeCost);
                CheckTurrets(tier.NeutralGarrison);
            }
            Positive(BaseRadius, nameof(BaseRadius));
            NotNegative(TurretRingRadius, nameof(TurretRingRadius));
            Positive(TurretRadius, nameof(TurretRadius));
            Positive(CaptureTime, nameof(CaptureTime));
            NotNegative(CaptureDecayRate, nameof(CaptureDecayRate));
            NotNegative(LeashDistance, nameof(LeashDistance));
            float largest = 0f;
            foreach (UnitDef unit in Units) largest = MathF.Max(largest, unit.Radius);
            Require(CaptureRadius > BaseRadius + largest * 2f, "CaptureRadius leaves no room around the base");
            Require((int)CaptureTurret < Turrets.Length, "CaptureTurret is unknown");
            Require(StartTurrets != null && StartUnits != null, "a start list is null");
            CheckTurrets(StartTurrets);
            foreach (UnitType type in StartUnits) Require((int)type < Units.Length, "a start unit is unknown");
            CheckCost(StartResources);
        }

        private void CheckTurrets(TurretType[] turrets)
        {
            Require(turrets.Length <= World.TurretSlots, "more turrets than slots");
            foreach (TurretType type in turrets) Require((int)type < Turrets.Length, "a turret type is unknown");
        }

        private static void CheckWeapon(WeaponDef weapon)
        {
            Require((int)weapon.DamageType < DamageTypeCount, "weapon DamageType is unknown");
            Require(weapon.Kind <= ProjectileKind.Ballistic, "weapon Kind is unknown");
            NotNegative(weapon.Damage, "weapon Damage");
            Positive(weapon.Range, "weapon Range");
            NotNegative(weapon.MinRange, "weapon MinRange");
            Require(weapon.MinRange < weapon.Range, "weapon MinRange is not below Range");
            Positive(weapon.Cooldown, "weapon Cooldown");
            NotNegative(weapon.SplashRadius, "weapon SplashRadius");
            NotNegative(weapon.Scatter, "weapon Scatter");
            Positive(weapon.FireArcDegrees, "weapon FireArcDegrees");
            if (weapon.Kind != ProjectileKind.Instant) Positive(weapon.ProjectileSpeed, "weapon ProjectileSpeed");
        }

        private static void CheckCost(Cost cost) => Require(cost.Metal >= 0 && cost.Energy >= 0, "a cost is negative");

        private static void Positive(float v, string what) => Require(SimMath.IsFinite(v) && v > 0f, what + " must be above 0");

        private static void NotNegative(float v, string what) => Require(SimMath.IsFinite(v) && v >= 0f, what + " must not be negative");

        internal static void Require(bool condition, string message)
        {
            if (!condition) throw new ArgumentException(message);
        }
    }
}
