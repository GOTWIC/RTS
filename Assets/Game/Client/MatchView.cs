using System;
using System.Collections.Generic;
using Rts.Net;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;
using UnityEngine.Rendering.Universal;

namespace Rts.Client
{
    /// <summary>
    /// One running match on this machine: reads the connection, draws the world and hands input to the server.
    /// The interface talks to it through <see cref="IGameContext"/>.
    /// </summary>
    [DefaultExecutionOrder(100)] // Draws after the camera has moved
    public sealed class MatchView : MonoBehaviour, IGameContext
    {
        private static readonly Bounds World = new Bounds(Vector3.zero, new Vector3(1e5f, 1e4f, 1e5f));
        private static readonly Color NeutralColor = new Color(0.62f, 0.6f, 0.55f);

        private ILink link;
        private ServerHost host;
        private ModelSet models;
        private InstancedDrawer drawer;
        private Planets planets;
        private BattleEffects effects;
        private FogView fog;
        private PlayerInput input;
        private AudioDirector sound;
        private Camera cam;
        private Mesh overlayMesh;
        private Material overlay;
        private EntityId[] ids = new EntityId[64];
        private float[] turretYaw = Array.Empty<float>(), turretAim = Array.Empty<float>(), turretFired = Array.Empty<float>();
        private Vec2[] places = new Vec2[64];
        private SmoothShare[] captures = Array.Empty<SmoothShare>();
        // How far each base is out of the fog, 0 to 1, or below 0 before the first picture
        private float[] seen = Array.Empty<float>();
        private readonly Dictionary<uint, int> turretSlots = new Dictionary<uint, int>();
        private readonly HashSet<uint> living = new HashSet<uint>();
        // The building pad that new ships left from; their own place when they came from elsewhere
        private readonly Dictionary<uint, (Vector3 Pad, float Leave)> launches = new Dictionary<uint, (Vector3, float)>();
        private float[] padProgress = Array.Empty<float>(), padBusyUntil = Array.Empty<float>();
        private ShieldBubbles shields;
        private WormholeView wormholes;
        // Ships of this frame whose shield is up
        private readonly List<UnitView> shieldShips = new List<UnitView>();
        private Func<bool> pointerOverUi = () => false, typing = () => false;
        private float time, pruneTimer, waited, savedShadowDistance, pixel = 0.1f;
        private bool ready;

        public ClientGame Game { get; private set; }
        public GameData Data { get; } = GameData.CreateDefault();
        public UnitTracker Units { get; private set; }
        public RtsCamera Camera { get; private set; }
        public Selection Selection { get; } = new Selection();
        public MapMarkers Markers { get; private set; }
        public OrderMode PendingOrder { get; set; }
        public PlayerInput Input => input;
        public BattleEffects Effects => effects;
        public InstancedDrawer Drawer => drawer;
        public Texture FogTexture => fog?.Texture;
        public ILink Link => link;
        public ServerHost Host => host;

        /// <summary>The player wants to leave.</summary>
        public event Action LeaveRequested;
        /// <summary>The world has arrived and can be shown.</summary>
        public event Action Started;

        /// <param name="host">The server if it runs in this process, or null.</param>
        public void Begin(ILink link, ServerHost host, string playerName, string token, bool spectate, AudioDirector sound)
        {
            this.link = link;
            this.host = host;
            this.sound = sound;
            models = Resources.Load<ModelSet>("ModelSet");
            Game = new ClientGame(link.Send);
            Units = new UnitTracker(Game);
            drawer = new InstancedDrawer();
            Markers = new MapMarkers();

            cam = SpaceLighting.CreateCamera(transform);
            SpaceLighting.Apply(transform);
            Camera = cam.gameObject.AddComponent<RtsCamera>();
            sound.Camera = cam;
            effects = new BattleEffects(Data, Units, models, ColorOf, transform);
            effects.Sound += (name, place, loudness) =>
            {
                if (FogAt(place) == FogState.Visible) { sound.PlayAt(name, place, loudness); }
            };
            effects.Hum += (name, place, loudness) => { if (!Paused && FogAt(place) == FogState.Visible) { sound.Hum(name, place, loudness); } };
            effects.TurretFired += (id, goal) =>
            {
                if (turretSlots.TryGetValue(id.Value, out int slot)) { turretAim[slot] = YawTo(TurretPlace(slot), goal); turretFired[slot] = time; }
            };
            effects.TurretAt = id => turretSlots.TryGetValue(id.Value, out int slot) ? TurretPlace(slot) : (Vector3?)null;
            effects.ShieldHit += OnShieldHit;
            input = new PlayerInput(this, cam);

            link.Connected += () => Game.SendHello(playerName, token, spectate);
            link.Received += Game.Receive;
            Game.Ready += OnReady;
            Game.EventArrived += OnEvent;
            Game.FrameArrived += _ => pruneTimer = 0f;
            if (UniversalRenderPipeline.asset != null) { savedShadowDistance = UniversalRenderPipeline.asset.shadowDistance; }
        }

        /// <summary>Lets the interface keep clicks and keys to itself.</summary>
        public void SetInterface(Func<bool> pointerOverUi, Func<bool> typing)
        {
            this.pointerOverUi = pointerOverUi;
            this.typing = typing;
        }

