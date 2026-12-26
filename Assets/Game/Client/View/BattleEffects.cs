using System;
using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;
using Random = UnityEngine.Random;

namespace Rts.Client
{
    /// <summary>
    /// Everything that flies, burns and explodes. Shots are not part of the snapshots: the server only reports that
    /// one was fired, and this flies a purely visual one to the target. Damage is always the server's.
    /// </summary>
    public sealed class BattleEffects : IDisposable
    {
        /// <summary>How a shot in flight looks.</summary>
        private enum Look { Shell, HeavyShell, Missile, Siege, Void, Great }

        private sealed class Shot
        {
            public int Weapon;
            public WeaponDef Definition;
            public Look Look;
            public Vector3 Start, Position, Goal, Direction;
            public EntityId Target;
            public float Age, Duration, TrailTimer;
            public Color Color;
            public bool Done;
        }

        private struct Wreck
        {
            public Model Model;
            public Vector3 Position, Velocity, Spin;
            public Quaternion Rotation;
            public Color Team;
            public float Age, Life, Size, NextBurst;
        }

        private struct PooledLight
        {
            public Light Light;
            public float Age, Life, Intensity;
        }

        private struct Repair
        {
            public EntityId Source, Target;
            public Vector3 From, To;
            public float Until, SparkTimer;
        }

        /// <summary>A beam that stays on its target for as long as the weapon keeps firing.</summary>
        private struct Beam
        {
            public EntityId Source, Target;
            public int Weapon, Faction;
            public bool Turret, Void;
            public Model Model;
            public Vector3 From, To;
            public float Since, Until, SparkTimer;
        }

        private struct Delayed
        {
            public SimEvent Event;
            public float Time;
        }

        private static readonly Color KineticColor = new Color(1f, 0.62f, 0.22f, 1f);
        private static readonly Color ShellColor = new Color(1f, 0.72f, 0.38f, 1f);
        private static readonly Color SmokeColor = new Color(0.24f, 0.225f, 0.22f, 1f);

        /// <summary>Set by the match view from what the server says.</summary>
        public float TicksPerSecond { get; set; } = 20f;

        private readonly GameData data;
        private readonly UnitTracker units;
        private readonly ModelSet models;
        private readonly Func<int, Color> colorOf;
        private readonly Particles particles;
        private readonly Queue<Delayed> waiting = new Queue<Delayed>();
        private readonly List<Shot> shots = new List<Shot>();
        private readonly Stack<Shot> spareShots = new Stack<Shot>();
        private readonly List<Wreck> wrecks = new List<Wreck>();
        private readonly PooledLight[] lights = new PooledLight[10];
        private readonly List<Repair> repairs = new List<Repair>();
        private readonly List<Beam> beams = new List<Beam>();
        private float time;

        /// <summary>Name, place, loudness. The audio system plays it.</summary>
        public event Action<string, Vector3, float> Sound;
        /// <summary>A lasting sound, reported every frame it goes on.</summary>
        public event Action<string, Vector3, float> Hum;
        /// <summary>Raised with a turret's id and the point it fires at, so its head can turn there.</summary>
        public event Action<EntityId, Vector3> TurretFired;
        /// <summary>Where a turret stands, null if that is not known.</summary>
        public Func<EntityId, Vector3?> TurretAt;
        /// <summary>A shield took a hit. What it was meant for, who owns that, where the shot came from and where it went, damage.</summary>
        public event Action<EntityId, int, Vector3, Vector3, float> ShieldHit;

        public Particles Particles => particles;
        public int ActiveShots => shots.Count;

        public BattleEffects(GameData data, UnitTracker units, ModelSet models, Func<int, Color> colorOf, Transform parent)
        {
            this.data = data;
            this.units = units;
            this.models = models;
            this.colorOf = colorOf;
            particles = new Particles();
            for (int i = 0; i < lights.Length; i++)
            {
                var light = new GameObject("Effect Light").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lights[i].Light = light;
            }
        }

        /// <summary>Queues an event. Units are drawn a moment in the past, so events wait just as long.</summary>
        public void Receive(in SimEvent e, float delay) => waiting.Enqueue(new Delayed { Event = e, Time = time + delay });

        public void Update(float deltaTime, InstancedDrawer drawer, Bounds world)
        {
            time += deltaTime;
            while (waiting.Count > 0 && waiting.Peek().Time <= time) { Handle(waiting.Dequeue().Event); }
            UpdateShots(deltaTime, drawer);
            UpdateWrecks(deltaTime, drawer);
            UpdateRepairs(deltaTime);
            UpdateBeams(deltaTime);
            UpdateLights(deltaTime);
            particles.UpdateAndDraw(deltaTime, world);
        }

        private static Vector3 Ground(Vec2 p) => new Vector3(p.X, 0f, p.Z);

        private void Handle(in SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.ShotFired: Fire(e); break;
                case SimEventType.Hit: ShowHit(e); break;
                case SimEventType.Repairing: KeepRepairing(e); break;
                case SimEventType.Explosion: Explode(e); break;
                case SimEventType.UnitDied: DestroyUnit(e); break;
                case SimEventType.TurretDestroyed: DestroyTurret(e); break;
                case SimEventType.BaseConquerable:
                    Sound?.Invoke("BaseFalling", Ground(e.Position), 1f);
                    for (int i = 0; i < 9; i++) { Blast(Ground(e.Position) + Random.insideUnitSphere * 42f, Random.Range(4f, 9f), 0.4f); }
                    break;
                case SimEventType.ShieldDown when e.Source.Kind == EntityKind.Unit:
                    Vector3 ship = PlaceOf(e.Source, e.Position);
                    Sound?.Invoke("BaseFalling", ship, 0.6f);
                    Glow(ship, 62f, new Color(0.25f, 0.55f, 1f, 0.9f), 0.45f);
                    particles.Add(new Particle { Kind = EffectKind.Shock, Position = ship, StartSize = 48f, EndSize = 70f, Life = 0.6f, Color = new Color(0.4f, 0.7f, 1f, 0.5f) });
                    break;
                case SimEventType.ShieldUp when e.Source.Kind == EntityKind.Unit:
                    Glow(PlaceOf(e.Source, e.Position), 50f, new Color(0.25f, 0.6f, 1f, 0.6f), 0.7f);
                    break;
                case SimEventType.WormholeOpened:
                    Sound?.Invoke("BaseFalling", Ground(e.Position), 0.7f);
                    Sound?.Invoke("BaseFalling", Ground(e.TargetPosition), 0.7f);
                    break;
                case SimEventType.UnitWarped:
                    float wide = units.TryGetLast(e.Source.Value, out UnitView warped) && warped.Type < data.Units.Length ? data.Units[warped.Type].Radius : 3f;
                    Warp(Ground(e.Position) + Vector3.up * 2f, wide);
                    Warp(Ground(e.TargetPosition) + Vector3.up * 2f, wide);
                    break;
                case SimEventType.ShieldDown:
                    Sound?.Invoke("BaseFalling", Ground(e.Position), 0.8f);
                    Glow(Ground(e.Position) + Vector3.up * 14f, 95f, new Color(0.25f, 0.55f, 1f, 1.1f), 0.5f);
                    particles.Add(new Particle { Kind = EffectKind.Shock, Position = Ground(e.Position) + Vector3.up * 8f, StartSize = 60f, EndSize = 95f, Life = 0.7f, Color = new Color(0.4f, 0.7f, 1f, 0.5f) });
                    break;
                case SimEventType.ShieldUp:
                    Glow(Ground(e.Position) + Vector3.up * 14f, 80f, new Color(0.25f, 0.6f, 1f, 0.7f), 0.8f);
                    break;
            }
        }

