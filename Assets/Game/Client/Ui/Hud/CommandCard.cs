using System;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>The order buttons in the corner: ship orders, or what a base can build.</summary>
    internal sealed class CommandCard : VisualElement
    {
        private sealed class OrderButton : UiButton
        {
            private readonly Label key;
            private readonly PictureView picture;
            private readonly Label metal, energy;
            private readonly Label number;
            private int state = -1, shownNumber;

            public OrderButton(Icon icon, string hotkey, Cost? cost = null, bool pictured = false) : base("order")
            {
                key = Ui.Text(hotkey, "order__key");
                if (pictured) { picture = new PictureView("order__picture", "order__icon"); this.With(picture, Ui.Box("order__shade")); } else { Add(new IconView(icon, "order__icon")); }
                Add(key);
                if (pictured) { Add(number = Ui.Text("", "order__number number")); }
                if (cost == null) { return; }
                metal = Ui.Text(cost.Value.Metal.ToString(), "order__metal number");
                energy = Ui.Text(cost.Value.Energy.ToString(), "order__energy number");
                AddToClassList("order--priced");
                Add(Ui.Box("order__cost").With(metal, cost.Value.Energy > 0 ? energy : null));
            }

            /// <summary>For a price that changes. Without one there is nothing to pay.</summary>
            public void Price(Cost? cost)
            {
                bool priced = cost != null;
                this.Q(className: "order__cost").Show(priced);
                if (!priced) { return; }
                metal.text = cost.Value.Metal.ToString();
                energy.text = cost.Value.Energy.ToString();
            }

            public void Show(RenderTexture shown, Icon otherwise) => picture.Set(shown, otherwise);

            /// <summary>How many of them are on order.</summary>
            public void Number(HudState hud, int value)
            {
                if (value == shownNumber) { return; }
                shownNumber = value;
                hud.Text.Clear();
                if (value > 0) { hud.Text.Add(value); }
                hud.Text.To(number);
            }

            /// <summary>Marks which half of the price is the problem.</summary>
            public void Afford(bool metalOk, bool energyOk, bool blocked)
            {
                int next = (metalOk ? 1 : 0) + (energyOk ? 2 : 0) + (blocked ? 4 : 0);
                if (next == state) { return; }
                state = next;
                Blocked = blocked;
                metal?.EnableInClassList("order__short", !metalOk);
                energy?.EnableInClassList("order__short", !energyOk);
            }
        }

        // One row of the keyboard for the ships of every base, the next one for those of a special base
        private static readonly Key[] TrainKeys = { Key.Q, Key.W, Key.E, Key.R, Key.T }, SpecialKeys = { Key.A, Key.S, Key.D, Key.F, Key.G };

        private readonly HudState hud;
        private readonly VisualElement orders, builder;
        private readonly OrderButton move, attack, patrol, stop, hold, capture, wormhole, upgrade, rally, clearRally;
        private readonly OrderButton[] train;
        private readonly Key[] trainKeys;
        private readonly Bar wormholeBar = new Bar("order__bar");
        private readonly Bar upgradeBar = new Bar("order__bar");
        private int shownUpgrade = -1;

        public CommandCard(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("panel commands tipabove");

            move = Mode(Icon.Move, "Move", Key.M, OrderMode.Move);
            attack = Mode(Icon.AttackMove, "Attack", Key.A, OrderMode.AttackMove);
            patrol = Mode(Icon.Patrol, "Patrol", Key.P, OrderMode.Patrol);
            stop = Order(Icon.Stop, "Stop", Key.S, () => hud.Context.StopSelected());
            hold = Order(Icon.Hold, "Hold", Key.H, () => hud.Context.HoldSelected());
            capture = Mode(Icon.Capture, "Capture", Key.C, OrderMode.Capture);
            wormhole = Order(Icon.Wormhole, "Wormhole", Key.W, () => Toggle(OrderMode.Wormhole));
            wormhole.name = "wormhole";
            wormhole.Add(wormholeBar);
            wormhole.Tip(FillWormhole);
            orders = Ui.Box("commands__grid").With(move, attack, patrol, stop, hold, capture, wormhole);

            builder = Ui.Box("commands__grid commands__grid--wide");
            train = new OrderButton[hud.Data.Units.Length];
            trainKeys = new Key[train.Length];
            var places = new int[World.BaseKindCount];
            for (int i = 0; i < train.Length; i++)
            {
                var type = (UnitType)i;
                UnitDef unit = hud.Data.Units[i];
                if (unit.IsCraft) { continue; }
                Key[] row = unit.BuiltAt == BaseKind.Standard ? TrainKeys : SpecialKeys;
                int place = places[(int)unit.BuiltAt]++;
                Key key = trainKeys[i] = place < row.Length ? row[place] : Key.None;
                train[i] = new OrderButton(Icons.Of(type), key != Key.None ? KeyName(key) : "", unit.Cost, true);
                train[i].Clicked += c =>
                {
                    if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
                    if (c.Right) { hud.CancelTraining(view, type, c.Amount); } else { hud.Train(view, type, c.Amount); }
                };
                train[i].Tip(t =>
                {
                    t.Title = unit.Name;
                    t.Key = key != Key.None ? KeyName(key) : null;
                    t.HasCost = true;
                    t.Cost = unit.Cost;
                    t.Population = unit.Population;
                    t.Body = Words.About(type);
                    if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
                    t.Seconds = unit.BuildTime / hud.BuildSpeedOf(view);
                    t.Problem = hud.WhyNotTrain(view, type);
                });
                builder.Add(train[i]);
            }

            upgrade = new OrderButton(Icon.Upgrade, KeyName(Key.U), hud.Data.BaseTiers[0].UpgradeCost) { name = "upgrade" };
            upgrade.Add(upgradeBar);
            upgrade.Clicked += c =>
            {
                if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
                if (c.Right) { hud.CancelUpgrade(view); } else { hud.Upgrade(view); }
            };
            upgrade.Tip(FillUpgrade);
            rally = new OrderButton(Icon.Rally, "") { name = "rally" };
            rally.Clicked += c => { if (!c.Right) { Toggle(OrderMode.Rally); } };
            rally.Tip("Rally point");
            clearRally = new OrderButton(Icon.ClearRally, "");
            clearRally.Clicked += c => { if (!c.Right && hud.OwnsSelectedBase(out BaseView view) && view.Info.HasRally) { hud.Context.Send(Command.ClearRally(view.Info.Index)); } };
            clearRally.Tip("Clear rally point");
            builder.With(upgrade, rally, clearRally);
            this.With(orders, builder);
        }

        /// <summary>The letter printed on the key, whatever the keyboard layout.</summary>
        public static string KeyName(Key key)
        {
            string name = Keyboard.current != null ? Keyboard.current[key].displayName : null;
            return string.IsNullOrEmpty(name) ? key.ToString() : name.Length == 1 ? name.ToUpperInvariant() : name;
        }

        private OrderButton Order(Icon icon, string name, Key key, Action act)
        {
            var button = new OrderButton(icon, KeyName(key));
            button.Clicked += c => { if (!c.Right) { act(); } };
            button.Tip(name, null, KeyName(key));
            return button;
        }

        private OrderButton Mode(Icon icon, string name, Key key, OrderMode mode) => Order(icon, name, key, () => Toggle(mode));

        private void Toggle(OrderMode mode) =>
            hud.Context.PendingOrder = hud.Context.PendingOrder == mode ? OrderMode.Default : mode;

        public void Refresh()
        {
            bool own = hud.OwnsSelectedBase(out BaseView view);
            bool units = hud.IsPlaying && hud.Selection.BaseIndex < 0 && hud.Selection.Units.Count > 0;
            style.visibility = own || units ? Visibility.Visible : Visibility.Hidden;
            orders.Show(units);
            builder.Show(own);
            if (units)
            {
                capture.Show(hud.SelectionCanCapture());
                bool opens = hud.SelectionOpensWormholes(out float ready);
                wormhole.Show(opens);
                if (opens)
                {
                    wormhole.Blocked = hud.WhyNotWormhole(ready) != null;
                    wormholeBar.Show(ready < 1f);
                    wormholeBar.Value = ready;
                }
            }
            RefreshModes();
            if (!own) { return; }

            FactionInfo e = hud.Game.Economy;
            for (int i = 0; i < train.Length; i++)
            {
                if (train[i] == null) { continue; }
                bool here = hud.Data.CanBuild(view.Info.Kind, (UnitType)i);
                train[i].Show(here);
                if (!here) { continue; }
                train[i].Show(hud.Pictures.Unit((UnitType)i, hud.Faction), Icons.Of((UnitType)i));
                train[i].Number(hud, view.Queued((UnitType)i));
            }
            clearRally.Blocked = !view.Info.HasRally;

            bool highest = view.Info.Tier >= hud.Data.BaseTiers.Length;
            Cost price = hud.TierOf(view).UpgradeCost;
            int state = view.Info.IsUpgrading ? 1 : highest ? 2 : 2 + view.Info.Tier;
            if (state != shownUpgrade)
            {
                shownUpgrade = state;
                upgradeBar.Show(state == 1);
                upgrade.On = state == 1;
                upgrade.Price(state > 2 ? price : (Cost?)null);
            }
            upgradeBar.Value = view.Info.UpgradeProgress;
            upgrade.Afford(e.Metal >= price.Metal, e.Energy >= price.Energy, hud.WhyNotUpgrade(view) != null);
        }

        /// <summary>Cheap enough for every frame, so a hotkey shows at once.</summary>
        public void RefreshModes()
        {
            OrderMode mode = hud.Context.PendingOrder;
            move.On = mode == OrderMode.Move;
            attack.On = mode == OrderMode.AttackMove;
            patrol.On = mode == OrderMode.Patrol;
            capture.On = mode == OrderMode.Capture;
            wormhole.On = mode == OrderMode.Wormhole;
            rally.On = mode == OrderMode.Rally;
        }

        private void FillWormhole(Tip t)
        {
            t.Title = "Wormhole";
            t.Key = KeyName(Key.W);
            if (!hud.SelectionOpensWormholes(out float ready)) { return; }
            TextBuffer text = hud.Text.Clear().Add(Mathf.CeilToInt(hud.Game.Economy.WormholePrice)).Add(" void energy");
            if (ready < 1f) { text.Add(", ready in ").AddClock(Mathf.CeilToInt((1f - ready) * hud.Data.WormholeCooldown)); }
            t.Body = text.ToString();
            t.Problem = hud.WhyNotWormhole(ready);
        }

        private void FillUpgrade(Tip t)
        {
            if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
            BaseTierDef now = hud.TierOf(view);
            if (view.Info.IsUpgrading)
            {
                t.Title = "Station level " + (view.Info.Tier + 1);
                t.Body = "Right-click: cancel";
                return;
            }
            if (view.Info.Tier >= hud.Data.BaseTiers.Length) { t.Title = "Highest level"; return; }
            BaseTierDef next = hud.Data.BaseTiers[view.Info.Tier];
            t.Title = "Station level " + (view.Info.Tier + 1);
            t.Key = KeyName(Key.U);
            t.HasCost = true;
            t.Cost = now.UpgradeCost;
            t.Seconds = now.UpgradeTime;
            t.Body = hud.Text.Clear().Add('+').Add(next.Population - now.Population).Add(" population, structures to level ").Add(next.MaxStructureLevel).ToString();
            t.Problem = hud.WhyNotUpgrade(view);
        }

        /// <summary>Train and upgrade keys. Only while an own base is selected.</summary>
        public void HandleKeys(Keyboard keys)
        {
            if (!hud.OwnsSelectedBase(out _) || keys.altKey.isPressed) { return; }
            for (int i = 0; i < train.Length; i++)
            {
                if (train[i] != null && trainKeys[i] != Key.None && train[i].IsShown() && keys[trainKeys[i]].wasPressedThisFrame) { train[i].Press(keys.shiftKey.isPressed, keys.ctrlKey.isPressed); }
            }
            if (keys.uKey.wasPressedThisFrame && !keys.ctrlKey.isPressed) { upgrade.Press(); }
        }
    }

    /// <summary>The ten control groups above the selection panel. Each keeps its place, so the eye learns it.</summary>
    internal sealed class GroupTabs : VisualElement
    {
        private readonly HudState hud;
        private readonly UiButton[] tabs = new UiButton[10];
        private readonly Label[] counts = new Label[10];
        private readonly int[] shown = new int[10];

        public GroupTabs(HudState hud)
        {
            this.hud = hud;
            pickingMode = PickingMode.Ignore;
            this.AddClasses("groups");
            // 1 to 9, then 0, as on the keyboard
            for (int place = 0; place < 10; place++)
            {
                int group = (place + 1) % 10;
                counts[group] = Ui.Text("", "groups__count number");
                shown[group] = -1;
                tabs[group] = new UiButton("groups__tab", c => Click(group, c));
                tabs[group].With(Ui.Text(group.ToString(), "groups__key number"), counts[group]);
                tabs[group].Tip(t =>
                {
                    t.Title = "Group " + group;
                    t.Key = group.ToString();
                    if (hud.Selection.GroupSize(group) == 0) { t.Body = "Ctrl+" + group; }
                });
                Add(tabs[group]);
            }
        }

        private void Click(int group, UiClick click)
        {
            if (click.Right || !hud.Selection.RecallGroup(group)) { return; }
            if (click.Count >= 2) { hud.LookAtSelection(); }
        }

        public void Refresh()
        {
            bool any = false;
            for (int i = 0; i < tabs.Length; i++)
            {
                int size = hud.Selection.GroupSize(i);
                any |= size > 0;
                if (size == shown[i]) { continue; }
                shown[i] = size;
                hud.Text.Clear();
                if (size > 0) { hud.Text.Add(size); }
                hud.Text.To(counts[i]);
                tabs[i].EnableInClassList("groups__tab--empty", size == 0);
            }
            style.visibility = any ? Visibility.Visible : Visibility.Hidden;
        }
    }
}