        private void OnReady()
        {
            fog?.Dispose();
            fog = new FogView(Game, Data);
            Camera.SetMapHalfSize(Game.MapHalfSize);
            effects.TicksPerSecond = Game.TickRate;
            turretYaw = new float[Game.Bases.Length * 6];
            turretAim = new float[turretYaw.Length];
            turretFired = new float[turretYaw.Length];
            captures = new SmoothShare[Game.Bases.Length];
            seen = new float[Game.Bases.Length];
            Array.Fill(seen, -1f);
            for (int i = 0; i < captures.Length; i++) { captures[i] = new SmoothShare(); }
            padProgress = new float[Game.Bases.Length];
            padBusyUntil = new float[Game.Bases.Length];
            shields?.Dispose();
            shields = new ShieldBubbles();
            wormholes?.Dispose();
            wormholes = new WormholeView(Data.WormholeRadius);
            for (int i = 0; i < turretYaw.Length; i++) { turretYaw[i] = turretAim[i] = i % 6 * 60f; turretFired[i] = -1f; }
            Shader.SetGlobalFloat("_RtsMapHalf", Game.MapHalfSize);
            overlay = new Material(GameAssets.Shader("RTS/MapOverlay")) { renderQueue = 2950 };
            overlayMesh = MakePlane(Game.MapHalfSize * 1.6f);
            ready = false;
        }

        private static Mesh MakePlane(float half)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-half, -8f, -half), new Vector3(-half, -8f, half), new Vector3(half, -8f, half), new Vector3(half, -8f, -half) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnEvent(SimEvent e)
        {
            float delay = Units.DelayTicks / Game.TickRate;
            effects.Receive(e, delay);
            int me = Game.Faction;
            switch (e.Type)
            {
                case SimEventType.ShotFired:
                    if (e.Faction == me || IsOwn(e.Target)) { sound.AddHeat(0.012f); }
                    break;
                case SimEventType.UnitJoined: if (e.Faction == me) { joining.Add((e.Source.Value, e.Target.Value, Time.unscaledTime + 3f)); } break;
                case SimEventType.UnitDied: if (e.Faction == me || e.OtherFaction == me) { sound.AddHeat(0.06f); } break;
                case SimEventType.TurretDestroyed: if (e.Faction == me || e.OtherFaction == me) { sound.AddHeat(0.12f); } break;
            }
        }

        // Its first position may arrive after the news
        private void JoinGroups()
        {
            for (int i = joining.Count - 1; i >= 0; i--)
            {
                (uint unit, uint other, float until) = joining[i];
                bool there = Units.TryGet(unit, out _);
                if (there) { Selection.Join(unit, other); }
                if (there || Time.unscaledTime > until) { joining.RemoveAt(i); }
            }
        }

        private readonly List<(uint Unit, uint Other, float Until)> joining = new List<(uint, uint, float)>();

        private bool IsOwn(EntityId id) => Units.TryGet(id.Value, out UnitView unit) && unit.Owner == Game.Faction;

        // Frame ----------------------------------------------------------------------------------

        private void Update()
        {
            if (link == null) { return; }
            link.Poll();
            // The server waits a moment so that its reason arrives. No need to wait with it
            if (Game.Refused != RefuseReason.None) { link.Dispose(); }
            Units.Update(Paused ? 0f : Time.unscaledDeltaTime);
            if (!Game.IsReady || Game.Frames.Count == 0) { return; }

            if (!ready)
            {
                // Bases can arrive a few frames after the first ships; the camera needs to know where home is
                waited += Time.unscaledDeltaTime;
                if (!Game.IsSpectating && !HasHome() && waited < 2f) { return; }
                ready = true;
                Camera.FocusOn(HomePosition(), true);
                planets?.Dispose();
                planets = Planets.ForMap(LookSeed(), Game.MapHalfSize, HomePosition());
                Started?.Invoke();
            }
            if (pruneTimer <= 0f)
            {
                pruneTimer = 1f;
                living.Clear();
                foreach (Protocol.EntityState unit in Game.Frames[Game.Frames.Count - 1].Units) { living.Add(unit.Id); }
                Selection.Prune(living.Contains);
            }
            JoinGroups();
            bool over = pointerOverUi();
            Camera.PointerOverUi = over;
            Camera.KeysBlocked = typing();
            if (Selection.Units.Count == 0 && PendingOrder != OrderMode.Rally || Selection.BaseIndex < 0 && PendingOrder == OrderMode.Rally) { PendingOrder = OrderMode.Default; }
            input.Update(over, typing());
        }

        private bool HasHome()
        {
            foreach (BaseView view in Game.Bases) { if (view.IsOwnedBy(Game.Faction)) { return true; } }
            return false;
        }

        // The same planets for everyone in a match, and again after a reconnect
        private uint LookSeed()
        {
            uint seed = 2166136261u;
            foreach (BaseView view in Game.Bases) { seed = (seed ^ (uint)(int)(view.Info.Position.X * 8f)) * 16777619u; seed = (seed ^ (uint)(int)(view.Info.Position.Z * 8f)) * 16777619u; }
            return seed;
        }

        private Vector3 HomePosition()
        {
            foreach (BaseView view in Game.Bases) { if (view.IsOwnedBy(Game.Faction)) { return new Vector3(view.Info.Position.X, 0f, view.Info.Position.Z); } }
            return Vector3.zero;
        }

        private void LateUpdate()
        {
            if (Game == null || !Game.IsReady || !ready) { return; }
            float dt = Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            time += dt;
            fog.Update(Time.unscaledDeltaTime, Units);

            float distance = Vector3.Distance(cam.transform.position, Camera.Focus);
            sound.Focus = Camera.Focus;
            sound.ViewDistance = distance;
            // Shadows sharpen as the camera comes closer
            if (UniversalRenderPipeline.asset != null) { UniversalRenderPipeline.asset.shadowDistance = Mathf.Min(distance * 1.9f + 60f, 1400f); }

            drawer.Begin(cam);
            Markers.Begin();
            effects.Particles.Begin();
            // World units per pixel at the middle of the screen
            pixel = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            DrawBases(dt);
            DrawAsteroids();
            planets.Draw(time);
            DrawUnits();
            DrawRanges();
            DrawPath();
            wormholes.Draw(Game.Wormholes, effects, Markers, (float)Units.RenderTick, Game.TickRate, Data.WormholeTime, pixel, dt, World);
            effects.Update(dt, drawer, World);
            drawer.Draw(World);
            Markers.Draw(World);
            Graphics.RenderMesh(new RenderParams(overlay) { worldBounds = World }, overlayMesh, 0, Matrix4x4.identity);
        }

