using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;

namespace Rts.Ai
{
    /// <summary>
    /// Plays one faction with the commands and the view of a normal player. Works in layers: spend resources,
    /// defend what is attacked, gather an army, pick the best target, bring a conqueror, take the base.
    /// </summary>
    public sealed class CommanderBrain : IBrain
    {
        // The longest turret range plus the ring the turrets of an ordinary base stand on, with some margin
        private const float TurretReach = 280f;
        // Shorter ways are not worth a wormhole
        private const float LeastWarp = 700f;

        private sealed class Front
        {
            public int Target = -1;
            public bool Attacking;
            public int StartedAt;
            /// <summary>Tick at which it gives up. Large ships need long to arrive.</summary>
            public int GivesUpAt;
            public readonly List<EntityId> Units = new List<EntityId>();
        }

        private struct Unit
        {
            public EntityId Id;
            public UnitType Type;
            public Vec2 Position;
            public float HpShare;
            public OrderType Order;
            public Vec2 OrderPosition;
            public EntityId OrderTarget;
            public float Readiness;
        }

        private struct Known
        {
            public float Turrets;
            public float Army;
            public int SeenAt;
            public int FailedAt;
            /// <summary>Tick until which its turrets cannot be hurt, because it was just captured.</summary>
            public int ProtectedUntil;
        }

        private static readonly float[] StrongMix = { 0.04f, 0.15f, 0.2f, 0.55f, 0f, 0.06f };

        private readonly Skill skill;
        private readonly float[] mix;
        private readonly float defence;
        private readonly Personality style;
        private readonly EntityId[] buffer = new EntityId[4096];
        private readonly EntityId[] order = new EntityId[1024];
        private readonly List<Unit> units = new List<Unit>();
        private readonly List<int> ownBases = new List<int>();
        private readonly List<int> hostileBases = new List<int>();
        private readonly Dictionary<int, Known> known = new Dictionary<int, Known>();
        private readonly List<Front> fronts = new List<Front>();
        private readonly List<EntityId> lost = new List<EntityId>();
        private readonly List<Vec2> path = new List<Vec2>();
        private int nextScout;
        private readonly HashSet<EntityId> busy = new HashSet<EntityId>();
        private readonly Dictionary<EntityId, int> scouting = new Dictionary<EntityId, int>();
        private readonly float[] seenEnemyMix = new float[Enum.GetValues(typeof(UnitType)).Length];
        private SimRandom random;
        private float[] unitValue;
        private float[] siegeValue;
        private int nextThink = -1;
        private int faction;
        private World world;
        private Vec2 home;
        private int maxAttacks = 1;
        private bool rich;
        // Income the AI is not good enough to use. It piles up in the storage.
        private float wastedMetal, wastedEnergy;
        private int spentAt;
        private int lastAttack;
        // Put aside for the next large ship
        private float savedMetal, savedEnergy;
        private UnitType wish;
        private bool hasWish;
        // Void ships without void energy can't fire
        private float voidPower = 1f;
        /// <summary>Damage per second of the whole fleet against stations.</summary>
        private float firepower;
        /// <summary>A home base is worth a siege if the fleet can shoot it down in this time.</summary>
        private const float SiegeSeconds = 240f;

        public string Name => style.Name;
        public Personality Style => style;

        public CommanderBrain(Difficulty difficulty, Personality personality, ulong seed) : this(Skill.For(difficulty), personality, seed) { }

        public CommanderBrain(Skill skill, Personality personality, ulong seed)
        {
            this.skill = skill;
            style = personality;
            mix = new float[style.Mix.Length];
            for (int i = 0; i < mix.Length; i++) { mix[i] = style.Mix[i] + (StrongMix[i] - style.Mix[i]) * skill.Knowledge; }
            defence = style.Defence * (1f - 0.7f * skill.Knowledge);
            random = new SimRandom(seed, 9);
        }

        public void Think(World currentWorld, int ownFaction)
        {
            if (currentWorld.Tick < nextThink) { return; }
            bool first = nextThink < 0;
            // Opponents don't all think in the same tick
            nextThink = currentWorld.Tick + Math.Max(1, (int)(skill.ReactionTime * currentWorld.TickRate * random.Range(0.8f, 1.2f)));
            if (first) { nextThink += random.NextInt(currentWorld.TickRate); return; }

            world = currentWorld;
            faction = ownFaction;
            unitValue = unitValue ?? ValueUnits(world.Data, false);
            siegeValue = siegeValue ?? ValueUnits(world.Data, true);
            if (!world.TryGetFaction(faction, out FactionInfo info) || info.State != FactionState.Alive || world.GetMatch().IsOver) { return; }

            Look();
            if (ownBases.Count > 0)
            {
                home = PositionOf(ownBases[0]);
                foreach (int b in ownBases) { if (world.TryGetBase(faction, b, out BaseInfo own) && own.IsHome) { home = own.Position; } }
            }
            voidPower = info.Void >= 15f ? 1f : 0.15f;
            rich = info.Population > info.PopulationCap * 0.85f && info.Metal > info.MetalStorage * 0.6f;
            Defend();
            Attack();
            Warp(info);
            Scout();
            Spend(ref info);
        }

        // Seeing -------------------------------------------------------------------------------

        private void Look()
        {
            units.Clear();
            busy.Clear();
            firepower = 0f;
            int count = world.GetFactionUnits(faction, buffer);
            for (int i = 0; i < count; i++)
            {
                if (!world.TryGetUnit(faction, buffer[i], out UnitInfo u)) { continue; }
                // Craft follow their carrier and take no orders
                if (world.Data.Units[(int)u.Type].IsCraft) { continue; }
                WeaponDef weapon = world.Data.Units[(int)u.Type].Weapon;
                if (weapon != null) { firepower += weapon.Damage / weapon.Cooldown * world.Data.DamageTable[(int)weapon.DamageType, (int)ArmourClass.Structure]; }
                units.Add(new Unit
                {
                    Id = u.Id, Type = u.Type, Position = u.Position, HpShare = u.Hp / u.MaxHp, Order = u.Order,
                    OrderPosition = u.OrderPosition, OrderTarget = u.OrderTarget, Readiness = u.Readiness
                });
            }

            ownBases.Clear();
            hostileBases.Clear();
            for (int b = 0; b < world.BaseCount; b++)
            {
                world.TryGetBase(faction, b, out BaseInfo info);
                if (info.IsExplored && info.Owner == faction) { ownBases.Add(b); continue; }
                if (!info.IsExplored || info.Owner == 0 || !world.AreAllied(faction, info.Owner)) { hostileBases.Add(b); }
                if (!info.IsVisible) { continue; }
                known.TryGetValue(b, out Known k);
                k.Turrets = TurretValue(b);
                k.Army = EnemyValue(info.Position, 260f, false);
                k.SeenAt = world.Tick;
                k.ProtectedUntil = info.ProtectedUntil;
                known[b] = k;
            }
        }

