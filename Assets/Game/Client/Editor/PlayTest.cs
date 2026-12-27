using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rts.Session;
using Rts.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using EntityId = Rts.Sim.EntityId;

namespace Rts.Client.Editor
{
    /// <summary>
    /// Plays the real game without a person, checks that it works and takes pictures: Tools/unity.sh run
    /// Rts.Client.Editor.PlayTest.Run. Pictures go to Logs/shots.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayTest
    {
        private const string Key = "Rts.PlayTest";
        public const string ScenePath = "Assets/Game/Game.unity";
        private static readonly List<string> Errors = new List<string>();
        private static readonly List<(string Name, Func<bool> Do, double Limit)> Steps = new List<(string, Func<bool>, double)>();
        private static GameApp app;
        private static RenderTexture screen, world;
        private static int step;
        private static double stepStart;
        private static bool failed;
        private static int frames, lastFrame = -1;
        private static double frameTime, worstFrame;

        static PlayTest()
        {
            if (!SessionState.GetBool(Key, false)) { return; }
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
        }

        [MenuItem("RTS/Create Game Scene")]
        public static void CreateScene()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Game").AddComponent<GameApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
        }

        public static void Run()
        {
            if (!File.Exists(ScenePath)) { CreateScene(); }
            SessionState.SetBool(Key, true);
            if (Application.isBatchMode) { EditorUtility.audioMasterMute = true; }
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning || stack.Contains("UnityEditor.Search")) { return; }
            string line = text.Split('\n')[0] + " @ " + stack.Split('\n').FirstOrDefault(s => s.Contains("Assets/"));
            if (!Errors.Contains(line)) { Errors.Add(line); }
        }

        private static void Report(bool ok, string what)
        {
            if (!ok) { failed = true; }
            Debug.Log($"CI: {(ok ? "PASS" : "FAIL")} {what}");
        }

        private static MatchView Match => app.Match;
        private static double Elapsed => EditorApplication.timeSinceStartup - stepStart;

        private static Mouse mouse;
        private static int path;
        private static int joined;
        private static EntityId[] squad, crew;
        private static double wait;

        private static void Pointer(Vec2 place, bool right)
        {
            Vector2 at = Match.Camera.GetComponent<Camera>().WorldToScreenPoint(new Vector3(place.X, 0f, place.Z));
            var state = new MouseState { position = at };
            InputSystem.QueueStateEvent(mouse, right ? state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right) : state);
        }

        private static bool Rest() => squad.All(s => Match.Units.TryGet(s.Value, out UnitView u) && UnitBits.OrderOf(u.Flags) == OrderType.Idle);

        // Largest gap from each ship to its nearest neighbour, against the smallest
        private static (float Least, float Most) Gaps()
        {
            Vector3[] at = squad.Select(s => { Match.Units.TryGet(s.Value, out UnitView u); return u.Position; }).ToArray();
            float[] near = at.Select(a => at.Where(b => b != a).Min(b => Vector3.Distance(a, b))).ToArray();
            return (near.Min(), near.Max());
        }

        private static void Plan()
        {
            squad = null;
            Vector3 start = default;

            Do("menu", 12, () => Elapsed > 4 && Shot("play_menu"));

            // Watching AIs: the heaviest scenes, with everything visible
            Do("watching starts", 20, () =>
            {
                if (Match == null) { app.StartMatch(new MatchOptions { Spectate = true, Opponents = 8, Bases = 40, Difficulty = 2, Seed = 11 }); }
                return Match != null && Match.Game.IsSpectating && Match.Units.Units.Count > 0;
            });
            Do("first picture", 5, () => Elapsed > 1.5 && Look(BiggestBase(), 170) && Elapsed > 3 && Shot("play_base"));
            Do("AIs fight", 60, () => { app.Host.Speed = 25; return app.Host.Current.Tick > 20 * 60 * 9 && Hot().HasValue; });
            Do("battle pictures", 40, () =>
            {
                app.Host.Speed = 1;
                Vector3? hot = Hot();
                if (hot.HasValue && Elapsed < 14) { Look(hot.Value, Elapsed < 8 ? 150 : 90); }
                if (Elapsed > 5 && shots == 0) { Shot("play_battle_1"); shots++; }
                if (Elapsed > 7.5 && shots == 1) { Shot("play_battle_2"); shots++; }
                if (Elapsed > 11 && shots == 2) { Shot("play_battle_close"); shots++; }
                if (Elapsed > 13 && shots == 3) { Look(hot ?? Vector3.zero, 400); }
                return Elapsed > 15 && Shot("play_far");
            });

            // Two fleets of large ships meet in empty space
            Vec2 arena = default;
            int craft = 0;
            Do("large ships fight", 60, () =>
            {
                if (shots < 5)
                {
                    shots = 5;
                    arena = EmptySpace();
                    app.Host.Post(game =>
                    {
                        Fleet(game.World, 1, arena + new Vec2(-75, -20), new Vec2(1, 0), UnitType.Carrier, UnitType.HeavyCarrier, UnitType.Dreadnought, UnitType.ShieldShip, UnitType.VoidDestroyer, UnitType.VoidFighter, UnitType.VoidFighter, UnitType.VoidArtillery, UnitType.Jammer);
                        Fleet(game.World, 2, arena + new Vec2(75, 20), new Vec2(-1, 0), UnitType.SuperDreadnought, UnitType.Dreadnought, UnitType.Carrier, UnitType.Stealth, UnitType.Stealth, UnitType.Frigate, UnitType.Frigate, UnitType.RadarShip, UnitType.Support);
                    });
                }
                Look(new Vector3(arena.X, 0, arena.Z), Elapsed < 7 ? 190 : 110);
                if (shots == 5 && Elapsed > 3) { shots = 6; Shot("play_large_1"); }
                if (shots == 6 && Elapsed > 6) { shots = 7; Shot("play_large_2"); }
                if (shots == 7 && Elapsed > 11) { shots = 8; Shot("play_large_3"); }
                if (Elapsed > 11) { foreach (UnitView u in Match.Units.Units) { if (u.Type == (int)UnitType.HeavyCarrier) { Look(u.Position, 70); break; } } }
                // The most at one time: they are shot down again soon
                craft = Math.Max(craft, Match.Units.Units.Count(u => u.Type == (int)UnitType.Interceptor || u.Type == (int)UnitType.HeavyFighter));
                if (Elapsed < 15 || craft < 6) { return false; }
                shots = 0;
                return Shot("play_large_4");
            });

            // Playing: orders have to reach the server and come back
            Do("solo match starts", 20, () =>
            {
                if (!Match.Game.IsSpectating) { return Match.Game.IsReady && Match.Units.Units.Count > 3; }
                app.StartMatch(new MatchOptions { PlayerName = "Tester", Opponents = 3, Bases = 24, Difficulty = 1, Seed = 5 });
                return false;
            });
            Do("own units are selected and move", 15, () =>
            {
                if (squad == null)
                {
                    squad = Match.Units.Units.Where(u => u.Owner == Match.Game.Faction).Select(u => new EntityId(u.Id)).ToArray();
                    Match.Selection.Set(squad.Select(s => s.Value));
                    Match.Units.TryGet(squad[0].Value, out UnitView unit);
                    start = unit.Position;
                    Match.Send(Command.Move(squad, squad.Length, new Vec2(start.x * 0.75f, start.z * 0.75f)));
                }
                return Match.Units.TryGet(squad[0].Value, out UnitView now) && Vector3.Distance(now.Position, start) > 40;
            });
            Do("training works", 15, () =>
            {
                BaseView home = Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction));
                Look(HomeBase(), 95);
                if (home.Info.QueueLength == 0 && Elapsed < 0.5) { Match.Send(Command.Train(home.Info.Index, UnitType.Scout)); }
                return Match.Units.Units.Any(u => u.Owner == Match.Game.Faction && !squad.Contains(new EntityId(u.Id)));
            });
            Do("a new ship leaves the station", 6, () =>
            {
                Match.Selection.Clear();
                UnitView fresh = Match.Units.Units.First(u => u.Owner == Match.Game.Faction && u.Age < 100f);
                if (shots < 7) { Match.Camera.FocusOn(Vector3.Lerp(fresh.Position, HomeBase(), 0.3f), true); Match.Camera.SetDistance(75f, true); }
                else { Look(HomeBase(), 95); }
                if (shots < 5 && Elapsed > 0.25) { shots = 5; Shot("play_launch_1"); BaseView home = Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction)); Match.Send(Command.BuildTurret(home.Info.Index, Array.FindIndex(home.Turrets, t => t.State == TurretState.Empty), TurretType.Laser)); }
                if (shots == 5 && Elapsed > 0.8) { shots = 6; Shot("play_launch_2"); }
                if (shots == 6 && Elapsed > 1.5) { shots = 7; Shot("play_launch_3"); }
                return Elapsed > 4 && Shot("play_turret_build");
            });
            Do("own picture", 6, () => { Look(HomeBase(), 190); return Elapsed > 2.5 && Shot("play_home"); });
            Do("a ship grows on the pad", 25, () =>
            {
                BaseView home = Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction));
                if (shots < 20)
                {
                    shots = 20;
                    Match.Selection.Clear();
                    int me = Match.Game.Faction, index = home.Info.Index;
                    app.Host.Post(game =>
                    {
                        game.World.SetResources(me, 5000, 5000);
                        game.World.Submit(me, Command.Train(index, UnitType.Frigate));
                        game.World.Submit(me, Command.UpgradeStructure(index, StructureType.Refinery));
                        game.World.Submit(me, Command.UpgradeStructure(index, StructureType.Radar));
                    });
                }
                var pad = new Vector3(Sim.World.PadDirection.X, 0, Sim.World.PadDirection.Z) * 46;
                Look(HomeBase() + pad * 0.9f, shots < 22 ? 62 : 200);
                if (shots == 20 && home.Info.IsBuilding && home.Info.ProductionProgress > 0.3f) { shots = 21; Shot("play_pad_1"); }
                if (shots == 21 && home.Info.IsBuilding && home.Info.ProductionProgress > 0.75f) { shots = 22; Shot("play_pad_2"); }
                return shots == 22 && Elapsed > 14.5 && Shot("play_structures");
            });
            // A real mouse: a right drag draws a path, a right click makes a diamond that then turns as one
            Do("a drawn path spreads the ships", 40, () =>
            {
                Vector3 home = HomeBase();
                Vec2 middle = new Vec2(home.x * 0.8f, home.z * 0.8f) + new Vec2(home.x > 0 ? -60f : 60f, 0f);
                Look(new Vector3(middle.X, 0, middle.Z), 210);
                if (path == 0)
                {
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
                    mouse.MakeCurrent();
                    int me = Match.Game.Faction;
                    app.Host.Post(game => { squad = new EntityId[15]; for (int i = 0; i < 15; i++) { squad[i] = game.World.SpawnUnit(i % 5 == 4 ? UnitType.Frigate : UnitType.Fighter, me, middle + new Vec2(-70f + i % 5 * 8f, -30f + i / 5 * 8f)); } });
                    path = 1;
                    wait = Elapsed + 1.5;
                }
                if (Elapsed < wait) { return false; }
                if (path == 1) { Match.Selection.Set(squad.Select(s => s.Value)); }
                if (path <= 24)
                {
                    float t = (path - 1) / 23f;
                    Pointer(middle + new Vec2(-75f + 150f * t, 45f * Mathf.Sin(t * Mathf.PI)), true);
                    if (path == 24) { Shot("play_path_1"); }
                    path++;
                    wait = Elapsed + 0.03;
                    return false;
                }
                if (path == 25) { Pointer(middle + new Vec2(75f, 0f), false); path = 26; wait = Elapsed + 1; return false; }
                if (!Rest()) { return false; }
                (float least, float most) = Gaps();
                Debug.Log($"CI: gaps along the path {least:0.0} to {most:0.0}");
                return least > 9f && most < 16f && Shot("play_path_2");
            });
            Do("a diamond turns as one", 40, () =>
            {
                Vector3 home = HomeBase();
                Vec2 middle = new Vec2(home.x * 0.8f, home.z * 0.8f) + new Vec2(home.x > 0 ? -60f : 60f, 0f);
                Look(new Vector3(middle.X, 0, middle.Z), 210);
                if (Elapsed < wait) { return false; }
                switch (path)
                {
                    case 26: Pointer(middle + new Vec2(-40f, 10f), true); path++; wait = Elapsed + 0.2; return false;
                    case 27: Pointer(middle + new Vec2(-40f, 10f), false); path++; wait = Elapsed + 1.5; return false;
                    case 28: if (!Rest()) { return false; } Shot("play_diamond_1"); path++; wait = Elapsed + 0.2; return false;
                    case 29: Pointer(middle + new Vec2(60f, 30f), true); path++; wait = Elapsed + 0.1; return false;
                    case 30: Pointer(middle + new Vec2(60f, 30f), false); path++; wait = Elapsed + 0.9; return false;
                    case 31: Shot("play_diamond_2"); path++; wait = Elapsed + 0.8; return false;
                    case 32: Shot("play_diamond_3"); path++; wait = Elapsed + 0.5; return false;
                    default:
                        if (!Rest()) { return false; }
                        InputSystem.RemoveDevice(mouse);
                        return Shot("play_diamond_4");
                }
            });
            Do("a new ship joins the nearest group", 45, () =>
            {
                Vector3 home = HomeBase();
                Vec2 place = new Vec2(home.x, home.z) + new Vec2(home.x > 0 ? -130f : 130f, home.z > 0 ? -90f : 90f);
                Look(new Vector3(place.X, 0, place.Z), 210);
                if (joined == 0)
                {
                    int me = Match.Game.Faction, index = Match.Game.Bases.First(b => b.IsOwnedBy(me)).Info.Index;
                    uint[] olds = Match.Units.Units.Where(u => u.Owner == me).Select(u => u.Id).ToArray();
                    app.Host.Post(game =>
                    {
                        // The only group near the hangar, and room for the crew of more ships
                        foreach (uint old in olds) { game.World.KillUnit(new EntityId(old)); }
                        crew = new EntityId[6];
                        for (int i = 0; i < 6; i++) { crew[i] = game.World.SpawnUnit(UnitType.Frigate, me, place + new Vec2(i % 3 * 16f, i / 3 * 16f)); }
                        game.World.Submit(me, Command.CancelTraining(index, UnitType.Scout, 999));
                        game.World.Submit(me, Command.CancelTraining(index, UnitType.Frigate, 999));
                        game.World.SetResources(me, 5000, 5000);
                        game.World.Submit(me, Command.Train(index, UnitType.Fighter, 3));
                    });
                    joined = 1;
                }
                if (joined == 1 && Elapsed > 1.5) { Match.Selection.Set(crew.Select(s => s.Value)); Match.Selection.StoreGroup(5); joined = 2; }
                if (joined == 2 && Match.Selection.GroupSize(5) >= 9) { joined = 3; wait = Elapsed + 7; }
                return joined == 3 && Elapsed > wait && Shot("play_join");
            });
            // Lasers have to stay on ships that fly past: pictures a few frames apart
            Do("lasers follow moving ships", 20, () =>
            {
                Vector3 home = HomeBase();
                BaseView target = Match.Game.Bases.Where(b => !b.IsOwnedBy(Match.Game.Faction)).OrderBy(b => (b.Info.Position - new Vec2(home.x, home.z)).Length).First();
                Vec2 at = target.Info.Position;
                if (shots < 25)
                {
                    shots = 25;
                    int me = Match.Game.Faction;
                    app.Host.Post(game =>
                    {
                        var ships = new EntityId[6];
                        for (int i = 0; i < ships.Length; i++) { ships[i] = game.World.SpawnUnit(UnitType.Conqueror, me, at + new Vec2(-90f - i * 14f, 85f + i % 2 * 12f)); }
                        game.World.Submit(me, Command.Move(ships, ships.Length, at + new Vec2(160f, 90f)));
                    });
                }
                Look(new Vector3(at.X, 0, at.Z + 60), 110);
                if (shots < 29 && Elapsed > 2.5f + (shots - 25) * 0.12f) { shots++; Shot("play_laser_" + (shots - 25)); }
                return shots == 29;
            });
            Do("siege of a neutral base", 30, () =>
            {
                Vector3 home = HomeBase();
                BaseView target = Match.Game.Bases.Where(b => !b.IsOwnedBy(Match.Game.Faction)).OrderBy(b => (b.Info.Position - new Vec2(home.x, home.z)).Length).First();
                Vec2 at = target.Info.Position;
                if (shots < 30)
                {
                    shots = 30;
                    int me = Match.Game.Faction;
                    app.Host.Post(game =>
                    {
                        for (int i = 0; i < 18; i++) { game.World.SpawnUnit(i % 3 == 0 ? UnitType.Artillery : i % 3 == 1 ? UnitType.Frigate : UnitType.Fighter, me, at + new Vec2(-110f + i % 6 * 12f, -100f - i / 6 * 12f)); }
                    });
                }
                Look(new Vector3(at.X - 25, 0, at.Z - 30), Elapsed < 7 ? 170 : 100);
                if (shots == 30 && Elapsed > 4) { shots = 31; Shot("play_siege_1"); }
                if (shots == 31 && Elapsed > 6) { shots = 32; Shot("play_siege_2"); }
                return Elapsed > 9 && Shot("play_siege_3");
            });
            Do("an enemy home base can be shot down", 60, () =>
            {
                int me = Match.Game.Faction;
                if (shots < 40)
                {
                    shots = 40;
                    app.Host.Post(game =>
                    {
                        int b = 0;
                        while (!game.World.TryGetBase(World.ServerView, b, out BaseInfo info) || !info.IsHome || info.Owner == me) { b++; }
                        besieged = b;
                        game.World.TryGetBase(World.ServerView, b, out BaseInfo target);
                        for (int s = 0; s < World.TurretSlots; s++) { game.World.RemoveTurret(b, s); }
                        for (int i = 0; i < 150; i++) { game.World.SpawnUnit(i % 4 == 0 ? UnitType.Dreadnought : UnitType.Stealth, me, target.Position + new Vec2(-190f + i % 15 * 18f, -130f - i / 15 * 26f)); }
                    });
                }
                if (besieged < 0) { return false; }
                BaseInfo home = Match.Game.Bases[besieged].Info;
                Look(new Vector3(home.Position.X, 0, home.Position.Z - 25), 190);
                if (shots == 40 && Elapsed > 1.5)
                {
                    shots = 41;
                    Match.Selection.SelectBase(besieged);
                    app.Host.Post(game =>
                    {
                        var all = new EntityId[2048];
                        int count = game.World.GetFactionUnits(me, all);
                        EntityId[] near = all.Take(count).Where(id => game.World.TryGetUnit(me, id, out UnitInfo u) && Vec2.Distance(u.Position, home.Position) < 500f).ToArray();
                        game.World.Submit(me, Command.Attack(near, near.Length, EntityId.ForBase(besieged)));
                    });
                }
                if (shots == 41 && home.HullHp > 0f && home.HullHp < 440000f) { shots = 42; Shot("play_home_1"); }
                if (shots == 42 && home.HullHp > 0f && home.HullHp < 150000f) { shots = 43; Shot("play_home_2"); }
                return shots == 43 && home.IsConquerable && Shot("play_home_3");
            });
            Do("zoomed out", 6, () => { Look(HomeBase(), 900); return Elapsed > 3 && Shot("play_zoomed_out"); });
            Do("bases in the fog show only their kind", 10, () =>
            {
                Vec2 home = Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction)).Info.Position;
                BaseInfo hidden = Match.Game.Bases.Where(b => !b.Info.IsVisible).OrderBy(b => (b.Info.Position - home).Length).First().Info;
                Look(new Vector3(hidden.Position.X, 0f, hidden.Position.Z), 330);
                Match.Selection.SelectBase(hidden.Index);
                return Elapsed > 3 && hidden.Owner == 0 && hidden.Tier == 0 && hidden.Levels == 0 && Shot("play_fog");
            });
            Do("station panel", 6, () => { Match.Selection.SelectBase(Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction)).Info.Index); return Elapsed > 2 && Shot("play_station"); });
            Do("fleet panel", 6, () => { Match.Selection.Set(Match.Units.Units.Where(u => u.Owner == Match.Game.Faction).Select(u => u.Id)); return Elapsed > 2 && Shot("play_fleet"); });
            Do("leaving saves the match", 10, () =>
            {
                if (app.Match != null) { app.Match.Leave(); return false; }
                return app.HasSavedMatch;
            });
            Do("the saved match continues", 15, () =>
            {
                if (app.Match == null) { app.ContinueSavedMatch(); return false; }
                return Match.Game.IsReady && Match.Units.Units.Count(u => u.Owner == Match.Game.Faction) > 0;
            });
        }

        private static int shots;

        private static void Do(string name, double limit, Func<bool> action) => Steps.Add((name, action, limit));

        private static bool Look(Vector3 place, float distance)
        {
            Match.Camera.FocusOn(place);
            Match.Camera.SetDistance(distance);
            return true;
        }

        /// <summary>The point of the map that is farthest from any base.</summary>
        private static Vec2 EmptySpace()
        {
            Vec2 best = default;
            float room = 0;
            float half = Match.Game.Bases.Max(b => Mathf.Max(Mathf.Abs(b.Info.Position.X), Mathf.Abs(b.Info.Position.Z))) * 0.9f;
            for (float x = -half; x <= half; x += half / 20)
            {
                for (float z = -half; z <= half; z += half / 20)
                {
                    var at = new Vec2(x, z);
                    float free = Match.Game.Bases.Min(b => Vec2.Distance(b.Info.Position, at));
                    if (free > room) { room = free; best = at; }
                }
            }
            return best;
        }

        private static void Fleet(Sim.World world, int faction, Vec2 at, Vec2 ahead, params UnitType[] types)
        {
            var side = new Vec2(-ahead.Z, ahead.X);
            for (int i = 0; i < types.Length; i++)
            {
                EntityId ship = world.SpawnUnit(types[i], faction, at + side * ((i % 3 - 1) * 42f) - ahead * (i / 3 * 34f));
                world.Submit(faction, Command.AttackMove(new[] { ship }, 1, at + ahead * 60f + side * ((i % 3 - 1) * 42f)));
            }
        }

        private static int besieged = -1;

        private static Vector3 HomeBase()
        {
            Vec2 p = Match.Game.Bases.First(b => b.IsOwnedBy(Match.Game.Faction)).Info.Position;
            return new Vector3(p.X, 0, p.Z);
        }

        private static Vector3 BiggestBase()
        {
            Vec2 p = Match.Game.Bases.OrderByDescending(b => b.Info.Tier).First().Info.Position;
            return new Vector3(p.X, 0, p.Z);
        }

        /// <summary>Where the most ships of different sides are close together.</summary>
        private static Vector3? Hot()
        {
            IReadOnlyList<UnitView> units = Match.Units.Units;
            float best = 0;
            Vector3? place = null;
            for (int i = 0; i < units.Count; i += 3)
            {
                int own = 0, foreign = 0;
                foreach (UnitView other in units)
                {
                    if ((other.Position - units[i].Position).sqrMagnitude > 75 * 75) { continue; }
                    if (other.Owner == units[i].Owner) { own++; } else { foreign++; }
                }
                float score = Mathf.Min(own, foreign * 2) + (own + foreign) * 0.1f;
                if (foreign > 1 && score > best) { best = score; place = units[i].Position; }
            }
            return best > 1.5f ? place : null;
        }

        private static bool Shot(string name)
        {
            Directory.CreateDirectory("Logs/shots");
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = screen;
            var pixels = new Texture2D(screen.width, screen.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, screen.width, screen.height), 0, 0);
            RenderTexture.active = old;
            File.WriteAllBytes($"Logs/shots/{name}.jpg", pixels.EncodeToJPG(90));
            UnityEngine.Object.Destroy(pixels);
            Debug.Log(Match == null ? "CI: shot " + name : $"CI: shot {name}: {Match.Units.Units.Count} units, {Match.Drawer.DrawnInstances} models in {Match.Drawer.DrawCalls} calls, {Match.Effects.Particles.Count} particles, frame {frameTime / Math.Max(1, frames) * 1000:0.0} ms, worst {worstFrame * 1000:0} ms");
            frames = 0;
            frameTime = worstFrame = 0;
            return true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) { return; }
            try
            {
                if (app == null)
                {
                    app = UnityEngine.Object.FindFirstObjectByType<GameApp>();
                    if (app == null) { return; }
                    screen = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    world = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Steps.Clear();
                    Plan();
                    stepStart = EditorApplication.timeSinceStartup;
                }
                frames++;
                frameTime += Time.unscaledDeltaTime;
                worstFrame = Math.Max(worstFrame, Time.unscaledDeltaTime);
                // The interface draws over the picture of the world later in the frame
                Ui.UiRoot.PreviewTarget = screen;
                Camera view = Match != null && Match.Camera != null ? Match.Camera.GetComponent<Camera>() : app.Scene != null ? app.Scene.Camera : null;
                if (view != null) { view.targetTexture = world; }
                // The editor may tick several times per frame
                bool newFrame = Time.frameCount != lastFrame;
                lastFrame = Time.frameCount;
                if (!newFrame) { return; }

                (string name, Func<bool> action, double limit) = Steps[step];
                bool done = action();
                if (view != null) { Graphics.Blit(world, screen); }
                if (!done && Elapsed < limit) { return; }
                Report(done, name);
                step++;
                stepStart = EditorApplication.timeSinceStartup;
                if (!done || step == Steps.Count) { Finish(); }
            }
            catch (Exception e)
            {
                Report(false, $"{Steps.ElementAtOrDefault(step).Name} threw {e.GetType().Name}: {e.Message} {e.StackTrace?.Split('\n')[0]}");
                Finish();
            }
        }

        private static void Finish()
        {
            foreach (string error in Errors.Take(12)) { Report(false, "error: " + error); }
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