        private void DrawAsteroids()
        {
            Asteroid[] asteroids = Game.Asteroids;
            for (int i = 0; i < asteroids.Length; i++)
            {
                uint hash = (uint)i * 2654435761u;
                var place = new Vector3(asteroids[i].Position.X, ((hash >> 8 & 255) / 255f - 0.5f) * 3f, asteroids[i].Position.Z);
                Model model = models.Asteroids.For((int)(hash >> 16 & 0xFF));
                Quaternion turn = Quaternion.Euler(hash & 0xFF, hash >> 8 & 0x1FF, 0f) * Quaternion.Euler(0f, time * ((hash >> 20 & 15) - 7.5f) * 0.12f, 0f);
                drawer.Add(model, place, turn, asteroids[i].Radius / Mathf.Max(0.01f, model.Radius), Color.black, new Vector3(0f, 1f, 0f), 0f, 0f);
            }
        }

        private static readonly Color ShieldColor = new Color(0.3f, 0.65f, 1f), ProtectedColor = new Color(1f, 0.78f, 0.35f);

        private void DrawBases(float dt)
        {
            turretSlots.Clear();
            int tick = (int)Units.RenderTick;
            for (int b = 0; b < Game.Bases.Length; b++)
            {
                BaseView view = Game.Bases[b];
                BaseInfo info = view.Info;
                var place = new Vector3(info.Position.X, 0f, info.Position.Z);
                float outer = Data.RadiusOf(info.Kind) + 8f;
                bool visible = info.IsVisible;
                seen[b] = Mathf.MoveTowards(seen[b], visible ? 1f : 0f, seen[b] < 0f ? 2f : dt * 2.5f);
                if (!drawer.IsVisible(place, outer * 2f)) { continue; }
                bool selected = Selection.BaseIndex == b, hovered = input.HoveredBase == b;
                float thick = Mathf.Max(0.18f, pixel * 0.9f), grey = seen[b] - 1f;
                Quaternion turned = info.Kind == BaseKind.Standard ? Quaternion.Euler(0f, b * 47f % 360f, 0f) : Quaternion.identity;
                if (!visible)
                {
                    // Always the plainest look of its kind: how far it was built up is not known
                    Model bare = models.Station(info.Kind, 1, 0), deck = models.RingOf(info.Kind, 0);
                    if (bare != null) { drawer.Add(bare, place, turned, 1f, Color.grey, new Vector3(0f, 1f, 0f), 0f, 0f, grey); }
                    if (deck != null) { drawer.Add(deck, place, Quaternion.identity, RingScale(info.Kind, deck), Color.grey, new Vector3(0f, 1f, 0f), 0f, 0f, grey); }
                    BaseColors.HiddenRing(Markers, info.Kind, place, outer, thick, hovered);
                    if (selected) { Markers.Selection(place, outer + 5f, 0.25f, new Color(0.9f, 0.96f, 1f, 0.9f)); }
                    continue;
                }

                Color team = BaseColors.Of(Game, info, ColorOf(info.Owner));
                bool strong = info.IsHome && !info.IsSafe;
                float hull = strong ? Mathf.Clamp01(info.HullHp / Mathf.Max(1f, Data.HomeBaseHp)) : 1f;
                float damage = info.IsConquerable ? 0.55f : 0.5f * (1f - hull);
                var whole = new Vector3(0f, 1f, damage);
                Model station = models.Station(info.Kind, info.Tier, info.Owner), ring = models.RingOf(info.Kind, info.Owner);
                if (station != null) { drawer.Add(station, place, turned, 1f, team, whole, 0f, time, grey); }
                if (ring != null) { drawer.Add(ring, place, Quaternion.identity, RingScale(info.Kind, ring), team, whole, 0f, time, grey); }
                if (dt > 0f && pixel < 0.6f && station != null)
                {
                    foreach (Vector3 core in station.Core) { effects.Core(place + core, info.Kind == BaseKind.Void ? WormholeView.Violet : new Color(0.35f, 0.8f, 1f), time, info.Kind == BaseKind.Void ? 4f : 1f); }
                }
                for (int s = 0; s < Rts.Sim.World.StructureCount; s++) { DrawStructure(info, (StructureType)s, place, team, damage, dt); }
                DrawPad(b, info, ring != null && ring.Weld.Length > 0 ? ring : station, place, ColorOf(info.Owner), dt);

                BaseColors.Rings(Markers, info, place, outer, thick, team, hovered ? 0.95f : 0.6f);
                if (info.Kind != BaseKind.Standard) { Markers.Ring(place, outer + 2.5f + thick * 2f, thick * 1.4f, WithAlpha(BaseLayout.ColorOf(info.Kind), 0.8f), 48); }
                Markers.Disc(place, outer * 1.5f, new Color(team.r, team.g, team.b, info.Owner == 0 ? 0.02f : 0.05f + 0.12f * Mathf.InverseLerp(0.35f, 1.2f, pixel)));
                if (selected) { Markers.Selection(place, outer + 5f, 0.25f, new Color(0.9f, 0.96f, 1f, 0.9f)); }

                if (!Paused)
                {
                    if (info.Owner != 0) { sound.Hum("LoopBaseAmbience", place, 0.75f * Mathf.InverseLerp(300f, 130f, sound.ViewDistance)); }
                    if (info.CapturingFaction != 0 && info.CaptureProgress > 0f) { sound.Hum("LoopCapture", place, 1f, 1f + info.CaptureProgress * 0.12f); }
                }
                for (int slot = 0; slot < view.Turrets.Length; slot++) { DrawTurret(b * 6 + slot, view.Turrets[slot], info, team, selected || hovered, dt); }
                DrawShield(info, place, selected || hovered, tick);
                if (strong && (selected || hovered || hull < 0.9999f)) { DrawHull(place, hull, dt); }
                float taken = captures[b].Step(info.CapturingFaction, info.CaptureProgress, dt);
                if (info.CapturingFaction != 0 && info.CaptureProgress > 0f)
                {
                    Color taker = ColorOf(info.CapturingFaction);
                    Markers.Arc(place, outer + 9f, 0.55f, new Color(taker.r, taker.g, taker.b, 0.95f), taken);
                }
                else if (info.IsConquerable)
                {
                    float pulse = 0.45f + 0.35f * Mathf.Sin(time * 4f);
                    Markers.Ring(place, Data.CaptureRadiusOf(info.Kind), 0.22f, new Color(1f, 0.82f, 0.3f, pulse), 24);
                }
                if (info.IsUpgrading && dt > 0f) { effects.Weld(place, outer * 0.4f, 14f, dt * 3f); }
                // Fires where the turrets used to be
                if (info.IsConquerable && dt > 0f && UnityEngine.Random.value < dt * 2.5f)
                {
                    Vector2 spot = UnityEngine.Random.insideUnitCircle * (outer * 0.6f);
                    effects.Blast(place + new Vector3(spot.x, 4f, spot.y), UnityEngine.Random.Range(1.5f, 4f), 0.25f);
                }
                if (selected && info.HasPrivateInfo && info.HasRally)
                {
                    var rally = new Vector3(info.RallyPoint.X, 0f, info.RallyPoint.Z);
                    Markers.Line(place + (rally - place).normalized * outer, rally, 0.6f, new Color(0.5f, 1f, 0.6f, 0.8f));
                    Markers.Ring(rally, 3f, 0.35f, new Color(0.5f, 1f, 0.6f, 0.9f));
                }
            }
        }

