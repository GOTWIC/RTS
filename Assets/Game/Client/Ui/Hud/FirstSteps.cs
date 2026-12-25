using System;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>
    /// A short list for the first match: what to do next, ticked off as it happens. Goes away when everything is
    /// done or the player closes it, and can be brought back in the settings.
    /// </summary>
    internal sealed class FirstSteps : VisualElement
    {
        private sealed class Step
        {
            public string Text, How;
            public Func<bool> Done;
            public VisualElement Row;
            public IconView Mark;
            public Label Detail;
            public bool IsDone;
        }

        private const float StayAfterLast = 6f;

        private readonly HudState hud;
        private readonly Step[] steps;
        private int current = -1, turretsAtStart, basesAtStart = -1;
        private float closeAt = -1f;

        public FirstSteps(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("panel steps");
            steps = new[]
            {
                new Step { Text = "Select your ships", How = "Drag a box around them.", Done = () => hud.Selection.Units.Count > 1 },
                new Step { Text = "Send them somewhere", How = "Right-click on the map. Press A first to attack on the way.", Done = HasMovingShip },
                new Step { Text = "Build a frigate", How = "Click your base, then the frigate at the bottom right.", Done = () => AnyBase(b => b.IsOwnedBy(hud.Faction) && Builds(b, UnitType.Frigate)) },
                new Step { Text = "Add a turret to your base", How = "Click your base, then a free turret slot.", Done = HasNewTurret },
                new Step { Text = "Upgrade a structure", How = "Click your base, then the refinery or another part of it.", Done = () => AnyBase(b => b.IsOwnedBy(hud.Faction) && (b.Info.StructuresUpgrading != 0 || b.Info.IsUpgrading)) },
                new Step { Text = "Disarm a neutral base", How = "Send several warships. All its turrets have to go.", Done = () => OwnsMore() || AnyBase(b => b.Info.IsVisible && b.Info.Owner != hud.Faction && b.Info.IsConquerable) },
                new Step { Text = "Capture it", How = "Bring a conqueror, right-click the base and keep enemies away.", Done = OwnsMore }
            };
            VisualElement list = Ui.Box("steps__list");
            foreach (Step step in steps)
            {
                step.Mark = new IconView(Icon.Check);
                step.Detail = Ui.Text(step.How, "steps__how");
                step.Row = Ui.Box("steps__row").With(Ui.Box("steps__mark").With(step.Mark), Ui.Box("steps__words").With(Ui.Text(step.Text, "steps__text"), step.Detail));
                list.Add(step.Row);
            }
            UiButton close = UiButton.WithIcon(Icon.Close, "steps__close", Finish);
            close.Tip("Hide", "You can bring this list back in the settings.");
            this.With(Ui.Box("steps__head").With(Ui.Text("First steps", "heading"), Ui.Box("grow"), close), list);
            GameSettings.Changed += ShowOrHide;
            ShowOrHide();
        }

        public void Dispose() => GameSettings.Changed -= ShowOrHide;

        private void ShowOrHide() => this.Show(GameSettings.FirstSteps && hud.IsPlaying && closeAt != 0f);

        private void Finish()
        {
            closeAt = 0f;
            GameSettings.FirstSteps = false;
            ShowOrHide();
        }

        public void Refresh()
        {
            if (!GameSettings.FirstSteps) { closeAt = -1f; return; }
            ShowOrHide();
            if (!hud.IsPlaying || closeAt == 0f) { return; }
            if (closeAt > 0f) { if (Time.unscaledTime > closeAt) { Finish(); } return; }

            // Later steps count at any time, so nobody has to do again what they already know
            int next = -1;
            for (int i = 0; i < steps.Length; i++)
            {
                Step step = steps[i];
                if (!step.IsDone && step.Done()) { step.IsDone = true; step.Row.AddToClassList("steps__row--done"); if (i == current) { UiSounds.Play(UiSound.Click); } }
                if (!step.IsDone && next < 0) { next = i; }
            }
            if (next < 0) { closeAt = Time.unscaledTime + StayAfterLast; }
            if (next == current && current >= 0) { return; }
            current = next;
            for (int i = 0; i < steps.Length; i++)
            {
                steps[i].Detail.Show(i == next);
                steps[i].Row.EnableInClassList("steps__row--next", i == next);
            }
        }

        private bool OwnsMore() => hud.Game.Economy.BaseCount > 1;

        private bool AnyBase(Func<BaseView, bool> test)
        {
            foreach (BaseView view in hud.Bases) { if (test(view)) { return true; } }
            return false;
        }

        private static bool Builds(BaseView view, UnitType type)
        {
            for (int i = 0; i < Mathf.Min(view.Info.QueueLength, BaseView.QueueSlots); i++) { if (view.Queue[i] == type) { return true; } }
            return false;
        }

        private bool HasMovingShip()
        {
            foreach (UnitView unit in hud.Context.Units.Units) { if (unit.Owner == hud.Faction && unit.Velocity.sqrMagnitude > 9f && hud.Selection.Contains(unit.Id)) { return true; } }
            return false;
        }

        private bool HasNewTurret()
        {
            int count = 0;
            foreach (BaseView view in hud.Bases) { if (view.IsOwnedBy(hud.Faction)) { count += view.Info.TurretCount; } }
            // Bases come with turrets of their own, so every gain or loss starts the count again
            if (hud.Game.Economy.BaseCount != basesAtStart) { basesAtStart = hud.Game.Economy.BaseCount; turretsAtStart = count; }
            turretsAtStart = Mathf.Min(turretsAtStart, count);
            return count > turretsAtStart;
        }
    }
}
