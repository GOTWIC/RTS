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
        private float[] turretYaw = Array.Empty<float>(), turretAim = Array.Empty<float>();
        private readonly Dictionary<uint, int> turretSlots = new Dictionary<uint, int>();
        private readonly HashSet<uint> living = new HashSet<uint>();
        // Where ships that were just built came from; their own place when that was no station
        private readonly Dictionary<uint, Vector3> launches = new Dictionary<uint, Vector3>();
        private Func<bool> pointerOverUi = () => false, typing = () => false;
        private float time, pruneTimer, waited, savedShadowDistance;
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
                if (turretSlots.TryGetValue(id.Value, out int slot)) { turretAim[slot] = YawTo(TurretPlace(slot), goal); }
            };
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
            for (int i = 0; i < turretYaw.Length; i++) { turretYaw[i] = turretAim[i] = i % 6 * 60f; }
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
                case SimEventType.UnitDied: if (e.Faction == me || e.OtherFaction == me) { sound.AddHeat(0.06f); } break;
                case SimEventType.TurretDestroyed: if (e.Faction == me || e.OtherFaction == me) { sound.AddHeat(0.12f); } break;
            }
        }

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
            if (UniversalRenderPipeline.asset != null) { UniversalRenderPipeline.asset.shadowDistance = distance * 1.9f + 60f; }

            drawer.Begin(cam);
            Markers.Begin();
            effects.Particles.Begin();
            float iconFade = Mathf.InverseLerp(230f, 330f, distance);
            DrawBases(dt);
            DrawAsteroids();
            planets.Draw(time);
            DrawUnits(distance, iconFade);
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

        private void DrawBases(float dt)
        {
            turretSlots.Clear();
            for (int b = 0; b < Game.Bases.Length; b++)
            {
                BaseView view = Game.Bases[b];
                BaseInfo info = view.Info;
                var place = new Vector3(info.Position.X, 0f, info.Position.Z);
                if (!drawer.IsVisible(place, 130f)) { continue; }
                float outer = Data.BaseRadius + 6f;
                bool selected = Selection.BaseIndex == b, hovered = input.HoveredBase == b;
                if (!info.IsExplored)
                {
                    Markers.Ring(place, outer, hovered ? 0.6f : 0.35f, new Color(0.6f, 0.65f, 0.75f, 0.4f), 16);
                    if (selected) { Markers.Selection(place, outer + 5f, 0.25f, Color.white); }
                    continue;
                }

                Color team = ColorOf(info.Owner);
                bool visible = info.IsVisible;
                float damage = visible && info.IsConquerable ? 0.55f : 0f;
                Model station = models.Station(info.Tier, info.Owner);
                if (station != null)
                {
                    drawer.Add(station, place, Quaternion.Euler(0f, b * 47f % 360f, 0f), 1f, team, new Vector3(0f, 1f, damage), 0f, time);
                }
                Markers.Ring(place, outer, 0.18f, new Color(team.r, team.g, team.b, hovered ? 0.95f : 0.6f));
                Markers.Disc(place, outer * 1.5f, new Color(team.r, team.g, team.b, info.Owner == 0 ? 0.02f : 0.05f));
                if (selected) { Markers.Selection(place, outer + 5f, 0.25f, new Color(0.9f, 0.96f, 1f, 0.9f)); }

                if (visible && !Paused)
                {
                    if (info.Owner != 0) { sound.Hum("LoopBaseAmbience", place, 0.75f * Mathf.InverseLerp(300f, 130f, sound.ViewDistance)); }
                    if (info.CapturingFaction != 0 && info.CaptureProgress > 0f) { sound.Hum("LoopCapture", place, 1f, 1f + info.CaptureProgress * 0.12f); }
                }
                if (visible)
                {
                    for (int slot = 0; slot < view.Turrets.Length; slot++) { DrawTurret(b * 6 + slot, view.Turrets[slot], info.Owner, team, selected || hovered, dt); }
                    if (info.CapturingFaction != 0 && info.CaptureProgress > 0f)
                    {
                        Color taker = ColorOf(info.CapturingFaction);
                        Markers.Arc(place, outer + 9f, 0.55f, new Color(taker.r, taker.g, taker.b, 0.95f), info.CaptureProgress);
                    }
                    else if (info.IsConquerable)
                    {
                        float pulse = 0.45f + 0.35f * Mathf.Sin(time * 4f);
                        Markers.Ring(place, Data.CaptureRadius, 0.22f, new Color(1f, 0.82f, 0.3f, pulse), 24);
                    }
                    if (info.IsUpgrading && dt > 0f) { effects.Weld(place, 24f, 9f, dt * 2f); }
                    // Fires where the turrets used to be
                    if (info.IsConquerable && dt > 0f && UnityEngine.Random.value < dt * 2.5f)
                    {
                        Vector2 spot = UnityEngine.Random.insideUnitCircle * 20f;
                        effects.Blast(place + new Vector3(spot.x, 6f, spot.y), UnityEngine.Random.Range(1.5f, 4f), 0.25f);
                    }
                }
                if (selected && info.HasPrivateInfo && info.HasRally)
                {
                    var rally = new Vector3(info.RallyPoint.X, 0f, info.RallyPoint.Z);
                    Markers.Line(place + (rally - place).normalized * outer, rally, 0.8f, new Color(0.5f, 1f, 0.6f, 0.8f));
                    Markers.Ring(rally, 5f, 0.5f, new Color(0.5f, 1f, 0.6f, 0.9f));
                }
            }
        }

        private Vector3 TurretPlace(int index)
        {
            Vec2 p = Game.Bases[index / 6].Turrets[index % 6].Position;
            return new Vector3(p.X, 0f, p.Z);
        }

        private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        private void DrawTurret(int index, in TurretInfo turret, int owner, Color team, bool showBar, float dt)
        {
            if (turret.State == TurretState.Empty) { return; }
            turretSlots[turret.Id.Value] = index;
            if (turret.State == TurretState.Active) { turretAim[index] = Mathf.Atan2(turret.Facing.X, turret.Facing.Z) * Mathf.Rad2Deg; }
            turretYaw[index] = Mathf.LerpAngle(turretYaw[index], turretAim[index], 1f - Mathf.Exp(-9f * dt));

            Model model = models.Turret(turret.Type, owner);
            if (model == null) { return; }
            var place = new Vector3(turret.Position.X, 0f, turret.Position.Z);
            float health = turret.MaxHp > 0f ? turret.Hp / turret.MaxHp : 1f;
            float built = turret.State == TurretState.Building ? Mathf.Max(0.02f, turret.Progress) : 1f;
            drawer.Add(model, place, Quaternion.identity, 1f, team, new Vector3(0f, built, 1f - health), turretYaw[index], time);
            if (turret.State == TurretState.Building && dt > 0f) { effects.Weld(place, 3.5f, 2f + 6f * built, dt); }
            if (turret.State == TurretState.Building) { Markers.Arc(place, 7f, 0.16f, new Color(1f, 0.8f, 0.4f, 0.9f), turret.Progress); }
            if (health < 0.995f && turret.State == TurretState.Active || showBar && turret.State == TurretState.Active)
            {
                Markers.Bar(place + Vector3.up * 11f, 5f, 0.6f, health, HealthColor(health));
            }
        }

        /// <summary>
        /// Just built, so it slides out of its station while the last plates close. Only for ships that can't have come
        /// out of the fog instead.
        /// </summary>
        /// <returns>How much of the hull is there.</returns>
        private float Launch(ref UnitView unit, float size)
        {
            const float Seconds = 2.4f, Way = 20f;
            if (unit.Age >= Seconds || unit.Owner != Game.Faction && !Game.IsSpectating) { return 1f; }
            if (!launches.TryGetValue(unit.Id, out Vector3 station))
            {
                station = unit.Position;
                float reach = Data.BaseRadius + 30f;
                foreach (BaseView view in Game.Bases)
                {
                    var place = new Vector3(view.Info.Position.X, unit.Position.y, view.Info.Position.Z);
                    if (view.Info.Owner == unit.Owner && (place - unit.Position).sqrMagnitude < reach * reach) { station = place; break; }
                }
                if (launches.Count > 256) { launches.Clear(); }
                launches[unit.Id] = station;
                if (station != unit.Position && !Paused) { effects.Release(Vector3.MoveTowards(unit.Position, station, Way), size); }
            }
            Vector3 back = station - unit.Position;
            if (back.sqrMagnitude < 1f) { return 1f; }
            float inside = 1f - Mathf.SmoothStep(0f, 1f, unit.Age / Seconds);
            unit.Position += back.normalized * (Way * inside);
            return Mathf.Lerp(0.35f, 1f, unit.Age / (Seconds * 0.45f));
        }

        private void DrawUnits(float distance, float iconFade)
        {
            // Bars and icons keep their size on screen
            float pixel = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            bool allBars = GameSettings.ShowHealthBars;
            IReadOnlyList<UnitView> units = Units.Units;
            for (int i = 0; i < units.Count; i++)
            {
                UnitView unit = units[i];
                if (unit.Type >= Data.Units.Length) { continue; }
                UnitDef def = Data.Units[unit.Type];
                if (!drawer.IsVisible(unit.Position, def.Radius * 4f)) { continue; }
                float built = Launch(ref unit, def.Radius);

                Color team = ColorOf(unit.Owner);
                Quaternion rotation = Quaternion.Euler(0f, unit.Yaw, unit.Bank);
                Model model = models.Unit(unit.Type, unit.Owner);
                if (model != null) { drawer.Add(model, unit.Position, rotation, 1f, team, new Vector3(unit.Flash, built, 1f - unit.Hp), 0f, time); }

                float speed = Mathf.Clamp01(unit.Velocity.magnitude / def.Speed);
                if (built < 1f || unit.Age < 2f) { speed = Mathf.Max(speed, Mathf.Clamp01(unit.Age) * 0.8f * Mathf.Clamp01(2.4f - unit.Age)); }
                if (iconFade < 1f) { UnitLayout.Flames(effects.Particles, model, unit.Type, unit.Position, rotation, speed, (unit.Id & 63) / 63f); }

                if (speed > 0.05f && !Paused)
                {
                    bool large = def.Radius >= 5f;
                    sound.Hum(large ? "LoopEngineLarge" : "LoopEngineSmall", unit.Position, speed * (large ? 0.4f : 0.22f), large ? 0.85f + 0.25f * speed : 0.9f + 0.3f * speed);
                }

                if (unit.Type == (int)UnitType.Conqueror) { DrawCapture(unit, team); }

                bool selected = Selection.Contains(unit.Id), hovered = input.HoveredUnit == unit.Id;
                float radius = def.Radius * 1.45f;
                if (selected) { Markers.Selection(unit.Position, radius, 0.16f, unit.Owner == Game.Faction ? new Color(0.65f, 1f, 0.7f, 0.95f) : new Color(1f, 0.6f, 0.5f, 0.95f)); }
                else if (iconFade < 1f || hovered) { Markers.Ring(unit.Position, radius, 0.09f, new Color(team.r, team.g, team.b, hovered ? 1f : 0.45f * (1f - iconFade))); }

                if (selected || hovered || allBars || unit.Hp < 0.6f)
                {
                    Vector3 above = unit.Position + cam.transform.up * (def.Radius * 1.5f + pixel * 6f);
                    Markers.Bar(above, Mathf.Max(def.Radius * 1.1f, pixel * 13f), pixel * 3.2f, unit.Hp, HealthColor(unit.Hp));
                }
                if (iconFade > 0f)
                {
                    int shape = unit.Type == (int)UnitType.Conqueror ? 4 : def.Radius >= 5f ? 3 : 1;
                    var color = new Color(team.r, team.g, team.b, iconFade);
                    if (selected) { color = Color.Lerp(color, Color.white, 0.55f); }
                    Markers.Icon(unit.Position, pixel * (shape == 1 ? 7f : 8.5f), unit.Yaw - cam.transform.eulerAngles.y, color, shape);
                }
            }
        }

        private void DrawCapture(in UnitView unit, Color team)
        {
            float reach = Data.CaptureRadius + 12f;
            foreach (BaseView view in Game.Bases)
            {
                if (!view.Info.IsVisible || view.Info.CapturingFaction != unit.Owner || view.Info.CaptureProgress <= 0f) { continue; }
                var place = new Vector3(view.Info.Position.X, 0f, view.Info.Position.Z);
                Vector3 away = place - unit.Position;
                if (away.x * away.x + away.z * away.z < reach * reach) { effects.Capture(unit, place, view.Info.CaptureProgress, team); return; }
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
            Markers?.Dispose();
            link?.Dispose();
            if (overlay != null) { Destroy(overlay); }
            if (overlayMesh != null) { Destroy(overlayMesh); }
            if (UniversalRenderPipeline.asset != null && savedShadowDistance > 0f) { UniversalRenderPipeline.asset.shadowDistance = savedShadowDistance; }
        }
    }
}