        private bool HasShield(in BaseInfo info) =>
            !info.IsUntouchable((int)Units.RenderTick) && info.ShieldDownUntil == 0 && info.ShieldHp > 0f;

        private void DrawStructure(in BaseInfo info, StructureType type, Vector3 middle, Color team, float damage, float dt)
        {
            int level = info.LevelOf(type);
            bool growing = info.HasPrivateInfo && info.IsUpgradingStructure(type);
            if (level == 0 && !growing) { return; }
            Vec2 offset = Rts.Sim.World.StructureOffset(type, Data.RingOf(info.Kind));
            Vector3 place = middle + new Vector3(offset.X, 0f, offset.Z);
            Quaternion outward = Quaternion.LookRotation(new Vector3(offset.X, 0f, offset.Z));
            Model model = models.Structure(type, level);
            if (model != null)
            {
                drawer.Add(model, place, outward, 1f, team, new Vector3(0f, 1f, damage), outward.eulerAngles.y, time);
                if (dt > 0f && pixel < 0.45f)
                {
                    foreach (Vector3 chimney in model.Smoke) { effects.Chimney(place + outward * chimney, dt); }
                    if (type == StructureType.Shipyard && info.IsBuilding) { foreach (Vector3 arm in model.Weld) { effects.Torch(place + outward * arm, dt * 0.5f); } }
                    if (type != StructureType.Shield || info.ShieldDownUntil == 0)
                    {
                        Color glow = type == StructureType.Shield ? ShieldColor : new Color(0.35f, 0.8f, 1f);
                        foreach (Vector3 core in model.Core) { effects.Core(place + outward * core, glow, time); }
                    }
                }
            }
            if (!growing) { return; }
            // The next level rises around the present one
            Model next = models.Structure(type, level + 1);
            float done = Mathf.Clamp(info.StructureProgress[type], 0.01f, 0.999f);
            if (next != null) { drawer.Add(next, place, outward, 1f, team, new Vector3(0f, done, 0f), outward.eulerAngles.y, time); }
            if (dt > 0f) { effects.Weld(place, 6f, 2f + 10f * done, dt * 1.5f); }
            Markers.Arc(place, 10f, 0.16f, new Color(1f, 0.8f, 0.4f, 0.9f), done);
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        // The deck of an ordinary station stands in for a larger one that has no model of its own
        private float RingScale(BaseKind kind, Model ring) => ring == models.Ring.For(0) || ring == models.Ring.For(1) ? Data.RingOf(kind) / Data.TurretRingRadius : 1f;

        // Large hulls are flat for their length
        public static float PadHeight(UnitDef def) => Mathf.Min(def.Radius * 0.8f, 2.5f + def.Radius * 0.25f) + 1.6f;

        private void DrawPad(int b, in BaseInfo info, Model hangar, Vector3 station, Color team, float dt)
        {
            if (!info.IsBuilding || time < padBusyUntil[b]) { padProgress[b] = 0f; return; }
            // The server tells it in steps
            float progress = padProgress[b];
            if (info.ProductionProgress < progress - 0.1f) { progress = 0f; }
            progress = Mathf.Lerp(progress, info.ProductionProgress, 1f - Mathf.Exp(-4f * dt));
            padProgress[b] = progress;

            int type = (int)info.Building;
            Model model = models.Unit(type, info.Owner);
            if (model == null || type >= Data.Units.Length) { return; }
            Vector3 ground = station + BaseLayout.Pad(Data, info.Kind), place = ground + Vector3.up * PadHeight(Data.Units[type]);
            float built = Mathf.Clamp(progress, 0.005f, 0.999f);
            drawer.Add(model, place, BaseLayout.ExitFacing, 1f, team, new Vector3(0f, built, 0f), 0f, time);
            Markers.Arc(ground + Vector3.up * 0.3f, Mathf.Max(7.5f, Data.Units[type].Radius * 2.2f), 0.14f, new Color(0.45f, 0.8f, 1f, 0.8f), built);
            if (dt <= 0f || pixel > 0.45f) { return; }
            float size = Data.Units[type].Radius;
            effects.Weld(place - Vector3.up * Mathf.Min(size * 0.5f, 3f), size * 0.9f, Mathf.Min(size, 6f) * (0.3f + built), dt * Mathf.Max(2.5f, size * 0.7f));
            if (hangar != null) { foreach (Vector3 arm in hangar.Weld) { effects.Torch(station + arm, dt * 0.6f); } }
        }

        private void DrawShield(in BaseInfo info, Vector3 place, bool attention, int tick)
        {
            StructureLevelDef level = Data.Level(StructureType.Shield, info.LevelOf(StructureType.Shield));
            bool safe = tick < info.ProtectedUntil;
            float power = level.ShieldHp > 0f ? Mathf.Clamp01(info.ShieldHp / level.ShieldHp) : 0f;
            if (safe) { shields.Draw(info.Id.Value, place, BaseLayout.Bubble(Data, info.Kind), ProtectedColor, 0.5f, 1f, time, World); }
            else if (HasShield(info)) { shields.Draw(info.Id.Value, place, BaseLayout.Bubble(Data, info.Kind), ShieldColor, attention ? 0.55f : 0.2f + 0.16f * level.ShieldReduction, power, time, World); }

            if (info.IsSafe || !safe && !attention && power > 0.995f) { return; }
            // Above the station: what is left of the protection or the shield, or how far a broken shield is from coming back
            Vector3 above = place + Vector3.up * 30f + cam.transform.up * (pixel * 14f);
            float width = Mathf.Max(11f, pixel * 34f), height = Mathf.Max(0.7f, pixel * 3f);
            if (safe) { Markers.Bar(above, width, height, (info.ProtectedUntil - tick) / (Data.CaptureProtection * Game.TickRate), ProtectedColor); }
            else if (info.ShieldDownUntil != 0) { Markers.Bar(above, width, height, 1f - (info.ShieldDownUntil - tick) / Mathf.Max(1f, Data.ShieldDownTime * Game.TickRate), new Color(0.5f, 0.52f, 0.58f)); }
            else { Markers.Bar(above, width, height, power, ShieldColor); }
        }

        // What is left of a home station, under the bar of its shield
        private void DrawHull(Vector3 place, float share, float dt)
        {
            float width = Mathf.Max(22f, pixel * 68f), height = Mathf.Max(1.1f, pixel * 5f);
            Markers.Bar(place + Vector3.up * 30f + cam.transform.up * (pixel * 14f - height * 1.6f), width, height, share, HealthColor(share));
            if (dt > 0f && share < 0.75f && pixel < 0.6f) { effects.Smoulder(place + Vector3.up * 8f, 9f, 1f - share, dt); }
        }

        // The bubble that took the hit lights up where the shot went in
        private void OnShieldHit(EntityId target, int owner, Vector3 from, Vector3 to, float damage)
        {
            Vector3 middle, size;
            uint key;
            if (target.Kind == EntityKind.Turret || target.Kind == EntityKind.Base)
            {
                int slot = target.Index * 6;
                if (target.Kind == EntityKind.Turret && !turretSlots.TryGetValue(target.Value, out slot) || slot / 6 >= Game.Bases.Length) { return; }
                BaseInfo info = Game.Bases[slot / 6].Info;
                middle = new Vector3(info.Position.X, 0f, info.Position.Z);
                size = BaseLayout.Bubble(Data, info.Kind);
                key = info.Id.Value;
            }
            else
            {
                // The strongest one takes it, as on the server
                int best = -1;
                for (int i = 0; i < shieldShips.Count; i++)
                {
                    UnitView ship = shieldShips[i];
                    float reach = Data.Units[ship.Type].Shield.Radius + 6f;
                    if (!Game.AreAllied(ship.Owner, owner) || (ship.Position - to).sqrMagnitude > reach * reach || best >= 0 && shieldShips[best].Extra >= ship.Extra) { continue; }
                    best = i;
                }
                if (best < 0) { return; }
                middle = shieldShips[best].Position;
                size = BaseLayout.Bubble(Data.Units[shieldShips[best].Type].Shield);
                key = shieldShips[best].Id;
            }
            Vector3 contact = ShieldBubbles.Contact(middle, size, from, to);
            float strength = Mathf.Clamp(0.3f + Mathf.Sqrt(damage) * 0.11f, 0.3f, 3f);
            shields.Hit(key, contact, strength, time);
            effects.ShieldSpark(middle + Vector3.Scale(contact, size), contact, strength, ShieldColor);
        }

        /// <summary>The ship under the pointer, 0 for none.</summary>
        internal uint PointedUnit => input.HoveredUnit;

        private Vector3 TurretPlace(int index)
        {
            Vec2 p = Game.Bases[index / 6].Turrets[index % 6].Position;
            return new Vector3(p.X, 0f, p.Z);
        }

        private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        private void DrawTurret(int index, in TurretInfo turret, in BaseInfo info, Color team, bool showBar, float dt)
        {
            if (turret.State == TurretState.Empty) { return; }
            turretSlots[turret.Id.Value] = index;
            // While it fires it follows its target. What the server says about it comes in steps
            bool firing = time - turretFired[index] < 0.35f;
            if (turret.State == TurretState.Active && !firing) { turretAim[index] = Mathf.Atan2(turret.Facing.X, turret.Facing.Z) * Mathf.Rad2Deg; }
            turretYaw[index] = Mathf.LerpAngle(turretYaw[index], turretAim[index], 1f - Mathf.Exp((firing ? -20f : -9f) * dt));

            Model model = models.Turret(turret.Type, info.Owner);
            if (model == null) { return; }
            var place = new Vector3(turret.Position.X, 0f, turret.Position.Z);
            float health = turret.MaxHp > 0f ? turret.Hp / turret.MaxHp : 1f;
            float built = turret.State == TurretState.Building ? Mathf.Max(0.02f, turret.Progress) : 1f;
            drawer.Add(model, place, Quaternion.identity, 1f, team, new Vector3(0f, built, 1f - health), turretYaw[index], time);
            if (turret.State == TurretState.Building && dt > 0f) { effects.Weld(place, 2f, 1f + 4f * built, dt); }
            if (turret.State == TurretState.Building) { Markers.Arc(place, 4.6f, 0.14f, new Color(1f, 0.8f, 0.4f, 0.9f), turret.Progress); }
            if (turret.State != TurretState.Active) { return; }
            if (dt > 0f && health < 0.6f && pixel < 0.5f) { effects.Smoulder(place + Vector3.up * 3f, 2.2f, 1f - health, dt); }
            if (health < 0.995f || showBar && !info.IsSafe)
            {
                Markers.Bar(place + Vector3.up * 6.5f + cam.transform.up * (pixel * 4f), Mathf.Max(2.8f, pixel * 11f), Mathf.Max(0.35f, pixel * 2.4f), health, HealthColor(health));
            }
        }

        /// <summary>
        /// A ship that was just finished: the last plates close over the pad, light runs over the hull, then it lifts off
        /// and flies out to where the server has it. Only for ships that can't have come out of the fog instead.
        /// </summary>
        /// <returns>False once it flies like any other.</returns>
        private bool Launch(ref UnitView unit)
        {
            const float Finish = 0.75f, Longest = 5.5f;
            UnitDef def = Data.Units[unit.Type];
            if (unit.Age >= Finish + Longest || def.IsCraft) { return false; }
            if (!launches.TryGetValue(unit.Id, out (Vector3 Pad, float Leave) launch))
            {
                launch = (unit.Position, 0f);
                foreach (BaseView view in Game.Bases)
                {
                    if (view.Info.Owner != unit.Owner || !view.Info.IsVisible) { continue; }
                    var station = new Vector3(view.Info.Position.X, 0f, view.Info.Position.Z);
                    var way = new Vector3(unit.Position.x - station.x, 0f, unit.Position.z - station.z);
                    float reach = Data.RadiusOf(view.Info.Kind) + def.Radius + 24f;
                    if (way.sqrMagnitude > reach * reach || Vector3.Dot(way.normalized, BaseLayout.Exit) < 0.9f) { continue; }
                    launch.Pad = station + BaseLayout.Pad(Data, view.Info.Kind) + Vector3.up * PadHeight(Data.Units[unit.Type]);
                    // The way out of a hangar in the middle is long
                    launch.Leave = Mathf.Clamp((launch.Pad - unit.Position).magnitude / 24f, 1.9f, Longest);
                    padBusyUntil[view.Info.Index] = time + Finish + 0.7f;
                    break;
                }
                if (launches.Count > 256) { launches.Clear(); }
                launches[unit.Id] = launch;
                if (launch.Leave > 0f && !Paused) { effects.Finish(launch.Pad, def.Radius); }
            }
            if (launch.Leave <= 0f || unit.Age >= Finish + launch.Leave) { return false; }
            Vector3 pad = launch.Pad;
            float left = Mathf.Clamp01((unit.Age - Finish) / launch.Leave);
            if (left <= 0f)
            {
                unit.Position = pad;
                unit.Yaw = BaseLayout.ExitFacing.eulerAngles.y;
                unit.Bank = 0f;
                unit.Flash = 2.2f * Mathf.Pow(1f - unit.Age / Finish, 1.5f);
                return true;
            }
            if (!released.Contains(unit.Id))
            {
                if (released.Count > 256) { released.Clear(); }
                released.Add(unit.Id);
                if (!Paused) { effects.Release(pad, def.Radius); }
            }
            float gone = left * left * (3f - 2f * left);
            unit.Yaw = Mathf.LerpAngle(BaseLayout.ExitFacing.eulerAngles.y, unit.Yaw, gone);
            unit.Position = Vector3.Lerp(pad, unit.Position, gone) + Vector3.up * (Mathf.Sin(left * Mathf.PI) * 1.2f);
            return true;
        }

        private readonly HashSet<uint> released = new HashSet<uint>();

        /// <summary>
        /// Ships keep a readable size on screen: from far away they are drawn larger than they are instead of being
        /// replaced by symbols.
        /// </summary>
        private float ScaleFromAfar(UnitDef def)
        {
            float readable = def.Radius >= 2.9f ? 7f : def.Radius >= 2.2f ? 6f : 5f;
            return Mathf.Clamp(pixel * readable / def.Radius, 1f, 2.6f);
        }

        private void DrawUnits()
        {
            bool allBars = GameSettings.ShowHealthBars;
            float far = Mathf.InverseLerp(0.3f, 0.7f, pixel);
            float dt = Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            IReadOnlyList<UnitView> units = Units.Units;
            shieldShips.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                UnitView unit = units[i];
                if (unit.Type >= Data.Units.Length) { continue; }
                UnitDef def = Data.Units[unit.Type];
                if (def.Shield != null) { DrawShipShield(unit, def); }
                if (!drawer.IsVisible(unit.Position, def.Radius * 4f + 12f)) { continue; }
                bool launching = Launch(ref unit);

                Color team = ColorOf(unit.Owner);
                float scale = ScaleFromAfar(def), size = def.Radius * scale;
                Quaternion rotation = Quaternion.Euler(0f, unit.Yaw, unit.Bank);
                Model model = models.Unit(unit.Type, unit.Owner);
                if (model != null) { drawer.Add(model, unit.Position, rotation, scale, team, new Vector3(unit.IsDisabled ? -1f : unit.Flash, 1f, 1f - unit.Hp), 0f, time, unit.Cloak); }
                if (unit.IsDisabled && dt > 0f && far < 1f) { effects.Disabled(unit.Position, def.Radius, dt); }

                float speed = Mathf.Clamp01(unit.Velocity.magnitude / def.Speed);
                if (launching) { speed = Mathf.Max(speed, 0.9f * Mathf.Clamp01((unit.Age - 0.5f) * 1.5f)); }
                if (far < 1f && !unit.IsDisabled && unit.Cloak < 0.5f) { UnitLayout.Flames(effects.Particles, model, unit.Type, unit.Position, rotation, speed, (unit.Id & 63) / 63f, scale); }
                if (dt > 0f && far < 0.5f && unit.Hp < 0.55f) { effects.Smoulder(unit.Position + unit.Velocity * 0.02f, def.Radius, 1f - unit.Hp, dt); }

                if (model != null && far < 0.8f && !unit.IsDisabled && unit.Cloak < 0.5f)
                {
                    foreach (Vector3 core in model.Core) { effects.Core(unit.Position + rotation * core * scale, UnitLayout.IsVoid(unit.Type) ? WormholeView.Violet : new Color(0.35f, 0.8f, 1f), time, def.Radius * 0.28f); }
                }
                bool large = def.Radius >= 2.4f;
                if (speed > 0.05f && !Paused)
                {
                    sound.Hum(large ? "LoopEngineLarge" : "LoopEngineSmall", unit.Position, speed * (large ? 0.4f : 0.22f), large ? 0.85f + 0.25f * speed : 0.9f + 0.3f * speed);
                }

                if (unit.Type == (int)UnitType.Conqueror) { DrawCapture(unit, team); }

                bool selected = Selection.Contains(unit.Id), hovered = input.HoveredUnit == unit.Id;
                float radius = size * 1.6f;
                if (far > 0f) { Markers.Disc(unit.Position, size * 2.6f, new Color(team.r, team.g, team.b, 0.75f * far)); }
                if (def.IsCraft && !hovered) { }
                else if (selected) { Markers.Selection(unit.Position, radius, Mathf.Max(0.1f, pixel * 0.9f), unit.Owner == Game.Faction ? new Color(0.65f, 1f, 0.7f, 0.95f) : new Color(1f, 0.6f, 0.5f, 0.95f)); }
                else { Markers.Ring(unit.Position, radius, Mathf.Max(0.06f, pixel * 0.55f), new Color(team.r, team.g, team.b, hovered ? 1f : 0.45f * (1f - 0.6f * unit.Cloak))); }
                if (selected && def.JamRadius > 0f) { ShowJam(unit, def); }

                if (selected || hovered || allBars || unit.Hp < 0.6f)
                {
                    Vector3 above = unit.Position + cam.transform.up * (size * 1.7f + pixel * 6f);
                    Markers.Bar(above, Mathf.Max(def.Radius * 1.2f, pixel * 12f), Mathf.Max(0.12f, pixel * 2.6f), unit.Hp, HealthColor(unit.Hp));
                }
            }
        }

