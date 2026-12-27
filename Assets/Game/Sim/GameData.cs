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
        /// <summary>Hits do not touch shields.</summary>
        public bool IgnoresShields;
        /// <summary>A ship that is hit cannot move, shoot or use what it carries for this long. See <see cref="GameData.DisableRest"/>.</summary>
        public float DisableSeconds;
        /// <summary>Void energy per shot. Without it the weapon stays silent.</summary>
        public float VoidCost;
        /// <summary>Smaller ships are left alone unless the shooter was ordered to attack them. For shots that are too good for them.</summary>
        public ShipSize SmallestTarget;
    }

    /// <summary>Small craft that live on a ship. They fly out to fight, come back, and are replaced for free.</summary>
    public sealed class HangarDef
    {
        public UnitType Craft;
        /// <summary>At most 15.</summary>
        public int Capacity = 6;
        /// <summary>Seconds to replace a lost one.</summary>
        public float BuildTime = 30f;
        /// <summary>Seconds between two launches.</summary>
        public float LaunchTime = 0.5f;
        /// <summary>How far from the ship they fight.</summary>
        public float Range = 240f;
        /// <summary>The hangars open to the sides instead of forwards.</summary>
        public bool SideLaunch;
    }

    /// <summary>A shield around a ship. Works like the one of a base, but for all ships of its side inside it.</summary>
    public sealed class ShipShieldDef
    {
        public float Radius = 45f;
        public float Reduction = 0.4f;
        public float Hp = 800f;
        public float Recharge = 15f;
    }

    public sealed class UnitDef
    {
        public string Name = "";
        public ShipClass Class;
        public ShipSize Size => SizeOf(Class);
        /// <summary>The kind of base that builds it. <see cref="BaseKind.Standard"/> for all of them.</summary>
        public BaseKind BuiltAt;
        /// <summary>Belongs to a <see cref="HangarDef"/>: no base builds it and nobody can give it orders.</summary>
        public bool IsCraft;
        public Cost Cost;
        /// <summary>Seconds at a tier 1 base.</summary>
        public float BuildTime = 10f;
        public float MaxHp = 100f;
        public ArmourClass Armour = ArmourClass.Light;
        public float Speed = 40f;
        public float Acceleration = 40f;
        public float TurnRateDegrees = 180f;
        public float Radius = 4f;
        /// <summary>For hulls much longer than wide: half their length, to keep others off bow and stern. 0 for round ones.</summary>
        public float HalfLength;
        public float Vision = 200f;
        /// <summary>How far an idle or attack-moving unit looks for something to do. At least the weapon range is used.</summary>
        public float AcquireRange = 140f;
        /// <summary>Null for unarmed units.</summary>
        public WeaponDef Weapon;
        /// <summary>A second set of guns that picks its own targets and turns all around. Null for most ships.</summary>
        public WeaponDef Secondary;
        public HangarDef Hangar;
        public ShipShieldDef Shield;
        /// <summary>Enemies only see what is very close to them in this radius around the ship. 0 for none.</summary>
        public float JamRadius;
        /// <summary>Above 0, enemies cannot see the ship until it fires, and again this many seconds after its last shot.</summary>
        public float CloakDelay;
        public bool OpensWormholes;
        public float RepairPerSecond;
        public float RepairRange;
        public bool CanCapture;
        public int Population = 1;
        /// <summary>Multiplier on how attractive this unit is to enemies choosing a target.</summary>
        public float TargetPriority = 1f;
        /// <summary>Lower ranks stand further forward in a formation.</summary>
        public int FormationRank;

        public static ShipSize SizeOf(ShipClass shipClass)
        {
            switch (shipClass)
            {
                case ShipClass.LightCraft: return ShipSize.Small;
                case ShipClass.HeavyCraft:
                case ShipClass.Corvette: return ShipSize.Medium;
                case ShipClass.Frigate:
                case ShipClass.Destroyer: return ShipSize.Large;
                default: return ShipSize.ExtraLarge;
            }
        }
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
        /// <summary>Only counts at void bases.</summary>
        public float VoidPerSecond;
        /// <summary>Only counts at void bases.</summary>
        public int VoidStorage;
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

    /// <summary>What sets a kind of base apart from the others, besides the ships that are only built there.</summary>
    public sealed class BaseKindDef
    {
        public string Name = "";
        // 0 for the same as a standard base
        public float Radius;
        public float RingRadius;
        public float CaptureRadius;
        /// <summary>Ships are built in the middle of the station instead of on a pad of the ring.</summary>
        public bool HangarInside;
        /// <summary>Lowest tier that neutral bases of this kind get on a generated map.</summary>
        public int LowestTier = 1;
        /// <summary>Share of the neutral bases on a generated map. There is at least one of each kind above 0.</summary>
        public float MapShare;
        /// <summary>Never close to where anyone starts.</summary>
        public bool Remote;
        /// <summary>Turrets while it is neutral. Null for those of its tier.</summary>
        public TurretType[] NeutralGarrison;
    }

    /// <summary>
    /// Every gameplay number. Fill it in code (or from ScriptableObjects on the Unity side) before creating a world,
    /// and do not change it afterwards: the world copies the values into flat tables at start-up.
    /// </summary>
    public sealed class GameData
    {
        public const int ArmourClassCount = 4;
        public const int DamageTypeCount = 6;

        /// <summary>Indexed by <see cref="UnitType"/>.</summary>
        public UnitDef[] Units = Array.Empty<UnitDef>();
        /// <summary>Indexed by <see cref="TurretType"/>.</summary>
        public TurretDef[] Turrets = Array.Empty<TurretDef>();
        /// <summary>Indexed by <see cref="StructureType"/>.</summary>
        public StructureDef[] Structures = Array.Empty<StructureDef>();
        /// <summary>Tier 1 is index 0.</summary>
        public BaseTierDef[] BaseTiers = Array.Empty<BaseTierDef>();
        /// <summary>Indexed by <see cref="BaseKind"/>.</summary>
        public BaseKindDef[] BaseKinds = Array.Empty<BaseKindDef>();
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
        public bool SafeHomeBases = false;
        /// <summary>
        /// Without <see cref="SafeHomeBases"/>: hit points of the station a faction started on. It can only be taken
        /// once they and its turrets are gone. 0 makes it a base like any other.
        /// </summary>
        public float HomeBaseHp = 500000f;
        /// <summary>Hit points a damaged home station gets back per second.</summary>
        public float HomeBaseRepair = 500f;
        /// <summary>Seconds without damage until that starts.</summary>
        public float HomeBaseQuietTime = 30f;
        /// <summary>The same once all hit points are gone, so there is time to take it.</summary>
        public float HomeBaseDownTime = 300f;
        /// <summary>Seconds after a capture in which no turret of the base can be hurt, however new it is.</summary>
        public float CaptureProtection = 300f;
        /// <summary>Seconds after a turret was destroyed in which nothing can be built in its slot.</summary>
        public float TurretRebuildDelay = 60f;
        /// <summary>Share of its hit points a finished turret gets back every second, under fire too.</summary>
        public float TurretRepairShare = 0.01f;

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
        public int MaxPopulation = 2000;

        // Wormholes
        public float WormholeTime = 20f;
        /// <summary>Seconds until the same ship can open the next one.</summary>
        public float WormholeCooldown = 300f;
        /// <summary>
        /// Price in void energy, as a share of what one void base of the player stores. Above a half, so that every
        /// void base is good for one wormhole.
        /// </summary>
        public float WormholeShare = 0.6f;
        public float WormholeRadius = 16f;

        // Unit behaviour
        /// <summary>How far ships see inside the area of a hostile jammer. Bases see this much further than their edge.</summary>
        public float JammedVision = 110f;
        /// <summary>Seconds after being disabled in which a ship cannot be disabled again, by <see cref="ShipSize"/>.</summary>
        public float[] DisableRest = { 0f, 1f, 2f, 6f };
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
                        Name = "Scout", Class = ShipClass.LightCraft, Cost = new Cost(40, 0), BuildTime = 5f, MaxHp = 60f, Armour = ArmourClass.Light,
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
                        Name = "Fighter", Class = ShipClass.LightCraft, Cost = new Cost(60, 0), BuildTime = 7f, MaxHp = 110f,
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
                        Name = "Frigate", Class = ShipClass.Frigate, Cost = new Cost(140, 20), BuildTime = 14f, MaxHp = 400f,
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
                        Name = "Artillery", Class = ShipClass.Frigate, Cost = new Cost(170, 60), BuildTime = 18f, MaxHp = 150f,
                        Armour = ArmourClass.Medium, Speed = 24f, Acceleration = 15f, TurnRateDegrees = 120f,
                        Radius = 3f, Vision = 290f, AcquireRange = 260f, Population = 3, TargetPriority = 1.3f,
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
                        Name = "Conqueror", Class = ShipClass.Corvette, Cost = new Cost(220, 100), BuildTime = 25f, MaxHp = 450f,
                        Armour = ArmourClass.Heavy, Speed = 30f, Acceleration = 20f, TurnRateDegrees = 90f,
                        Radius = 3.5f, Vision = 180f, CanCapture = true, Population = 3, TargetPriority = 1.5f,
                        FormationRank = 3
                    },
                    new UnitDef
                    {
                        Name = "Support", Class = ShipClass.Corvette, BuiltAt = BaseKind.Support, Cost = new Cost(90, 35), BuildTime = 13f, MaxHp = 220f,
                        Armour = ArmourClass.Medium, Speed = 38f, Acceleration = 35f, TurnRateDegrees = 160f,
                        Radius = 2.5f, Vision = 200f, AcquireRange = 150f, RepairPerSecond = 26f, RepairRange = 90f,
                        Population = 2, TargetPriority = 1.3f, FormationRank = 2
                    },
                    // Craft of the carriers
                    new UnitDef
                    {
                        Name = "Heavy fighter", Class = ShipClass.HeavyCraft, BuiltAt = BaseKind.Capital, IsCraft = true, MaxHp = 750f,
                        Armour = ArmourClass.Medium, Speed = 55f, Acceleration = 55f, TurnRateDegrees = 170f, Radius = 2.2f,
                        Vision = 180f, AcquireRange = 130f, Population = 0, TargetPriority = 0.8f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 240f, Range = 85f,
                            Cooldown = 0.6f, ProjectileSpeed = 190f, FireArcDegrees = 80f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Interceptor", Class = ShipClass.LightCraft, BuiltAt = BaseKind.Capital, IsCraft = true, MaxHp = 260f,
                        Armour = ArmourClass.Light, Speed = 80f, Acceleration = 95f, TurnRateDegrees = 280f, Radius = 1.4f,
                        Vision = 180f, AcquireRange = 130f, Population = 0, TargetPriority = 0.8f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Kinetic, Damage = 27f, Range = 70f,
                            Cooldown = 0.15f, FireArcDegrees = 80f
                        }
                    },
                    // Capital bases
                    new UnitDef
                    {
                        Name = "Dreadnought", Class = ShipClass.Dreadnought, BuiltAt = BaseKind.Capital, Cost = new Cost(4200, 1700),
                        BuildTime = 180f, MaxHp = 60000f, Armour = ArmourClass.Heavy, Speed = 14f, Acceleration = 4f,
                        TurnRateDegrees = 14f, Radius = 12f, HalfLength = 22f, Vision = 260f, AcquireRange = 200f, Population = 16,
                        TargetPriority = 0.9f, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 270f, Range = 170f,
                            Cooldown = 0.4f, ProjectileSpeed = 220f, SplashRadius = 5f, FireArcDegrees = 310f
                        },
                        Secondary = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Flak, Damage = 21f, Range = 115f, Cooldown = 0.1f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Super dreadnought", Class = ShipClass.Dreadnought, BuiltAt = BaseKind.Capital, Cost = new Cost(4500, 2000),
                        BuildTime = 240f, MaxHp = 48000f, Armour = ArmourClass.Heavy, Speed = 11f, Acceleration = 3f,
                        TurnRateDegrees = 10f, Radius = 12.5f, HalfLength = 24f, Vision = 370f, AcquireRange = 340f, Population = 20,
                        TargetPriority = 1.1f, FormationRank = 4,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Siege, Damage = 15000f, Range = 340f, MinRange = 60f,
                            Cooldown = 60f, ProjectileSpeed = 420f, SplashRadius = 40f, FireArcDegrees = 20f, SmallestTarget = ShipSize.Large
                        }
                    },
                    new UnitDef
                    {
                        Name = "Carrier", Class = ShipClass.Capital, BuiltAt = BaseKind.Capital, Cost = new Cost(3400, 1300),
                        BuildTime = 160f, MaxHp = 66000f, Armour = ArmourClass.Heavy, Speed = 15f, Acceleration = 4f,
                        TurnRateDegrees = 13f, Radius = 13f, HalfLength = 25f, Vision = 320f, AcquireRange = 280f, Population = 16, FormationRank = 3,
                        Hangar = new HangarDef { Craft = UnitType.Interceptor, Capacity = 12, BuildTime = 30f, LaunchTime = 0.4f, Range = 260f }
                    },
                    new UnitDef
                    {
                        Name = "Heavy carrier", Class = ShipClass.Capital, BuiltAt = BaseKind.Capital, Cost = new Cost(3900, 1600),
                        BuildTime = 190f, MaxHp = 72000f, Armour = ArmourClass.Heavy, Speed = 13f, Acceleration = 4f,
                        TurnRateDegrees = 12f, Radius = 13f, HalfLength = 24.2f, Vision = 300f, AcquireRange = 280f, Population = 18, FormationRank = 3,
                        Hangar = new HangarDef { Craft = UnitType.HeavyFighter, Capacity = 6, BuildTime = 30f, LaunchTime = 0.8f, Range = 260f, SideLaunch = true }
                    },
                    // Void bases. The three warships cost eight times as much as their ordinary counterparts and are twice as fast
                    new UnitDef
                    {
                        Name = "Wormhole ship", Class = ShipClass.Corvette, BuiltAt = BaseKind.Void, Cost = new Cost(3600, 1600),
                        BuildTime = 150f, MaxHp = 1200f, Armour = ArmourClass.Medium, Speed = 45f, Acceleration = 25f,
                        TurnRateDegrees = 90f, Radius = 3.6f, Vision = 220f, Population = 6, TargetPriority = 1.3f, FormationRank = 3,
                        OpensWormholes = true
                    },
                    new UnitDef
                    {
                        Name = "Void fighter", Class = ShipClass.LightCraft, BuiltAt = BaseKind.Void, Cost = new Cost(480, 0),
                        BuildTime = 24f, MaxHp = 300f, Armour = ArmourClass.Light, Speed = 104f, Acceleration = 120f,
                        TurnRateDegrees = 300f, Radius = 1.75f, Vision = 220f, AcquireRange = 140f, Population = 1, FormationRank = 1,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Void, Damage = 16f, Range = 80f, Cooldown = 0.5f,
                            FireArcDegrees = 90f, IgnoresShields = true, DisableSeconds = 1.5f, VoidCost = 0.25f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Void artillery", Class = ShipClass.Frigate, BuiltAt = BaseKind.Void, Cost = new Cost(1360, 480),
                        BuildTime = 60f, MaxHp = 320f, Armour = ArmourClass.Medium, Speed = 48f, Acceleration = 30f,
                        TurnRateDegrees = 120f, Radius = 3f, Vision = 300f, AcquireRange = 270f, Population = 3,
                        TargetPriority = 1.3f, FormationRank = 4,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Void, Damage = 170f, Range = 270f, MinRange = 60f,
                            Cooldown = 3f, ProjectileSpeed = 260f, SplashRadius = 14f, FireArcDegrees = 40f, IgnoresShields = true,
                            DisableSeconds = 4f, VoidCost = 3f
                        }
                    },
                    new UnitDef
                    {
                        Name = "Void destroyer", Class = ShipClass.Destroyer, BuiltAt = BaseKind.Void, Cost = new Cost(2080, 480),
                        BuildTime = 80f, MaxHp = 3000f, Armour = ArmourClass.Heavy, Speed = 60f, Acceleration = 40f,
                        TurnRateDegrees = 90f, Radius = 4.5f, Vision = 240f, AcquireRange = 160f, Population = 2, FormationRank = 0,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Void, Damage = 75f, Range = 125f, Cooldown = 0.4f,
                            ProjectileSpeed = 260f, FireArcDegrees = 300f, IgnoresShields = true, DisableSeconds = 2.5f, VoidCost = 0.5f
                        }
                    },
                    // Support bases
                    new UnitDef
                    {
                        Name = "Jammer", Class = ShipClass.LightCraft, BuiltAt = BaseKind.Support, Cost = new Cost(120, 90),
                        BuildTime = 14f, MaxHp = 110f, Armour = ArmourClass.Light, Speed = 48f, Acceleration = 45f,
                        TurnRateDegrees = 200f, Radius = 1.6f, Vision = 180f, Population = 2, TargetPriority = 1.4f, FormationRank = 3,
                        JamRadius = 160f
                    },
                    new UnitDef
                    {
                        Name = "Radar ship", Class = ShipClass.LightCraft, BuiltAt = BaseKind.Support, Cost = new Cost(120, 70),
                        BuildTime = 14f, MaxHp = 110f, Armour = ArmourClass.Light, Speed = 48f, Acceleration = 45f,
                        TurnRateDegrees = 200f, Radius = 1.6f, Vision = 700f, Population = 2, TargetPriority = 1.2f, FormationRank = 3
                    },
                    new UnitDef
                    {
                        Name = "Shield ship", Class = ShipClass.HeavyCraft, BuiltAt = BaseKind.Support, Cost = new Cost(340, 220),
                        BuildTime = 32f, MaxHp = 420f, Armour = ArmourClass.Medium, Speed = 34f, Acceleration = 25f,
                        TurnRateDegrees = 120f, Radius = 2.6f, Vision = 180f, Population = 3, TargetPriority = 1.4f, FormationRank = 2,
                        Shield = new ShipShieldDef { Radius = 48f, Reduction = 0.4f, Hp = 900f, Recharge = 15f }
                    },
                    new UnitDef
                    {
                        Name = "Stealth fighter", Class = ShipClass.HeavyCraft, BuiltAt = BaseKind.Support, Cost = new Cost(200, 160),
                        BuildTime = 20f, MaxHp = 380f, Armour = ArmourClass.Medium, Speed = 50f, Acceleration = 50f,
                        TurnRateDegrees = 180f, Radius = 2.4f, Vision = 200f, AcquireRange = 130f, Population = 3, FormationRank = 1,
                        CloakDelay = 10f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 60f, Range = 95f, Cooldown = 0.8f,
                            ProjectileSpeed = 200f, FireArcDegrees = 80f
                        }
                    }
                },
                Turrets = new[]
                {
                    new TurretDef
                    {
                        Name = "Missile", Cost = new Cost(180, 80), BuildTime = 20f, MaxHp = 3600f, TurnRateDegrees = 120f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Homing, DamageType = DamageType.Explosive, Damage = 72f, Range = 210f,
                            Cooldown = 0.8f, ProjectileSpeed = 130f, SplashRadius = 9f, FireArcDegrees = 60f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Laser", Cost = new Cost(140, 60), BuildTime = 15f, MaxHp = 3300f, TurnRateDegrees = 240f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Laser, Damage = 20f, Range = 170f,
                            Cooldown = 0.15f, FireArcDegrees = 20f
                        }
                    },
                    new TurretDef
                    {
                        Name = "Flak", Cost = new Cost(120, 30), BuildTime = 12f, MaxHp = 3300f, TurnRateDegrees = 300f,
                        Weapon = new WeaponDef
                        {
                            Kind = ProjectileKind.Instant, DamageType = DamageType.Flak, Damage = 14.4f, Range = 140f,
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
                            new StructureLevelDef { MetalPerSecond = 15f, UpgradeCost = new Cost(320, 140), UpgradeTime = 35f },
                            new StructureLevelDef { MetalPerSecond = 25f, UpgradeCost = new Cost(700, 320), UpgradeTime = 60f },
                            new StructureLevelDef { MetalPerSecond = 40f, UpgradeCost = new Cost(1400, 700), UpgradeTime = 100f },
                            new StructureLevelDef { MetalPerSecond = 64f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Reactor", Levels = new[]
                        {
                            new StructureLevelDef { EnergyPerSecond = 2.9f, VoidPerSecond = 1.5f, UpgradeCost = new Cost(150, 40), UpgradeTime = 20f },
                            new StructureLevelDef { EnergyPerSecond = 5f, VoidPerSecond = 2.6f, UpgradeCost = new Cost(320, 100), UpgradeTime = 35f },
                            new StructureLevelDef { EnergyPerSecond = 8.5f, VoidPerSecond = 4.4f, UpgradeCost = new Cost(700, 240), UpgradeTime = 60f },
                            new StructureLevelDef { EnergyPerSecond = 14f, VoidPerSecond = 7f, UpgradeCost = new Cost(1400, 550), UpgradeTime = 100f },
                            new StructureLevelDef { EnergyPerSecond = 22f, VoidPerSecond = 11f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Storage", Levels = new[]
                        {
                            new StructureLevelDef { MetalStorage = 1000, EnergyStorage = 500, VoidStorage = 300, UpgradeCost = new Cost(120, 40), UpgradeTime = 15f },
                            new StructureLevelDef { MetalStorage = 6000, EnergyStorage = 3000, VoidStorage = 1800, UpgradeCost = new Cost(250, 90), UpgradeTime = 25f },
                            new StructureLevelDef { MetalStorage = 12000, EnergyStorage = 6000, VoidStorage = 3600, UpgradeCost = new Cost(500, 200), UpgradeTime = 45f },
                            new StructureLevelDef { MetalStorage = 22500, EnergyStorage = 11400, VoidStorage = 6600, UpgradeCost = new Cost(1000, 450), UpgradeTime = 75f },
                            new StructureLevelDef { MetalStorage = 42000, EnergyStorage = 21000, VoidStorage = 12000 }
                        }
                    },
                    // Dear and slow on purpose: a full shield makes turrets untouchable for as long as it lasts
                    new StructureDef
                    {
                        Name = "Shield generator", Levels = new[]
                        {
                            new StructureLevelDef { ShieldReduction = 0.2f, ShieldHp = 5000f, ShieldRecharge = 5f, UpgradeCost = new Cost(700, 450), UpgradeTime = 120f },
                            new StructureLevelDef { ShieldReduction = 0.4f, ShieldHp = 20000f, ShieldRecharge = 12f, UpgradeCost = new Cost(1500, 1000), UpgradeTime = 240f },
                            new StructureLevelDef { ShieldReduction = 0.6f, ShieldHp = 60000f, ShieldRecharge = 24f, UpgradeCost = new Cost(3000, 2000), UpgradeTime = 480f },
                            new StructureLevelDef { ShieldReduction = 0.8f, ShieldHp = 120000f, ShieldRecharge = 42f, UpgradeCost = new Cost(6000, 4000), UpgradeTime = 900f },
                            new StructureLevelDef { ShieldReduction = 1f, ShieldHp = 210000f, ShieldRecharge = 70f }
                        }
                    },
                    new StructureDef
                    {
                        Name = "Shipyard", Levels = new[]
                        {
                            new StructureLevelDef { BuildSpeed = 1f, UpgradeCost = new Cost(160, 60), UpgradeTime = 20f },
                            new StructureLevelDef { BuildSpeed = 1.5f, UpgradeCost = new Cost(350, 150), UpgradeTime = 35f },
                            new StructureLevelDef { BuildSpeed = 2.2f, UpgradeCost = new Cost(750, 350), UpgradeTime = 60f },
                            new StructureLevelDef { BuildSpeed = 3.2f, UpgradeCost = new Cost(1500, 750), UpgradeTime = 100f },
                            new StructureLevelDef { BuildSpeed = 4.5f }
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
                        Population = 50, Vision = 300f, UpgradeCost = new Cost(300, 150), UpgradeTime = 40f,
                        MaxStructureLevel = 2, NeutralStructureLevel = 1, NeutralShieldLevel = 1,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak }
                    },
                    new BaseTierDef
                    {
                        Population = 110, Vision = 340f, UpgradeCost = new Cost(800, 400), UpgradeTime = 70f,
                        MaxStructureLevel = 4, NeutralStructureLevel = 2, NeutralShieldLevel = 1,
                        NeutralGarrison = new[] { TurretType.Laser, TurretType.Flak, TurretType.Missile }
                    },
                    new BaseTierDef
                    {
                        Population = 200, Vision = 380f,
                        MaxStructureLevel = 5, NeutralStructureLevel = 3, NeutralShieldLevel = 2,
                        NeutralGarrison = new[]
                        {
                            TurretType.Laser, TurretType.Missile, TurretType.Flak, TurretType.Laser, TurretType.Missile
                        }
                    }
                },
                BaseKinds = new[]
                {
                    new BaseKindDef { Name = "Standard" },
                    new BaseKindDef
                    {
                        Name = "Capital", Radius = 108f, RingRadius = 92f, CaptureRadius = 155f, HangarInside = true, LowestTier = 2,
                        MapShare = 1f / 30f, Remote = true, NeutralGarrison = FullGarrison()
                    },
                    new BaseKindDef { Name = "Void", LowestTier = 2, MapShare = 1f / 30f, Remote = true, NeutralGarrison = FullGarrison() },
                    new BaseKindDef { Name = "Support", MapShare = 0.1f }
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
                    { 0.50f, 0.90f, 1.60f, 2.00f }, // Siege
                    { 1.00f, 1.00f, 1.00f, 0.60f }  // Void
                }
            };
            return data;
        }

        // As many turrets as fit
        private static TurretType[] FullGarrison() => new[]
        {
            TurretType.Laser, TurretType.Missile, TurretType.Flak, TurretType.Laser, TurretType.Missile, TurretType.Flak
        };

        /// <summary>Distance from the centre of a base that no ship can enter.</summary>
        public float RadiusOf(BaseKind kind) => Or(BaseKinds[(int)kind].Radius, BaseRadius);

        /// <summary>Distance of the turrets and structures from the centre of a base.</summary>
        public float RingOf(BaseKind kind) => Or(BaseKinds[(int)kind].RingRadius, TurretRingRadius);

        public float CaptureRadiusOf(BaseKind kind) => Or(BaseKinds[(int)kind].CaptureRadius, CaptureRadius);

        private static float Or(float own, float standard) => own > 0f ? own : standard;

        public TurretType[] GarrisonOf(BaseKind kind, int tier) =>
            BaseKinds[(int)kind].NeutralGarrison ?? BaseTiers[Math.Max(0, Math.Min(tier, BaseTiers.Length) - 1)].NeutralGarrison;

        /// <summary>
        /// The weapon behind an index from an event or projectile: unit types first, then turret types, then the
        /// second weapons of unit types. Null for an unknown one.
        /// </summary>
        public WeaponDef WeaponAt(int index)
        {
            if (index < 0) return null;
            if (index < Units.Length) return Units[index].Weapon;
            index -= Units.Length;
            if (index < Turrets.Length) return Turrets[index].Weapon;
            index -= Turrets.Length;
            return index < Units.Length ? Units[index].Secondary : null;
        }

        /// <summary>Whether a kind of base builds this ship.</summary>
        public bool CanBuild(BaseKind kind, UnitType type) =>
            !Units[(int)type].IsCraft && (Units[(int)type].BuiltAt == BaseKind.Standard || Units[(int)type].BuiltAt == kind);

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
                Require(unit.Weapon == null || unit.Vision >= unit.Weapon.Range, unit.Name + " has to see as far as it shoots, or it flies closer than it needs to");
                NotNegative(unit.BuildTime, "unit BuildTime");
                NotNegative(unit.RepairPerSecond, "unit RepairPerSecond");
                NotNegative(unit.RepairRange, "unit RepairRange");
                NotNegative(unit.TargetPriority, "unit TargetPriority");
                Require(unit.Population >= 0, "unit Population is negative");
                Require((int)unit.Armour < ArmourClassCount, "unit Armour is unknown");
                CheckCost(unit.Cost);
                if (unit.Weapon != null) CheckWeapon(unit.Weapon);
                if (unit.Secondary != null) CheckWeapon(unit.Secondary);
                NotNegative(unit.JamRadius, "unit JamRadius");
                NotNegative(unit.CloakDelay, "unit CloakDelay");
                if (unit.Shield != null)
                {
                    Positive(unit.Shield.Radius, "ship shield Radius");
                    NotNegative(unit.Shield.Reduction, "ship shield Reduction");
                    Require(unit.Shield.Reduction <= 1f, "ship shield Reduction is above 1");
                    NotNegative(unit.Shield.Hp, "ship shield Hp");
                    NotNegative(unit.Shield.Recharge, "ship shield Recharge");
                }
                if (unit.Hangar != null)
                {
                    Require((int)unit.Hangar.Craft < Units.Length && Units[(int)unit.Hangar.Craft].IsCraft, "a hangar needs a craft");
                    Require(unit.Hangar.Capacity >= 1 && unit.Hangar.Capacity <= 15, "a hangar holds 1 to 15 craft");
                    Require(unit.Weapon == null && unit.RepairPerSecond <= 0f, "a ship has a hangar, a weapon or repairs");
                    NotNegative(unit.Hangar.BuildTime, "hangar BuildTime");
                    NotNegative(unit.Hangar.LaunchTime, "hangar LaunchTime");
                    Positive(unit.Hangar.Range, "hangar Range");
                }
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
            Require(BaseKinds != null && BaseKinds.Length == World.BaseKindCount, "every kind of base is needed");
            float widest = 0f;
            foreach (UnitDef unit in Units) widest = MathF.Max(widest, unit.Radius);
            for (int k = 0; k < BaseKinds.Length; k++)
            {
                BaseKindDef kind = BaseKinds[k];
                Require(kind != null, "a kind of base is null");
                NotNegative(kind.Radius, "base Radius");
                NotNegative(kind.RingRadius, "base RingRadius");
                NotNegative(kind.CaptureRadius, "base CaptureRadius");
                NotNegative(kind.MapShare, "base MapShare");
                Require(CaptureRadiusOf((BaseKind)k) > RadiusOf((BaseKind)k) + widest * 2f, "CaptureRadius leaves no room around the base");
                if (kind.NeutralGarrison != null) CheckTurrets(kind.NeutralGarrison);
            }
            Require(DisableRest != null && DisableRest.Length == 4, "DisableRest needs a value for every ship size");
            foreach (float rest in DisableRest) NotNegative(rest, nameof(DisableRest));
            NotNegative(WormholeTime, nameof(WormholeTime));
            NotNegative(WormholeCooldown, nameof(WormholeCooldown));
            NotNegative(WormholeShare, nameof(WormholeShare));
            Positive(WormholeRadius, nameof(WormholeRadius));
            NotNegative(JammedVision, nameof(JammedVision));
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
                    NotNegative(level.VoidPerSecond, "structure VoidPerSecond");
                    Require(level.VoidStorage >= 0, "a storage is negative");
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
            NotNegative(TurretRebuildDelay, nameof(TurretRebuildDelay));
            NotNegative(TurretRepairShare, nameof(TurretRepairShare));
            NotNegative(HomeBaseHp, nameof(HomeBaseHp));
            NotNegative(HomeBaseRepair, nameof(HomeBaseRepair));
            NotNegative(HomeBaseQuietTime, nameof(HomeBaseQuietTime));
            NotNegative(HomeBaseDownTime, nameof(HomeBaseDownTime));
            NotNegative(ShieldQuietTime, nameof(ShieldQuietTime));
            NotNegative(ShieldRestartShare, nameof(ShieldRestartShare));
            Require(ShieldRestartShare <= 1f, "ShieldRestartShare is above 1");
            Positive(BaseRadius, nameof(BaseRadius));
            NotNegative(TurretRingRadius, nameof(TurretRingRadius));
            Positive(TurretRadius, nameof(TurretRadius));
            Positive(CaptureTime, nameof(CaptureTime));
            NotNegative(CaptureDecayRate, nameof(CaptureDecayRate));
            NotNegative(LeashDistance, nameof(LeashDistance));
            Require((int)CaptureTurret < Turrets.Length, "CaptureTurret is unknown");
            Require(StartTurrets != null && StartUnits != null, "a start list is null");
            CheckTurrets(StartTurrets);
            foreach (UnitType type in StartUnits) Require((int)type < Units.Length && !Units[(int)type].IsCraft, "a start unit is unknown");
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
            NotNegative(weapon.DisableSeconds, "weapon DisableSeconds");
            NotNegative(weapon.VoidCost, "weapon VoidCost");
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
