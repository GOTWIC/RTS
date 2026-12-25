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
            private readonly Label key, caption;
            private readonly PictureView picture;
            private readonly Label metal, energy;
            private int state = -1;

            public OrderButton(Icon icon, string title, string hotkey, Cost? cost = null, bool pictured = false) : base("order")
            {
                key = Ui.Text(hotkey, "order__key");
                caption = Ui.Text(title, "order__name");
                if (pictured) { picture = new PictureView("order__picture", "order__icon"); this.With(picture, Ui.Box("order__shade")); } else { Add(new IconView(icon, "order__icon")); }
                Add(key);
                if (cost == null) { Add(caption); return; }
                metal = Ui.Text(cost.Value.Metal.ToString(), "order__metal number");
                energy = Ui.Text(cost.Value.Energy.ToString(), "order__energy number");
                AddToClassList("order--priced");
                Add(Ui.Box("order__cost").With(metal, cost.Value.Energy > 0 ? energy : null));
            }

            public void Show(RenderTexture shown, Icon otherwise) => picture.Set(shown, otherwise);

            public string Name { set { if (caption.text != value) { caption.text = value; } } }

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

        private static readonly Key[] TrainKeys = { Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y };

        private readonly HudState hud;
        private readonly VisualElement orders, builder, captureCell;
        private readonly OrderButton move, attack, patrol, stop, hold, capture, upgrade, rally, clearRally;
        private readonly OrderButton[] train;
        private readonly Bar upgradeBar = new Bar("order__bar");
        private int shownUpgrade = -1;

        public CommandCard(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("panel commands tipabove");

            move = Mode(Icon.Move, "Move", Key.M, OrderMode.Move, "Go there and ignore enemies on the way.");
            attack = Mode(Icon.AttackMove, "Attack", Key.A, OrderMode.AttackMove, "Go there and fight everything on the way.");
            patrol = Mode(Icon.Patrol, "Patrol", Key.P, OrderMode.Patrol, "Go back and forth between here and there, and fight what comes close.");
            stop = Order(Icon.Stop, "Stop", Key.S, () => hud.Context.StopSelected(), "Drop all orders.");
            hold = Order(Icon.Hold, "Hold", Key.H, () => hud.Context.HoldSelected(), "Stay here and fire at whatever comes in range.");
            capture = Mode(Icon.Capture, "Capture", Key.C, OrderMode.Capture, "Take a base that has no turrets left. The conqueror is used up.");
            captureCell = capture;
            orders = Ui.Box("commands__grid").With(move, attack, patrol, stop, hold, capture);

            builder = Ui.Box("commands__grid");
            train = new OrderButton[hud.Data.Units.Length];
            for (int i = 0; i < train.Length; i++)
            {
                var type = (UnitType)i;
                UnitDef unit = hud.Data.Units[i];
                train[i] = new OrderButton(Icons.Of(type), unit.Name, i < TrainKeys.Length ? KeyName(TrainKeys[i]) : "", unit.Cost, true);
                train[i].Clicked += c => { if (!c.Right && hud.OwnsSelectedBase(out BaseView view)) { hud.Train(view, type, c.Shift ? BaseView.QueueSlots : 1); } };
                int index = i;
                train[i].Tip(t =>
                {
                    t.Title = unit.Name;
                    t.Key = index < TrainKeys.Length ? KeyName(TrainKeys[index]) : null;
                    t.HasCost = true;
                    t.Cost = unit.Cost;
                    t.Population = unit.Population;
                    t.Body = Words.About(type) + " Shift-click fills the queue.";
                    if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
                    t.Seconds = unit.BuildTime / hud.BuildSpeedOf(view);
                    t.Problem = hud.WhyNotTrain(view, type);
                });
                builder.Add(train[i]);
            }

            upgrade = new OrderButton(Icon.Upgrade, "Upgrade", KeyName(Key.U));
            upgrade.AddToClassList("order--named");
            upgrade.Add(upgradeBar);
            upgrade.Clicked += c => { if (!c.Right && hud.OwnsSelectedBase(out BaseView view)) { hud.ToggleUpgrade(view); } };
            upgrade.Tip(FillUpgrade);
            rally = new OrderButton(Icon.Rally, "Rally", "");
            rally.Clicked += c => { if (!c.Right) { Toggle(OrderMode.Rally); } };
            rally.Tip("Set rally point", "New ships go there on their own. Right-click on the map does the same.");
            clearRally = new OrderButton(Icon.ClearRally, "Clear", "");
            clearRally.Clicked += c => { if (!c.Right && hud.OwnsSelectedBase(out BaseView view) && view.Info.HasRally) { hud.Context.Send(Command.ClearRally(view.Info.Index)); } };
            clearRally.Tip("Clear rally point", "New ships wait next to the base.");
            builder.With(upgrade, rally, clearRally);
            this.With(orders, builder);
        }

        /// <summary>The letter printed on the key, whatever the keyboard layout.</summary>
        public static string KeyName(Key key)
        {
            string name = Keyboard.current != null ? Keyboard.current[key].displayName : null;
            return string.IsNullOrEmpty(name) ? key.ToString() : name.Length == 1 ? name.ToUpperInvariant() : name;
        }

        private OrderButton Order(Icon icon, string name, Key key, Action act, string about)
        {
            var button = new OrderButton(icon, name, KeyName(key));
            button.AddToClassList("order--named");
            button.Clicked += c => { if (!c.Right) { act(); } };
            button.Tip(name, about, KeyName(key));
            return button;
        }

        private OrderButton Mode(Icon icon, string name, Key key, OrderMode mode, string about)
        {
            OrderButton button = Order(icon, name, key, () => Toggle(mode), about + " Then click the map.");
            return button;
        }

        private void Toggle(OrderMode mode) =>
            hud.Context.PendingOrder = hud.Context.PendingOrder == mode ? OrderMode.Default : mode;

        public void Refresh()
        {
            bool own = hud.OwnsSelectedBase(out BaseView view);
            bool units = hud.IsPlaying && hud.Selection.BaseIndex < 0 && hud.Selection.Units.Count > 0;
            style.visibility = own || units ? Visibility.Visible : Visibility.Hidden;
            orders.Show(units);
            builder.Show(own);
            if (units) { captureCell.Show(hud.SelectionCanCapture()); }
            RefreshModes();
            if (!own) { return; }

            FactionInfo e = hud.Game.Economy;
            for (int i = 0; i < train.Length; i++)
            {
                Cost cost = hud.Data.Units[i].Cost;
                train[i].Show(hud.Pictures.Unit((UnitType)i, hud.Faction), Icons.Of((UnitType)i));
                train[i].Afford(e.Metal >= cost.Metal, e.Energy >= cost.Energy, hud.WhyNotTrain(view, (UnitType)i) != null);
            }
            clearRally.Blocked = !view.Info.HasRally;

            int state = view.Info.IsUpgrading ? 1 : view.Info.Tier >= hud.Data.BaseTiers.Length ? 2 : 0;
            if (state != shownUpgrade)
            {
                shownUpgrade = state;
                upgradeBar.Show(state == 1);
                upgrade.Name = state == 1 ? "Cancel" : state == 2 ? "Top tier" : "Upgrade";
                upgrade.On = state == 1;
            }
            upgradeBar.Value = view.Info.UpgradeProgress;
            upgrade.Blocked = hud.WhyNotUpgrade(view) != null;
        }

        /// <summary>Cheap enough for every frame, so a hotkey shows at once.</summary>
        public void RefreshModes()
        {
            OrderMode mode = hud.Context.PendingOrder;
            move.On = mode == OrderMode.Move;
            attack.On = mode == OrderMode.AttackMove;
            patrol.On = mode == OrderMode.Patrol;
            capture.On = mode == OrderMode.Capture;
            rally.On = mode == OrderMode.Rally;
        }

        private void FillUpgrade(Tip t)
        {
            if (!hud.OwnsSelectedBase(out BaseView view)) { return; }
            BaseTierDef now = hud.TierOf(view);
            if (view.Info.IsUpgrading)
            {
                t.Title = "Cancel upgrade";
                t.Key = KeyName(Key.U);
                t.Body = "Refunds the full cost.";
                return;
            }
            if (view.Info.Tier >= hud.Data.BaseTiers.Length) { t.Title = "Highest tier"; t.Body = "This base can't grow any further."; return; }
            BaseTierDef next = hud.Data.BaseTiers[view.Info.Tier];
            t.Title = "Upgrade to tier " + (view.Info.Tier + 1);
            t.Key = KeyName(Key.U);
            t.HasCost = true;
            t.Cost = now.UpgradeCost;
            t.Seconds = now.UpgradeTime;
            t.Body = hud.Text.Clear().Add("A larger station. +").Add(next.Population - now.Population)
                .Add(" population, and its structures can grow up to level ").Add(next.MaxStructureLevel).Add('.').ToString();
            t.Problem = hud.WhyNotUpgrade(view);
        }

        /// <summary>Train and upgrade keys. Only while an own base is selected.</summary>
        public void HandleKeys(Keyboard keys)
        {
            if (!hud.OwnsSelectedBase(out _) || keys.ctrlKey.isPressed || keys.altKey.isPressed) { return; }
            for (int i = 0; i < train.Length && i < TrainKeys.Length; i++)
            {
                if (keys[TrainKeys[i]].wasPressedThisFrame) { train[i].Press(keys.shiftKey.isPressed); }
            }
            if (keys.uKey.wasPressedThisFrame) { upgrade.Press(); }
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
                    t.Body = hud.Selection.GroupSize(group) == 0 ? $"Empty. Press Ctrl+{group} to store the selection here." : "Double-click to go there.";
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
