using System;
using System.Linq;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;

namespace Rts.Client.Ui.Editor
{
    // What to show: one method per state of the interface.
    public static partial class Preview
    {
        private sealed class FakeApp : IAppControl
        {
            public string Text;
            public bool Saved = true;
            public MatchOptions Started;
            public string Joined;
            public void StartMatch(MatchOptions options) => Started = options;
            public void Join(string address, ushort port, string playerName) { Joined = address + ":" + port; }
            public bool HasSavedMatch => Saved;
            public void ContinueSavedMatch() { }
            public void Quit() { }
            public string Status => Text;
            public event Action StatusChanged;
            public void Say(string text) { Text = text; StatusChanged?.Invoke(); }
        }

        private static Camera view;
        private static RtsCamera rig;
        private static PreviewMatch match;
        private static GameHud hud;
        private static MainMenu menu;
        private static FakeApp app;

        private static void Setup()
        {
            var holder = new GameObject("Camera");
            view = holder.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.035f, 0.05f, 0.075f);
            rig = holder.AddComponent<RtsCamera>();
            SetSize(1920, 1080);
            hud = new GameObject("Hud").AddComponent<GameHud>();
            menu = new GameObject("Menu").AddComponent<MainMenu>();
            app = new FakeApp();
            GameSettings.InterfaceScale = 1f;
            match = new PreviewMatch(42, 8, 60, "Commander", rig);
            match.Tick(20 * 60 * 9);
            Debug.Log($"CI: match at {match.World.Time:0} s, {match.World.UnitCount} units, own bases {match.Game.Economy.BaseCount}");
        }

        private static void Animate() => match.Update(1f / 30f);

        private static void InMatch()
        {
            menu.Hide();
            match.Paused = false;
            match.PendingOrder = OrderMode.Default;
            match.Selection.Clear();
            hud.Show(match);
        }

        private static void InMenu(MainMenu.Page page = MainMenu.Page.None, string status = null)
        {
            hud.Hide();
            app.Text = status;
            menu.Show(app);
            menu.Open(page);
        }

        private static void AddShots()
        {
            Vec2 home = match.Game.Bases[match.BaseOf(1)].Info.Position;
            void Shot(string name, Action prepare, int wait = 14, int w = 1920, int h = 1080) =>
                shots.Add(new Shot { Name = name, Prepare = prepare, Wait = wait, Width = w, Height = h });

            Shot("menu-home", () => InMenu());
            Shot("menu-solo", () => InMenu(MainMenu.Page.Solo));
            Shot("empty", () => { InMatch(); rig.FocusOn(HudState.ToWorld(home), true); });
            Shot("unit", () =>
            {
                InMatch();
                uint id = match.Spawn(UnitType.Artillery, 1, 1, home + new Vec2(110, 60))[0];
                match.World.SetUnitHp(new EntityId(id), 118);
                match.Tick(6);
                match.Units.Update(1f);
                match.Selection.Set(new[] { id });
                match.PendingOrder = OrderMode.AttackMove;
            });
            Action fleet = () =>
            {
                InMatch();
                var ids = match.Spawn(UnitType.Fighter, 1, 18, home + new Vec2(120, 0)).Concat(match.Spawn(UnitType.Scout, 1, 4, home + new Vec2(120, 90)))
                    .Concat(match.Spawn(UnitType.Frigate, 1, 8, home + new Vec2(180, 0))).Concat(match.Spawn(UnitType.Artillery, 1, 5, home + new Vec2(60, 120)))
                    .Concat(match.Spawn(UnitType.Conqueror, 1, 2, home + new Vec2(60, -120))).Concat(match.Spawn(UnitType.Support, 1, 3, home + new Vec2(160, 120))).ToArray();
                for (int i = 0; i < ids.Length; i++)
                {
                    match.World.TryGetUnit(World.ServerView, new EntityId(ids[i]), out UnitInfo u);
                    match.World.SetUnitHp(new EntityId(ids[i]), u.MaxHp * Mathf.Clamp01(0.15f + (i * 37 % 100) / 85f));
                }
                match.Tick(6);
                match.Units.Update(1f);
                match.Selection.Set(ids);
                for (int g = 1; g < 5; g++) { match.Selection.Set(ids.Skip(g * 7).Take(g * 5)); match.Selection.StoreGroup(g); }
                match.Selection.Set(ids);
            };
            Shot("fleet", fleet);
            Shot("base-busy", () =>
            {
                InMatch();
                match.World.SetResources(1, 3400, 1650);
                int b = match.BaseOf(1);
                for (int s = 0; s < 6; s++) { match.World.RemoveTurret(b, s); }
                match.World.AddTurret(b, 0, TurretType.Laser);
                match.World.AddTurret(b, 1, TurretType.Flak);
                match.World.AddTurret(b, 3, TurretType.Missile);
                match.Selection.SelectBase(b);
                match.Send(Command.BuildTurret(b, 2, TurretType.Missile));
                match.Send(Command.UpgradeBase(b));
                foreach (UnitType t in new[] { UnitType.Frigate, UnitType.Artillery, UnitType.Conqueror }) { match.Send(Command.Train(b, t)); }
                match.Send(Command.SetRally(b, home + new Vec2(200, 0)));
                match.Tick(150);
            });
        }
    }
}