        // Shots ----------------------------------------------------------------------------------

        private Vector3 PlaceOf(EntityId id, Vec2 fallback)
        {
            if (id.Kind == EntityKind.Unit && units.TryGet(id.Value, out UnitView unit)) { return unit.Position; }
            return Ground(fallback) + Vector3.up * (id.Kind == EntityKind.Turret ? 2.5f : UnitLayout.Height(0, id.Value));
        }

        // A station is too large to be hit in the middle: every shooter has its own spot on the side that faces it
        private static Vector3 SpotOn(EntityId station, EntityId shooter, Vector3 middle, Vector3 from)
        {
            if (station.Kind != EntityKind.Base) { return middle; }
            uint h = shooter.Value * 2654435761u;
            h = (h ^ h >> 15) * 3266489917u;
            float turn = ((h & 1023) / 1023f - 0.5f) * 170f, reach = Mathf.Lerp(9f, 43f, (h >> 10 & 1023) / 1023f), height = Mathf.Lerp(2f, 9f, (h >> 20 & 1023) / 1023f);
            Vector3 side = from - middle;
            side.y = 0f;
            middle.y = 0f;
            return middle + Quaternion.Euler(0f, turn, 0f) * (side.sqrMagnitude > 1f ? side.normalized : Vector3.forward) * reach + Vector3.up * height;
        }

        private void Fire(in SimEvent e)
        {
            int weapon = e.Item, unitTypes = data.Units.Length;
            if (weapon < 0) { return; }
            bool turret = weapon >= unitTypes;
            WeaponDef def = data.WeaponAt(weapon);
            if (def == null) { return; }
            // Second weapons follow after the turrets
            int shooterType = weapon;
            if (weapon >= unitTypes + data.Turrets.Length) { turret = false; shooterType = weapon - unitTypes - data.Turrets.Length; }
            Look look = LookOf(def, turret, shooterType);

            Vector3 goal = PlaceOf(e.Target, e.TargetPosition);
            Vector3 center = PlaceOf(e.Source, e.Position);
            goal = SpotOn(e.Target, e.Source, goal, center);
            // The target is hidden: shoot past the edge of sight
            Vector3 direction = goal - center;
            if (direction.sqrMagnitude < 1f)
            {
                if (!units.TryGet(e.Source.Value, out UnitView shooter)) { return; }
                direction = Quaternion.Euler(0f, shooter.Yaw, 0f) * Vector3.forward;
                goal = center + direction * def.Range * 0.8f;
            }
            direction.Normalize();

            Model model = turret ? models.Turret((TurretType)(weapon - unitTypes), e.Faction) : models.Unit(shooterType, e.Faction);
            Quaternion facing = Quaternion.LookRotation(new Vector3(direction.x, 0.0001f, direction.z));
            if (!turret && units.TryGet(e.Source.Value, out UnitView own)) { facing = Quaternion.Euler(0f, own.Yaw, 0f); center = own.Position; }
            else if (turret)
            {
                // The event tells where the shot left the barrel, but muzzles are measured from the turret
                center = TurretAt?.Invoke(e.Source) ?? Ground(e.Position) - facing * Vector3.forward * data.TurretRadius;
                TurretFired?.Invoke(e.Source, goal);
            }
            Vector3 start = center + facing * MuzzleTowards(model, Quaternion.Inverse(facing) * direction);

            Color team = colorOf(e.Faction);
            switch (def.Kind)
            {
                case ProjectileKind.Instant when look == Look.Void:
                    KeepBeam(e, weapon, turret, model, center, goal, VoidBeamTime);
                    Glow(start, 2f, VoidHot, 0.14f);
                    VoidImpact(goal, -direction, 0.6f);
                    if (Random.value < 0.6f) { Sound?.Invoke("TurretLaser", start, 0.7f); }
                    break;

                case ProjectileKind.Instant when def.DamageType == DamageType.Laser:
                    // Longer than the pause between two shots, also when one arrives late
                    KeepBeam(e, weapon, turret, model, center, goal, def.Cooldown + 0.16f);
                    if (Random.value < 0.2f) { Puff(goal, 0.5f, 2.2f, 1.1f, 0.4f); }
                    if (Random.value < 0.45f) { Sound?.Invoke("TurretLaser", start, 0.8f); }
                    break;

                case ProjectileKind.Instant:
                    bool flak = def.DamageType == DamageType.Flak;
                    int rounds = turret ? 2 : 1;
                    Vector3 side = Vector3.Cross(Vector3.up, direction);
                    for (int i = 0; i < rounds; i++)
                    {
                        Vector3 from = start + side * ((i - (rounds - 1) * 0.5f) * 1.2f);
                        Vector3 to = goal + Random.insideUnitSphere * 1.6f;
                        Tracer(from, to, 380f, turret ? 0.17f : 0.13f, KineticColor, i * 0.04f);
                    }
                    Glow(start, turret ? 2.3f : 1.5f, KineticColor, 0.06f);
                    if (Random.value < (turret ? 0.3f : 0.16f)) { Puff(start + direction * 0.6f, 0.25f, turret ? 1.8f : 1.1f, 0.9f, 0.32f, direction * 5f); }
                    if (flak && Random.value < 0.4f)
                    {
                        Vector3 burst = goal + Random.insideUnitSphere * 3.5f;
                        Puff(burst, 0.5f, Random.Range(1.8f, 3.2f), Random.Range(0.9f, 1.7f), 0.75f);
                        Glow(burst, 2.4f, ShellColor, 0.1f);
                    }
                    if (Random.value < 0.4f) { Sound?.Invoke(flak ? "FlakBurst" : shooterType == (int)UnitType.Scout ? "LaserLight" : "FighterGun", start, 0.85f); }
                    break;

                default:
                    Shot shot = spareShots.Count > 0 ? spareShots.Pop() : new Shot();
                    shot.Weapon = weapon;
                    shot.Look = look;
                    shot.Definition = def;
                    shot.Start = shot.Position = start;
                    shot.Goal = goal;
                    shot.Direction = direction;
                    shot.Target = def.Kind == ProjectileKind.Homing ? e.Target : EntityId.None;
                    shot.Age = shot.TrailTimer = 0f;
                    shot.Duration = Mathf.Max(0.05f, Vector3.Distance(start, goal) / def.ProjectileSpeed);
                    shot.Color = team;
                    shot.Done = false;
                    shots.Add(shot);
                    if (look == Look.Void) { VoidLaunch(start, direction, def.SplashRadius > 0f); break; }
                    if (look == Look.Great) { GreatLaunch(start, direction); break; }
                    if (look == Look.HeavyShell) { HeavyLaunch(start, direction); break; }
                    bool siege = look == Look.Siege;
                    Glow(start, siege ? 8f : 3f, ShellColor, siege ? 0.16f : 0.08f);
                    if (siege)
                    {
                        Flash(start, 40f, 5f, 0.12f);
                        for (int i = 0; i < 9; i++)
                        {
                            particles.Add(new Particle
                            {
                                Kind = EffectKind.Smoke, Position = start, Velocity = direction * Random.Range(3f, 20f) + Random.insideUnitSphere * 3f, Drag = 2.5f, Rotation = Random.value * 6.28f,
                                StartSize = 0.7f, EndSize = Random.Range(2.5f, 4.6f), Life = Random.Range(1.2f, 2.6f), Color = SmokeColor
                            });
                        }
                    }
                    else if (def.DamageType == DamageType.Explosive)
                    {
                        // The launcher is wrapped in its own exhaust
                        for (int i = 0; i < 4; i++) { Puff(start - direction * Random.Range(0.5f, 3f), 0.5f, Random.Range(1.8f, 3f), Random.Range(1f, 2f), 0.5f, -direction * Random.Range(2f, 9f) + Random.insideUnitSphere * 1.5f); }
                    }
                    else if (Random.value < 0.6f) { Puff(start + direction * 0.8f, 0.3f, Random.Range(1.3f, 2.1f), Random.Range(0.8f, 1.5f), 0.4f, direction * 6f); }
                    Sound?.Invoke(siege ? "ArtilleryLaunch" : def.DamageType == DamageType.Explosive ? "MissileLaunch" : "FrigateCannon", start, 1f);
                    break;
            }
        }