        private void DrawShipShield(in UnitView unit, UnitDef def)
        {
            float share = UnitBits.Shield(unit.Extra);
            if (share <= 0f || unit.IsDisabled) { return; }
            shieldShips.Add(unit);
            if (!drawer.IsVisible(unit.Position, def.Shield.Radius)) { return; }
            bool attention = input.HoveredUnit == unit.Id || Selection.Contains(unit.Id);
            shields.Draw(unit.Id, unit.Position, BaseLayout.Bubble(def.Shield), ShieldColor, attention ? 0.5f : 0.26f, share, time, World);
        }

        private void ShowJam(in UnitView unit, UnitDef def)
        {
            float width = Mathf.Max(0.15f, pixel);
            Color color = WithAlpha(new Color(1f, 0.5f, 0.85f), 0.65f);
            Markers.Ring(unit.Position, def.JamRadius, width, color, 40);
            // A wave that keeps running outwards
            float run = time * 0.35f % 1f;
            Markers.Ring(unit.Position, def.JamRadius * run, width, WithAlpha(color, 0.45f * (1f - run)));
        }

        /// <summary>What the ship or turret under the pointer can reach: all around, and the part it covers without turning.</summary>
        private void DrawRanges()
        {
            if (input.HoveredUnit != 0 && Units.TryGet(input.HoveredUnit, out UnitView unit) && unit.Type < Data.Units.Length)
            {
                UnitDef def = Data.Units[unit.Type];
                if (def.Weapon != null) { ShowRange(unit.Position, unit.Yaw, def.Weapon, unit.Owner); }
                else if (def.Hangar != null) { Markers.Sector(unit.Position, def.Hangar.Range, 0f, 0f, 360f, Mathf.Max(0.15f, pixel), RangeColor(unit.Owner)); }
                else if (def.JamRadius > 0f) { ShowJam(unit, def); }
                else if (def.Vision > 400f) { Markers.Ring(unit.Position, def.Vision, Mathf.Max(0.15f, pixel), new Color(0.45f, 1f, 0.75f, 0.6f), 64); }
                else if (def.RepairRange > 0f) { Markers.Sector(unit.Position, def.RepairRange, 0f, 0f, 360f, Mathf.Max(0.15f, pixel), new Color(0.35f, 1f, 0.65f, 0.75f)); }
                else if (def.CanCapture) { Markers.Ring(unit.Position, Data.CaptureRadius, Mathf.Max(0.15f, pixel), new Color(1f, 0.82f, 0.3f, 0.6f), 24); }
                return;
            }
            int slot = input.HoveredTurret;
            if (slot < 0 || slot >= turretYaw.Length) { return; }
            TurretInfo turret = Game.Bases[slot / 6].Turrets[slot % 6];
            if (turret.State == TurretState.Empty) { return; }
            WeaponDef weapon = Data.Turrets[(int)turret.Type].Weapon;
            // Turret heads turn freely, so all of it counts
            Markers.Sector(TurretPlace(slot), weapon.Range, weapon.MinRange, 0f, 360f, Mathf.Max(0.15f, pixel), RangeColor(Game.Bases[slot / 6].Info.Owner));
        }

