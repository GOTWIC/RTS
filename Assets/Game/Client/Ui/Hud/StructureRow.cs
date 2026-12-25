using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>The structures of an own base: what each one is, how far it has grown, and what the next level costs.</summary>
    internal sealed class StructureRow : VisualElement
    {
        private enum State { Unknown, CanGrow, Growing, NeedsTier, Complete }

        private sealed class Tile : UiButton
        {
            public readonly StructureType Type;
            private readonly PictureView picture = new PictureView("structure__picture");
            private readonly VisualElement pips = Ui.Box("structure__pips");
            private readonly Label metal = Ui.Text("", "order__metal number"), energy = Ui.Text("", "order__energy number"), note = Ui.Text("", "structure__note number");
            private readonly VisualElement cost;
            private readonly Bar bar = new Bar("order__bar");
            private State state;
            private int level = -1, seconds = -1, afford = -1, tier = -1;

            public Tile(StructureType type, string name, string key, int levels) : base("structure")
            {
                Type = type;
                for (int i = 0; i < levels; i++) { pips.Add(Ui.Box("structure__pip")); }
                cost = Ui.Box("structure__cost").With(metal, energy);
                this.With(picture, Ui.Box("structure__shade"), Ui.Text(name, "structure__name"), Ui.Text(key, "structure__key"), pips, cost, note, bar);
            }

            public void Set(HudState hud, BaseView view)
            {
                BaseInfo info = view.Info;
                int now = info.LevelOf(Type);
                StructureLevelDef def = hud.Data.Level(Type, now);
                State next = info.IsUpgradingStructure(Type) ? State.Growing : now >= hud.Data.Structures[(int)Type].Levels.Length ? State.Complete :
                    now >= hud.Data.LevelLimit(Type, info.Tier) ? State.NeedsTier : State.CanGrow;
                // Until it stands, the picture shows what it would become
                picture.Set(hud.Pictures.Structure(Type, Mathf.Max(1, now), info.Owner), Icons.Of(Type));
                if (now != level)
                {
                    level = now;
                    EnableInClassList("structure--missing", now == 0);
                    for (int i = 0; i < pips.childCount; i++) { pips[i].EnableInClassList("structure__pip--on", i < now); }
                    hud.Text.Clear().Add(def.UpgradeCost.Metal).To(metal);
                    hud.Text.Clear().Add(def.UpgradeCost.Energy).To(energy);
                    seconds = afford = -1;
                }
                if (next != state || tier != info.Tier)
                {
                    state = next;
                    tier = info.Tier;
                    seconds = -1;
                    cost.Show(state == State.CanGrow);
                    note.Show(state != State.CanGrow);
                    bar.Show(state == State.Growing);
                    On = state == State.Growing;
                    for (int i = 0; i < pips.childCount; i++) { pips[i].EnableInClassList("structure__pip--next", state == State.Growing && i == level); }
                    if (state == State.Complete) { note.text = "Complete"; }
                    if (state == State.NeedsTier) { hud.Text.Clear().Add("Tier ").Add(info.Tier + 1).To(note); }
                }
                if (state == State.Growing)
                {
                    float share = info.StructureProgress[Type];
                    bar.Value = share;
                    int left = Mathf.CeilToInt(def.UpgradeTime * (1f - share));
                    if (left != seconds) { seconds = left; hud.Text.Clear().AddClock(left).To(note); }
                }
                bool metalOk = hud.Game.Economy.Metal >= def.UpgradeCost.Metal, energyOk = hud.Game.Economy.Energy >= def.UpgradeCost.Energy;
                Blocked = state == State.NeedsTier || state == State.Complete || state == State.CanGrow && !(metalOk && energyOk);
                int can = (metalOk ? 1 : 0) + (energyOk ? 2 : 0);
                if (can == afford) { return; }
                afford = can;
                metal.EnableInClassList("structure__short", !metalOk);
                energy.EnableInClassList("structure__short", !energyOk);
            }
        }

        // Next to each other on the keyboard, in the order of the tiles
        private static readonly Key[] Keys = { Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N };

        private readonly HudState hud;
        private readonly Tile[] tiles;
        private BaseView view;

        public StructureRow(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("structures");
            tiles = new Tile[hud.Data.Structures.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                var type = (StructureType)i;
                Tile tile = tiles[i] = new Tile(type, Words.Name(type), i < Keys.Length ? CommandCard.KeyName(Keys[i]) : "", hud.Data.Structures[i].Levels.Length);
                tile.Clicked += c => Click(type, c.Right);
                tile.Tip(t => Fill(t, type));
                Add(tile);
            }
        }

        public void Refresh(BaseView shown)
        {
            view = shown;
            foreach (Tile tile in tiles) { tile.Set(hud, shown); }
        }

        public void HandleKeys(Keyboard keys)
        {
            for (int i = 0; i < tiles.Length && i < Keys.Length; i++) { if (keys[Keys[i]].wasPressedThisFrame) { tiles[i].Press(); } }
        }

        internal void Press(StructureType type) => Click(type, false);

        // A click starts the next level. Only a right click stops it, so nobody loses minutes of work by accident
        private void Click(StructureType type, bool right)
        {
            if (view == null || !hud.OwnsSelectedBase(out BaseView own)) { return; }
            if (own.Info.IsUpgradingStructure(type))
            {
                if (right) { hud.Context.Send(Command.CancelStructure(own.Info.Index, type)); }
                return;
            }
            if (right) { return; }
            string problem = hud.WhyNotUpgrade(own, type);
            if (problem != null) { hud.Refuse(problem); return; }
            hud.Context.Send(Command.UpgradeStructure(own.Info.Index, type));
        }

        private void Fill(Tip t, StructureType type)
        {
            if (view == null) { return; }
            int level = view.Info.LevelOf(type), top = hud.Data.Structures[(int)type].Levels.Length;
            StructureLevelDef now = hud.Data.Level(type, level);
            string name = hud.Data.Structures[(int)type].Name;
            t.Title = level == 0 ? name : name + ", level " + level;
            t.Key = (int)type < Keys.Length ? CommandCard.KeyName(Keys[(int)type]) : null;
            string body = Words.About(type);
            if (level > 0) { body += "\nNow: " + Words.Effect(type, now, hud.TierOf(view)) + "."; }
            if (level < top)
            {
                body += (level == 0 ? "\nLevel 1: " : "\nNext: ") + Words.Effect(type, hud.Data.Level(type, level + 1), hud.TierOf(view)) + ".";
                if (view.Info.IsUpgradingStructure(type)) { body += "\nRight-click to cancel and get the full cost back."; }
                else
                {
                    t.HasCost = true;
                    t.Cost = now.UpgradeCost;
                    t.Seconds = now.UpgradeTime;
                    t.Problem = hud.WhyNotUpgrade(view, type);
                }
            }
            t.Body = body;
        }
    }

    /// <summary>The same at a glance for a base of someone else: symbols and levels.</summary>
    internal sealed class StructureLevels : VisualElement
    {
        private readonly Label[] numbers;
        private readonly VisualElement[] cells;
        private uint shown = uint.MaxValue;

        public StructureLevels(HudState hud)
        {
            this.AddClasses("levels");
            numbers = new Label[hud.Data.Structures.Length];
            cells = new VisualElement[numbers.Length];
            for (int i = 0; i < numbers.Length; i++)
            {
                var type = (StructureType)i;
                numbers[i] = Ui.Text("", "levels__number number");
                cells[i] = new VisualElement().AddClasses("levels__cell").With(new IconView(Icons.Of(type), "levels__icon"), numbers[i]);
                cells[i].Tip(t => { t.Title = hud.Data.Structures[(int)type].Name; t.Body = Words.About(type); });
                Add(cells[i]);
            }
        }

        public void Set(in BaseInfo info)
        {
            if (info.Levels == shown) { return; }
            shown = info.Levels;
            for (int i = 0; i < numbers.Length; i++)
            {
                int level = info.LevelOf((StructureType)i);
                numbers[i].text = level == 0 ? "-" : level.ToString();
                cells[i].EnableInClassList("levels__cell--missing", level == 0);
            }
        }
    }
}