        private void UpdateShots(float deltaTime, InstancedDrawer drawer)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot s = shots[i];
                s.Age += deltaTime;
                if (!s.Target.IsNone && s.Target.Kind == EntityKind.Unit && units.TryGet(s.Target.Value, out UnitView target)) { s.Goal = target.Position; }

                float t = s.Age / s.Duration;
                Vector3 before = s.Position;
                bool missile = s.Look == Look.Missile;
                if (s.Definition.Kind == ProjectileKind.Ballistic)
                {
                    float arc = Vector3.Distance(s.Start, s.Goal) * 0.16f;
                    s.Position = Vector3.LerpUnclamped(s.Start, s.Goal, t) + Vector3.up * (arc * 4f * t * (1f - t));
                    s.Done = t >= 1f;
                }
                else
                {
                    Vector3 to = s.Goal - s.Position;
                    float step = s.Definition.ProjectileSpeed * deltaTime;
                    // Missiles leave upwards and turn in, shells go straight
                    Vector3 wanted = to.normalized;
                    s.Direction = missile ? Vector3.Slerp(s.Direction, wanted, 1f - Mathf.Exp(-9f * deltaTime * (1f + s.Age * 3f))).normalized : wanted;
                    s.Position += s.Direction * step;
                    s.Done = to.magnitude <= step * 1.5f || s.Age > s.Duration * 2f + 0.5f;
                }
                if (deltaTime > 0f && s.Position != before) { s.Direction = (s.Position - before).normalized; }