        /// <summary>How much further out the turrets of a base stand than those of an ordinary one.</summary>
        private float Wider(int b)
        {
            world.TryGetBase(faction, b, out BaseInfo info);
            return world.Data.RingOf(info.Kind) - world.Data.RingOf(BaseKind.Standard);
        }

        /// <summary>
        /// Whether attacking this base is pointless: a home base is safe or takes this fleet too long, and one that was
        /// just captured cannot be hurt for longer than it takes to get there.
        /// </summary>
        private bool IsUntouchable(in BaseInfo info, float distance)
        {
            if (info.IsExplored && info.IsHome)
            {
                float left = info.IsVisible ? info.HullHp : world.Data.HomeBaseHp;
                StructureLevelDef shield = world.Data.Level(StructureType.Shield, info.LevelOf(StructureType.Shield));
                left += Soaked(shield, info.IsVisible ? info.ShieldHp : shield.ShieldHp, left);
                if (info.IsSafe || left > firepower * SiegeSeconds) { return true; }
            }
            float travel = distance / 25f * world.TickRate;
            return known.TryGetValue(info.Index, out Known k) && k.ProtectedUntil > world.Tick + travel;
        }

        /// <summary>
        /// How much a shield adds to the fighting value of turrets. Until it breaks it takes its share of the damage,
        /// which works like more hit points, and value grows with the root of those.
        /// </summary>
        private static float ShieldFactor(StructureLevelDef shield, float shieldHp, float turretHp)
        {
            return turretHp <= 0f ? 1f : MathF.Sqrt(1f + Soaked(shield, shieldHp, turretHp) / turretHp);
        }

        /// <summary>The damage a shield takes before what stands behind it, with that many hit points, is gone.</summary>
        private static float Soaked(StructureLevelDef shield, float shieldHp, float hp) =>
            shield.ShieldReduction <= 0f ? 0f : shield.ShieldReduction >= 1f ? shieldHp : MathF.Min(shieldHp, hp * shield.ShieldReduction / (1f - shield.ShieldReduction));

        private float TurretValue(int b)
        {
            float value = 0f, hp = 0f;
            for (int slot = 0; slot < World.TurretSlots; slot++)
            {
                if (world.TryGetTurret(faction, b, slot, out TurretInfo turret) && turret.State == TurretState.Active)
                {
                    TurretDef def = world.Data.Turrets[(int)turret.Type];
                    value += Value(turret.Hp, def.Weapon, 0f) * 1.3f;
                    hp += turret.Hp;
                }
            }
            world.TryGetBase(faction, b, out BaseInfo info);
            return value * ShieldFactor(world.Data.Level(StructureType.Shield, info.LevelOf(StructureType.Shield)), info.ShieldHp, hp);
        }

        private float EnemyValue(Vec2 center, float radius, bool remember)
        {
            float value = 0f;
            int count = world.QueryUnits(faction, center, radius, buffer, QueryFilter.Enemies);
            for (int i = 0; i < count; i++)
            {
                if (!world.TryGetUnit(faction, buffer[i], out UnitInfo u) || world.AreAllied(faction, u.Faction)) { continue; }
                // Counted with their carrier
                if (world.Data.Units[(int)u.Type].IsCraft) { continue; }
                value += unitValue[(int)u.Type] * (0.3f + 0.7f * u.Hp / u.MaxHp);
                if (remember) { seenEnemyMix[(int)u.Type] += 1f; }
            }
            return value;
        }

        /// <summary>Fighting value grows with the square root of toughness times damage, so sums stay comparable.</summary>
        private static float Value(float hp, WeaponDef weapon, float repair)
        {
            float damage = weapon == null ? repair * 0.8f : DamageOf(weapon);
            float reach = weapon == null ? 1f : 0.7f + weapon.Range / 250f;
            return MathF.Sqrt(MathF.Max(0f, hp) * damage) * reach;
        }

        private static float DamageOf(WeaponDef weapon) => weapon == null ? 0f : weapon.Damage / weapon.Cooldown * (weapon.SplashRadius > 0 ? 1.5f : 1f);

        private static float[] ValueUnits(GameData data, bool againstTurrets)
        {
            var values = new float[data.Units.Length];
            float turretRange = 0f;
            foreach (TurretDef turret in data.Turrets) { turretRange = MathF.Max(turretRange, turret.Weapon.Range); }
            for (int i = 0; i < values.Length; i++)
            {
                UnitDef unit = data.Units[i];
                WeaponDef weapon = unit.Weapon;
                values[i] = Value(unit.MaxHp, weapon, unit.RepairPerSecond);
                if (unit.Secondary != null) { values[i] *= MathF.Sqrt(1f + DamageOf(unit.Secondary) / DamageOf(weapon)); }
                if (unit.Hangar != null)
                {
                    // Fights with what it carries, and takes the fire for it
                    UnitDef craft = data.Units[(int)unit.Hangar.Craft];
                    values[i] = MathF.Sqrt((unit.MaxHp * 0.5f + unit.Hangar.Capacity * craft.MaxHp) * unit.Hangar.Capacity * DamageOf(craft.Weapon));
                    weapon = craft.Weapon;
                }
                else if (unit.Shield != null) { values[i] = MathF.Sqrt(unit.MaxHp + unit.Shield.Hp) * 3f; }
                if (!againstTurrets || weapon == null) { continue; }
                values[i] *= MathF.Sqrt(data.DamageTable[(int)weapon.DamageType, (int)ArmourClass.Structure]);
                // Can shell turrets without being shot at
                if (weapon == unit.Weapon && weapon.Range > turretRange) { values[i] *= 1.5f; }
            }
            return values;
        }

        /// <summary>How hard a fight is: below 1 the army should win, above 1 it should lose.</summary>
        private static float Risk(float turrets, float army, float siege, float strength) =>
            turrets / MathF.Max(1f, siege) + army / MathF.Max(1f, strength);

        private Vec2 PositionOf(int b)
        {
            world.TryGetBase(faction, b, out BaseInfo info);
            return info.Position;
        }

        // Defence ------------------------------------------------------------------------------

