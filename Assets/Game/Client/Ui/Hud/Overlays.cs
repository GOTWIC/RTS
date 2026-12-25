using System;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>A dimmed screen with one window in the middle.</summary>
    internal abstract class Overlay : VisualElement
    {
        protected readonly VisualElement Window;

        protected Overlay(string classes)
        {
            this.AddClasses("overlay");
            Window = Ui.Panel("window " + classes);
            Add(Window);
            this.Show(false);
        }

        public bool IsOpen => this.IsShown();

        public virtual void Open()
        {
            this.Show(true);
            RemoveFromClassList("overlay--shown");
            schedule.Execute(() => AddToClassList("overlay--shown")).StartingIn(20);
        }

        public virtual void Close()
        {
            RemoveFromClassList("overlay--shown");
            this.Show(false);
        }

        protected static VisualElement Head(string title, Action close) =>
            Ui.Box("window__head").With(Ui.Text(title, "window__title"), Ui.Box("grow"),
                close != null ? UiButton.WithIcon(Icon.Close, "window__close", close) : null);
    }

    internal sealed class PauseMenu : Overlay
    {
        private readonly HudState hud;
        private readonly Label subtitle;
        private readonly VisualElement main, confirm;

        public PauseMenu(HudState hud, Action resume, Action settings, Action help) : base("window--menu")
        {
            this.hud = hud;
            subtitle = Ui.Text("", "window__subtitle");
            main = Ui.Box("menu__list").With(
                Entry(Icon.Play, "Resume", resume, "button--primary"),
                Entry(Icon.Settings, "Settings", settings),
                Entry(Icon.Help, "Controls", help),
                Entry(Icon.Quit, "Leave match", () => Ask(true)));
            confirm = Ui.Box("menu__list").With(
                Ui.Text("", "menu__question"),
                Entry(Icon.Quit, "Leave match", hud.Context.Leave, "button--danger"),
                Entry(Icon.ChevronLeft, "Back", () => Ask(false)));
            Window.With(Head("Menu", null), subtitle, main, confirm);
        }

        private static UiButton Entry(Icon icon, string text, Action act, string classes = null)
        {
            UiButton button = UiButton.WithText(text, "menu__entry " + classes, act);
            button.Insert(0, new IconView(icon));
            return button;
        }

        public override void Open()
        {
            Ask(false);
            subtitle.text = hud.Context.CanPause ? "The match is paused" : "The match keeps running";
            base.Open();
        }

        private void Ask(bool leaving)
        {
            main.Show(!leaving);
            confirm.Show(leaving);
            confirm.Q<Label>(className: "menu__question").text = hud.Context.CanPause
                ? "Leave this match?" : "Leave this match? Your bases stay behind, and you can come back to them.";
        }

        /// <summary>One step back. False when the menu itself should close.</summary>
        public bool Back()
        {
            if (!confirm.IsShown()) { return false; }
            Ask(false);
            return true;
        }
    }

    internal sealed class SettingsWindow : Overlay
    {
        public SettingsWindow(Action close) : base("window--settings")
        {
            Window.With(Head("Settings", close), new SettingsView());
        }
    }

    /// <summary>All controls on one page.</summary>
    internal sealed class HelpWindow : Overlay
    {
        public HelpWindow(Action close) : base("window--help")
        {
            VisualElement left = Ui.Box("help__column"), middle = Ui.Box("help__column"), right = Ui.Box("help__column");
            Group(left, "Select",
                "Click|Select one", "Drag|Select a group", "Double-click|All of that type on screen", "Shift+click|Add or remove",
                "Ctrl+1 to 0|Store a group", "1 to 0|Select a group", "1 1|Go to a group");
            Group(left, "Camera",
                "Arrows|Move", "Middle drag|Move", "Wheel|Zoom", "Insert, Delete|Turn", "Home|Face north", "Space|Go to the last alert");
            Group(middle, "Ships",
                "Right-click|Move, attack, repair or capture", "A|Attack on the way", "M|Move, ignore enemies", "P|Patrol", "H|Hold position",
                "S|Stop", "C|Capture a base", "Shift|Queue orders");
            Group(middle, "Minimap", "Click|Move the camera", "Right-click|Send the selection there");
            string[] train = { "Q", "W", "E", "R", "T", "Y" };
            Group(right, "Base",
                train[0] + "|Scout", train[1] + "|Fighter", train[2] + "|Frigate", train[3] + "|Artillery", train[4] + "|Conqueror", train[5] + "|Support",
                "Shift+key|Fill the queue", "U|Upgrade the station", "Z to N|Upgrade a structure", "Right-click|Set the rally point");
            Group(right, "Interface", "Enter|Chat", "Tab|Switch channel, or player list", "L|Clans", "F1|This page", "Esc|Menu, or cancel");
            Window.With(Head("Controls", close), Ui.Box("help").With(left, middle, right),
                Ui.Text("To take a base: destroy its turrets, then bring a conqueror and keep enemies away until it is done. Home bases can't be taken, and a captured base is protected for five minutes. Point at a ship or turret to see its range.", "help__note"));
        }

        private static void Group(VisualElement column, string title, params string[] rows)
        {
            column.Add(Ui.Text(title, "heading"));
            foreach (string row in rows)
            {
                string[] parts = row.Split('|');
                column.Add(Ui.Box("help__row").With(Ui.Box("help__keys").With(Ui.Text(parts[0], "key")), Ui.Text(parts[1], "help__text")));
            }
            column.Add(Ui.Box("help__gap"));
        }
    }

    internal enum MatchResult { Victory, Defeat, Draw, Over }

    /// <summary>How it ended, with the player's numbers.</summary>
    internal sealed class ResultScreen : Overlay
    {
        private readonly HudState hud;
        private readonly Label title, subtitle;
        private readonly VisualElement table, emblem;
        private readonly IconView icon;
        private readonly Label watch;

        public ResultScreen(HudState hud, Action keepWatching) : base("window--result")
        {
            this.hud = hud;
            icon = new IconView(Icon.Trophy, "result__icon");
            emblem = Ui.Box("result__emblem").With(icon);
            title = Ui.Text("", "result__title");
            subtitle = Ui.Text("", "result__subtitle");
            table = Ui.Box("result__table");
            UiButton stay = UiButton.WithText("Keep watching", "result__button", keepWatching);
            watch = stay.Q<Label>();
            Window.With(
                Ui.Box("result__head").With(emblem, Ui.Box("result__words").With(title, subtitle)),
                table,
                Ui.Box("result__buttons").With(stay, UiButton.WithText("Leave match", "result__button button--primary", hud.Context.Leave)));
        }

        public void Open(MatchResult result, int winner)
        {
            string duration = new TextBuffer().AddClock((int)hud.MatchSeconds).ToString();
            bool good = result == MatchResult.Victory;
            title.text = good ? "Victory" : result == MatchResult.Defeat ? "Defeat" : result == MatchResult.Draw ? "Draw" : "Match over";
            subtitle.text =
                good ? $"Won after {duration}" :
                result == MatchResult.Draw ? $"Nobody was left after {duration}" :
                winner > 0 ? $"{(hud.Game.ClanOf(winner)?.Name ?? hud.NameOf(winner))} won after {duration}" : $"You lost your last base after {duration}";
            icon.Icon = good ? Icon.Trophy : result == MatchResult.Defeat ? Icon.Skull : Icon.Clock;
            EnableInClassList("result--victory", good);
            EnableInClassList("result--defeat", result == MatchResult.Defeat);
            // After an early defeat the match goes on without the player
            watch.text = winner > 0 || good || result == MatchResult.Draw ? "Look around" : "Keep watching";

            table.Clear();
            table.Show(hud.Faction > 0);
            FactionStats s = hud.Game.Economy.Stats;
            table.With(
                Column("Fleet", "Ships built", s.UnitsBuilt, "Ships lost", s.UnitsLost, "Ships destroyed", s.UnitsKilled, "Damage dealt", s.DamageDealt, "Damage taken", s.DamageTaken, "Damage repaired", s.DamageRepaired),
                Ui.Box("divider"),
                Column("Bases", "Bases captured", s.BasesCaptured, "Bases lost", s.BasesLost, "Turrets built", s.TurretsBuilt, "Turrets lost", s.TurretsLost, "Turrets destroyed", s.TurretsDestroyed),
                Ui.Box("divider"),
                Column("Economy", "Metal earned", s.MetalEarned, "Metal spent", s.MetalSpent, "Energy earned", s.EnergyEarned, "Energy spent", s.EnergySpent));
            base.Open();
        }

        private static VisualElement Column(string heading, params object[] pairs)
        {
            VisualElement column = Ui.Box("result__column").With(Ui.Text(heading, "heading"));
            var text = new TextBuffer();
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                long value = (long)Math.Round(Convert.ToDouble(pairs[i + 1]));
                column.Add(Ui.Box("result__row").With(Ui.Text((string)pairs[i], "result__name"), Ui.Text(text.Clear().Add(value).ToString(), "result__value number")));
            }
            return column;
        }
    }
}