                DrawShot(s, before, deltaTime, missile, drawer);
                if (!s.Done) { continue; }
                // Splash weapons get their explosion from the server's own event
                if (s.Look == Look.Void) { VoidImpact(s.Position, -s.Direction, s.Definition.SplashRadius > 0f ? 2.4f : 1f); }
                else if (s.Definition.SplashRadius <= 0f) { Glow(s.Position, 2.8f, ShellColor, 0.1f); Sparks(s.Position, -s.Direction, 3, 22f, ShellColor); if (Random.value < 0.5f) { Puff(s.Position, 0.4f, Random.Range(1.5f, 2.6f), Random.Range(0.8f, 1.6f), 0.6f); } }
                spareShots.Push(s);
                shots[i] = shots[shots.Count - 1];
                shots.RemoveAt(shots.Count - 1);
            }
        }

        private void DrawShot(Shot s, Vector3 before, float deltaTime, bool missile, InstancedDrawer drawer)
        {
            if (s.Look == Look.Void) { DrawVoidShot(s, before, deltaTime); return; }
            if (s.Look == Look.Great) { DrawGreatShot(s, before, deltaTime); return; }
            bool siege = s.Look == Look.Siege || s.Look == Look.HeavyShell;
            if (missile)
            {
                Model model = models.Missiles.For(0);
                if (model != null) { drawer.Add(model, s.Position, Quaternion.LookRotation(s.Direction), 1f, s.Color, new Vector3(0f, 1f, 0f), 0f, 0f); }
                particles.AddNow(EffectKind.Exhaust, s.Position - s.Direction * 2.6f, s.Direction, new Vector2(0.55f, 2f), new Color(1f, 0.55f, 0.2f, 1.6f), 0f, s.Age);
            }
            else
            {
                Color hot = siege ? new Color(1f, 0.5f, 0.16f, 1.5f) : ShellColor;
                particles.AddNow(EffectKind.Tracer, s.Position - s.Direction * (siege ? 3f : 1.6f), s.Direction, new Vector2(siege ? 0.9f : 0.38f, siege ? 3.6f : 2.4f), hot, 0f, 0f);
                particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(siege ? 3.2f : 1.4f, 1f), hot, 0f, 0f);
            }

            if (!missile && !siege) { return; }
            s.TrailTimer += deltaTime;
            float interval = missile ? 0.013f : s.Look == Look.HeavyShell ? 0.03f : 0.016f;
            // Many trails side by side would hide the fight
            interval *= Mathf.Clamp(shots.Count / 40f, 1f, 3.5f);
            while (s.TrailTimer > interval)
            {
                s.TrailTimer -= interval;
                Vector3 place = Vector3.Lerp(before, s.Position, deltaTime > 0f ? 1f - s.TrailTimer / deltaTime : 1f) - s.Direction * (missile ? 3.2f : 1.8f);
                particles.Add(new Particle
                {
                    Kind = EffectKind.Smoke, Position = place, Velocity = Random.insideUnitSphere * 0.9f - s.Direction * 4f, Drag = 1.5f,
                    StartSize = missile ? 0.9f : 0.75f, EndSize = Random.Range(2.6f, 4.4f), Life = Random.Range(1f, 2.1f), Rotation = Random.value * 6.28f,
                    Color = new Color(0.4f, 0.39f, 0.38f, missile ? 0.27f : 0.17f)
                });
            }
        }

        private void ShowHit(in SimEvent e)
        {
            Vector3 place = PlaceOf(e.Target, e.Position);
            Vector3 from = PlaceOf(e.Source, e.Position);
            place = SpotOn(e.Target, e.Source, place, from);
            Vector3 back = (from - place).sqrMagnitude > 1f ? (from - place).normalized : Vector3.up;
            if (e.Item > 0)
            {
                ShieldHit?.Invoke(e.Target, e.Faction, from, place, e.Item);
                // Nothing came through
                if (e.Value <= 0f) { return; }
            }
            place += back * 0.8f + Random.insideUnitSphere * 0.9f;
            Sparks(place, back, Mathf.Clamp((int)(e.Value * 0.4f), 1, 8), 24f, KineticColor);
            Glow(place, Mathf.Clamp(0.9f + e.Value * 0.05f, 1f, 4f), KineticColor, 0.08f);
            if (Random.value < Mathf.Clamp(e.Value * 0.05f, 0.1f, 0.7f)) { Puff(place, 0.3f, Mathf.Clamp(1.2f + e.Value * 0.05f, 1.3f, 3.5f), Random.Range(0.8f, 1.8f), 0.6f, back * 2.5f); }
            if (Random.value < 0.2f) { Sound?.Invoke("HitHull", place, Mathf.Clamp01(0.4f + e.Value / 60f)); }
        }

        private void Explode(in SimEvent e)
        {
            Vector3 place = Ground(e.Position) + Vector3.up * 2f;
            WeaponDef weapon = data.WeaponAt(e.Item);
            if (weapon != null && weapon.DamageType == DamageType.Void) { VoidBlast(place, e.Value); return; }
            if (weapon != null && LookOf(weapon, false, e.Item) == Look.Great) { GreatBlast(place, e.Value); return; }
            Blast(place, Mathf.Max(4.5f, e.Value * 0.62f), 1f);
            Linger(place, Mathf.Max(4.5f, e.Value * 0.62f), 3);
            Sound?.Invoke("ShellExplosion", place, 1f);
        }

        // Beams ----------------------------------------------------------------------------------

        private const float VoidBeamTime = 0.26f, BeamFade = 0.1f;

        private void KeepBeam(in SimEvent e, int weapon, bool turret, Model model, Vector3 from, Vector3 to, float duration)
        {
            var beam = new Beam
            {
                Source = e.Source, Target = e.Target, Weapon = weapon, Faction = e.Faction, Turret = turret, Void = data.WeaponAt(weapon).DamageType == DamageType.Void,
                Model = model, From = from, To = to, Since = time, Until = time + duration
            };
            for (int i = 0; i < beams.Count; i++)
            {
                if (beams[i].Source != e.Source || beams[i].Weapon != weapon) { continue; }
                beam.SparkTimer = beams[i].SparkTimer;
                if (beams[i].Target == e.Target && !beam.Void) { beam.Since = beams[i].Since; }
                beams[i] = beam;
                return;
            }
            beams.Add(beam);
        }

        private void UpdateBeams(float deltaTime)
        {
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                Beam b = beams[i];
                Quaternion facing = Quaternion.identity;
                bool gone = time > b.Until;
                if (!gone && b.Source.Kind == EntityKind.Unit)
                {
                    gone = !units.TryGet(b.Source.Value, out UnitView source);
                    b.From = source.Position;
                    facing = Quaternion.Euler(0f, source.Yaw, 0f);
                }
                if (gone)
                {
                    beams[i] = beams[beams.Count - 1];
                    beams.RemoveAt(beams.Count - 1);
                    continue;
                }
                if (b.Target.Kind == EntityKind.Unit)
                {
                    if (units.TryGet(b.Target.Value, out UnitView target)) { b.To = target.Position; }
                    else { b.Until = Mathf.Min(b.Until, time + BeamFade); }
                }
                Vector3 direction = b.To - b.From;
                if (b.Turret)
                {
                    facing = Quaternion.LookRotation(new Vector3(direction.x, 0.0001f, direction.z));
                    // The head follows as closely as the beam
                    TurretFired?.Invoke(b.Source, b.To);
                }
                direction.Normalize();
                Vector3 start = b.From + facing * SteadyMuzzle(b.Model, b.Source.Index), line = (b.To - start) * 0.5f;
                float left = b.Until - time, strength = Mathf.Clamp01(left / BeamFade), width;
                Color color;
                if (b.Void)
                {
                    color = VoidColor;
                    width = Mathf.Lerp(0.5f, 1.1f, left / VoidBeamTime);
                }
                else
                {
                    color = Color.Lerp(colorOf(b.Faction), Color.white, 0.12f).linear * 1.6f;
                    strength *= Mathf.Clamp01((time - b.Since) * 14f + 0.3f);
                    width = 0.62f + 0.06f * Mathf.Sin(time * 47f + b.Source.Index);
                }
                color.a = strength;
                particles.AddNow(EffectKind.Beam, start + line, line, new Vector2(width, line.magnitude), color, 0f, b.Source.Index * 0.37f % 1f);
                if (!b.Void)
                {
                    particles.AddNow(EffectKind.Glow, start, Vector3.zero, new Vector2(2.2f, 1f), color, 0f, 0f);
                    particles.AddNow(EffectKind.Glow, b.To, Vector3.zero, new Vector2(2.7f, 1f), color, 0f, 0f);
                    b.SparkTimer -= deltaTime;
                    if (b.SparkTimer <= 0f && deltaTime > 0f)
                    {
                        b.SparkTimer = Random.Range(0.15f, 0.4f);
                        Sparks(b.To, -direction, 2, 20f, new Color(color.r, color.g, color.b, 1f));
                    }
                }
                beams[i] = b;
            }
        }

        // The same one all the time, or the beam would jump between them
        private static Vector3 SteadyMuzzle(Model model, int number) =>
            model == null || model.Muzzles.Length == 0 ? new Vector3(0f, 0f, 2f) : model.Muzzles[number % model.Muzzles.Length];

        // Repairs --------------------------------------------------------------------------------

        private void KeepRepairing(in SimEvent e)
        {
            var repair = new Repair
            {
                Source = e.Source, Target = e.Target, From = PlaceOf(e.Source, e.Position), To = PlaceOf(e.Target, e.TargetPosition),
                // A little longer than the pause between two events, so the beam does not flicker
                Until = time + (World.RepairEventTicks + 4f) / TicksPerSecond
            };
            for (int i = 0; i < repairs.Count; i++)
            {
                if (repairs[i].Source != e.Source) { continue; }
                repair.SparkTimer = repairs[i].SparkTimer;
                repairs[i] = repair;
                return;
            }
            repairs.Add(repair);
        }

        private void UpdateRepairs(float deltaTime)
        {
            for (int i = repairs.Count - 1; i >= 0; i--)
            {
                Repair r = repairs[i];
                if (time > r.Until)
                {
                    repairs[i] = repairs[repairs.Count - 1];
                    repairs.RemoveAt(repairs.Count - 1);
                    continue;
                }
                Vector3[] arms = null;
                Quaternion turned = Quaternion.identity;
                if (units.TryGet(r.Source.Value, out UnitView source))
                {
                    r.From = source.Position;
                    turned = Quaternion.Euler(0f, source.Yaw, source.Bank);
                    arms = models.Unit(source.Type, source.Owner)?.Muzzles;
                }
                if (r.Target.Kind == EntityKind.Unit && units.TryGet(r.Target.Value, out UnitView target)) { r.To = target.Position; }
                Vector3 half = (r.To - r.From) * 0.5f;
                if (half.sqrMagnitude > 1f)
                {
                    // The beam wanders over the hull like a welder
                    float phase = time * 2.3f + r.Source.Index * 1.7f;
                    // On top of the hull: inside it, the beam would end at the outer wall
                    float reach = r.Target.Kind == EntityKind.Unit && units.TryGet(r.Target.Value, out UnitView hull) && hull.Type < data.Units.Length ? data.Units[hull.Type].Radius : 2.5f;
                    Vector3 spot = r.To + new Vector3(Mathf.Sin(phase) * reach * 0.4f, reach * 0.75f, Mathf.Cos(phase * 1.31f) * reach * 0.4f);
                    half = (spot - r.From) * 0.5f;
                    float strength = Mathf.Clamp01((r.Until - time) * 6f);
                    int beams = arms != null && arms.Length > 0 ? Mathf.Min(arms.Length, 2) : 1;
                    for (int n = 0; n < beams; n++)
                    {
                        Vector3 start = arms != null && arms.Length > 0 ? r.From + turned * arms[n] : r.From;
                        Vector3 line = (spot - start) * 0.5f;
                        particles.AddNow(EffectKind.Beam, start + line, line, new Vector2(0.32f, line.magnitude), new Color(0.2f, 0.95f, 0.6f, (beams > 1 ? 0.13f : 0.2f) * strength), 0f, (r.Source.Index * 0.37f + n * 0.5f) % 1f);
                        particles.AddNow(EffectKind.Glow, start, Vector3.zero, new Vector2(0.8f, 1f), new Color(0.35f, 1f, 0.7f, 0.6f * strength), 0f, 0f);
                    }
                    particles.AddNow(EffectKind.Glow, spot, Vector3.zero, new Vector2(2f, 1f), new Color(0.35f, 1f, 0.7f, 0.9f * strength), 0f, 0f);
                    r.SparkTimer -= deltaTime;
                    if (r.SparkTimer <= 0f)
                    {
                        r.SparkTimer = Random.Range(0.08f, 0.22f);
                        Sparks(spot, (-half).normalized, 2, 14f, new Color(0.75f, 1f, 0.85f, 1f));
                    }
                    Hum?.Invoke("LoopRepairBeam", spot, 0.8f * strength);
                }
                repairs[i] = r;
            }
        }

        /// <summary>The conqueror holds on to a station with beams while it takes it. Call every frame.</summary>
        /// <param name="reach">How far the deck of the station extends.</param>
        public void Capture(in UnitView unit, Vector3 station, float reach, float progress, Color team)
        {
            Model model = models.Unit(unit.Type, unit.Owner);
            if (model == null) { return; }
            Vector3[] arms = model.Grips.Length > 0 ? model.Grips : model.Muzzles;
            Quaternion turned = Quaternion.Euler(0f, unit.Yaw, unit.Bank);
            Color color = Color.Lerp(team, Color.white, 0.2f).linear;
            Vector3 side = turned * Vector3.right, near = unit.Position - station;
            near.y = 0f;
            near = near.normalized * (reach - 6f);
            for (int n = 0; n < arms.Length && n < 2; n++)
            {
                Vector3 start = unit.Position + turned * arms[n];
                float phase = time * 1.1f + n * 3.1f;
                // Every arm works on its own side, so the beams never cross
                Vector3 goal = station + near + side * (Mathf.Sign(arms[n].x) * (6f + Mathf.Sin(phase) * 4f)) + Vector3.up * (4f + Mathf.Sin(phase * 1.7f) * 3f);
                Vector3 line = (goal - start) * 0.5f;
                color.a = 0.35f + 0.5f * progress;
                particles.AddNow(EffectKind.Beam, start + line, line, new Vector2(0.7f, line.magnitude), color, 0f, n * 0.5f);
                particles.AddNow(EffectKind.Glow, goal, Vector3.zero, new Vector2(3.5f, 1f), color, 0f, 0f);
                if (Random.value < Time.deltaTime * 9f) { Sparks(goal, (-line).normalized, 2, 18f, new Color(color.r, color.g, color.b, 1f)); }
            }
        }

        // Destruction ----------------------------------------------------------------------------

        private void DestroyUnit(in SimEvent e)
        {
            int type = Mathf.Clamp(e.Item, 0, data.Units.Length - 1);
            Vector3 place = Ground(e.Position) + Vector3.up * UnitLayout.Height(type, e.Source.Value);
            float yaw = Random.value * 360f;
            Vector3 velocity = Vector3.zero;
            if (units.TryGetLast(e.Source.Value, out UnitView last)) { place = last.Position; yaw = last.Yaw; velocity = last.Velocity; }

            Model model = models.Unit(type, e.Faction);
            float size = data.Units[type].Radius;
            bool large = size >= 2.4f, giant = size >= 8f;
            Blast(place, large ? size * 1.7f : size * 2.6f, large ? 0.8f : 1f);
            Sound?.Invoke(large ? "ShipDeathLarge" : "ShipDeathSmall", place, 1f);
            if (model == null || wrecks.Count > 80) { return; }
            wrecks.Add(new Wreck
            {
                Model = model, Position = place, Rotation = Quaternion.Euler(0f, yaw, 0f), Team = colorOf(e.Faction), Size = size,
                Velocity = velocity * 0.6f + Random.insideUnitSphere * 2f, Spin = Random.insideUnitSphere * (giant ? 7f : large ? 32f : 170f),
                // The sound of large ships has its main blast about this late
                Life = giant ? Random.Range(3.4f, 4.4f) : large ? Random.Range(1.05f, 1.35f) : Random.Range(0.25f, 0.6f), NextBurst = 0.15f
            });
        }

        private void DestroyTurret(in SimEvent e)
        {
            Vector3 place = Ground(e.Position) + Vector3.up * 3f;
            EntityId turret = e.Source;
            beams.RemoveAll(b => b.Source == turret);
            Blast(place, 9f, 1.2f);
            Linger(place, 9f, 6);
            Debris(place, 14, 26f);
            Sound?.Invoke("TurretDestroyed", place, 1f);
        }

        private void UpdateWrecks(float deltaTime, InstancedDrawer drawer)
        {
            for (int i = wrecks.Count - 1; i >= 0; i--)
            {
                Wreck w = wrecks[i];
                w.Age += deltaTime;
                w.Position += w.Velocity * deltaTime;
                w.Rotation = (Quaternion.Euler(w.Spin * deltaTime) * w.Rotation).normalized;
                w.NextBurst -= deltaTime;
                if (w.NextBurst <= 0f)
                {
                    w.NextBurst = Random.Range(0.08f, 0.24f);
                    Blast(w.Position + w.Rotation * new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-1.3f, 1.3f)) * w.Size, w.Size * Random.Range(0.4f, 0.8f), 0.3f);
                }
                Smoulder(w.Position, w.Size, 1f, deltaTime * 2f);
                if (w.Age >= w.Life)
                {
                    Blast(w.Position, w.Size * 3.5f, 1.3f);
                    Linger(w.Position, w.Size * 3f, w.Size >= 2.4f ? 5 : 2);
                    Debris(w.Position, (int)(w.Size * 4f), 18f + w.Size * 4f);
                    if (w.Size >= 8f)
                    {
                        for (int k = 0; k < 7; k++) { Blast(w.Position + w.Rotation * new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-1.6f, 1.6f)) * w.Size, w.Size * Random.Range(1f, 1.9f), 1f); }
                        particles.Add(new Particle { Kind = EffectKind.Shock, Position = w.Position, StartSize = w.Size * 9f, EndSize = w.Size * 11f, Life = 1.1f, Color = new Color(1f, 0.8f, 0.55f, 0.45f) });
                        Sound?.Invoke("ShipDeathLarge", w.Position, 1f);
                    }
                    wrecks.RemoveAt(i);
                    continue;
                }
                drawer.Add(w.Model, w.Position, w.Rotation, 1f, w.Team, new Vector3(0f, 1f, Mathf.Clamp01(0.85f + w.Age)), 0f, 0f);
                wrecks[i] = w;
            }
        }

        // Void weapons and great guns ------------------------------------------------------------

        private static readonly Color VoidColor = new Color(0.42f, 0.12f, 1f, 1f), VoidHot = new Color(0.55f, 0.55f, 1f, 1f);

        private static Look LookOf(WeaponDef def, bool turret, int type)
        {
            if (def.DamageType == DamageType.Void) { return Look.Void; }
            if (def.Kind == ProjectileKind.Ballistic) { return Look.Siege; }
            if (def.DamageType == DamageType.Siege) { return Look.Great; }
            if (!turret && type == (int)UnitType.Dreadnought && def.DamageType == DamageType.Explosive) { return Look.HeavyShell; }
            return def.DamageType == DamageType.Explosive ? Look.Missile : Look.Shell;
        }

        /// <summary>Large ships have guns all over: one that points at the target fires, not one behind the bridge.</summary>
        private static Vector3 MuzzleTowards(Model model, Vector3 direction)
        {
            if (model == null || model.Muzzles.Length == 0) { return new Vector3(0f, 0f, 2f); }
            Vector3 best = model.Muzzles[Random.Range(0, model.Muzzles.Length)];
            for (int i = 0; i < 2 && model.Muzzles.Length > 4; i++)
            {
                Vector3 other = model.Muzzles[Random.Range(0, model.Muzzles.Length)];
                if (Vector3.Dot(other, direction) > Vector3.Dot(best, direction)) { best = other; }
            }
            return best;
        }

        private void VoidLaunch(Vector3 start, Vector3 direction, bool heavy)
        {
            Glow(start, heavy ? 8f : 4f, VoidColor, 0.22f);
            Glow(start, heavy ? 4f : 2f, VoidHot, 0.12f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = start, StartSize = heavy ? 6f : 2.6f, EndSize = heavy ? 11f : 4.5f, Life = 0.35f, Color = new Color(0.5f, 0.3f, 1f, 0.6f) });
            if (heavy) { Flash(start, 40f, 5f, 0.18f, VoidHot); }
            Sound?.Invoke(heavy ? "ArtilleryLaunch" : "FrigateCannon", start, heavy ? 0.8f : 0.5f);
        }

        private void DrawVoidShot(Shot s, Vector3 before, float deltaTime)
        {
            float size = s.Definition.SplashRadius > 0f ? 1.7f : 1f, flicker = 0.85f + 0.3f * Mathf.PerlinNoise(s.Age * 23f, s.Start.x);
            particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(3.4f * size * flicker, 1f), new Color(VoidColor.r, VoidColor.g, VoidColor.b, 1.2f), 0f, 0f);
            particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(1.2f * size, 1f), new Color(0.8f, 0.8f, 1f, 1.6f), 0f, 0f);
            particles.AddNow(EffectKind.Tracer, s.Position - s.Direction * (3.2f * size), s.Direction, new Vector2(0.75f * size, 3.8f * size), new Color(0.45f, 0.2f, 1f, 1.5f), 0f, 0f);
            for (s.TrailTimer += deltaTime; s.TrailTimer > 0.02f; s.TrailTimer -= 0.02f)
            {
                Vector3 place = Vector3.Lerp(before, s.Position, deltaTime > 0f ? 1f - s.TrailTimer / deltaTime : 1f) + Random.insideUnitSphere * (0.4f * size);
                particles.Add(new Particle { Kind = EffectKind.Glow, Position = place, Velocity = Random.insideUnitSphere * 2.5f, StartSize = 0.9f * size, EndSize = 0.1f, Life = Random.Range(0.25f, 0.6f), Color = Color.Lerp(VoidColor, VoidHot, Random.value) });
            }
        }

        // Void energy discharges over what it hits instead of burning it
        private void VoidImpact(Vector3 place, Vector3 back, float size)
        {
            Glow(place, 3.4f * size, VoidColor, 0.25f);
            Glow(place, 1.5f * size, VoidHot, 0.14f);
            Sparks(place, back, (int)(3 + 3 * size), 15f, new Color(0.6f, 0.4f, 1f, 1f));
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = 1.4f * size, EndSize = 3.4f * size, Life = 0.32f, Color = new Color(0.5f, 0.3f, 1f, 0.7f) });
        }

        private void VoidBlast(Vector3 place, float radius)
        {
            Glow(place, radius * 2f, VoidColor, 0.45f);
            Glow(place, radius * 0.8f, VoidHot, 0.25f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = radius, EndSize = radius * 1.5f, Life = 0.55f, Color = new Color(0.5f, 0.3f, 1f, 0.9f) });
            Sparks(place, Vector3.zero, 22, radius * 3.2f, new Color(0.6f, 0.45f, 1f, 1f));
            for (int i = 0; i < 9; i++)
            {
                particles.Add(new Particle { Kind = EffectKind.Glow, Position = place + Random.insideUnitSphere * radius * 0.4f, Velocity = Random.insideUnitSphere * radius * 0.9f, Drag = 1.5f, StartSize = radius * 0.35f, EndSize = 0.3f, Life = Random.Range(0.5f, 1.1f), Color = Color.Lerp(VoidColor, VoidHot, Random.value * 0.6f) });
            }
            Flash(place, radius * 5f, 5f, 0.35f, VoidHot);
            Sound?.Invoke("ShellExplosion", place, 0.8f);
        }

        /// <summary>Void energy runs over a disabled ship. Call every frame.</summary>
        public void Disabled(Vector3 place, float size, float deltaTime)
        {
            if (Random.value > deltaTime * 9f) { return; }
            Vector3 spot = place + Random.insideUnitSphere * size * 0.9f;
            Glow(spot, 0.6f + size * 0.25f, VoidHot, 0.12f);
            Sparks(spot, Vector3.zero, 2, 6f + size, new Color(0.6f, 0.45f, 1f, 1f));
        }

        private void HeavyLaunch(Vector3 start, Vector3 direction)
        {
            Glow(start, 6.5f, ShellColor, 0.12f);
            Flash(start, 26f, 4f, 0.09f);
            for (int i = 0; i < 3; i++) { Puff(start + direction * Random.Range(0.5f, 2.5f), 0.7f, Random.Range(2.2f, 3.6f), Random.Range(1f, 2f), 0.45f, direction * Random.Range(5f, 14f) + Random.insideUnitSphere * 2f); }
            Sound?.Invoke("FrigateCannon", start, 1f);
        }

        private void GreatLaunch(Vector3 start, Vector3 direction)
        {
            Glow(start, 42f, new Color(0.55f, 0.75f, 1f, 1.8f), 0.55f);
            Glow(start, 18f, new Color(1f, 0.95f, 0.85f, 2.2f), 0.3f);
            Flash(start, 170f, 11f, 0.6f, new Color(0.7f, 0.82f, 1f));
            for (int i = 0; i < 3; i++)
            {
                particles.Add(new Particle { Kind = EffectKind.Shock, Position = start + direction * (i * 7f), StartSize = 22f - i * 5f, EndSize = 44f - i * 9f, Life = 0.6f + i * 0.12f, Color = new Color(0.65f, 0.82f, 1f, 0.7f) });
            }
            Sparks(start, direction, 60, 90f, new Color(0.7f, 0.85f, 1f, 1f));
            for (int i = 0; i < 26; i++)
            {
                Vector3 way = (direction + Random.insideUnitSphere * 0.55f).normalized;
                Puff(start + way * 2f, 1.6f, Random.Range(6f, 12f), Random.Range(2.2f, 4.8f), 0.5f, way * Random.Range(8f, 46f));
            }
            Sound?.Invoke("ArtilleryLaunch", start, 1f);
            Sound?.Invoke("BaseFalling", start, 1f);
        }

        private void DrawGreatShot(Shot s, Vector3 before, float deltaTime)
        {
            particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(15f, 1f), new Color(0.5f, 0.72f, 1f, 1.5f), 0f, 0f);
            particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(5f, 1f), new Color(1f, 0.97f, 0.9f, 2.4f), 0f, 0f);
            particles.AddNow(EffectKind.Tracer, s.Position - s.Direction * 16f, s.Direction, new Vector2(2.4f, 19f), new Color(0.55f, 0.75f, 1f, 2f), 0f, 0f);
            for (s.TrailTimer += deltaTime; s.TrailTimer > 0.008f; s.TrailTimer -= 0.008f)
            {
                Vector3 place = Vector3.Lerp(before, s.Position, deltaTime > 0f ? 1f - s.TrailTimer / deltaTime : 1f);
                particles.Add(new Particle { Kind = EffectKind.Glow, Position = place, Velocity = Random.insideUnitSphere * 3f, StartSize = 4.5f, EndSize = 0.6f, Life = Random.Range(0.6f, 1.3f), Color = new Color(0.4f, 0.62f, 1f, 0.8f) });
                if (Random.value < 0.5f) { Puff(place, 1.2f, Random.Range(3.5f, 6f), Random.Range(1.6f, 3f), 0.22f, Random.insideUnitSphere * 2f); }
            }
        }

        private void GreatBlast(Vector3 place, float radius)
        {
            Blast(place, radius * 0.7f, 1.6f);
            for (int i = 0; i < 6; i++) { Blast(place + Random.insideUnitSphere * radius * 0.55f, radius * Random.Range(0.22f, 0.4f), 0.7f); }
            Linger(place, radius * 0.6f, 9);
            Debris(place, 40, 60f);
            Glow(place, radius * 3f, new Color(0.75f, 0.85f, 1f, 1.8f), 0.4f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = radius * 2f, EndSize = radius * 2.8f, Life = 0.8f, Color = new Color(0.75f, 0.87f, 1f, 0.7f) });
            Flash(place, radius * 6f, 11f, 0.6f, new Color(0.9f, 0.9f, 1f));
            Sound?.Invoke("ShellExplosion", place, 1f);
            Sound?.Invoke("ShipDeathLarge", place, 1f);
        }

        // Shields and wormholes ------------------------------------------------------------------

        /// <summary>Light where a shot meets a shield.</summary>
        public void ShieldSpark(Vector3 place, Vector3 outwards, float strength, Color color)
        {
            Glow(place, 2.2f + 3.2f * strength, new Color(color.r, color.g, color.b, 0.9f), 0.16f);
            if (Random.value < 0.4f + strength * 0.5f) { Sparks(place, outwards, 1 + (int)(strength * 4f), 12f, new Color(0.65f, 0.85f, 1f, 1f)); }
            if (Random.value < 0.25f) { Sound?.Invoke("HitHull", place, Mathf.Clamp01(0.3f + 0.3f * strength)); }
        }

        /// <summary>A wormhole tears open or falls shut.</summary>
        public void WormholeFlash(Vector3 place, float radius, float strength)
        {
            Glow(place, radius * 4f, new Color(0.5f, 0.5f, 1f, 1.5f * strength), 0.5f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = radius * 1.6f, EndSize = radius * 3.4f, Life = 0.7f, Color = new Color(0.55f, 0.5f, 1f, 0.8f * strength) });
            Sparks(place, Vector3.zero, (int)(40 * strength), 45f, new Color(0.6f, 0.6f, 1f, 1f));
            Flash(place, radius * 7f, 7f * strength, 0.5f, VoidHot);
        }

        /// <summary>A ship goes into a wormhole or comes out.</summary>
        private void Warp(Vector3 place, float size)
        {
            Glow(place, size * 5f, new Color(0.45f, 0.55f, 1f, 1.4f), 0.35f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = size * 2f, EndSize = size * 5f, Life = 0.45f, Color = new Color(0.5f, 0.6f, 1f, 0.7f) });
            Sound?.Invoke("ShipLaunch", place, 0.7f);
        }

        public void Humming(string name, Vector3 place, float loudness) => Hum?.Invoke(name, place, loudness);

        // Building blocks ------------------------------------------------------------------------

        /// <param name="strength">Scales light, sparks and shock wave.</param>
        public void Blast(Vector3 place, float radius, float strength)
        {
            int clouds = Mathf.Clamp((int)(radius * 0.45f), 2, 7);
            for (int i = 0; i < clouds; i++)
            {
                Vector3 offset = Random.insideUnitSphere;
                particles.Add(new Particle
                {
                    Kind = EffectKind.Fire, Position = place + offset * radius * 0.3f, Velocity = offset * radius * 1.5f, Drag = 3.2f, Rotation = Random.value * 6.28f, Spin = Random.Range(-0.5f, 0.5f),
                    StartSize = radius * 0.3f, EndSize = radius * Random.Range(0.75f, 1.15f), Life = Random.Range(0.65f, 1.05f) + radius * 0.035f, Color = SmokeColor
                });
            }
            for (int i = 0; i < clouds / 2; i++)
            {
                Vector3 offset = Random.insideUnitSphere;
                particles.Add(new Particle
                {
                    Kind = EffectKind.Smoke, Position = place + offset * radius * 0.4f, Velocity = offset * radius * 0.8f, Drag = 1.6f, Rotation = Random.value * 6.28f, Spin = Random.Range(-0.25f, 0.25f),
                    StartSize = radius * 0.5f, EndSize = radius * Random.Range(1.2f, 1.7f), Life = Random.Range(1.6f, 3.2f), Color = new Color(0.13f, 0.125f, 0.125f, 0.55f)
                });
            }
            Glow(place, radius * 3.4f, new Color(1f, 0.62f, 0.3f, 1.4f * Mathf.Min(1f, strength)), 0.24f);
            Sparks(place, Vector3.zero, (int)(radius * 1.9f * strength), radius * 5.5f, new Color(1f, 0.55f, 0.2f, 1f));
            if (strength >= 0.8f)
            {
                particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = radius * 2f, EndSize = radius * 2.3f, Life = 0.26f, Color = new Color(0.7f, 0.82f, 1f, 0.16f) });
                Flash(place, radius * 9f, 7f * strength, 0.35f);
            }
        }

        /// <summary>Someone is working here with a torch. Call every frame.</summary>
        public void Weld(Vector3 middle, float radius, float height, float deltaTime)
        {
            if (Random.value > deltaTime * 3.5f) { return; }
            Vector2 spot = Random.insideUnitCircle * radius;
            Vector3 place = middle + new Vector3(spot.x, height * Random.Range(0.3f, 1f), spot.y);
            Arc(place);
        }

        /// <summary>The tip of a welding arm that is at work. Call every frame.</summary>
        public void Torch(Vector3 place, float deltaTime)
        {
            if (Random.value < deltaTime * 4f) { Arc(place + Random.insideUnitSphere * 0.25f); }
        }

        private void Arc(Vector3 place)
        {
            Glow(place, 1.5f, new Color(0.62f, 0.8f, 1f, 2f), 0.14f);
            Glow(place, 0.55f, new Color(0.9f, 0.95f, 1f, 3f), 0.22f);
            Sparks(place, Vector3.up, Random.Range(3, 7), 8f, new Color(1f, 0.72f, 0.4f, 1f));
            if (Random.value < 0.3f) { Puff(place, 0.2f, 1.1f, 1.2f, 0.25f, Vector3.up * 1.5f); }
            if (Random.value < 0.35f) { Sound?.Invoke("Weld", place, 1f); }
        }

        /// <summary>Light runs over a ship that has just been completed.</summary>
        public void Finish(Vector3 place, float size)
        {
            Glow(place, size * 4.5f, new Color(0.45f, 0.75f, 1f, 1.1f), 0.55f);
            particles.Add(new Particle { Kind = EffectKind.Shock, Position = place, StartSize = size * 2.2f, EndSize = size * 4f, Life = 0.6f, Color = new Color(0.5f, 0.8f, 1f, 0.55f) });
            for (int i = 0; i < 5; i++) { Sparks(place + Random.insideUnitSphere * size, Vector3.up, 4, 9f, new Color(0.7f, 0.88f, 1f, 1f)); }
        }

        /// <summary>Smoke from something damaged, with flames once it is nearly gone. Call every frame.</summary>
        /// <param name="damage">0 to 1.</param>
        public void Smoulder(Vector3 place, float size, float damage, float deltaTime)
        {
            // Leave room for the effects of the fight itself
            if (particles.Count > 9000 || Random.value > deltaTime * Mathf.Lerp(3f, 15f, damage)) { return; }
            Vector3 spot = place + Random.insideUnitSphere * size * 0.6f;
            Puff(spot, size * 0.25f, size * Random.Range(0.9f, 1.6f), Random.Range(1.2f, 2.6f), 0.35f + 0.35f * damage, Vector3.up * 1.2f + Random.insideUnitSphere * 0.7f);
            if (damage > 0.7f && Random.value < 0.35f)
            {
                particles.Add(new Particle { Kind = EffectKind.Fire, Position = spot, Velocity = Vector3.up, Rotation = Random.value * 6.28f, StartSize = size * 0.2f, EndSize = size * 0.7f, Life = Random.Range(0.4f, 0.8f), Color = SmokeColor });
            }
        }

        /// <summary>Steam and smoke from a stack. Call every frame.</summary>
        public void Chimney(Vector3 place, float deltaTime)
        {
            if (particles.Count > 9000 || Random.value > deltaTime * 4.5f) { return; }
            particles.Add(new Particle
            {
                Kind = EffectKind.Smoke, Position = place, Velocity = Vector3.up * Random.Range(2.2f, 3.4f) + new Vector3(0.9f, 0f, 0.5f), Drag = 0.35f, Rotation = Random.value * 6.28f, Spin = Random.Range(-0.3f, 0.3f),
                StartSize = 0.45f, EndSize = Random.Range(1.8f, 3f), Life = Random.Range(2.2f, 3.6f), Color = new Color(0.5f, 0.5f, 0.52f, 0.3f)
            });
        }

        /// <summary>The pulsing heart of a reactor or a shield generator. Call every frame.</summary>
        public void Core(Vector3 place, Color color, float seconds, float size = 1f)
        {
            float pulse = 0.55f + 0.2f * Mathf.Sin(seconds * 2.1f + place.x);
            particles.AddNow(EffectKind.Glow, place, Vector3.zero, new Vector2(2.6f * size, 1f), new Color(color.r, color.g, color.b, pulse), 0f, 0f);
        }

        private void Puff(Vector3 place, float from, float to, float life, float strength, Vector3 velocity = default)
        {
            particles.Add(new Particle
            {
                Kind = EffectKind.Smoke, Position = place, Velocity = velocity, Drag = 1.8f, Rotation = Random.value * 6.28f, Spin = Random.Range(-0.4f, 0.4f),
                StartSize = from, EndSize = to, Life = life, Color = new Color(SmokeColor.r, SmokeColor.g, SmokeColor.b, strength)
            });
        }

        /// <summary>Dark clouds that hang in place after a large explosion.</summary>
        private void Linger(Vector3 place, float radius, int clouds)
        {
            if (particles.Count > 11000) { return; }
            for (int i = 0; i < clouds; i++)
            {
                Puff(place + Random.insideUnitSphere * radius * 0.6f, radius * 0.35f, radius * Random.Range(0.9f, 1.5f), Random.Range(2.8f, 5f), 0.5f, Random.insideUnitSphere * radius * 0.25f + Vector3.up * 0.8f);
            }
        }

        /// <summary>A new ship lets go of its station: gas from the clamps.</summary>
        public void Release(Vector3 place, float size)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 way = Random.onUnitSphere;
                particles.Add(new Particle
                {
                    Kind = EffectKind.Smoke, Position = place + way * size * 0.5f, Velocity = way * size * 1.6f, Drag = 2.4f, Rotation = Random.value * 6.28f, Spin = Random.Range(-0.4f, 0.4f),
                    StartSize = size * 0.35f, EndSize = size * Random.Range(0.9f, 1.4f), Life = Random.Range(0.7f, 1.3f), Color = new Color(0.4f, 0.46f, 0.54f, 0.22f)
                });
            }
            Glow(place, size * 2.6f, new Color(0.5f, 0.72f, 1f, 0.8f), 0.4f);
            Sound?.Invoke("ShipLaunch", place, Mathf.Clamp(0.5f + size * 0.18f, 0.6f, 1f));
        }

        private void Debris(Vector3 place, int pieces, float speed)
        {
            for (int i = 0; i < pieces; i++)
            {
                // Glowing fragments that keep burning on their way out
                particles.Add(new Particle
                {
                    Kind = EffectKind.Glow, Position = place, Velocity = Random.onUnitSphere * speed * Random.Range(0.3f, 1f), Drag = 0.5f, StartSize = Random.Range(0.4f, 1f), EndSize = 0.2f,
                    Life = Random.Range(0.9f, 2.2f), Color = new Color(1f, 0.42f, 0.12f, 2.2f)
                });
            }
        }

        private void Glow(Vector3 place, float size, Color color, float life) =>
            particles.Add(new Particle { Kind = EffectKind.Glow, Position = place, StartSize = size, EndSize = size * 0.8f, Life = life, Color = color });

        /// <param name="direction">Zero for every direction.</param>
        private void Sparks(Vector3 place, Vector3 direction, int number, float speed, Color color)
        {
            for (int i = 0; i < number; i++)
            {
                Vector3 way = direction == Vector3.zero ? Random.onUnitSphere : (direction + Random.insideUnitSphere * 0.9f).normalized;
                particles.Add(new Particle
                {
                    Kind = EffectKind.Tracer, Position = place, Velocity = way * speed * Random.Range(0.35f, 1.15f), Drag = 2.2f, StartSize = Random.Range(0.1f, 0.2f), EndSize = 0.05f,
                    Life = Random.Range(0.25f, 0.75f), Stretch = 0.09f, Color = new Color(color.r, color.g, color.b, 1.6f)
                });
            }
        }

        private void Tracer(Vector3 from, Vector3 to, float speed, float width, Color color, float delay)
        {
            Vector3 way = to - from;
            float distance = way.magnitude;
            if (distance < 0.5f) { return; }
            Vector3 velocity = way / distance * speed;
            particles.Add(new Particle
            {
                Kind = EffectKind.Tracer, Position = from - velocity * delay, Velocity = velocity, StartSize = width, EndSize = width, Life = distance / speed + delay, Stretch = 0.032f,
                Color = new Color(color.r, color.g, color.b, 1.8f)
            });
        }

        private void Flash(Vector3 place, float range, float intensity, float life) => Flash(place, range, intensity, life, new Color(1f, 0.68f, 0.4f));

        private void Flash(Vector3 place, float range, float intensity, float life, Color color)
        {
            int oldest = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                if (!lights[i].Light.enabled) { oldest = i; break; }
                if (lights[i].Age / lights[i].Life > lights[oldest].Age / lights[oldest].Life) { oldest = i; }
            }
            ref PooledLight l = ref lights[oldest];
            // High enough that the nearest hull is lit brightly but keeps its texture
            l.Light.transform.position = place + Vector3.up * (range * 0.16f);
            l.Light.range = range;
            l.Light.color = color;
            l.Light.enabled = true;
            l.Age = 0f;
            l.Life = life;
            // Point lights fall off with the square of the distance, so larger blasts need much more
            l.Intensity = intensity * range * range * 0.02f;
        }

        private void UpdateLights(float deltaTime)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                ref PooledLight l = ref lights[i];
                if (!l.Light.enabled) { continue; }
                l.Age += deltaTime;
                if (l.Age >= l.Life) { l.Light.enabled = false; continue; }
                float left = 1f - l.Age / l.Life;
                l.Light.intensity = l.Intensity * left * left;
            }
        }

        public void Dispose() => particles.Dispose();
    }
}