        private void Defend()
        {
            foreach (int b in ownBases)
            {
                Vec2 position = PositionOf(b);
                float threat = EnemyValue(position, 320f, true);
                if (threat <= 0f) { continue; }

                float needed = threat * 1.3f - TurretValue(b);
                if (needed <= 0f) { continue; }
                int n = 0;
                float sent = 0f;
                // The nearest free units go, and no more of them than it takes
                while (sent < needed && n < order.Length)
                {
                    int best = -1;
                    float bestDistance = 1400f * 1400f;
                    for (int i = 0; i < units.Count; i++)
                    {
                        if (busy.Contains(units[i].Id) || !Fights(units[i].Type)) { continue; }
                        float distance = Vec2.DistanceSquared(units[i].Position, position);
                        if (distance < bestDistance) { bestDistance = distance; best = i; }
                    }
                    if (best < 0) { break; }
                    busy.Add(units[best].Id);
                    sent += Strength(units[best], unitValue);
                    if (!Heading(units[best], OrderType.AttackMove, position, 120f)) { order[n++] = units[best].Id; }
                }
                if (n > 0) { world.Submit(faction, Command.AttackMove(order, n, position)); }
            }
        }

        private bool IsArmed(UnitType type) => type != UnitType.Scout && (world.Data.Units[(int)type].Weapon != null || world.Data.Units[(int)type].Hangar != null);

        /// <summary>Warships and those that make them stronger.</summary>
        private bool Fights(UnitType type) => IsArmed(type) || world.Data.Units[(int)type].RepairPerSecond > 0f || world.Data.Units[(int)type].Shield != null;

        private float Strength(in Unit unit, float[] values)
        {
            WeaponDef weapon = world.Data.Units[(int)unit.Type].Weapon;
            return values[(int)unit.Type] * (0.3f + 0.7f * unit.HpShare) * (weapon != null && weapon.VoidCost > 0f ? voidPower : 1f);
        }

        private static bool Heading(in Unit unit, OrderType type, Vec2 position, float tolerance) =>
            unit.Order == type && Vec2.DistanceSquared(unit.OrderPosition, position) < tolerance * tolerance;

        // Attack -------------------------------------------------------------------------------

        private void Attack()
        {
            fronts.RemoveAll(f => f.Units.Count == 0);
            // One group always gathers, so that new units never walk into battle one by one
            if (!fronts.Exists(f => !f.Attacking)) { fronts.Add(new Front()); }
            maxAttacks = Math.Min(skill.MaxFronts, 1 + ownBases.Count / 4) + (rich ? 1 : 0);

            AssignArmy();
            foreach (Front front in fronts) { Lead(front); }
        }

        private void AssignArmy()
        {
            var assigned = new HashSet<EntityId>();
            var alive = new HashSet<EntityId>();
            foreach (Unit unit in units) { alive.Add(unit.Id); }
            foreach (Front front in fronts)
            {
                front.Units.RemoveAll(id => !alive.Contains(id) || busy.Contains(id) || !assigned.Add(id));
            }
            foreach (Unit unit in units)
            {
                if (unit.Type == UnitType.Scout || unit.Type == UnitType.Wormhole || busy.Contains(unit.Id) || assigned.Contains(unit.Id)) { continue; }
                // Fresh units join the smallest group that is still gathering
                Front smallest = null;
                foreach (Front front in fronts)
                {
                    if (!front.Attacking && (smallest == null || front.Units.Count < smallest.Units.Count)) { smallest = front; }
                }
                smallest?.Units.Add(unit.Id);
            }
        }

        private void Lead(Front front)
        {
            if (front.Units.Count == 0) { return; }
            float strength = 0f, siege = 0f;
            int fighters = 0, crew = 0;
            float slowest = 40f;
            bool conqueror = false;
            Vec2 center = default;
            foreach (Unit unit in units)
            {
                if (!front.Units.Contains(unit.Id)) { continue; }
                if (unit.Type == UnitType.Conqueror) { conqueror = true; continue; }
                strength += Strength(unit, unitValue);
                siege += Strength(unit, siegeValue);
                center += unit.Position;
                // One large ship is an army of its own
                fighters += 1;
                crew += Fights(unit.Type) ? Math.Max(1, world.Data.Units[(int)unit.Type].Population / 6) : 0;
                slowest = MathF.Min(slowest, world.Data.Units[(int)unit.Type].Speed);
            }
            center = fighters > 0 ? center * (1f / fighters) : home;

            if (front.Attacking && !StillWorthIt(front)) { front.Attacking = false; front.Target = -1; }

            if (front.Attacking)
            {
                Vec2 target = PositionOf(front.Target);
                if (skill.Retreats && fighters > 0)
                {
                    float enemies = EnemyValue(center, 230f, true);
                    float turrets = Vec2.Distance(center, target) < TurretReach + Wider(front.Target) ? TurretValue(front.Target) : 0f;
                    if (Risk(turrets, enemies, siege, strength) > 1.3f + 0.5f * style.Aggression)
                    {
                        known.TryGetValue(front.Target, out Known k);
                        k.FailedAt = world.Tick;
                        k.Turrets = MathF.Max(k.Turrets, turrets);
                        k.Army = MathF.Max(k.Army, enemies);
                        known[front.Target] = k;
                        front.Attacking = false;
                        front.Target = -1;
                        Send(front, Command.Move, RallyPoint(center), 200f, true);
                        return;
                    }
                }
                Advance(front, target);
                return;
            }

            int choice = ChooseTarget(center, siege, strength, out float risk);
            int attacks = 0;
            foreach (Front other in fronts) { if (other.Attacking) { attacks++; } }
            bool ready = choice >= 0 && crew >= 3 && conqueror && attacks < maxAttacks &&
                         (risk * (skill.Caution - 0.25f * style.Aggression) < 1f || rich && risk < 1.1f + Impatience());
            if (ready)
            {
                front.Target = choice;
                front.Attacking = true;
                front.StartedAt = lastAttack = world.Tick;
                world.TryGetBase(faction, choice, out BaseInfo target);
                front.GivesUpAt = world.Tick + (int)((400f + (target.IsHome ? 2f * SiegeSeconds : 0f) + 1.6f * Vec2.Distance(center, PositionOf(choice)) / slowest) * world.TickRate);
                Advance(front, PositionOf(choice));
                return;
            }
            // Wait together near the base closest to the enemy
            Send(front, Command.AttackMove, RallyPoint(choice >= 0 ? PositionOf(choice) : center), 140f, true);
        }

        /// <summary>A full army that waits for a safe target may wait forever, so the accepted risk grows with time.</summary>
        private float Impatience()
        {
            float minutes = (world.Tick - lastAttack) / (60f * world.TickRate) - 1.5f;
            return MathF.Max(0f, minutes) * (0.4f + 0.4f * style.Aggression);
        }

        private bool StillWorthIt(Front front)
        {
            if (front.Target < 0) { return false; }
            world.TryGetBase(faction, front.Target, out BaseInfo info);
            if (info.Owner != 0 && world.AreAllied(faction, info.Owner)) { return false; }
            if (IsUntouchable(info, 400f)) { return false; }
            if (world.Tick > front.GivesUpAt)
            {
                // Something is in the way that this AI doesn't understand: try another base first
                known.TryGetValue(front.Target, out Known k);
                k.FailedAt = world.Tick;
                known[front.Target] = k;
                return false;
            }
            foreach (Unit unit in units)
            {
                if (unit.Type != UnitType.Conqueror && front.Units.Contains(unit.Id)) { return true; }
            }
            return false;
        }

