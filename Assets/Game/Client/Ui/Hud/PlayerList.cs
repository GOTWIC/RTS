using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Everyone in the match, folded away until asked for.</summary>
    internal sealed class PlayerList : VisualElement
    {
        private sealed class Row : VisualElement
        {
            public readonly RelationMark Mark = new RelationMark();
            public readonly Label Name = Ui.Text("", "players__name"), Note = Ui.Text("", "players__note"), Bases = Ui.Text("", "players__bases number");
            public int Faction = -1, ShownBases = -1;
            public PlayerInfo Info;

            public Row()
            {
                AddToClassList("players__row");
                this.With(Mark, Name, Note, Bases);
            }
        }

        private readonly HudState hud;
        private readonly ScrollView list;
        private readonly Label count;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<PlayerInfo> order = new List<PlayerInfo>();
        private readonly Dictionary<int, int> bases = new Dictionary<int, int>();
        private bool playersDirty = true, basesDirty = true;
        private float next;

        public bool IsOpen => this.IsShown();

        public PlayerList(HudState hud, Action<int> whisper, Action close)
        {
            this.hud = hud;
            this.AddClasses("panel players");
            count = Ui.Text("", "players__count number");
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("players__list");
            UiButton fold = UiButton.WithIcon(Icon.Close, "players__close", close);
            this.With(Ui.Box("players__head").With(Ui.Text("Players", "heading"), count, Ui.Box("grow"), fold), list);
            Whisper = whisper;
            hud.Game.PlayersChanged += OnPlayers;
            hud.Game.BaseChanged += OnBase;
            this.Show(false);
        }

        private Action<int> Whisper { get; }

        public void Dispose()
        {
            hud.Game.PlayersChanged -= OnPlayers;
            hud.Game.BaseChanged -= OnBase;
        }

        private void OnPlayers() => playersDirty = true;
        private void OnBase(int index) => basesDirty = true;

        public void SetOpen(bool open)
        {
            this.Show(open);
            next = 0f;
        }

        public void Refresh()
        {
            if (!IsOpen || (!playersDirty && !basesDirty) || Time.unscaledTime < next) { return; }
            next = Time.unscaledTime + 0.5f;
            if (basesDirty) { CountBases(); }
            if (playersDirty) { ShowPlayers(); }
            playersDirty = basesDirty = false;
            foreach (Row row in rows)
            {
                if (row.Faction < 0) { continue; }
                bases.TryGetValue(row.Faction, out int n);
                if (n == row.ShownBases) { continue; }
                row.ShownBases = n;
                // Unknown is not the same as none
                if (n == 0 && row.Faction != hud.Faction && row.Info.State == FactionState.Alive) { row.Bases.text = "?"; }
                else { hud.Text.Clear().Add(n).To(row.Bases); }
            }
        }

        private void CountBases()
        {
            bases.Clear();
            foreach (BaseView view in hud.Bases)
            {
                if (!view.Info.IsExplored || view.Info.Owner == 0) { continue; }
                bases.TryGetValue(view.Info.Owner, out int n);
                bases[view.Info.Owner] = n + 1;
            }
        }

        // You first, then allies, then the rest; players who are out sink to the bottom
        private int Compare(PlayerInfo a, PlayerInfo b)
        {
            int byRank = Rank(a).CompareTo(Rank(b));
            return byRank != 0 ? byRank : a.Faction.CompareTo(b.Faction);
        }

        private int Rank(PlayerInfo p)
        {
            Relation side = hud.RelationTo(p.Faction);
            return (p.State == FactionState.Eliminated ? 10 : 0) + (side == Relation.Own ? 0 : side == Relation.Ally ? 1 : 2);
        }

        private void ShowPlayers()
        {
            order.Clear();
            int alive = 0;
            foreach (PlayerInfo p in hud.Game.Players.Values)
            {
                if (p.State == FactionState.Unused) { continue; }
                order.Add(p);
                if (p.State == FactionState.Alive) { alive++; }
            }
            order.Sort(Compare);
            hud.Text.Clear().Add(alive).Add(" of ").Add(order.Count).Add(" left").To(count);

            while (rows.Count < order.Count)
            {
                var row = new Row();
                row.Tip(t => FillTip(t, row));
                row.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0 && row.Faction != hud.Faction) { UiSounds.Play(UiSound.Click); Whisper(row.Faction); } });
                rows.Add(row);
                list.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                row.Show(i < order.Count);
                if (i >= order.Count) { row.Faction = -1; continue; }
                PlayerInfo p = order[i];
                row.Faction = p.Faction;
                row.Info = p;
                row.ShownBases = -1;
                Relation side = hud.RelationTo(p.Faction);
                row.Mark.Set(side, hud.ColorOf(p.Faction));
                row.Name.text = hud.NameOf(p.Faction);
                row.Note.text = p.State == FactionState.Eliminated ? "Out" : side == Relation.Own ? "You" : side == Relation.Ally ? "Ally" :
                    p.Controller == FactionController.Ai ? "AI" : p.Connected ? "" : "Away";
                row.EnableInClassList("players__row--out", p.State == FactionState.Eliminated);
                row.EnableInClassList("players__row--own", side == Relation.Own);
            }
        }

        private void FillTip(Tip t, Row row)
        {
            if (row.Faction < 0) { return; }
            PlayerInfo p = row.Info;
            t.Title = hud.NameOf(p.Faction);
            string who = p.Controller == FactionController.Ai ? "Played by an AI. " : p.Connected ? "" : "Not connected. ";
            string side = p.Alliance != 0 ? "In alliance " + p.Alliance + ". " : "No alliance. ";
            string known = p.Faction == hud.Faction ? "" : "The number counts the bases you know of. Click to write to them.";
            t.Body = (p.State == FactionState.Eliminated ? "Out of the match. " : "") + who + side + known;
        }
    }
}
