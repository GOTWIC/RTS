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
        private static PreviewMatch match, current;
        private static GameHud hud;
        private static MainMenu menu;
        private static FakeApp app;

        private static void Setup()
        {
            view = SpaceLighting.CreateCamera(null);
            SpaceLighting.Apply(null);
            rig = view.gameObject.AddComponent<RtsCamera>();
            SetSize(1920, 1080);
            hud = new GameObject("Hud").AddComponent<GameHud>();
            menu = new GameObject("Menu").AddComponent<MainMenu>();
            app = new FakeApp();
            GameSettings.InterfaceScale = 1f;
            match = new PreviewMatch(42, 8, 60, "Commander", rig);
            match.Tick(20 * 60 * 9);
            current = match;
            backdrop = new PreviewScene(match, view);
            new GameObject("Driver").AddComponent<PreviewDriver>().Frame = Animate;
            Debug.Log($"CI: match at {match.World.Time:0} s, {match.World.UnitCount} units, own bases {match.Game.Economy.BaseCount}");
        }

        private static PreviewScene backdrop;

        private static void Animate()
        {
            current.Update(1f / 30f);
            backdrop.Match = current;
            backdrop.Draw();
        }

        private static void InMatch()
        {
            menu.Hide();
            current = match;
            match.Autopilot = true;
            match.Paused = false;
            match.PendingOrder = OrderMode.Default;
            match.Selection.Clear();
            hud.Show(match);
            LookAt(match.BaseOf(1), 230f);
        }

        private static void LookAt(int station, float distance)
        {
            rig.FocusOn(HudState.ToWorld(match.Game.Bases[station].Info.Position), true);
            rig.SetDistance(distance, true);
        }

        private static void InMenu(MainMenu.Page page = MainMenu.Page.None, string status = null)
        {
            hud.Hide();
            app.Text = status;
            menu.Show(app);
            menu.Open(page);
        }

        private static int Take(BaseKind kind)
        {
            for (int i = 0; i < match.Game.Bases.Length; i++)
            {
                if (match.Game.Bases[i].Info.Kind != kind) { continue; }
                match.World.SetBaseOwner(i, 1);
                return i;
            }
            return -1;
        }

        private static void Special(BaseKind kind)
        {
            InMatch();
            int b = Take(kind);
            match.World.SetResources(1, 9000, 4000);
            LookAt(b, kind == BaseKind.Capital ? 420f : 230f);
            match.Selection.SelectBase(b);
            Settle();
        }

        private static uint[] One(UnitType type)
        {
            InMatch();
            int b = Take(BaseKind.Void);
            uint[] ids = match.Spawn(type, 1, 1, match.Game.Bases[b].Info.Position + new Vec2(110, 0));
            LookAt(b, 230f);
            Settle();
            return ids;
        }

        private static void AddShots()
        {
            Vec2 home = match.Game.Bases[match.BaseOf(1)].Info.Position;
            void Shot(string name, Action prepare, int wait = 14, Action then = null) =>
                shots.Add(new Shot { Name = name, Prepare = prepare, Wait = wait, Then = then });

            // Whose base is it?
            for (int i = 0; i < 6; i++) { int whose = i; Shot("style-" + new[] { "own-home", "own", "ally-home", "ally", "enemy-home", "enemy" }[i], () => Style(whose / 2, whose % 2 == 0), 30); }

            // Before a match
            Shot("menu-home", () => InMenu());
            Shot("menu-solo", () => InMenu(MainMenu.Page.Solo));
            Shot("menu-host", () => InMenu(MainMenu.Page.Host));
            Shot("menu-watch", () => InMenu(MainMenu.Page.Watch));
            Shot("menu-join", () => InMenu(MainMenu.Page.Join), 60);
            Shot("menu-join-error", () => InMenu(MainMenu.Page.Join, "Could not connect to play.example.net:7777. The host did not answer. Check the address, and that the match is open."));
            Shot("menu-settings", () => InMenu(MainMenu.Page.Settings));
            Shot("menu-credits", () => InMenu(MainMenu.Page.Credits));

            // Selections
            Shot("empty", () => InMatch());
            Shot("unit", () =>
            {
                InMatch();
                uint id = match.Spawn(UnitType.Frigate, 1, 1, home + new Vec2(60, -30))[0];
                match.World.SetUnitHp(new EntityId(id), 118);
                Settle();
                match.Selection.Set(new[] { id });
                match.PendingOrder = OrderMode.AttackMove;
            });
            Shot("fleet", () => Fleet(home));
            Shot("base-idle", () =>
            {
                InMatch();
                int b = match.BaseOf(1, 1);
                ClearQueue(b);
                match.World.SetResources(1, 45, 12);
                LookAt(b, 230f);
                match.Selection.SelectBase(b);
                Settle();
            });
            Shot("base-busy", () => Busy(home));
            Shot("base-picker", () => Busy(home), then: () => hud.PressSlot(4));
            Shot("base-enemy", () => Visit(match.BaseOf(3)));
            Shot("base-neutral", () => Visit(match.BaseOf(0)));
            // In the fog of war, one of each kind
            for (int i = 0; i < 4; i++)
            {
                var kind = (BaseKind)i;
                Shot("base-unknown" + (i == 0 ? "" : "-" + kind.ToString().ToLowerInvariant()), () =>
                {
                    InMatch();
                    int b = Array.FindIndex(match.Game.Bases, v => !v.Info.IsVisible && v.Info.Kind == kind);
                    if (b >= 0) { LookAt(b, 230f); match.Selection.SelectBase(b); }
                });
            }

            // Special bases and their ships
            foreach (BaseKind kind in new[] { BaseKind.Capital, BaseKind.Void, BaseKind.Support })
            {
                BaseKind k = kind;
                Shot("base-special-" + k.ToString().ToLowerInvariant(), () => Special(k));
                Shot("tip-special-" + k.ToString().ToLowerInvariant(), () => Special(k), then: () => PointTo(Find("order", 6)));
            }
            foreach (UnitType type in new[] { UnitType.Carrier, UnitType.Dreadnought, UnitType.ShieldShip, UnitType.Wormhole })
            {
                UnitType t = type;
                Shot("unit-" + t.ToString().ToLowerInvariant(), () => { match.Selection.Set(One(t)); }, 40);
            }
            Shot("tip-wormhole", () => { match.Selection.Set(One(UnitType.Wormhole)); }, then: () => PointTo(Find("order", 5)));

            // Talking and news
            Shot("chat-open", () => { InMatch(); hud.Chat.Open(); Talk(); });
            Shot("chat-closed", () => { InMatch(); Talk(); });
            Shot("players", () => { InMatch(); hud.PressPlayers(); });
            Shot("alerts", () => { Fleet(home); News(); }, then: () =>
            {
                Vector3 at = HudState.ToWorld(match.Game.Bases[match.BaseOf(1)].Info.Position);
                hud.AlertCards.Add(AlertKind.UnitReady, 1, "Fighter ready", at);
                for (int i = 0; i < 12; i++) { hud.AlertCards.Add(AlertKind.UnitReady, 2, "Frigate ready", at); }
                hud.AlertCards.Add(AlertKind.BaseCaptured, 7, Words.BaseName(7) + " is yours", at);
                hud.AlertCards.Add(AlertKind.BaseLost, 9, Words.BaseName(9) + " was taken by Old Man Tarkin Reyes", at);
                hud.AlertCards.Add(AlertKind.BaseAttacked, 11, Words.BaseName(11) + " is under attack", at);
            });
            Shot("tip-train", () => { Busy(home); }, then: () => PointTo(Find("order", 3)));
            Shot("tip-structure", () => { Busy(home); }, then: () => PointTo(Find("structure", 3)));
            Shot("tip-turret", () => { Busy(home); }, then: () => PointTo(Find("slot", 1)));
            Shot("tip-bar", () => InMatch(), then: () => PointTo(Find("resource")));

            // Windows
            Shot("pause", () => { InMatch(); hud.PressMenu(); });
            Shot("settings", () => { InMatch(); hud.SettingsScreen.Open(); });
            Shot("help", () => { InMatch(); hud.HelpScreen.Open(); });

            // Clans
            Shot("clan-invited", () => { InMatch(); Clans(false); hud.ClanScreen.Open(); });
            Shot("clan-refused", () => { InMatch(); Clans(false); hud.ClanScreen.Open(); }, then: () => match.Game.SendClan(ClanAction.Create, 0, "Northwind", "NW"));
            Shot("clan-leader", () => { InMatch(); Clans(true); hud.ClanScreen.Open(); });
            Shot("clan-names", () => { InMatch(); Clans(true); hud.PressPlayers(); Talk(); });

            // Watching
            Shot("watching", () => { Watch(); LookAt(match.BaseOf(3), 260f); spectator.Selection.SelectBase(match.BaseOf(3)); });

            // The end
            Shot("victory", () => { InMatch(); hud.End(1, MatchResult.Victory); });
            Shot("defeat", () => { InMatch(); hud.End(4, MatchResult.Defeat); });

            // The same at other sizes
            foreach ((int w, int h) in new[] { (1280, 720), (2560, 1440), (3440, 1440), (3840, 2160) })
            {
                foreach (string name in new[] { "menu-solo", "menu-settings", "fleet", "base-busy", "base-picker", "chat-open", "alerts", "settings", "help", "clan-leader", "clan-invited", "victory", "watching" })
                {
                    Shot original = shots.Find(s => s.Name == name && s.Width == 1920);
                    shots.Add(new Shot { Name = name, Width = w, Height = h, Wait = original.Wait, Prepare = original.Prepare, Then = original.Then });
                }
            }
            foreach (string name in new[] { "fleet", "base-picker", "chat-open", "help", "clan-leader" })
            {
                Shot original = shots.Find(s => s.Name == name && s.Width == 1920);
                shots.Add(new Shot { Name = name + "-large", Wait = original.Wait, Prepare = () => { GameSettings.InterfaceScale = 1.3f; original.Prepare(); }, Then = original.Then });
            }
        }

        private static void Settle()
        {
            match.Tick(6);
            match.Units.Update(1f);
        }

        private static void Fleet(Vec2 home)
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
            rig.FocusOn(HudState.ToWorld(home + new Vec2(130, 20)), true);
            Settle();
            for (int g = 1; g < 5; g++) { match.Selection.Set(ids.Skip(g * 7).Take(g * 5)); match.Selection.StoreGroup(g); }
            match.Selection.Set(ids);
        }

        private static void ClearQueue(int b)
        {
            BaseView view = match.Game.Bases[b];
            for (int i = 0; i < view.Info.QueueTypes; i++) { match.Send(Command.CancelTraining(b, view.Queue[i].Type, World.MaxQueued)); }
            if (view.Info.IsUpgrading) { match.Send(Command.CancelUpgrade(b)); }
            for (int s = 0; s < World.StructureCount; s++) { if (view.Info.IsUpgradingStructure((StructureType)s)) { match.Send(Command.CancelStructure(b, (StructureType)s)); } }
            for (int s = 0; s < 6; s++) { if (view.Turrets[s].State == TurretState.Building) { match.Send(Command.CancelTurret(b, s)); } }
            match.Tick(2);
        }

        private static void Busy(Vec2 home)
        {
            InMatch();
            int b = match.BaseOf(1);
            // Earlier screens left more ships than a player can have
            match.Trim(1, 40);
            match.Autopilot = false;
            ClearQueue(b);
            match.World.SetResources(1, 3400, 1650);
            for (int s = 0; s < 6; s++) { match.World.RemoveTurret(b, s, true); }
            match.World.AddTurret(b, 0, TurretType.Laser);
            match.World.AddTurret(b, 1, TurretType.Flak);
            match.World.AddTurret(b, 3, TurretType.Missile);
            match.Selection.SelectBase(b);
            match.Send(Command.BuildTurret(b, 2, TurretType.Missile));
            match.World.AddTurret(b, 4, TurretType.Flak);
            match.World.RemoveTurret(b, 4);
            if (match.Game.Bases[b].Info.Tier < 3) { match.Send(Command.UpgradeBase(b)); }
            match.Send(Command.UpgradeStructure(b, StructureType.Refinery));
            match.Send(Command.UpgradeStructure(b, StructureType.Radar));
            foreach (UnitType t in new[] { UnitType.Frigate, UnitType.Artillery, UnitType.Conqueror, UnitType.Fighter }) { match.Send(Command.Train(b, t, 3 + (int)t * 7 % 24)); }
            match.Send(Command.SetRally(b, home + new Vec2(70, 40)));
            match.Tick(90);
        }

        private static void Visit(int b)
        {
            InMatch();
            // Sturdy enough to still be there when the picture is taken
            match.Spawn(UnitType.Frigate, 1, 3, match.Game.Bases[b].Info.Position + new Vec2(110, 80));
            Settle();
            LookAt(b, 230f);
            match.Selection.SelectBase(b);
        }

        private static void Talk()
        {
            match.Server.Say(2, ChatChannel.All, "Good luck everyone.");
            match.Server.Say(5, ChatChannel.All, "Whoever takes the two bases in the middle first will have a hard time holding them, there is no cover at all and everyone can reach them within a minute.");
            match.Server.SystemMessage("The match is saved every five minutes");
            match.Server.Say(3, ChatChannel.Private, "Leave my northern base alone and I'll leave yours alone. Deal?", 1);
            match.Server.Say(4, ChatChannel.All, "<b>bold?</b> <color=red>no</color> \\n just text");
            match.Server.Say(6, ChatChannel.All, "Удачи всем! 頑張って");
            match.Server.Say(1, ChatChannel.All, "Deal, until the others are gone.");
            Settle();
        }

        private static void News()
        {
            int own = match.BaseOf(1, 1);
            for (int s = 0; s < 6; s++) { match.World.RemoveTurret(own, s); }
            match.World.SetBaseOwner(match.BaseOf(0), 1);
            match.World.SetBaseOwner(match.BaseOf(1, 2), 4);
            match.Tick(20 * 25);
            match.Units.Update(1f);
        }

        private static void Clans(bool lead)
        {
            ServerGame server = match.Server;
            for (int f = 1; f <= 8; f++) { server.Apply(f, ClanAction.Leave); }
            // Leaving costs a minute before the next clan
            match.Tick(20 * 61);
            server.Apply(2, ClanAction.Create, 0, "Northwind Trading Company", "NTC");
            if (match.Server.Apply(2, ClanAction.Create, 0, "Northwind", "NW") == ClanResult.Done) { server.Apply(3, ClanAction.Join, match.Game.Clans.Count + 1); }
            server.Apply(5, ClanAction.Create, 0, "The long way home, slowly", "LWH");
            server.Apply(5, ClanAction.Create, 0, "The long way home", "LWH");
            server.Apply(5, ClanAction.SetOpen, 0);
            if (lead)
            {
                server.Apply(1, ClanAction.Create, 0, "Iron Harbour", "IRON");
                server.Apply(1, ClanAction.SetOpen, 0);
                match.Tick(2);
                int mine = match.Game.MyClan.Id;
                server.Apply(1, ClanAction.Invite, 4);
                server.Apply(4, ClanAction.Join, mine);
                server.Apply(6, ClanAction.Join, mine);
                server.Apply(7, ClanAction.Join, mine);
            }
            else { server.Apply(5, ClanAction.Invite, 1); }
            Settle();
        }

        private static void Watch()
        {
            InMatch();
            hud.Hide();
            spectator ??= new PreviewMatch(match, rig);
            spectator.Tick(4);
            current = spectator;
            hud.Show(spectator);
        }

        private static PreviewMatch spectator;

        /// <param name="whose">0 the player, 1 an ally, 2 an enemy.</param>
        private static void Style(int whose, bool home)
        {
            InMatch();
            if (match.Game.MyClan == null) { Clans(true); }
            int faction = whose == 0 ? 1 : 0;
            for (int f = 2; f <= 8 && faction == 0; f++) { if (match.Game.AreAllied(f, 1) == (whose == 1)) { faction = f; } }
            int found = -1;
            for (int i = 0; i < match.Game.Bases.Length && found < 0; i++)
            {
                match.World.TryGetBase(World.ServerView, i, out BaseInfo info);
                if (info.Kind == BaseKind.Standard && (home ? info.IsHome && info.Owner == faction : info.Owner == 0)) { found = i; }
            }
            if (found < 0) { throw new InvalidOperationException("no base for faction " + faction); }
            if (!home) { match.World.SetBaseOwner(found, faction); }
            match.Autopilot = false;
            match.Spawn(UnitType.Scout, 1, 1, match.Game.Bases[found].Info.Position + new Vec2(0f, 150f));
            Settle();
            LookAt(found, 300f);
        }
    }
}