        private int ChooseTarget(Vec2 from, float siege, float strength, out float bestRisk)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            bestRisk = 0f;
            for (int b = 0; b < world.BaseCount; b++)
            {
                world.TryGetBase(faction, b, out BaseInfo info);
                if (info.IsExplored && info.Owner != 0 && world.AreAllied(faction, info.Owner)) { continue; }
                if (fronts.Exists(f => f.Attacking && f.Target == b)) { continue; }

                bool informed = known.TryGetValue(b, out Known k);
                if (k.FailedAt > 0 && world.Tick - k.FailedAt < 90 * world.TickRate) { continue; }
                float turrets = informed ? k.Turrets : GuessDefence(info);
                // Armies move on, so an old sighting counts for less
                float age = informed ? (world.Tick - k.SeenAt) / (float)world.TickRate : 0f;
                float risk = Risk(turrets, k.Army / (1f + age / 120f), siege, strength);

                float distance = Vec2.Distance(info.Position, from);
                if (IsUntouchable(info, distance)) { continue; }
                foreach (int own in ownBases) { distance = MathF.Min(distance, Vec2.Distance(info.Position, PositionOf(own)) * 1.1f); }
                float tier = info.IsExplored ? info.Tier : 1;
                // Close, weak and rich is good. Players are worth a detour, more so for aggressive styles.
                float score = distance * (0.4f + MathF.Min(risk, 6f)) / (0.8f + 0.2f * tier);
                if (info.IsExplored && info.Owner != 0) { score *= 1.1f - 0.5f * style.Aggression; }
                // Special bases build what nobody else has
                if (info.IsExplored && info.IsHome) { score *= 2f; }
                if (info.Kind != BaseKind.Standard) { score *= info.Kind == BaseKind.Support ? 0.8f : 0.6f; }
                if (score >= bestScore) { continue; }
                // Marching past other turrets costs as much as attacking them
                float onTheWay = TurretsAlong(from, info.Position, b);
                risk += onTheWay / MathF.Max(1f, siege);
                score *= (0.4f + MathF.Min(risk, 12f)) / (0.4f + MathF.Min(risk - onTheWay / MathF.Max(1f, siege), 6f));
                if (score < bestScore) { bestScore = score; best = b; bestRisk = risk; }
            }
            return best;
        }

        private float GuessDefence(in BaseInfo info)
        {
            BaseTierDef[] tiers = world.Data.BaseTiers;
            int tier = Math.Clamp(info.IsExplored ? info.Tier : 1, 1, tiers.Length);
            float value = 0f, hp = 0f;
            foreach (TurretType type in world.Data.GarrisonOf(info.Kind, tier))
            {
                TurretDef def = world.Data.Turrets[(int)type];
                value += Value(def.MaxHp, def.Weapon, 0f) * 1.3f;
                hp += def.MaxHp;
            }
            StructureLevelDef shield = world.Data.Level(StructureType.Shield, tiers[tier - 1].NeutralShieldLevel);
            return value * ShieldFactor(shield, shield.ShieldHp, hp);
        }

        private void Advance(Front front, Vec2 target)
        {
            world.TryGetBase(faction, front.Target, out BaseInfo info);
            bool open = info.IsVisible && info.IsConquerable;

            // Conquerors stay behind until the way is clear
            int n = 0, m = 0;
            Vec2 center = CenterOf(front);
            foreach (Unit unit in units)
            {
                if (unit.Type != UnitType.Conqueror || !front.Units.Contains(unit.Id)) { continue; }
                if (open)
                {
                    if (unit.Order != OrderType.Capture || unit.OrderTarget != EntityId.ForBase(front.Target)) { order[n++] = unit.Id; }
                }
                else
                {
                    Vec2 back = center + (home - target).NormalizedOr(new Vec2(0, 1)) * 90f;
                    if (Vec2.Distance(unit.Position, back) > 70f && !Heading(unit, OrderType.Move, back, 70f)) { order[m++] = unit.Id; center = CenterOf(front); }
                }
            }
            if (n > 0) { world.Submit(faction, Command.Capture(order, n, front.Target)); }
            if (m > 0) { world.Submit(faction, Command.Move(order, m, center + (home - target).NormalizedOr(new Vec2(0, 1)) * 90f)); }

            // Gather outside of turret range first, so the army arrives together
            float spread = 0f;
            int fighters = 0;
            foreach (Unit unit in units)
            {
                if (unit.Type == UnitType.Conqueror || !front.Units.Contains(unit.Id)) { continue; }
                spread += Vec2.Distance(unit.Position, center);
                fighters++;
            }
            spread = fighters > 0 ? spread / fighters : 0f;
            float wider = Wider(front.Target), distance = Vec2.Distance(center, target) - wider;
            Vec2 staging = target + (center - target).NormalizedOr(new Vec2(0, 1)) * (345f + wider);
            bool waited = world.Tick - front.StartedAt > 120 * world.TickRate;
            if (distance > 435f && spread > 60f && !waited || distance > (waited ? 495f : 395f)) { Send(front, Command.AttackMove, staging, 90f, false); return; }

            bool station = info.HullHp > 0f && !AnyTurret(front.Target);
            if ((skill.FocusesFire || station) && info.IsVisible && !open && distance < 345f && EnemyValue(center, 200f, true) < 60f)
            {
                // No defenders left: put everything on the weakest turret
                EntityId weakest = station ? EntityId.ForBase(front.Target) : EntityId.None;
                float hp = float.MaxValue;
                for (int slot = 0; slot < World.TurretSlots; slot++)
                {
                    if (world.TryGetTurret(faction, front.Target, slot, out TurretInfo turret) && turret.Hp < hp) { hp = turret.Hp; weakest = turret.Id; }
                }
                if (!weakest.IsNone)
                {
                    int f = 0;
                    foreach (Unit unit in units)
                    {
                        if (IsArmed(unit.Type) && front.Units.Contains(unit.Id) &&
                            (unit.Order != OrderType.Attack || unit.OrderTarget != weakest)) { order[f++] = unit.Id; if (f == order.Length) { break; } }
                    }
                    if (f > 0) { world.Submit(faction, Command.Attack(order, f, weakest)); }
                    return;
                }
            }
            Send(front, Command.AttackMove, target, 60f, false);
        }

        private bool AnyTurret(int b)
        {
            for (int slot = 0; slot < World.TurretSlots; slot++) { if (world.TryGetTurret(faction, b, slot, out _)) { return true; } }
            return false;
        }

