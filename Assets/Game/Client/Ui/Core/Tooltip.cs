using System;
using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>What a tooltip says. Filled in each time it is shown, so it is always current.</summary>
    internal sealed class Tip
    {
        public string Title, Key, Body, Problem;
        public Cost Cost;
        public bool HasCost;
        public float Seconds;
        public int Population;

        public void Clear()
        {
            Title = Key = Body = Problem = null;
            HasCost = false;
            Cost = default;
            Seconds = 0f;
            Population = 0;
        }
    }

    internal static class TipExtensions
    {
        public static T Tip<T>(this T element, Action<Tip> fill) where T : VisualElement
        {
            element.RegisterCallback<PointerEnterEvent>(_ => TooltipLayer.For(element)?.Enter(element, fill));
            element.RegisterCallback<PointerLeaveEvent>(_ => TooltipLayer.For(element)?.Leave(element));
            element.RegisterCallback<DetachFromPanelEvent>(e => TooltipLayer.For(e.originPanel)?.Leave(element));
            return element;
        }

        public static T Tip<T>(this T element, string title, string body = null, string key = null) where T : VisualElement =>
            element.Tip(t => { t.Title = title; t.Body = body; t.Key = key; });
    }

    /// <summary>The single tooltip of a screen. Appears after a short rest, at once when moving on to a neighbour.</summary>
    internal sealed class TooltipLayer
    {
        private const long Delay = 380, Refresh = 250;
        private const float Gap = 8f, Margin = 8f;

        private static readonly List<TooltipLayer> layers = new List<TooltipLayer>();

        private readonly VisualElement root, box;
        private readonly Label title, key, body, problem, metal, energy, time, population;
        private readonly VisualElement costs, metalBox, energyBox, timeBox, populationBox;
        private readonly Tip tip = new Tip();
        private readonly TextBuffer text = new TextBuffer();
        private readonly IVisualElementScheduledItem open, refresh;
        private VisualElement owner;
        private Action<Tip> fill;
        private float closedAt = -10f;
        private bool visible;

        public TooltipLayer(VisualElement root)
        {
            this.root = root;
            title = Ui.Text("", "tooltip__title");
            key = Ui.Text("", "key");
            body = Ui.Text("", "tooltip__body");
            problem = Ui.Text("", "tooltip__problem");
            costs = Ui.Box("tooltip__costs").With(
                metalBox = Amount(Icon.Metal, "metal", out metal), energyBox = Amount(Icon.Energy, "energy", out energy),
                populationBox = Amount(Icon.Population, "dim", out population), timeBox = Amount(Icon.Clock, "dim", out time));
            box = Ui.Box("tooltip").With(Ui.Box("tooltip__head").With(title, key), costs, body, problem);
            box.RegisterCallback<GeometryChangedEvent>(_ => Place());
            box.Show(false);
            root.Add(box);
            open = root.schedule.Execute(Open);
            open.Pause();
            refresh = root.schedule.Execute(Fill).Every(Refresh);
            refresh.Pause();
            layers.Add(this);
        }

        public void Dispose() => layers.Remove(this);

        public static TooltipLayer For(VisualElement element) => For(element.panel);

        public static TooltipLayer For(IPanel panel)
        {
            foreach (TooltipLayer layer in layers) { if (panel != null && layer.root.panel == panel) { return layer; } }
            return null;
        }

        private static VisualElement Amount(Icon icon, string tone, out Label label)
        {
            label = Ui.Text("", "number");
            return Ui.Box("amount " + tone).With(new IconView(icon), label);
        }

        public void Enter(VisualElement element, Action<Tip> content)
        {
            owner = element;
            fill = content;
            if (visible || Time.unscaledTime - closedAt < 0.25f) { Open(); return; }
            open.ExecuteLater(Delay);
        }

        public void Leave(VisualElement element)
        {
            if (owner != element) { return; }
            owner = null;
            open.Pause();
            refresh.Pause();
            if (visible) { closedAt = Time.unscaledTime; }
            visible = false;
            box.RemoveFromClassList("tooltip--shown");
            box.Show(false);
        }

        private void Open()
        {
            if (owner == null) { return; }
            // Stays above whatever was added since
            box.BringToFront();
            visible = true;
            Fill();
            if (owner == null) { return; }
            box.Show(true);
            box.AddToClassList("tooltip--shown");
            Place();
            refresh.Resume();
        }

        private void Fill()
        {
            if (owner == null) { return; }
            tip.Clear();
            fill(tip);
            if (string.IsNullOrEmpty(tip.Title)) { Leave(owner); return; }
            Set(title, tip.Title);
            Set(key, tip.Key);
            Set(body, tip.Body);
            Set(problem, tip.Problem);
            costs.Show(tip.HasCost || tip.Seconds > 0f);
            metalBox.Show(tip.HasCost && tip.Cost.Metal > 0);
            energyBox.Show(tip.HasCost && tip.Cost.Energy > 0);
            populationBox.Show(tip.Population > 0);
            timeBox.Show(tip.Seconds > 0f);
            text.Clear().Add(tip.Cost.Metal).To(metal);
            text.Clear().Add(tip.Cost.Energy).To(energy);
            text.Clear().Add(tip.Population).To(population);
            text.Clear().AddShort(tip.Seconds, 1).Add(" s").To(time);
        }

        private static void Set(Label label, string value)
        {
            bool any = !string.IsNullOrEmpty(value);
            label.Show(any);
            if (any && label.text != value) { label.text = value; }
        }

        // Above its owner if there is room, else below, and never outside the screen
        private void Place()
        {
            if (owner == null) { return; }
            Rect at = root.WorldToLocal(owner.worldBound), size = box.layout, screen = root.contentRect;
            if (float.IsNaN(size.width) || size.width <= 0f) { return; }
            float x = Mathf.Clamp(at.center.x - size.width * 0.5f, Margin, Mathf.Max(Margin, screen.width - size.width - Margin));
            // A panel full of buttons stays readable: its tooltips go above all of it
            float top = at.yMin;
            for (VisualElement e = owner; e != null; e = e.parent) { if (e.ClassListContains("tipabove")) { top = root.WorldToLocal(e.worldBound).yMin; break; } }
            float y = top - Gap - size.height;
            if (y < Margin) { y = at.yMax + Gap; }
            y = Mathf.Clamp(y, Margin, Mathf.Max(Margin, screen.height - size.height - Margin));
            box.style.left = Mathf.Round(x);
            box.style.top = Mathf.Round(y);
        }
    }
}
