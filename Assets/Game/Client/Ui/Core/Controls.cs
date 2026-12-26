using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    internal static class UiExtensions
    {
        /// <summary>Several class names, separated by spaces.</summary>
        public static T AddClasses<T>(this T element, string classes) where T : VisualElement
        {
            if (string.IsNullOrEmpty(classes)) { return element; }
            foreach (string name in classes.Split(' ')) { element.AddToClassList(name); }
            return element;
        }

        /// <summary>Adds children and returns the parent, so layouts read like a tree.</summary>
        public static T With<T>(this T parent, params VisualElement[] children) where T : VisualElement
        {
            foreach (VisualElement child in children) { if (child != null) { parent.Add(child); } }
            return parent;
        }

        public static void Show(this VisualElement element, bool visible)
        {
            DisplayStyle wanted = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != wanted) { element.style.display = wanted; }
        }

        public static bool IsShown(this VisualElement element) => element.style.display != DisplayStyle.None;

        public static T FirstOfType<T>(this VisualElement element) where T : VisualElement =>
            element as T ?? element.GetFirstAncestorOfType<T>();
    }

    internal static class Ui
    {
        /// <summary>A container that lets clicks through.</summary>
        public static VisualElement Box(string classes = null) =>
            new VisualElement { pickingMode = PickingMode.Ignore }.AddClasses(classes);

        /// <summary>A container that stops clicks from reaching the map.</summary>
        public static VisualElement Panel(string classes = null) => new VisualElement().AddClasses("panel").AddClasses(classes);

        public static Label Text(string text = "", string classes = null)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false, parseEscapeSequences = false };
            return label.AddClasses("text").AddClasses(classes);
        }

        public static VisualElement Line(string classes = null) => Box("line").AddClasses(classes);
    }

    internal readonly struct UiClick
    {
        public readonly bool Right, Shift, Control;
        public readonly int Count;
        /// <summary>How many of something: 5 with shift, 20 with control, 100 with both.</summary>
        public int Amount => (Shift ? 5 : 1) * (Control ? 20 : 1);
        public UiClick(bool right, bool shift, int count, bool control = false) { Right = right; Shift = shift; Count = count; Control = control; }
    }

    /// <summary>
    /// The one button of the interface. Never takes the focus, reports right clicks, and stays hoverable while
    /// it is blocked, so its tooltip can say why.
    /// </summary>
    internal class UiButton : VisualElement
    {
        private bool blocked, on;
        private int down = -1;

        public event Action<UiClick> Clicked;

        public UiButton(string classes = null, Action<UiClick> clicked = null)
        {
            AddToClassList("button");
            this.AddClasses(classes);
            if (clicked != null) { Clicked += clicked; }
            RegisterCallback<PointerEnterEvent>(_ => { if (!blocked) { UiSounds.Play(UiSound.Hover); } });
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => { down = -1; RemoveFromClassList("button--down"); });
        }

        public static UiButton WithText(string text, string classes = null, Action clicked = null)
        {
            var button = new UiButton("button--text " + classes);
            button.Add(Ui.Text(text, "button__label"));
            if (clicked != null) { button.Clicked += c => { if (!c.Right) { clicked(); } }; }
            return button;
        }

        public static UiButton WithIcon(Icon icon, string classes = null, Action clicked = null)
        {
            var button = new UiButton("button--icon " + classes);
            button.Add(new IconView(icon));
            if (clicked != null) { button.Clicked += c => { if (!c.Right) { clicked(); } }; }
            return button;
        }

        /// <summary>Looks disabled. Clicks still arrive, so the owner can explain the problem.</summary>
        public bool Blocked
        {
            get => blocked;
            set { if (blocked != value) { blocked = value; EnableInClassList("button--blocked", value); } }
        }

        /// <summary>Highlighted as the active choice.</summary>
        public bool On
        {
            get => on;
            set { if (on != value) { on = value; EnableInClassList("button--on", value); } }
        }

        private void OnDown(PointerDownEvent e)
        {
            if (e.button > 1 || down >= 0) { return; }
            down = e.button;
            AddToClassList("button--down");
            this.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (down != e.button) { return; }
            bool inside = worldBound.Contains(e.position);
            bool right = down == 1;
            this.ReleasePointer(e.pointerId);
            e.StopPropagation();
            if (!inside) { return; }
            UiSounds.Play(blocked ? UiSound.Error : UiSound.Click);
            Clicked?.Invoke(new UiClick(right, e.shiftKey, e.clickCount, e.ctrlKey));
        }

        /// <summary>The same as a click, for hotkeys. Flashes so the player sees which button it was.</summary>
        public void Press(bool shift = false, bool control = false)
        {
            UiSounds.Play(blocked ? UiSound.Error : UiSound.Click);
            AddToClassList("button--down");
            schedule.Execute(() => { if (down < 0) { RemoveFromClassList("button--down"); } }).StartingIn(110);
            Clicked?.Invoke(new UiClick(false, shift, 1, control));
        }
    }

    /// <summary>A thin progress or health bar. Only the transform changes, so updating it costs no layout.</summary>
    internal sealed class Bar : VisualElement
    {
        private readonly VisualElement fill;
        private float value = -1f;
        private string tone = "";

        public Bar(string classes = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("bar");
            this.AddClasses(classes);
            fill = Ui.Box("bar__fill");
            Add(fill);
            Value = 0f;
        }

        public float Value
        {
            get => value;
            set
            {
                float v = Mathf.Clamp01(value);
                if (Mathf.Abs(v - this.value) < 0.0015f && (v > 0f || this.value == 0f) && (v < 1f || this.value == 1f)) { return; }
                this.value = v;
                fill.style.scale = new Scale(new Vector3(v, 1f, 1f));
            }
        }

        /// <summary>One of "good", "warn", "bad", "metal", "energy" or empty for the accent colour.</summary>
        public string Tone
        {
            set
            {
                if (tone == value) { return; }
                if (tone.Length > 0) { fill.RemoveFromClassList("bar__fill--" + tone); }
                tone = value;
                if (tone.Length > 0) { fill.AddToClassList("bar__fill--" + tone); }
            }
        }

        public static string HealthTone(float share) => share > 0.6f ? "good" : share > 0.3f ? "warn" : "bad";
    }

    /// <summary>A labelled slider for the settings and the match setup.</summary>
    internal sealed class UiSlider : VisualElement
    {
        private readonly VisualElement track, fill, knob;
        private readonly Label number;
        private readonly float min, max, step;
        private readonly Func<float, string> format;
        private float value;

        public event Action<float> Changed;

        public UiSlider(float min, float max, float step, float value, Func<float, string> format, Action<float> changed)
        {
            this.min = min; this.max = max; this.step = step; this.format = format;
            AddToClassList("slider");
            fill = Ui.Box("slider__fill");
            knob = Ui.Box("slider__knob");
            track = new VisualElement().AddClasses("slider__track").With(Ui.Box("slider__rail").With(fill), knob);
            number = Ui.Text("", "slider__number number");
            this.With(track, number);
            SetWithoutNotify(value);
            Changed += changed;

            track.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) { return; }
                track.CapturePointer(e.pointerId);
                AddToClassList("slider--active");
                Drag(e.localPosition.x);
                e.StopPropagation();
            });
            track.RegisterCallback<PointerMoveEvent>(e => { if (track.HasPointerCapture(e.pointerId)) { Drag(e.localPosition.x); } });
            track.RegisterCallback<PointerUpEvent>(e => { if (track.HasPointerCapture(e.pointerId)) { track.ReleasePointer(e.pointerId); UiSounds.Play(UiSound.Click); } });
            track.RegisterCallback<PointerCaptureOutEvent>(_ => RemoveFromClassList("slider--active"));
            track.RegisterCallback<WheelEvent>(e => { Set(this.value - Mathf.Sign(e.delta.y) * step); e.StopPropagation(); });
        }

        public float Value => value;

        public void SetWithoutNotify(float next)
        {
            value = Mathf.Clamp(min + Mathf.Round((next - min) / step) * step, min, max);
            float share = max > min ? (value - min) / (max - min) : 0f;
            fill.style.width = Length.Percent(share * 100f);
            knob.style.left = Length.Percent(share * 100f);
            number.text = format(value);
        }

        private void Drag(float x) => Set(Mathf.Lerp(min, max, Mathf.InverseLerp(0f, track.contentRect.width, x)));

        private void Set(float next)
        {
            float before = value;
            SetWithoutNotify(next);
            if (value != before) { Changed?.Invoke(value); }
        }
    }

    /// <summary>On or off, with the word next to it.</summary>
    internal sealed class UiSwitch : VisualElement
    {
        private readonly Label word;
        private bool value;

        public UiSwitch(bool value, Action<bool> changed)
        {
            AddToClassList("switch");
            word = Ui.Text("", "switch__word");
            this.With(Ui.Box("switch__track").With(Ui.Box("switch__knob")), word);
            Set(value);
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) { return; }
                Set(!this.value);
                UiSounds.Play(UiSound.Click);
                changed(this.value);
                e.StopPropagation();
            });
        }

        private void Set(bool next)
        {
            value = next;
            EnableInClassList("switch--on", next);
            word.text = next ? "On" : "Off";
        }
    }

    /// <summary>A few choices side by side.</summary>
    internal sealed class UiChoice : VisualElement
    {
        private readonly UiButton[] buttons;

        public int Index { get; private set; }

        public UiChoice(string[] options, int index, Action<int> changed)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("choice");
            buttons = new UiButton[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int captured = i;
                buttons[i] = UiButton.WithText(options[i], "choice__option", () =>
                {
                    if (Index == captured) { return; }
                    Select(captured);
                    changed?.Invoke(captured);
                });
                Add(buttons[i]);
            }
            Select(index);
        }

        public void Select(int index)
        {
            Index = Mathf.Clamp(index, 0, buttons.Length - 1);
            for (int i = 0; i < buttons.Length; i++) { buttons[i].On = i == Index; }
        }

        public UiButton Option(int index) => buttons[index];
    }

    /// <summary>A one-line text input.</summary>
    internal sealed class UiInput : TextField
    {
        public event Action<string> Submitted;

        public UiInput(string value, int maxLength, string placeholder, string classes = null)
        {
            this.AddClasses("input " + classes);
            this.maxLength = maxLength;
            SetValueWithoutNotify(value ?? "");
            textEdition.placeholder = placeholder;
            textEdition.hidePlaceholderOnFocus = false;
            RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    e.StopPropagation();
                    Submitted?.Invoke(value);
                }
            }, TrickleDown.TrickleDown);
        }
    }
}
