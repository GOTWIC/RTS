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

    /// <summary>One level of a structure: everything the base gets from it. Each kind of structure fills in its own part.</summary>
    public sealed class StructureLevelDef
    {
        public float MetalPerSecond;
        public float EnergyPerSecond;
        public int MetalStorage;
        public int EnergyStorage;
        /// <summary>Multiplier on unit and turret build speed. 0 for structures that have nothing to do with it.</summary>
        public float BuildSpeed;
        /// <summary>Share of the damage to turrets that the shield takes instead, 0 to 1.</summary>
        public float ShieldReduction;
        public float ShieldHp;
        /// <summary>Hit points per second. Half of it while the base is under fire.</summary>
        public float ShieldRecharge;
        /// <summary>How far the base sees with it, if that is further than it does anyway.</summary>
        public float Vision;
        /// <summary>Price and duration of going from this level to the next one. Unused for the last level.</summary>
        public Cost UpgradeCost;
        public float UpgradeTime = 30f;
    }

    /// <summary>A part of a base that is upgraded on its own.</summary>
    public sealed class StructureDef
    {
        public string Name = "";
        /// <summary>
        /// Set for structures that bases start without: what it takes to build one. Null for those that every base
        /// has at least at level 1.
        /// </summary>
        public StructureLevelDef Unbuilt;
        /// <summary>Level 1 is index 0.</summary>
        public StructureLevelDef[] Levels = Array.Empty<StructureLevelDef>();
    }

    /// <summary>The station itself. It limits how far the structures around it can grow.</summary>
    public sealed class BaseTierDef
    {
        public int Population = 20;
        public float Vision = 300f;
        /// <summary>Structures can be upgraded up to this level.</summary>
        public int MaxStructureLevel = 1;
        /// <summary>Level of the structures of a neutral base, and of its shield generator.</summary>
        public int NeutralStructureLevel = 1;
        public int NeutralShieldLevel = 1;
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
        /// <summary>Indexed by <see cref="StructureType"/>.</summary>
        public StructureDef[] Structures = Array.Empty<StructureDef>();
        /// <summary>Tier 1 is index 0.</summary>
        public BaseTierDef[] BaseTiers = Array.Empty<BaseTierDef>();
        /// <summary>Damage multiplier, [damage type, armour class].</summary>
        public float[,] DamageTable = new float[DamageTypeCount, ArmourClassCount];

        // Bases and capture
        public float BaseRadius = 58f;
        /// <summary>Distance of the six turrets, and of the structures between them, from the base centre.</summary>
        public float TurretRingRadius = 46f;
        public float TurretRadius = 3f;
        public float CaptureRadius = 105f;
        public float CaptureTime = 8f;
        /// <summary>Capture progress lost per second while nobody is capturing, as a multiple of the gain rate.</summary>
        public float CaptureDecayRate = 1.5f;
        /// <summary>Built instantly for the new owner of a captured base.</summary>
        public TurretType CaptureTurret = TurretType.Laser;
        /// <summary>
        /// Nobody can take the base a faction started on, or hurt its turrets. So nobody is ever wiped out, and
        /// matches are decided by the bases in between.
        /// </summary>
        public bool SafeHomeBases = true;
        /// <summary>Seconds after a capture in which no turret of the base can be hurt, however new it is.</summary>
        public float CaptureProtection = 300f;

        // Shields
        /// <summary>Seconds a shield stays off once it has broken down. It does not recharge during that time.</summary>
        public float ShieldDownTime = 300f;
        /// <summary>Share of its hit points a shield has when it comes back.</summary>
        public float ShieldRestartShare = 0.25f;
        /// <summary>Seconds without damage until a shield recharges at full speed again.</summary>
        public float ShieldQuietTime = 5f;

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
                        Speed = 75f, Acceleration = 90f, TurnRateDegrees = 300f, Radius = 1.5f, Vision = 380f,
                        AcquireRange = 90f, TargetPriority = 0.8f, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Kinetic, Damage = 1.4f, Range = 65f,
                            Cooldown = 0.2f, FireArcDegrees = 100f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Fighter", Cost = new Cost(60, 0), BuildTime = 7f, MaxHp = 110f,
                        Armour = ArmourClass.Light, Speed = 52f, Acceleration = 60f, TurnRateDegrees = 240f,
                        Radius = 1.75f, Vision = 200f, AcquireRange = 130f, FormationRank = 1,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Kinetic, Damage = 3f, Range = 75f,
                            Cooldown = 0.2f, FireArcDegrees = 80f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Frigate", Cost = new Cost(140, 20), BuildTime = 14f, MaxHp = 400f,
                        Armour = ArmourClass.Heavy, Speed = 34f, Acceleration = 25f, TurnRateDegrees = 100f,
                        Radius = 3f, Vision = 200f, AcquireRange = 140f, Population = 2, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Flak, Damage = 10.5f, Range = 90f,
                            Cooldown = 0.35f, ProjectileSpeed = 180f, FireArcDegrees = 290f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Artillery", Cost = new Cost(170, 60), BuildTime = 18f, MaxHp = 150f,
                        Armour = ArmourClass.Medium, Speed = 24f, Acceleration = 15f, TurnRateDegrees = 120f,
                        Radius = 3f, Vision = 170f, AcquireRange = 260f, Population = 3, TargetPriority = 1.3f,
                        FormationRank = 4,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Ballistic, DamageType = DamageType.Siege, Damage = 64f, Range = 260f,
                            MinRange = 70f, Cooldown = 3f, ProjectileSpeed = 130f, SplashRadius = 15f, Scatter = 4f,
                            FireArcDegrees = 35f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Conqueror", Cost = new Cost(220, 100), BuildTime = 25f, MaxHp = 450f,
                        Armour = ArmourClass.Heavy, Speed = 30f, Acceleration = 20f, TurnRateDegrees = 90f,
                        Radius = 3.5f, Vision = 180f, CanCapture = true, Population = 3, TargetPriority = 1.5f,
                        FormationRank = 3
                    },
                    new UnitDef
                    {
                        Name = "Support", Cost = new Cost(90, 35), BuildTime = 13f, MaxHp = 220f,
                        Armour = ArmourClass.Medium, Speed = 38f, Acceleration = 35f, TurnRateDegrees = 160f,
                        Radius = 2.5f, Vision = 200f, AcquireRange = 150f, RepairPerSecond = 26f, RepairRange = 90f,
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
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 18f, Range = 210f,
                            Cooldown = 0.8f, ProjectileSpeed = 130f, SplashRadius = 9f, FireArcDegrees = 60f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Laser", Cost = new Cost(140, 60), BuildTime = 15f, MaxHp = 550f, TurnRateDegrees = 240f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Laser, Damage = 5f, Range = 170f,
                            Cooldown = 0.15f, FireArcDegrees = 20f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Flak", Cost = new Cost(120, 30), BuildTime = 12f, MaxHp = 550f, TurnRateDegrees = 300f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Flak, Damage = 3.6f, Range = 140f,
                            Cooldown = 0.1f, FireArcDegrees = 40f
                        }
                    }
                },
                Structures = new[]
                {
                    new StructureDef
                    {
                        Name = "Refinery", Levels = new[]
                        {
                            new StructureLevelDef { MetalPerSecond = 9f, UpgradeCost = new Cost(150, 60), UpgradeTime = 20f },
                            new StructureLevelDef { MetalPerSecond = 12f, UpgradeCost = new Cost(320, 140), UpgradeTime = 35f },
                            new StructureLevelDef { MetalPerSecond = 16f, UpgradeCost = new Cost(700, 320), UpgradeTime = 60f },
                            new StructureLevelDef { MetalPerSecond = 21f, UpgradeCost = new Cost(1400, 700), UpgradeTime = 100f },
                            new StructureLevelDef { MetalPerSecond = 28f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Reactor", Levels = new[]
                        {
                            new StructureLevelDef { EnergyPerSecond = 2.9f, UpgradeCost = new Cost(150, 40), UpgradeTime = 20f },
                            new StructureLevelDef { EnergyPerSecond = 4f, UpgradeCost = new Cost(320, 100), UpgradeTime = 35f },
                            new StructureLevelDef { EnergyPerSecond = 5.6f, UpgradeCost = new Cost(700, 240), UpgradeTime = 60f },
                            new StructureLevelDef { EnergyPerSecond = 7.8f, UpgradeCost = new Cost(1400, 550), UpgradeTime = 100f },
                            new StructureLevelDef { EnergyPerSecond = 11f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Storage", Levels = new[]
                        {
                            new StructureLevelDef { MetalStorage = 1000, EnergyStorage = 500, UpgradeCost = new Cost(120, 40), UpgradeTime = 15f },
                            new StructureLevelDef { MetalStorage = 1500, EnergyStorage = 750, UpgradeCost = new Cost(250, 90), UpgradeTime = 25f },
                            new StructureLevelDef { MetalStorage = 2200, EnergyStorage = 1100, UpgradeCost = new Cost(500, 200), UpgradeTime = 45f },
                            new StructureLevelDef { MetalStorage = 3300, EnergyStorage = 1700, UpgradeCost = new Cost(1000, 450), UpgradeTime = 75f },
                            new StructureLevelDef { MetalStorage = 5000, EnergyStorage = 2600 }
                        }
                    },
                    // Dear and slow on purpose: a full shield makes turrets untouchable for as long as it lasts
                    new StructureDef
                    {
                        Name = "Shield generator", Levels = new[]
                        {
                            new StructureLevelDef { ShieldReduction = 0.2f, ShieldHp = 500f, ShieldRecharge = 5f, UpgradeCost = new Cost(700, 450), UpgradeTime = 120f },
                            new StructureLevelDef { ShieldReduction = 0.4f, ShieldHp = 1100f, ShieldRecharge = 10f, UpgradeCost = new Cost(1500, 1000), UpgradeTime = 240f },
                            new StructureLevelDef { ShieldReduction = 0.6f, ShieldHp = 2000f, ShieldRecharge = 18f, UpgradeCost = new Cost(3000, 2000), UpgradeTime = 480f },
                            new StructureLevelDef { ShieldReduction = 0.8f, ShieldHp = 3400f, ShieldRecharge = 30f, UpgradeCost = new Cost(6000, 4000), UpgradeTime = 900f },
                            new StructureLevelDef { ShieldReduction = 1f, ShieldHp = 5500f, ShieldRecharge = 50f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Shipyard", Levels = new[]
                        {
                            new StructureLevelDef { BuildSpeed = 1f, UpgradeCost = new Cost(160, 60), UpgradeTime = 20f },
                            new StructureLevelDef { BuildSpeed = 1.2f, UpgradeCost = new Cost(350, 150), UpgradeTime = 35f },
                            new StructureLevelDef { BuildSpeed = 1.4f, UpgradeCost = new Cost(750, 350), UpgradeTime = 60f },
                            new StructureLevelDef { BuildSpeed = 1.7f, UpgradeCost = new Cost(1500, 750), UpgradeTime = 100f },
                            new StructureLevelDef { BuildSpeed = 2f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Radar", Unbuilt = new StructureLevelDef { UpgradeCost = new Cost(200, 120), UpgradeTime = 25f },
                        Levels = new[]
                        {
                            new StructureLevelDef { Vision = 500f, UpgradeCost = new Cost(300, 200), UpgradeTime = 40f },
                            new StructureLevelDef { Vision = 650f, UpgradeCost = new Cost(600, 400), UpgradeTime = 60f },
                            new StructureLevelDef { Vision = 850f, UpgradeCost = new Cost(1200, 800), UpgradeTime = 90f },
                            new StructureLevelDef { Vision = 1100f, UpgradeCost = new Cost(2200, 1500), UpgradeTime = 130f },
                            new StructureLevelDef { Vision = 1400f }
                        }
                    }
                },
                BaseTiers = new[]
                {
                    new BaseTierDef
                    {
                        Population = 25, Vision = 300f, UpgradeCost = new Cost(300, 150), UpgradeTime = 40f,
                        MaxStructureLevel = 2, NeutralStructureLevel = 1, NeutralShieldLevel = 1,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak }
                    },
                    new BaseTierDef
                    {
                        Population = 40, Vision = 340f, UpgradeCost = new Cost(800, 400), UpgradeTime = 70f,
                        MaxStructureLevel = 4, NeutralStructureLevel = 3, NeutralShieldLevel = 1,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak, TurretType.Missile }
                    },
                    new BaseTierDef
                    {
                        Population = 60, Vision = 380f,
                        MaxStructureLevel = 5, NeutralStructureLevel = 4, NeutralShieldLevel = 2,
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

        /// <summary>What a structure gives at a level (1-based, 0 if it is not built, out of range values are clamped).</summary>
        public StructureLevelDef Level(StructureType type, int level)
        {
            if (level <= 0 && Structures[(int)type].Unbuilt != null) return Structures[(int)type].Unbuilt;
            StructureLevelDef[] levels = Structures[(int)type].Levels;
            return levels[Math.Max(0, Math.Min(level, levels.Length) - 1)];
        }

        /// <summary>How far a base sees.</summary>
        public float VisionOf(int tier, int radarLevel) =>
            Math.Max(BaseTiers[Math.Max(0, Math.Min(tier, BaseTiers.Length) - 1)].Vision, Level(StructureType.Radar, radarLevel).Vision);

        /// <summary>Highest level a structure can have at a base of this tier (1-based).</summary>
        public int LevelLimit(StructureType type, int tier) =>
            Math.Min(Structures[(int)type].Levels.Length, BaseTiers[Math.Max(0, Math.Min(tier, BaseTiers.Length) - 1)].MaxStructureLevel);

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
                Require(tier.Population >= 0, "a tier limit is negative");
                Require(tier.MaxStructureLevel >= 1 && tier.NeutralStructureLevel >= 1 && tier.NeutralShieldLevel >= 1, "structure levels start at 1");
                NotNegative(tier.Vision, "tier Vision");
                NotNegative(tier.UpgradeTime, "tier UpgradeTime");
                CheckCost(tier.UpgradeCost);
                CheckTurrets(tier.NeutralGarrison);
            }
            Require(Structures != null && Structures.Length == World.StructureCount, "every kind of structure is needed");
            foreach (StructureDef structure in Structures)
            {
                Require(structure != null && structure.Levels != null && structure.Levels.Length >= 1 &&
                        structure.Levels.Length <= World.MaxStructureLevels, "a structure needs 1 to 7 levels");
                for (int k = structure.Unbuilt != null ? -1 : 0; k < structure.Levels.Length; k++)
                {
                    StructureLevelDef level = k < 0 ? structure.Unbuilt : structure.Levels[k];
                    Require(level != null, "a structure level is null");
                    NotNegative(level.Vision, "structure Vision");
                    NotNegative(level.MetalPerSecond, "structure MetalPerSecond");
                    NotNegative(level.EnergyPerSecond, "structure EnergyPerSecond");
                    Require(level.MetalStorage >= 0 && level.EnergyStorage >= 0, "a storage is negative");
                    NotNegative(level.BuildSpeed, "structure BuildSpeed");
                    NotNegative(level.ShieldReduction, "structure ShieldReduction");
                    Require(level.ShieldReduction <= 1f, "structure ShieldReduction is above 1");
                    NotNegative(level.ShieldHp, "structure ShieldHp");
                    NotNegative(level.ShieldRecharge, "structure ShieldRecharge");
                    NotNegative(level.UpgradeTime, "structure UpgradeTime");
                    CheckCost(level.UpgradeCost);
                }
            }
            foreach (StructureLevelDef level in Structures[(int)StructureType.Shipyard].Levels) Positive(level.BuildSpeed, "shipyard BuildSpeed");
            NotNegative(CaptureProtection, nameof(CaptureProtection));
            NotNegative(ShieldDownTime, nameof(ShieldDownTime));
            NotNegative(ShieldQuietTime, nameof(ShieldQuietTime));
            NotNegative(ShieldRestartShare, nameof(ShieldRestartShare));
            Require(ShieldRestartShare <= 1f, "ShieldRestartShare is above 1");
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