        // The line that is being drawn, and the places where the ships will stand
        private void DrawPath()
        {
            ReadOnlySpan<Vec2> path = input.Path;
            if (path.Length < 2) { return; }
            float width = Mathf.Max(0.3f, pixel * 1.6f);
            Color color = input.PathColor;
            for (int i = 1; i < path.Length; i++)
            {
                Markers.Line(new Vector3(path[i - 1].X, 0f, path[i - 1].Z), new Vector3(path[i].X, 0f, path[i].Z), width, WithAlpha(color, 0.55f));
            }
            if (places.Length < input.PathShips) { places = new Vec2[input.PathShips * 2]; }
            Span<Vec2> used = places.AsSpan(0, input.PathShips);
            Spread.Along(path, used);
            foreach (Vec2 place in used) { Markers.Ring(new Vector3(place.X, 0f, place.Z), Mathf.Max(2f, pixel * 6f), width, WithAlpha(color, 0.95f)); }
        }

        private Color RangeColor(int owner) => Game.AreAllied(owner, Game.Faction) ? new Color(0.4f, 0.85f, 1f, 0.7f) : new Color(1f, 0.42f, 0.3f, 0.75f);

        private void ShowRange(Vector3 place, float yaw, WeaponDef weapon, int owner)
        {
            Color color = RangeColor(owner);
            float width = Mathf.Max(0.15f, pixel);
            Markers.Sector(place, weapon.Range, weapon.MinRange, yaw, weapon.FireArcDegrees, width, color);
            if (weapon.FireArcDegrees < 359f) { Markers.Ring(place, weapon.Range, width * 0.8f, new Color(color.r, color.g, color.b, 0.35f), 48); }
        }