        private Vec2 CenterOf(Front front)
        {
            Vec2 sum = default;
            int count = 0;
            foreach (Unit unit in units)
            {
                if (unit.Type == UnitType.Conqueror || !front.Units.Contains(unit.Id)) { continue; }
                sum += unit.Position;
                count++;
            }
            return count > 0 ? sum * (1f / count) : home;
        }

        private delegate Command UnitOrder(EntityId[] ids, int count, Vec2 position, bool queued = false);

        private void Send(Front front, UnitOrder make, Vec2 position, float tolerance, bool conquerors)
        {
            int n = 0;
            OrderType type = make(order, 0, position).Type == CommandType.Move ? OrderType.Move : OrderType.AttackMove;
            foreach (Unit unit in units)
            {
                if (!front.Units.Contains(unit.Id) || unit.Type == UnitType.Conqueror && !conquerors) { continue; }
                // On its way through a wormhole
                if (unit.Order == OrderType.Enter && front.Attacking) { continue; }
                // Repeating an order would restart the formation
                if (Heading(unit, type, position, tolerance) || Vec2.Distance(unit.Position, position) < tolerance && unit.Order != OrderType.Attack) { continue; }
                order[n++] = unit.Id;
                if (n == order.Length) { break; }
            }
            if (n > 0) { world.Submit(faction, make(order, n, position)); }
        }

        private Vec2 RallyPoint(Vec2 toward)
        {
            Vec2 best = home;
            float bestDistance = float.MaxValue, radius = 130f;
            foreach (int b in ownBases)
            {
                Vec2 position = PositionOf(b);
                float distance = Vec2.DistanceSquared(position, toward);
                if (distance < bestDistance) { bestDistance = distance; best = position; radius = 130f + 1.5f * Wider(b); }
            }
            return SafeSpot(best, toward, radius);
        }

        // Wormholes ----------------------------------------------------------------------------

        /// <summary>
        /// Wormhole ships wait with the group that gathers. When it leaves for a target far away, they open the way
        /// to a place just out of reach of the turrets there.
        /// </summary>
        private void Warp(in FactionInfo info)
        {
            foreach (Unit ship in units)
            {
                if (ship.Type != UnitType.Wormhole) { continue; }
                bool opened = false;
                foreach (Front front in fronts)
                {
                    if (!front.Attacking || front.Target < 0 || world.Tick - front.StartedAt > 30 * world.TickRate) { continue; }
                    Vec2 center = CenterOf(front), target = PositionOf(front.Target);
                    if (ship.Readiness < 1f || info.WormholePrice <= 0f || info.Void < info.WormholePrice ||
                        Vec2.Distance(center, ship.Position) > 170f || Vec2.Distance(center, target) < LeastWarp) { continue; }
                    order[0] = ship.Id;
                    Vec2 exit = target + (center - target).NormalizedOr(new Vec2(0, 1)) * (370f + Wider(front.Target));
                    if (world.Submit(faction, Command.OpenWormhole(order, 1, exit)) == RejectReason.None) { opened = true; break; }
                }
                if (opened) { continue; }
                Vec2 wait = home;
                foreach (Front front in fronts) { if (!front.Attacking && front.Units.Count > 0) { wait = CenterOf(front); break; } }
                if (Vec2.Distance(ship.Position, wait) > 120f && !Heading(ship, OrderType.Move, wait, 100f)) { order[0] = ship.Id; world.Submit(faction, Command.Move(order, 1, wait)); }
            }

            // Everyone who gains by it goes through
            for (int w = 0; w < World.MaxWormholes; w++)
            {
                if (!world.TryGetWormhole(faction, w, out WormholeInfo hole) || hole.Faction != faction) { continue; }
                foreach (Front front in fronts)
                {
                    if (!front.Attacking || front.Target < 0) { continue; }
                    Vec2 target = PositionOf(front.Target);
                    if (Vec2.Distance(hole.Far, target) > 600f) { continue; }
                    int n = 0;
                    foreach (Unit unit in units)
                    {
                        UnitDef def = world.Data.Units[(int)unit.Type];
                        float seconds = (hole.EndTick - world.Tick) / (float)world.TickRate;
                        if (!front.Units.Contains(unit.Id) || unit.Order == OrderType.Enter || def.Size == ShipSize.ExtraLarge || n == order.Length) { continue; }
                        if (Vec2.Distance(unit.Position, hole.Near) > def.Speed * seconds || Vec2.Distance(unit.Position, target) < Vec2.Distance(hole.Far, target) + 300f) { continue; }
                        order[n++] = unit.Id;
                    }
                    if (n > 0) { world.Submit(faction, Command.Move(order, n, hole.Near)); }
                }
            }
        }

