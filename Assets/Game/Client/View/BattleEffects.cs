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
        private sealed class Shot
        {
            public int Weapon;
            public WeaponDef Definition;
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
        private float time;

        /// <summary>Name, place, loudness. The audio system plays it.</summary>
        public event Action<string, Vector3, float> Sound;
        /// <summary>A lasting sound, reported every frame it goes on.</summary>
        public event Action<string, Vector3, float> Hum;
        /// <summary>Raised with a turret's id and the point it fires at, so its head can turn there.</summary>
        public event Action<EntityId, Vector3> TurretFired;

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
                    for (int i = 0; i < 7; i++) { Blast(Ground(e.Position) + Random.insideUnitSphere * 26f, Random.Range(5f, 10f), 0.4f); }
                    break;
            }
        }

        // Shots ----------------------------------------------------------------------------------

        private Vector3 PlaceOf(EntityId id, Vec2 fallback)
        {
            if (id.Kind == EntityKind.Unit && units.TryGet(id.Value, out UnitView unit)) { return unit.Position; }
            return Ground(fallback) + Vector3.up * (id.Kind == EntityKind.Turret ? 4f : UnitLayout.Height(0, id.Value));
        }

        private void Fire(in SimEvent e)
        {
            int weapon = e.Item, unitTypes = data.Units.Length;
            if (weapon < 0) { return; }
            bool turret = weapon >= unitTypes;
            WeaponDef def = turret ? data.Turrets[Mathf.Min(weapon - unitTypes, data.Turrets.Length - 1)].Weapon : data.Units[weapon].Weapon;
            if (def == null) { return; }

            Vector3 goal = PlaceOf(e.Target, e.TargetPosition);
            Vector3 center = PlaceOf(e.Source, e.Position);
            // The target is hidden: shoot past the edge of sight
            Vector3 direction = goal - center;
            if (direction.sqrMagnitude < 1f)
            {
                if (!units.TryGet(e.Source.Value, out UnitView shooter)) { return; }
                direction = Quaternion.Euler(0f, shooter.Yaw, 0f) * Vector3.forward;
                goal = center + direction * def.Range * 0.8f;
            }
            direction.Normalize();

            Model model = turret ? models.Turret((TurretType)(weapon - unitTypes), e.Faction) : models.Unit(weapon, e.Faction);
            Vector3 muzzle = model != null && model.Muzzles.Length > 0 ? model.Muzzles[Random.Range(0, model.Muzzles.Length)] : new Vector3(0f, 0f, 4f);
            Quaternion facing = Quaternion.LookRotation(new Vector3(direction.x, 0.0001f, direction.z));
            if (!turret && units.TryGet(e.Source.Value, out UnitView own)) { facing = Quaternion.Euler(0f, own.Yaw, 0f); center = own.Position; }
            else if (turret) { center = Ground(e.Position); TurretFired?.Invoke(e.Source, goal); }
            Vector3 start = center + facing * muzzle;

            Color team = colorOf(e.Faction);
            switch (def.Kind)
            {
                case ProjectileKind.Instant when def.DamageType == DamageType.Laser:
                    Vector3 half = (goal - start) * 0.5f;
                    Color beam = Color.Lerp(team, Color.white, 0.12f).linear * 1.6f;
                    beam.a = 1f;
                    particles.Add(new Particle { Kind = EffectKind.Beam, Position = start + half, HalfLine = half, StartSize = 1.5f, EndSize = 0.9f, Life = 0.17f, Color = beam });
                    Glow(start, 4.5f, beam, 0.12f);
                    Glow(goal, 5.5f, beam, 0.2f);
                    Sparks(goal, -direction, 3, 26f, new Color(beam.r, beam.g, beam.b, 1f));
                    Sound?.Invoke("TurretLaser", start, 1f);
                    break;

                case ProjectileKind.Instant:
                    bool flak = def.DamageType == DamageType.Flak;
                    int rounds = turret ? 2 : weapon == (int)UnitType.Fighter ? 2 : 1;
                    Vector3 side = Vector3.Cross(Vector3.up, direction);
                    for (int i = 0; i < rounds; i++)
                    {
                        Vector3 from = start + side * ((i - (rounds - 1) * 0.5f) * 2.4f);
                        Vector3 to = goal + Random.insideUnitSphere * 2.2f;
                        Tracer(from, to, 420f, 0.24f, KineticColor, i * 0.05f);
                    }
                    Glow(start, turret ? 4f : 2.6f, KineticColor, 0.07f);
                    if (flak && Random.value < 0.6f)
                    {
                        Vector3 burst = goal + Random.insideUnitSphere * 5f;
                        particles.Add(new Particle { Kind = EffectKind.Smoke, Position = burst, StartSize = 1f, EndSize = 3.4f, Life = 0.8f, Color = SmokeColor });
                        Glow(burst, 4f, ShellColor, 0.12f);
                    }
                    Sound?.Invoke(flak ? "FlakBurst" : weapon == (int)UnitType.Scout ? "LaserLight" : "FighterGun", start, 1f);
                    break;

                default:
                    Shot shot = spareShots.Count > 0 ? spareShots.Pop() : new Shot();
                    shot.Weapon = weapon;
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
                    bool siege = def.Kind == ProjectileKind.Ballistic;
                    Glow(start, siege ? 13f : 6f, ShellColor, siege ? 0.16f : 0.1f);
                    if (siege)
                    {
                        Flash(start, 60f, 5f, 0.12f);
                        for (int i = 0; i < 4; i++)
                        {
                            particles.Add(new Particle
                            {
                                Kind = EffectKind.Smoke, Position = start, Velocity = direction * Random.Range(6f, 22f) + Random.insideUnitSphere * 4f, Drag = 2.5f,
                                StartSize = 1.2f, EndSize = Random.Range(4f, 6.5f), Life = Random.Range(0.8f, 1.4f), Color = SmokeColor
                            });
                        }
                    }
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
                bool missile = s.Definition.DamageType == DamageType.Explosive;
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
                if (s.Definition.SplashRadius <= 0f) { Glow(s.Position, 5f, ShellColor, 0.12f); Sparks(s.Position, -s.Direction, 4, 30f, ShellColor); }
                spareShots.Push(s);
                shots[i] = shots[shots.Count - 1];
                shots.RemoveAt(shots.Count - 1);
            }
        }

        private void DrawShot(Shot s, Vector3 before, float deltaTime, bool missile, InstancedDrawer drawer)
        {
            bool siege = s.Definition.Kind == ProjectileKind.Ballistic;
            if (missile)
            {
                Model model = models.Missiles.For(0);
                if (model != null) { drawer.Add(model, s.Position, Quaternion.LookRotation(s.Direction), 1f, s.Color, new Vector3(0f, 1f, 0f), 0f, 0f); }
                particles.AddNow(EffectKind.Exhaust, s.Position - s.Direction * 5.2f, s.Direction, new Vector2(1.1f, 4f), new Color(1f, 0.55f, 0.2f, 1.6f), 0f, s.Age);
            }
            else
            {
                Color hot = siege ? new Color(1f, 0.5f, 0.16f, 1.5f) : ShellColor;
                particles.AddNow(EffectKind.Tracer, s.Position - s.Direction * (siege ? 5f : 3f), s.Direction, new Vector2(siege ? 1.5f : 0.75f, siege ? 6f : 4.5f), hot, 0f, 0f);
                particles.AddNow(EffectKind.Glow, s.Position, Vector3.zero, new Vector2(siege ? 5.5f : 2.6f, 1f), hot, 0f, 0f);
            }

            if (!missile && !siege) { return; }
            s.TrailTimer += deltaTime;
            float interval = missile ? 0.011f : 0.016f;
            while (s.TrailTimer > interval)
            {
                s.TrailTimer -= interval;
                Vector3 place = Vector3.Lerp(before, s.Position, deltaTime > 0f ? 1f - s.TrailTimer / deltaTime : 1f) - s.Direction * (missile ? 6.5f : 3f);
                particles.Add(new Particle
                {
                    Kind = EffectKind.Smoke, Position = place, Velocity = Random.insideUnitSphere * 1.3f - s.Direction * 5f, Drag = 1.5f,
                    StartSize = missile ? 1.1f : 0.8f, EndSize = Random.Range(2.8f, 4.4f), Life = Random.Range(0.6f, 1.2f), Rotation = Random.value * 6.28f,
                    Color = new Color(0.4f, 0.39f, 0.38f, missile ? 0.34f : 0.16f)
                });
            }
        }

        private void ShowHit(in SimEvent e)
        {
            Vector3 place = PlaceOf(e.Target, e.Position);
            Vector3 from = PlaceOf(e.Source, e.Position);
            Vector3 back = (from - place).sqrMagnitude > 1f ? (from - place).normalized : Vector3.up;
            place += back * 1.5f + Random.insideUnitSphere * 1.5f;
            Sparks(place, back, Mathf.Clamp((int)(e.Value * 0.35f), 2, 9), 34f, KineticColor);
            Glow(place, Mathf.Clamp(1.5f + e.Value * 0.06f, 2f, 6f), KineticColor, 0.1f);
            if (Random.value < 0.35f) { Sound?.Invoke("HitHull", place, Mathf.Clamp01(0.4f + e.Value / 60f)); }
        }

        private void Explode(in SimEvent e)
        {
            Vector3 place = Ground(e.Position) + Vector3.up * 2f;
            Blast(place, Mathf.Max(6f, e.Value * 0.62f), 1f);
            Sound?.Invoke("ShellExplosion", place, 1f);
        }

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
                    float reach = r.Target.Kind == EntityKind.Unit && units.TryGet(r.Target.Value, out UnitView hull) && hull.Type < data.Units.Length ? data.Units[hull.Type].Radius : 4f;
                    Vector3 spot = r.To + new Vector3(Mathf.Sin(phase) * reach * 0.4f, reach * 0.75f, Mathf.Cos(phase * 1.31f) * reach * 0.4f);
                    half = (spot - r.From) * 0.5f;
                    float strength = Mathf.Clamp01((r.Until - time) * 6f);
                    int beams = arms != null && arms.Length > 0 ? Mathf.Min(arms.Length, 2) : 1;
                    for (int n = 0; n < beams; n++)
                    {
                        Vector3 start = arms != null && arms.Length > 0 ? r.From + turned * arms[n] : r.From;
                        Vector3 line = (spot - start) * 0.5f;
                        particles.AddNow(EffectKind.Beam, start + line, line, new Vector2(0.5f, line.magnitude), new Color(0.2f, 0.95f, 0.6f, (beams > 1 ? 0.13f : 0.2f) * strength), 0f, (r.Source.Index * 0.37f + n * 0.5f) % 1f);
                        particles.AddNow(EffectKind.Glow, start, Vector3.zero, new Vector2(1.2f, 1f), new Color(0.35f, 1f, 0.7f, 0.6f * strength), 0f, 0f);
                    }
                    particles.AddNow(EffectKind.Glow, spot, Vector3.zero, new Vector2(3.2f, 1f), new Color(0.35f, 1f, 0.7f, 0.9f * strength), 0f, 0f);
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
        public void Capture(in UnitView unit, Vector3 station, float progress, Color team)
        {
            Model model = models.Unit(unit.Type, unit.Owner);
            if (model == null) { return; }
            Vector3[] arms = model.Grips.Length > 0 ? model.Grips : model.Muzzles;
            Quaternion turned = Quaternion.Euler(0f, unit.Yaw, unit.Bank);
            Color color = Color.Lerp(team, Color.white, 0.2f).linear;
            Vector3 side = turned * Vector3.right, near = unit.Position - station;
            near.y = 0f;
            near = near.normalized * 13f;
            for (int n = 0; n < arms.Length && n < 2; n++)
            {
                Vector3 start = unit.Position + turned * arms[n];
                float phase = time * 1.1f + n * 3.1f;
                // Every arm works on its own side, so the beams never cross
                Vector3 goal = station + near + side * (Mathf.Sign(arms[n].x) * (6f + Mathf.Sin(phase) * 4f)) + Vector3.up * (4f + Mathf.Sin(phase * 1.7f) * 3f);
                Vector3 line = (goal - start) * 0.5f;
                color.a = 0.35f + 0.5f * progress;
                particles.AddNow(EffectKind.Beam, start + line, line, new Vector2(1.1f, line.magnitude), color, 0f, n * 0.5f);
                particles.AddNow(EffectKind.Glow, goal, Vector3.zero, new Vector2(5f, 1f), color, 0f, 0f);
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
            bool large = size >= 5.5f;
            Blast(place, large ? size * 1.3f : size * 2.3f, large ? 0.8f : 1f);
            Sound?.Invoke(large ? "ShipDeathLarge" : "ShipDeathSmall", place, 1f);
            if (model == null || wrecks.Count > 80) { return; }
            wrecks.Add(new Wreck
            {
                Model = model, Position = place, Rotation = Quaternion.Euler(0f, yaw, 0f), Team = colorOf(e.Faction), Size = size,
                Velocity = velocity * 0.6f + Random.insideUnitSphere * 3f, Spin = Random.insideUnitSphere * (large ? 32f : 170f),
                // The sound of large ships has its main blast about this late
                Life = large ? Random.Range(1.05f, 1.35f) : Random.Range(0.25f, 0.6f), NextBurst = 0.15f
            });
        }

        private void DestroyTurret(in SimEvent e)
        {
            Vector3 place = Ground(e.Position) + Vector3.up * 3f;
            Blast(place, 13f, 1f);
            Debris(place, 14, 34f);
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
                    Blast(w.Position + w.Rotation * new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-1.3f, 1.3f)) * w.Size, w.Size * Random.Range(0.3f, 0.6f), 0.3f);
                }
                if (w.Age >= w.Life)
                {
                    Blast(w.Position, w.Size * 2.9f, 1.3f);
                    Debris(w.Position, (int)(w.Size * 2.4f), 26f + w.Size * 3f);
                    wrecks.RemoveAt(i);
                    continue;
                }
                drawer.Add(w.Model, w.Position, w.Rotation, 1f, w.Team, new Vector3(0f, 1f, Mathf.Clamp01(0.85f + w.Age)), 0f, 0f);
                wrecks[i] = w;
            }
        }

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
                    StartSize = radius * 0.5f, EndSize = radius * Random.Range(1.2f, 1.7f), Life = Random.Range(1.2f, 2.1f), Color = new Color(0.13f, 0.125f, 0.125f, 0.5f)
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
            Glow(place, 2.2f, new Color(0.62f, 0.8f, 1f, 2f), 0.14f);
            Glow(place, 0.8f, new Color(0.9f, 0.95f, 1f, 3f), 0.22f);
            Sparks(place, Vector3.up, Random.Range(4, 9), 11f, new Color(1f, 0.72f, 0.4f, 1f));
            if (Random.value < 0.4f) { Sound?.Invoke("Weld", place, 1f); }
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
                    StartSize = size * 0.35f, EndSize = size * Random.Range(0.9f, 1.4f), Life = Random.Range(0.7f, 1.3f), Color = new Color(0.4f, 0.46f, 0.54f, 0.13f)
                });
            }
            Glow(place, size * 2.6f, new Color(0.5f, 0.72f, 1f, 0.8f), 0.4f);
            Sound?.Invoke("ShipLaunch", place, Mathf.Clamp(0.5f + size * 0.09f, 0.6f, 1f));
        }

        private void Debris(Vector3 place, int pieces, float speed)
        {
            for (int i = 0; i < pieces; i++)
            {
                // Glowing fragments that keep burning on their way out
                particles.Add(new Particle
                {
                    Kind = EffectKind.Glow, Position = place, Velocity = Random.onUnitSphere * speed * Random.Range(0.3f, 1f), Drag = 0.5f, StartSize = Random.Range(0.7f, 1.6f), EndSize = 0.3f,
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
                    Kind = EffectKind.Tracer, Position = place, Velocity = way * speed * Random.Range(0.35f, 1.15f), Drag = 2.2f, StartSize = Random.Range(0.16f, 0.32f), EndSize = 0.08f,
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

        private void Flash(Vector3 place, float range, float intensity, float life)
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
            l.Light.color = new Color(1f, 0.68f, 0.4f);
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