        private void DrawCapture(in UnitView unit, Color team)
        {
            foreach (BaseView view in Game.Bases)
            {
                if (!view.Info.IsVisible || view.Info.CapturingFaction != unit.Owner || view.Info.CaptureProgress <= 0f) { continue; }
                var place = new Vector3(view.Info.Position.X, 0f, view.Info.Position.Z);
                Vector3 away = place - unit.Position;
                float reach = Data.CaptureRadiusOf(view.Info.Kind) + 12f;
                if (away.x * away.x + away.z * away.z < reach * reach) { effects.Capture(unit, place, Data.RingOf(view.Info.Kind), view.Info.CaptureProgress, team); return; }
            }
        }

        private static Color HealthColor(float health) =>
            health > 0.6f ? new Color(0.35f, 0.9f, 0.4f) : health > 0.3f ? new Color(1f, 0.78f, 0.25f) : new Color(1f, 0.3f, 0.22f);

        private void OnGUI()
        {
            if (input == null || !input.DragBox.HasValue || Event.current.type != EventType.Repaint) { return; }
            Rect box = input.DragBox.Value;
            box.y = Screen.height - box.yMax;
            Color old = GUI.color;
            GUI.color = new Color(0.55f, 1f, 0.65f, 0.1f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = new Color(0.65f, 1f, 0.72f, 0.85f);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.yMax, box.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.x, box.y, 1f, box.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(box.xMax, box.y, 1f, box.height + 1f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // IGameContext ---------------------------------------------------------------------------

        public Color ColorOf(int faction) => faction == 0 ? NeutralColor : TeamColors.For(faction);

        public string NameOf(int faction) => faction == 0 ? "Neutral" : Game.Players.TryGetValue(faction, out PlayerInfo player) ? player.Name : "Player " + faction;

        public void Send(in Command command) => Game.SendCommand(command);

        public void StopSelected()
        {
            int count = Selection.CopyTo(ref ids);
            if (count > 0) { Send(Command.Stop(ids, count)); PlayUi("OrderMove"); }
        }

        public void HoldSelected()
        {
            int count = Selection.CopyTo(ref ids);
            if (count > 0) { Send(Command.HoldPosition(ids, count)); PlayUi("OrderMove"); }
        }

        public void FocusOnSelection()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (uint id in Selection.Units) { if (Units.TryGet(id, out UnitView unit)) { sum += unit.Position; count++; } }
            if (count > 0) { Camera.FocusOn(sum / count); }
        }

        public void PlayUi(string name) => sound.Play(name);

        public FogState FogAt(Vector3 position) => fog != null ? fog.At(position) : FogState.Visible;

        public bool CanPause => host != null && host.Current.Players <= 1;

        public bool Paused
        {
            get => host != null && host.Paused;
            set { if (host != null && (CanPause || !value)) { host.Paused = value; } }
        }

        public void Leave() => LeaveRequested?.Invoke();

        private void OnDestroy()
        {
            fog?.Dispose();
            planets?.Dispose();
            effects?.Dispose();
            shields?.Dispose();
            wormholes?.Dispose();
            Markers?.Dispose();
            link?.Dispose();
            if (overlay != null) { Destroy(overlay); }
            if (overlayMesh != null) { Destroy(overlayMesh); }
            if (UniversalRenderPipeline.asset != null && savedShadowDistance > 0f) { UniversalRenderPipeline.asset.shadowDistance = savedShadowDistance; }
        }
    }
}
