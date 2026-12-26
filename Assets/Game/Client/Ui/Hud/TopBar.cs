using System;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Resources, limits, match clock and connection along the top edge.</summary>
    internal sealed class TopBar : VisualElement
    {
        private sealed class Resource : VisualElement
        {
            private readonly Label stored, storage, income;
            private readonly Bar bar;
            private int shownStored = -1, shownStorage = -1, shownIncome = int.MinValue, shownState = -1;

            public Resource(Icon icon, string tone)
            {
                this.AddClasses("resource " + tone);
                stored = Ui.Text("", "resource__stored number");
                storage = Ui.Text("", "resource__storage number");
                income = Ui.Text("", "resource__income number");
                bar = new Bar("resource__bar") { Tone = tone };
                this.With(
                    Ui.Box("resource__row").With(new IconView(icon), stored, storage, Ui.Box("grow"), income),
                    bar);
            }

            public void Set(HudState hud, float amount, int capacity, float perSecond)
            {
                TextBuffer text = hud.Text;
                int whole = Mathf.FloorToInt(amount), rate = Mathf.RoundToInt(perSecond * 10f);
                if (whole != shownStored) { shownStored = whole; text.Clear().Add(whole).To(stored); }
                if (capacity != shownStorage) { shownStorage = capacity; text.Clear().Add("/ ").Add(capacity).To(storage); }
                if (rate != shownIncome) { shownIncome = rate; text.Clear().Add(rate < 0 ? "" : "+").AddFixed(rate / 10f, 1).To(income); }
                bar.Value = capacity > 0 ? amount / capacity : 0f;
                int level = capacity > 0 && amount >= capacity - 0.5f ? 2 : amount < 10f ? 1 : 0;
                if (level == shownState) { return; }
                shownState = level;
                EnableInClassList("resource--full", level == 2);
                EnableInClassList("resource--empty", level == 1);
            }
        }

        private readonly HudState hud;
        private readonly Resource metal, energy, voidEnergy;
        private readonly Label population, populationCap, queued, bases, clock, mode, connection;
        private readonly VisualElement populationBox, connectionBox, resources;
        private readonly IconView connectionIcon;
        private readonly UiButton players;
        private readonly Label clanBadge;
        private int shownSeconds = -1, shownPopulation = -1, shownCap = -1, shownQueued = -1, shownBases = -1, shownLink = -1, shownWaiting = -1;
        private int frames;
        private uint lastTick;
        private float lastArrival;

        public TopBar(HudState hud, Action openMenu, Action openHelp, Action togglePlayers, Action toggleClans)
        {
            this.hud = hud;
            this.AddClasses("topbar");

            metal = new Resource(Icon.Metal, "metal");
            metal.Tip(t => FillResource(t, "Metal", hud.Game.Economy.MetalPerSecond, hud.Game.Economy.Metal, hud.Game.Economy.MetalStorage));
            energy = new Resource(Icon.Energy, "energy");
            energy.Tip(t => FillResource(t, "Energy", hud.Game.Economy.EnergyPerSecond, hud.Game.Economy.Energy, hud.Game.Economy.EnergyStorage));

            voidEnergy = new Resource(Icon.VoidEnergy, "void");
            voidEnergy.Tip(t => FillResource(t, "Void energy", hud.Game.Economy.VoidPerSecond, hud.Game.Economy.Void, hud.Game.Economy.VoidStorage));

            population = Ui.Text("", "stat__value number");
            queued = Ui.Text("", "stat__queued number");
            populationCap = Ui.Text("", "stat__cap number");
            populationBox = new VisualElement().AddClasses("stat").With(new IconView(Icon.Population), population, queued, populationCap);
            populationBox.Tip(FillPopulation);

            bases = Ui.Text("", "stat__value number");
            VisualElement basesBox = new VisualElement().AddClasses("stat").With(new IconView(Icon.Station), bases);
            basesBox.Tip("Bases");

            clock = Ui.Text("0:00", "topbar__clock number");
            mode = Ui.Text("", "topbar__mode");
            VisualElement middle = new VisualElement().AddClasses("topbar__middle").With(clock, mode);
            middle.Tip(t => { t.Title = Words.Name(hud.Game.Mode); t.Body = Words.About(hud.Game.Mode); });

            connection = Ui.Text("", "link__word");
            connectionIcon = new IconView(Icon.Warning);
            connectionBox = new VisualElement().AddClasses("link").With(connectionIcon, connection);
            connectionBox.Tip(FillConnection);

            players = UiButton.WithIcon(Icon.Players, "topbar__button", togglePlayers);
            players.Tip("Players", null, "Tab");
            UiButton clans = UiButton.WithIcon(Icon.Clan, "topbar__button", toggleClans);
            clans.Tip("Clans", null, "L");
            clanBadge = Ui.Text("", "badge number");
            clans.Add(clanBadge);
            clanBadge.Show(false);
            UiButton help = UiButton.WithIcon(Icon.Help, "topbar__button", openHelp);
            help.Tip("Controls", null, "F1");
            UiButton menu = UiButton.WithIcon(Icon.Menu, "topbar__button", openMenu);
            menu.Tip("Menu", null, "Esc");

            resources = Ui.Box("topbar__side").With(metal, energy, voidEnergy, populationBox, basesBox);
            this.With(resources, middle, Ui.Box("topbar__side topbar__side--right").With(connectionBox, players, clans, help, menu));
        }

        private int shownLeader;

        public bool PlayersOpen { set => players.On = value; }

        public void Refresh()
        {
            resources.style.visibility = hud.Faction > 0 ? Visibility.Visible : Visibility.Hidden;
            FactionInfo e = hud.Game.Economy;
            TextBuffer text = hud.Text;
            metal.Set(hud, e.Metal, e.MetalStorage, e.MetalPerSecond);
            energy.Set(hud, e.Energy, e.EnergyStorage, e.EnergyPerSecond);
            // Only void bases make and store it
            voidEnergy.Show(e.VoidStorage > 0);
            if (e.VoidStorage > 0) { voidEnergy.Set(hud, e.Void, e.VoidStorage, e.VoidPerSecond); }

            if (e.Population != shownPopulation) { shownPopulation = e.Population; text.Clear().Add(e.Population).To(population); }
            if (e.PopulationQueued != shownQueued)
            {
                shownQueued = e.PopulationQueued;
                queued.Show(shownQueued > 0);
                text.Clear().Add('+').Add(shownQueued).To(queued);
            }
            if (e.PopulationCap != shownCap) { shownCap = e.PopulationCap; text.Clear().Add("/ ").Add(shownCap).To(populationCap); }
            populationBox.EnableInClassList("stat--full", e.PopulationCap > 0 && e.Population + e.PopulationQueued >= e.PopulationCap);
            if (e.BaseCount != shownBases) { shownBases = e.BaseCount; text.Clear().Add(shownBases).To(bases); }

            int seconds = (int)hud.MatchSeconds;
            if (seconds != shownSeconds)
            {
                int leader = hud.Game.GoalLeader;
                if (leader != 0) { mode.text = (leader == hud.Faction ? "You  " : hud.NameOf(leader) + "  ") + hud.Game.GoalSeconds / 60 + ":" + (hud.Game.GoalSeconds % 60).ToString("00"); }
                else if (shownSeconds < 0 || shownLeader != 0) { mode.text = ""; }
                if (leader != shownLeader) { mode.EnableInClassList("topbar__mode--goal", leader != 0); shownLeader = leader; }
                shownSeconds = seconds;
                text.Clear().AddClock(seconds).To(clock);
            }
            int waiting = ClanNews.Waiting(hud.Game);
            if (waiting != shownWaiting)
            {
                shownWaiting = waiting;
                clanBadge.Show(waiting > 0);
                text.Clear().Add(waiting).To(clanBadge);
            }
            RefreshConnection();
        }

        // Snapshots come ten times a second, so silence says more than any ping
        private void RefreshConnection()
        {
            uint tick = hud.Game.Frames.Count > 0 ? hud.Game.Frames[hud.Game.Frames.Count - 1].Tick : 0;
            float now = Time.unscaledTime;
            if (tick != lastTick || frames++ == 0) { lastTick = tick; lastArrival = now; }
            float silence = now - lastArrival;
            int state = hud.Context.Paused ? 1 : silence > 4f ? 3 : silence > 1f ? 2 : 0;
            if (state == 1) { lastArrival = now; }
            if (state == shownLink) { return; }
            shownLink = state;
            connectionBox.Show(state != 0);
            connectionIcon.Icon = state == 1 ? Icon.Pause : Icon.Warning;
            connection.text = state == 1 ? "Paused" : state == 2 ? "Slow" : "Offline";
            connectionBox.EnableInClassList("link--slow", state == 2);
            connectionBox.EnableInClassList("link--lost", state == 3);
        }

        private void FillConnection(Tip t)
        {
            switch (shownLink)
            {
                case 1: t.Title = "Paused"; break;
                case 2: t.Title = "Slow connection"; break;
                case 3: t.Title = "No connection"; break;
            }
        }

        private void FillResource(Tip t, string name, float perSecond, float stored, int storage)
        {
            t.Title = name;
            if (stored >= storage - 0.5f) { t.Problem = "Full"; }
            else if (perSecond > 0f) { t.Body = hud.Text.Clear().Add("Full in ").AddClock(Mathf.CeilToInt((storage - stored) / perSecond)).ToString(); }
        }

        private void FillPopulation(Tip t)
        {
            FactionInfo e = hud.Game.Economy;
            t.Title = "Population";
            if (e.Population + e.PopulationQueued >= e.PopulationCap) { t.Problem = "Full"; }
        }
    }
}