        /// <summary>A place next to a base, out of reach of hostile turrets, on the side that faces the target.</summary>
        private Vec2 SafeSpot(Vec2 around, Vec2 toward, float radius = 130f, int except = -1)
        {
            Vec2 wish = (toward - around).NormalizedOr(new Vec2(0, 1));
            Vec2 best = around;
            float bestScore = float.MinValue;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * MathF.PI / 6f;
                Vec2 direction = wish.Rotated(MathF.Cos(angle), MathF.Sin(angle));
                Vec2 spot = around + direction * radius;
                float score = Vec2.Dot(direction, wish) * 25f;
                foreach (int b in hostileBases)
                {
                    if (b == except) { continue; }
                    float distance = Vec2.Distance(spot, PositionOf(b)), reach = TurretReach + Wider(b);
                    if (distance < reach) { score -= reach - distance; }
                }
                if (score > bestScore) { bestScore = score; best = spot; }
            }
            return best;
        }

        private float TurretsAlong(Vec2 from, Vec2 to, int except)
        {
            float sum = 0f;
            Vec2 line = to - from;
            float length = MathF.Max(1f, line.LengthSquared);
            foreach (int b in hostileBases)
            {
                if (b == except) { continue; }
                Vec2 position = PositionOf(b);
                float t = Math.Clamp(Vec2.Dot(position - from, line) / length, 0f, 1f);
                if (Vec2.DistanceSquared(position, from + line * t) > TurretReach * TurretReach) { continue; }
                world.TryGetBase(faction, b, out BaseInfo info);
                sum += known.TryGetValue(b, out Known k) ? k.Turrets : GuessDefence(info);
            }
            return sum;
        }

        // Scouting -----------------------------------------------------------------------------

        private void Scout()
        {
            // A scout that never came back: stay away from there for a while
            lost.Clear();
            foreach (KeyValuePair<EntityId, int> trip in scouting)
            {
                if (!world.TryGetUnit(faction, trip.Key, out _)) { lost.Add(trip.Key); }
            }
            foreach (EntityId id in lost)
            {
                known.TryGetValue(scouting[id], out Known k);
                k.SeenAt = world.Tick + 120 * world.TickRate;
                known[scouting[id]] = k;
                scouting.Remove(id);
                nextScout = world.Tick + 75 * world.TickRate;
            }

            foreach (Unit unit in units)
            {
                if (unit.Type != UnitType.Scout) { continue; }
                if (unit.Order != OrderType.Idle && scouting.ContainsKey(unit.Id)) { continue; }

                int best = -1;
                float bestScore = float.MaxValue;
                for (int b = 0; b < world.BaseCount; b++)
                {
                    world.TryGetBase(faction, b, out BaseInfo info);
                    if (info.IsVisible || scouting.ContainsValue(b)) { continue; }
                    float age = known.TryGetValue(b, out Known k) ? (world.Tick - k.SeenAt) / (float)world.TickRate : 600f;
                    if (age < 60f) { continue; }
                    float score = Vec2.Distance(info.Position, unit.Position) / MathF.Min(age, 600f) * random.Range(0.8f, 1.25f);
                    if (score < bestScore) { bestScore = score; best = b; }
                }
                if (best < 0) { continue; }
                scouting[unit.Id] = best;
                // Look from outside the range of the turrets
                Vec2 target = PositionOf(best);
                Travel(unit.Id, unit.Position, SafeSpot(target, unit.Position, 310f, best));
            }
        }

        /// <summary>Sends one unit along a path that stays out of reach of hostile bases where it can.</summary>
        private void Travel(EntityId id, Vec2 from, Vec2 to)
        {
            path.Clear();
            Detour(from, to, 3);
            path.Add(to);
            order[0] = id;
            for (int i = 0; i < path.Count && i < 8; i++) { world.Submit(faction, Command.Move(order, 1, path[i], i > 0)); }
        }

        private void Detour(Vec2 from, Vec2 to, int depth)
        {
            if (depth == 0) { return; }
            Vec2 line = to - from;
            float length = line.Length;
            if (length < 30f) { return; }
            Vec2 direction = line * (1f / length);
            int block = -1;
            float first = float.MaxValue, side = 0f;
            foreach (int b in hostileBases)
            {
                Vec2 offset = PositionOf(b) - from;
                float along = Vec2.Dot(offset, direction), across = Vec2.Cross(direction, offset);
                if (along < 40f || along > length - 40f || MathF.Abs(across) > TurretReach || along >= first) { continue; }
                first = along;
                block = b;
                side = across;
            }
            if (block < 0) { return; }
            // Pass on the side that needs the smaller turn, inside the map
            var left = new Vec2(-direction.Z, direction.X);
            Vec2 around = PositionOf(block) - left * ((side >= 0f ? 1f : -1f) * (TurretReach + 70f));
            float limit = world.MapHalfSize - 20f;
            if (MathF.Abs(around.X) > limit || MathF.Abs(around.Z) > limit)
            {
                around = PositionOf(block) + left * ((side >= 0f ? 1f : -1f) * (TurretReach + 70f));
            }
            around = new Vec2(Math.Clamp(around.X, -limit, limit), Math.Clamp(around.Z, -limit, limit));
            path.Add(around);
            Detour(around, to, depth - 1);
        }

        // Economy ------------------------------------------------------------------------------

        private void Spend(ref FactionInfo info)
        {
            if (ownBases.Count == 0) { return; }
            float seconds = (world.Tick - spentAt) / (float)world.TickRate;
            spentAt = world.Tick;
            float metal = Usable(info.Metal, info.MetalStorage, info.MetalPerSecond * seconds, ref wastedMetal);
            float energy = Usable(info.Energy, info.EnergyStorage, info.EnergyPerSecond * seconds, ref wastedEnergy);

            // One conqueror per front, plus a spare once the empire grows
            int conquerors = info.ConquerorCount;
            int population = info.Population + info.PopulationQueued;
            int queuedConquerors = 0;
            var queue = new QueueEntry[World.QueueTypes];
            var counts = new float[world.Data.Units.Length];
            float total = 1f;
            foreach (Unit unit in units) { counts[(int)unit.Type]++; total++; }
            foreach (int b in ownBases)
            {
                int length = world.GetProductionQueue(faction, b, queue);
                if (length == 0) { continue; }
                world.TryGetBase(faction, b, out BaseInfo own);
                for (int i = 0; i < length; i++)
                {
                    UnitDef unit = world.Data.Units[(int)queue[i].Type];
                    int number = queue[i].Count;
                    counts[(int)queue[i].Type] += number;
                    total += number;
                    if (queue[i].Type == UnitType.Conqueror) { queuedConquerors += number; }
                    // Ships are paid for while they are built: what those on order still cost is not there to spend
                    bool begun = i == 0 && own.IsBuilding;
                    float unpaid = number - (begun ? own.ProductionProgress : 0f);
                    metal -= unit.Cost.Metal * unpaid;
                    energy -= unit.Cost.Energy * unpaid;
                    population += unit.Population * (begun ? number - 1 : number);
                }
            }

            int fighting = 0;
            foreach (Unit unit in units) { if (Fights(unit.Type)) { fighting++; } }

            bool full = population >= info.PopulationCap - 1;
            Special(info, counts, total, fighting, conquerors + queuedConquerors == 0, seconds, ref population, ref metal, ref energy);
            TryUpgrade(ref metal, ref energy, full);
            BuildTurrets(ref metal, ref energy, full);

            foreach (int b in ByFront())
            {
                world.TryGetBase(faction, b, out BaseInfo own);
                // More money than one ship at a time can use
                if (own.QueueLength >= (metal > 1500f ? 4 : 2)) { continue; }
                if (population >= info.PopulationCap) { break; }
                UnitType type;
                if (conquerors + queuedConquerors < Math.Min(maxAttacks + 1, 1 + ownBases.Count / 5) && fighting >= 4) { type = UnitType.Conqueror; }
                else if (counts[(int)UnitType.Scout] < 1f + ownBases.Count / 8 && fighting >= 2 && world.Tick >= nextScout) { type = UnitType.Scout; }
                else { type = ChooseUnit(b, counts, total, energy > metal); }

                Cost cost = world.Data.Units[(int)type].Cost;
                // Save up for what is needed instead of spending on what is affordable
                if (metal < cost.Metal || energy < cost.Energy)
                {
                    if (type == UnitType.Conqueror || energy >= cost.Energy) { break; }
                    type = UnitType.Fighter;
                    cost = world.Data.Units[(int)type].Cost;
                    if (metal < cost.Metal * 2) { break; }
                }
                // A full fleet without a conqueror could never take another base and make room
                int kept = type == UnitType.Conqueror || conquerors + queuedConquerors > 0 ? 0 : world.Data.Units[(int)UnitType.Conqueror].Population;
                if (population + world.Data.Units[(int)type].Population + kept > info.PopulationCap) { continue; }
                if (world.Submit(faction, Command.Train(b, type)) != RejectReason.None) { continue; }
                population += world.Data.Units[(int)type].Population;
                metal -= cost.Metal;
                energy -= cost.Energy;
                counts[(int)type]++;
                total++;
                if (type == UnitType.Conqueror) { queuedConquerors++; }
            }
        }

        /// <summary>What the AI manages to spend of what it has. With a full storage, the rest is really lost.</summary>
        private float Usable(float stock, float storage, float earned, ref float wasted)
        {
            wasted += stock >= storage * 0.99f ? -earned * skill.Efficiency : earned * (1f - skill.Efficiency);
            wasted = Math.Clamp(wasted, 0f, stock);
            return stock - wasted;
        }

        private bool IsBig(UnitType type) => world.Data.Units[(int)type].Cost.Metal >= 1000;

        /// <summary>
        /// Orders what only special bases build. Puts part of the income aside for the next large ship, as long as
        /// there is an army that can protect the empire meanwhile.
        /// </summary>
        private void Special(in FactionInfo info, float[] counts, float total, int fighting, bool needsConqueror, float seconds, ref int population, ref float metal, ref float energy)
        {
            int capitals = 0, voids = 0, supports = 0, cap = info.PopulationCap;
            foreach (int b in ownBases)
            {
                world.TryGetBase(faction, b, out BaseInfo own);
                if (own.Kind == BaseKind.Capital) { capitals++; } else if (own.Kind == BaseKind.Void) { voids++; } else if (own.Kind == BaseKind.Support) { supports++; }
            }
            if (hasWish && (world.Data.Units[(int)wish].BuiltAt == BaseKind.Capital ? capitals : voids) == 0) { hasWish = false; savedMetal = savedEnergy = 0f; }
            if (capitals + voids + supports == 0 || fighting < 6) { return; }

            // Small ones as the fleet grows
            foreach (int b in ownBases)
            {
                world.TryGetBase(faction, b, out BaseInfo own);
                if (own.Kind != BaseKind.Support && own.Kind != BaseKind.Void || own.QueueLength > 2) { continue; }
                UnitType type = UnitType.Fighter;
                if (own.Kind == BaseKind.Support)
                {
                    if (counts[(int)UnitType.Support] < total * 0.08f) { type = UnitType.Support; }
                    else if (counts[(int)UnitType.ShieldShip] < total * 0.06f) { type = UnitType.ShieldShip; }
                    else if (counts[(int)UnitType.Jammer] < MathF.Min(2f, total / 25f)) { type = UnitType.Jammer; }
                    else if (counts[(int)UnitType.RadarShip] < MathF.Min(1f, total / 20f)) { type = UnitType.RadarShip; }
                    else if (counts[(int)UnitType.Stealth] < total * (0.05f + 0.1f * style.Aggression)) { type = UnitType.Stealth; }
                }
                else if (counts[(int)UnitType.VoidFighter] < 4f * voids && info.Void > info.VoidStorage * 0.3f) { type = UnitType.VoidFighter; }
                if (type != UnitType.Fighter) { Order(b, type, ref population, ref metal, ref energy); }
            }

            if (!hasWish && capitals + voids > 0)
            {
                // The rarest of what can be built and stored for
                float best = float.MaxValue;
                for (int i = 0; i < world.Data.Units.Length; i++)
                {
                    UnitDef unit = world.Data.Units[i];
                    if (!IsBig((UnitType)i) || (unit.BuiltAt == BaseKind.Capital ? capitals : unit.BuiltAt == BaseKind.Void ? voids : 0) == 0) { continue; }
                    if (unit.Cost.Metal > info.MetalStorage * 0.98f || unit.Cost.Energy > info.EnergyStorage * 0.98f || unit.Population > info.PopulationCap / 2) { continue; }
                    if (unit.OpensWormholes && counts[i] >= voids) { continue; }
                    float rank = counts[i] * 2f + random.Range(0f, 1.5f);
                    if (rank < best) { best = rank; wish = (UnitType)i; hasWish = true; }
                }
            }
            if (!hasWish) { return; }
            UnitDef big = world.Data.Units[(int)wish];
            float share = EnemyValue(home, 400f, false) > 0f ? 0f : (0.35f + 0.25f * style.Growth) * skill.Efficiency;
            savedMetal = MathF.Min(MathF.Min(savedMetal + info.MetalPerSecond * seconds * share, big.Cost.Metal), metal);
            savedEnergy = MathF.Min(MathF.Min(savedEnergy + info.EnergyPerSecond * seconds * share, big.Cost.Energy), energy);
            if (!needsConqueror && metal >= big.Cost.Metal && energy >= big.Cost.Energy)
            {
                foreach (int b in ByFront())
                {
                    world.TryGetBase(faction, b, out BaseInfo own);
                    if (own.Kind != big.BuiltAt || own.QueueLength > 1 || !Order(b, wish, ref population, ref metal, ref energy)) { continue; }
                    hasWish = false;
                    savedMetal = savedEnergy = 0f;
                    return;
                }
            }
            // Without a conqueror the fleet stands still
            if (needsConqueror) { return; }
            metal -= savedMetal;
            energy -= savedEnergy;

            bool Order(int b, UnitType type, ref int people, ref float haveMetal, ref float haveEnergy)
            {
                UnitDef unit = world.Data.Units[(int)type];
                if (haveMetal < unit.Cost.Metal || haveEnergy < unit.Cost.Energy || people + unit.Population > cap) { return false; }
                if (world.Submit(faction, Command.Train(b, type)) != RejectReason.None) { return false; }
                people += unit.Population;
                haveMetal -= unit.Cost.Metal;
                haveEnergy -= unit.Cost.Energy;
                counts[(int)type]++;
                return true;
            }
        }

        private UnitType ChooseUnit(int b, float[] counts, float total, bool useEnergy)
        {
            world.TryGetBase(faction, b, out BaseInfo at);
            float seen = 1f;
            foreach (float s in seenEnemyMix) { seen += s; }
            int best = (int)UnitType.Fighter;
            float bestNeed = float.MinValue;
            for (int i = 0; i < mix.Length; i++)
            {
                if (mix[i] <= 0f || i == (int)UnitType.Scout || !world.Data.CanBuild(at.Kind, (UnitType)i)) { continue; }
                float want = mix[i];
                if (skill.CountersEnemyMix && world.Data.Units[i].Weapon != null)
                {
                    // What does well against what the enemy has been seen with
                    float multiplier = 0f;
                    for (int e = 0; e < seenEnemyMix.Length; e++)
                    {
                        multiplier += seenEnemyMix[e] / seen * world.Data.DamageTable[(int)world.Data.Units[i].Weapon.DamageType, (int)world.Data.Units[e].Armour];
                    }
                    want *= 0.5f + multiplier + 1f / seen;
                }
                // Idle energy is wasted: lean towards what costs some
                if (useEnergy) { want *= 0.6f + 3f * world.Data.Units[i].Cost.Energy / (world.Data.Units[i].Cost.Metal + 1f); }
                float need = want - counts[i] / total + random.Range(-0.04f, 0.04f);
                if (need > bestNeed) { bestNeed = need; best = i; }
            }
            for (int e = 0; e < seenEnemyMix.Length; e++) { seenEnemyMix[e] *= 0.98f; }
            return (UnitType)best;
        }

        /// <summary>
        /// Starts at most one upgrade: the affordable one that is worth most for its price. Production pays for
        /// itself, so it comes first. The rest answers a need: storage when it runs over, a shipyard when money piles
        /// up, a shield where the enemy comes, a bigger station when nothing else can grow.
        /// </summary>
        private bool TryUpgrade(ref float metal, ref float energy, bool full)
        {
            GameData data = world.Data;
            world.TryGetFaction(faction, out FactionInfo own);
            float reserve = full ? 1f : 1.5f - 0.5f * style.Growth;
            // More than half a minute of income: ships cannot use it up
            bool flush = metal > MathF.Min(own.MetalStorage * 0.6f, 400f + own.MetalPerSecond * 25f), overflowing = metal > own.MetalStorage * 0.85f || energy > own.EnergyStorage * 0.9f;
            int running = 0;
            foreach (int b in ownBases)
            {
                world.TryGetBase(faction, b, out BaseInfo info);
                if (info.IsUpgrading) { running++; }
                for (int s = 0; s < World.StructureCount; s++) { if (info.IsUpgradingStructure((StructureType)s)) { running++; } }
            }
            // Money in upgrades is money not in ships
            if (running > (flush ? 2 + ownBases.Count : full ? 2 + ownBases.Count / 2 : ownBases.Count / 2)) { return false; }

            Command best = default;
            Cost bestCost = default;
            float bestWorth = 0f;
            foreach (int b in ownBases)
            {
                world.TryGetBase(faction, b, out BaseInfo info);
                if (info.IsContested || EnemyValue(info.Position, 350f, false) > 0f) { continue; }
                bool grown = true;
                for (int s = 0; s < World.StructureCount; s++)
                {
                    var type = (StructureType)s;
                    int level = info.LevelOf(type);
                    if (info.IsUpgradingStructure(type) || level >= data.LevelLimit(type, info.Tier)) { continue; }
                    StructureLevelDef now = data.Level(type, level), next = data.Level(type, level + 1);
                    float price = now.UpgradeCost.Metal + 2f * now.UpgradeCost.Energy, worth;
                    switch (type)
                    {
                        case StructureType.Refinery: worth = next.MetalPerSecond - now.MetalPerSecond; grown = false; break;
                        case StructureType.Reactor: worth = 2f * (next.EnergyPerSecond - now.EnergyPerSecond); grown = false; break;
                        case StructureType.Storage: worth = overflowing ? 6f : 0f; break;
                        case StructureType.Shipyard: worth = flush ? (next.BuildSpeed - now.BuildSpeed) * 25f : 0f; break;
                        case StructureType.Shield: worth = info.IsSafe || !flush ? 0f : 4f + 4f * style.Defence; break;
                        default: worth = flush ? 1.5f : 0f; break; // Radar
                    }
                    Consider(Command.UpgradeStructure(b, type), now.UpgradeCost, worth / MathF.Max(1f, price), metal, energy);
                }
                if (info.IsUpgrading || info.Tier >= data.BaseTiers.Length) { continue; }
                Cost cost = data.BaseTiers[info.Tier - 1].UpgradeCost;
                float room = data.BaseTiers[info.Tier].Population - data.BaseTiers[info.Tier - 1].Population;
                Consider(Command.UpgradeBase(b), cost, room * (full ? 0.6f : grown ? 0.3f : 0.08f) / MathF.Max(1f, cost.Metal + 2f * cost.Energy), metal, energy);
            }
            if (bestWorth <= 0f || world.Submit(faction, best) != RejectReason.None) { return false; }
            metal -= bestCost.Metal;
            energy -= bestCost.Energy;
            return true;

            void Consider(Command command, Cost cost, float worth, float haveMetal, float haveEnergy)
            {
                if (worth <= bestWorth || haveMetal < cost.Metal * reserve || haveEnergy < cost.Energy * reserve) { return; }
                bestWorth = worth;
                best = command;
                bestCost = cost;
            }
        }

        private void BuildTurrets(ref float metal, ref float energy, bool full)
        {
            int wanted = 2 + (int)MathF.Round(defence * 3f);
            foreach (int b in ownBases)
            {
                int standing = 0, free = -1;
                bool building = false;
                var have = new int[world.Data.Turrets.Length];
                for (int slot = 0; slot < World.TurretSlots; slot++)
                {
                    if (!world.TryGetTurret(faction, b, slot, out TurretInfo turret)) { if (free < 0 && turret.BlockedUntil == 0) { free = slot; } continue; }
                    standing++;
                    have[(int)turret.Type]++;
                    building |= turret.State == TurretState.Building;
                }
                if (free < 0 || building || standing >= (full ? World.TurretSlots : wanted)) { continue; }

                int type = 0;
                for (int i = 1; i < have.Length; i++) { if (have[i] < have[type]) { type = i; } }
                Cost cost = world.Data.Turrets[type].Cost;
                float reserve = standing == 0 ? 1f : 1.6f - 0.6f * style.Defence;
                if (metal < cost.Metal * reserve || energy < cost.Energy * reserve) { continue; }
                if (world.Submit(faction, Command.BuildTurret(b, free, (TurretType)type)) != RejectReason.None) { continue; }
                metal -= cost.Metal;
                energy -= cost.Energy;
                if (!full) { return; }
            }
        }

        /// <summary>Own bases, the one closest to the current target first: units should not walk across the map.</summary>
        private List<int> ByFront()
        {
            Vec2 toward = home;
            foreach (Front front in fronts) { if (front.Target >= 0) { toward = PositionOf(front.Target); break; } }
            var sorted = new List<int>(ownBases);
            sorted.Sort((a, b) =>
            {
                int byDistance = Vec2.DistanceSquared(PositionOf(a), toward).CompareTo(Vec2.DistanceSquared(PositionOf(b), toward));
                return byDistance != 0 ? byDistance : a.CompareTo(b);
            });
            return sorted;
        }
    }
}
