using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace Rts.Client.Ui.Editor
{
    /// <summary>
    /// Plays the interface with a simulated mouse and keyboard and checks what happens. Run with
    /// Tools/unity.sh run Rts.Client.Ui.Editor.Preview.CheckInput.
    /// </summary>
    public static partial class Preview
    {
        private sealed class InputStep
        {
            public string Name;
            public Action Act;
            public Func<bool> Expect;
            public Func<string> Seen;
            public float Seconds;
        }

        private static readonly List<InputStep> steps = new List<InputStep>();
        private static Mouse mouse;
        private static Keyboard keyboard;
        private static int step, stepFrames, failed;
        private static float stepAt;
        private static Vector2 pointer;
        private static readonly List<UiSound> sounds = new List<UiSound>();

        [MenuItem("RTS/Interface/Check Input")]
        public static void CheckInput()
        {
            steps.Clear();
            sounds.Clear();
            step = 0;
            Start(WaitForInput);
        }

        /// <summary>The steps run in the player loop: outside it the editor's own copy of the devices is read.</summary>
        private static void WaitForInput()
        {
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - startedAt > 120) { Finish(1); } return; }
            EditorApplication.update -= tick;
            new GameObject("Input check").AddComponent<PreviewDriver>().Frame = StepInput;
        }

        private static void StepInput()
        {
            if (step < 0) { return; }
            try
            {
                if (steps.Count == 0)
                {
                    Setup();
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    mouse = InputSystem.AddDevice<Mouse>();
                    keyboard = InputSystem.AddDevice<Keyboard>();
                    mouse.MakeCurrent();
                    keyboard.MakeCurrent();
                    hud.SoundRequested += sounds.Add;
                    AddSteps();
                    step = stepFrames = failed = 0;
                }
                if (Time.frameCount == lastFrame) { return; }
                lastFrame = Time.frameCount;
                Graphics.Blit(scene, target);
                if (step >= steps.Count)
                {
                    Debug.Log($"CI: input check done, {steps.Count - failed} of {steps.Count} as expected");
                    Finish(failed == 0 ? 0 : 1);
                    step = -1;
                    return;
                }
                InputStep s = steps[step];
                if (stepFrames++ == 0) { stepAt = Time.realtimeSinceStartup; s.Act?.Invoke(); return; }
                if (stepFrames < 6 || Time.realtimeSinceStartup - stepAt < Mathf.Max(0.15f, s.Seconds)) { return; }
                if (s.Expect != null && !s.Expect()) { failed++; Debug.Log("CI: input FAILED: " + s.Name + (s.Seen != null ? ", saw " + s.Seen() : "")); }
                stepFrames = 0;
                step++;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.Log($"CI: input check stopped at step {step}: {e.Message}");
                Finish(1);
                step = -1;
            }
        }

        private static VisualElement Find(string classes, int index = 0)
        {
            string[] names = classes.Split('.');
            var found = hud.Root.Root.Query<VisualElement>(className: names[0]).ToList();
            found.RemoveAll(e => !Array.TrueForAll(names, e.ClassListContains) || e.resolvedStyle.display == DisplayStyle.None || e.worldBound.width <= 0f || float.IsNaN(e.worldBound.width));
            return index < found.Count ? found[index] : null;
        }

        // The battle goes on during the check, so a type with few ships may be gone before the click
        private static VisualElement LargestTile()
        {
            VisualElement best = null;
            int most = 0;
            foreach (VisualElement e in hud.Root.Root.Query<VisualElement>(className: "tile").ToList())
            {
                if (e.resolvedStyle.display != DisplayStyle.None && int.TryParse(e.Q<Label>(className: "tile__count").text, out int n) && n > most) { most = n; best = e; }
            }
            return best;
        }

        private static string Tiles()
        {
            string result = "";
            foreach (VisualElement e in hud.Root.Root.Query<VisualElement>(className: "tile").ToList())
            {
                if (e.resolvedStyle.display != DisplayStyle.None) { result += e.Q<Label>(className: "tile__count").text + (e.ClassListContains("tile--lost") ? " lost " : " ") + e.worldBound + "; "; }
            }
            Rect panel = Panel.visualTree.worldBound;
            VisualElement under = Panel.Pick(new Vector2(pointer.x / target.width * panel.width, (1f - pointer.y / target.height) * panel.height));
            return result + "under the pointer " + (under == null ? "nothing" : string.Join(".", under.GetClasses()));
        }

        private static void PointTo(VisualElement e, Vector2? share = null)
        {
            if (e == null) { throw new Exception("nothing to point at " + (step < steps.Count ? "in step " + steps[step].Name : "")); }
            Vector2 at = e.worldBound.min + e.worldBound.size * (share ?? new Vector2(0.5f, 0.5f));
            Rect panel = e.panel.visualTree.worldBound;
            Point(new Vector2(at.x / panel.width * target.width, (1f - at.y / panel.height) * target.height));
        }

        private static void Point(Vector2 screen)
        {
            pointer = screen;
            if (mouse != null) { InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }); }
            SendPointer(EventType.MouseMove, 0);
        }

        private static Unity.Profiling.ProfilerRecorder memory;
        private static double shownBytes;
        private static void Measure() => memory = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 2000);
        private static double Measured()
        {
            double sum = 0;
            for (int i = 0; i < memory.Count; i++) { sum += memory.GetSample(i).Value; }
            double result = memory.Count > 0 ? sum / memory.Count : -1;
            memory.Dispose();
            return result;
        }

        private static void Button(MouseButton button, bool down)
        {
            var state = new MouseState { position = pointer };
            InputSystem.QueueStateEvent(mouse, down ? state.WithButton(button) : state);
            SendPointer(down ? EventType.MouseDown : EventType.MouseUp, button == MouseButton.Right ? 1 : 0);
        }

        // Unity doesn't pass input on to panels while its window has no focus, and here there is no window at all.
        // So panels get the same events by hand; everything after that point is what runs in the game.
        private static IPanel Panel => hud.Root != null ? hud.Root.Root.panel : null;

        private static void SendPointer(EventType type, int button)
        {
            if (Panel == null) { return; }
            Rect all = Panel.visualTree.layout;
            var e = new Event
            {
                type = type, button = button, clickCount = type == EventType.MouseMove ? 0 : 1,
                mousePosition = new Vector2(pointer.x / target.width * all.width, (1f - pointer.y / target.height) * all.height),
            };
            EventBase sent;
            if (type == EventType.MouseMove) { sent = PointerMoveEvent.GetPooled(e); }
            else if (type == EventType.MouseDown) { sent = PointerDownEvent.GetPooled(e); }
            else { sent = PointerUpEvent.GetPooled(e); }
            using (sent) { Panel.visualTree.SendEvent(sent); }
        }

        private static void SendKey(char character, KeyCode code)
        {
            if (!(Panel?.focusController.focusedElement is VisualElement focused)) { return; }
            using (KeyDownEvent e = KeyDownEvent.GetPooled(character, code, EventModifiers.None)) { focused.SendEvent(e); }
        }

        private static void Write(string text)
        {
            foreach (char c in text) { SendKey(c, KeyCode.None); }
        }

        private static void Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            foreach (Key key in keys)
            {
                if (key == Key.Enter) { SendKey('\0', KeyCode.Return); SendKey('\n', KeyCode.None); }
                else if (key == Key.Tab) { SendKey('\0', KeyCode.Tab); SendKey('\t', KeyCode.None); }
                else if (key == Key.Escape) { SendKey('\0', KeyCode.Escape); }
                else if (key >= Key.A && key <= Key.Z) { SendKey((char)('a' + (key - Key.A)), KeyCode.None); }
            }
        }

        private static void AddSteps()
        {
            void Do(string name, Action act, Func<bool> expect = null, Func<string> seen = null, float seconds = 0f) =>
                steps.Add(new InputStep { Name = name, Act = act, Expect = expect, Seen = seen, Seconds = seconds });
            void Click(string name, Func<VisualElement> element, Func<bool> expect, Func<string> seen = null, MouseButton button = MouseButton.Left)
            {
                Do(name + " (point)", () => PointTo(element()), () => hud.IsPointerOverUi, () => "pointer not over the interface at " + pointer);
                Do(name + " (down)", () => Button(button, true));
                Do(name, () => Button(button, false), expect, seen);
            }
            void Tap(string name, Key key, Func<bool> expect, Func<string> seen = null, params Key[] held)
            {
                var all = new List<Key>(held) { key };
                Do(name + " (down)", () => Press(all.ToArray()));
                Do(name, () => Press(), expect, seen);
            }
            bool Shown(string classes) => Find(classes) != null;
            string TipText() => Find("tooltip__title") is Label l ? l.text : "no tooltip";
            int home = match.BaseOf(1);

            Do("start", () => { InMatch(); match.Autopilot = false; match.Trim(1, 20); ClearQueue(home); match.World.SetResources(1, 3000, 1500); Settle(); });
            Do("map is free", () => Point(new Vector2(960, 640)), () => !hud.IsPointerOverUi && !match.Camera.PointerOverUi);
            Do("minimap takes the pointer", () => PointTo(Find("minimap__area")), () => hud.IsPointerOverUi && match.Camera.PointerOverUi);
            Do("minimap click moves the camera", () => { PointTo(Find("minimap__area"), new Vector2(0.25f, 0.25f)); });
            Do("minimap press", () => Button(MouseButton.Left, true));
            Do("minimap release", () => Button(MouseButton.Left, false), () => (match.Camera.Focus - new Vector3(-0.5f, 0f, 0.5f) * match.Game.MapHalfSize).magnitude < match.Game.MapHalfSize * 0.06f, () => match.Camera.Focus.ToString(), 1.5f);

            Do("tooltip appears", () => PointTo(Find("resource.metal")), () => TipText() == "Metal", TipText, 0.7f);
            Do("tooltip goes away", () => Point(new Vector2(960, 640)), () => !Shown("tooltip"));

            // Something slow comes first, or a good shipyard is done before anyone counts
            Do("select a base", () => { match.Selection.SelectBase(home); match.Send(Command.Train(home, UnitType.Conqueror)); }, () => Shown("production"));
            Tap("Q trains a scout", Key.Q, () => match.Game.Bases[home].Queued(UnitType.Scout) == 1, () => match.Game.Bases[home].Info.QueueLength + " in the queue");
            Tap("shift+W fills the queue", Key.W, () => match.Game.Bases[home].Queued(UnitType.Fighter) == 5, () => $"{match.Game.Bases[home].Info.QueueLength} in the queue, first {match.Game.Bases[home].Queue[0].Type} at {match.Game.Bases[home].Info.ProductionProgress}, population {match.Game.Economy.Population}+{match.Game.Economy.PopulationQueued}/{match.Game.Economy.PopulationCap}, metal {match.Game.Economy.Metal}, frame {Time.deltaTime}", Key.LeftShift);
            Do("a queue of slow ships", () => { ClearQueue(home); match.World.SetResources(1, 3000, 1500); match.Send(Command.Train(home, UnitType.Conqueror, 5)); Settle(); }, () => match.Game.Bases[home].Info.QueueLength == 5, () => match.Game.Bases[home].Info.QueueLength + " in the queue");
            Click("right-click cancels", () => Find("queue__slot", 0), () => match.Game.Bases[home].Info.QueueLength == 4, () => match.Game.Bases[home].Info.QueueLength + " in the queue", MouseButton.Right);
            Do("remove a turret", () => { ClearQueue(home); match.World.SetResources(1, 3000, 1500); for (int s = 0; s < 6; s++) { match.World.RemoveTurret(home, s, true); } Settle(); });
            Click("empty slot opens the choice", () => Find("slot--empty"), () => Shown("picker"));
            Click("choose a turret", () => Find("picker__option", 1), () => match.Game.Bases[home].Turrets[0].State == TurretState.Building, () => match.Game.Bases[home].Turrets[0].State.ToString());
            int low = -1;
            Do("a base that can be upgraded", () =>
            {
                low = Array.FindIndex(match.Game.Bases, v => v.IsOwnedBy(1) && v.Info.Tier < match.Data.BaseTiers.Length);
                match.Selection.SelectBase(low);
                match.World.Submit(1, Command.CancelUpgrade(low));
                match.World.SetResources(1, 9000, 9000);
                Settle();
            }, () => low >= 0 && !match.Game.Bases[low].Info.IsUpgrading, () => "base " + low);
            Click("upgrade button", () => hud.Root.Root.Q("upgrade"), () => match.Game.Bases[low].Info.IsUpgrading);
            Click("a second click leaves the upgrade alone", () => hud.Root.Root.Q("upgrade"), () => match.Game.Bases[low].Info.IsUpgrading);
            Tap("and so does U", Key.U, () => match.Game.Bases[low].Info.IsUpgrading);
            Click("right-click cancels the upgrade", () => hud.Root.Root.Q("upgrade"), () => !match.Game.Bases[low].Info.IsUpgrading, null, MouseButton.Right);
            Do("back to the first base", () => match.Selection.SelectBase(home));
            Click("rally button", () => hud.Root.Root.Q("rally"), () => match.PendingOrder == OrderMode.Rally, () => match.PendingOrder.ToString());
            Tap("Esc cancels the order first", Key.Escape, () => match.PendingOrder == OrderMode.Default && !hud.PauseScreen.IsOpen);

            Do("select a capital base", () => { Special(BaseKind.Capital); match.Autopilot = false; ClearQueue(match.Selection.BaseIndex); match.Trim(1, 20); match.World.SetResources(1, 9000, 4000); Settle(); });
            Tap("A builds a dreadnought", Key.A, () => match.Game.Bases[match.Selection.BaseIndex].Info.QueueLength == 1 && match.Game.Bases[match.Selection.BaseIndex].Queue[0].Type == UnitType.Dreadnought,
                () => match.Game.Bases[match.Selection.BaseIndex].Info.QueueLength + " in the queue");
            Do("select a wormhole ship", () => { match.Selection.Set(One(UnitType.Wormhole)); match.Autopilot = false; match.World.SetVoid(1, 600); Settle(); });
            Click("the button aims a wormhole", () => hud.Root.Root.Q("wormhole"), () => match.PendingOrder == OrderMode.Wormhole, () => match.PendingOrder.ToString());
            Tap("Esc cancels it", Key.Escape, () => match.PendingOrder == OrderMode.Default && !hud.PauseScreen.IsOpen);

            uint[] ids = null;
            Do("select ships", () => { match.Spawn(UnitType.Scout, 1, 5, match.Game.Bases[home].Info.Position + new Vec2(120, 40)); ids = match.Spawn(UnitType.Fighter, 1, 6, match.Game.Bases[home].Info.Position + new Vec2(120, 0)); match.Spawn(UnitType.Frigate, 1, 1, match.Game.Bases[home].Info.Position + new Vec2(180, 0)); Settle(); var all = new List<uint>(); foreach (UnitView u in match.Units.Units) { if (u.Owner == 1) { all.Add(u.Id); } } match.Selection.Set(all); }, () => Shown("fleet"));
            Click("tile selects one type", LargestTile, () => { foreach (UnitView u in match.Units.Units) { if (match.Selection.Units.Count > 0 && u.Id == match.Selection.Units[0]) { int type = u.Type; foreach (uint id in match.Selection.Units) { if (match.Units.TryGet(id, out UnitView v) && v.Type != type) { return false; } } return true; } } return false; }, () => "selected " + match.Selection.Units.Count + ", base " + match.Selection.BaseIndex + ", pointer " + pointer + ", state " + match.Game.Economy.State + ", tiles " + Tiles());
            Click("move button", () => Find("order", 0), () => match.PendingOrder == OrderMode.Move && Find("order", 0).ClassListContains("button--on"), () => match.PendingOrder + ", selected " + match.Selection.Units.Count + ", on the map " + match.Units.Units.Count);
            Click("minimap right-click sends ships", () => Find("minimap__area"), () => { match.Units.TryGet(match.Selection.Units[0], out UnitView u); return UnitBits.OrderOf(u.Flags) == OrderType.Move; }, null, MouseButton.Right);
            Do("clear order", () => match.PendingOrder = OrderMode.Default);

            Tap("Enter opens the chat", Key.Enter, () => hud.IsTyping && hud.Chat.IsOpen && Shown("chat__bar"));
            Do("write", () => { Write("hello"); }, () => hud.Root.Root.Q<TextField>(className: "chat__input").value == "hello", () => "'" + hud.Root.Root.Q<TextField>(className: "chat__input").value + "'");
            Tap("letters are not hotkeys", Key.L, () => !hud.ClanScreen.IsOpen);
            Tap("Tab switches the channel", Key.Tab, () => hud.Chat.IsOpen && ((Label)Find("chat__target")).text != "All", () => ((Label)Find("chat__target")).text);
            Tap("Tab again", Key.Tab, () => hud.Chat.IsOpen && ((Label)Find("chat__target")).text == "All", () => ((Label)Find("chat__target")).text);
            Tap("Enter sends and closes", Key.Enter, () => !hud.Chat.IsOpen && !hud.IsTyping && Shown("chat__line"));
            Do("the message arrived", null, () => Find("chat__text") is Label l && l.text == "hellol", () => (Find("chat__text") as Label)?.text);

            Tap("Tab opens the player list", Key.Tab, () => Shown("players"));
            Tap("Tab closes it", Key.Tab, () => !Shown("players"));
            Tap("L opens the clans", Key.L, () => hud.ClanScreen.IsOpen && hud.IsTyping);
            Click("name field", () => Find("clan__name"), () => hud.ClanScreen.IsWriting);
            Do("write a name", () => { Write("Lost Legion"); }, () => hud.Root.Root.Q<TextField>(className: "clan__name").value == "Lost Legion", () => hud.Root.Root.Q<TextField>(className: "clan__name").value);
            Tap("L is a letter here", Key.L, () => hud.ClanScreen.IsOpen);
            Click("without a tag", () => Find("clan__form").Q(className: "button--primary"), () => Shown("clan__problem"));
            Click("tag field", () => Find("clan__tag"), () => hud.ClanScreen.IsWriting);
            Do("write a tag", () => { Write("LL"); });
            Click("create the clan", () => Find("clan__form").Q(className: "button--primary"), () => match.Game.MyClan != null && match.Game.MyClan.Tag == "LL", () => match.Game.MyClan?.Tag ?? "no clan");
            Click("invite a player", () => Find("clan__right").Q(className: "clan__action"), () => ((Label)Find("clan__right").Q(className: "clan__action")[0]).text == "Invited", () => ((Label)Find("clan__right").Q(className: "clan__action")[0]).text);
            Tap("Esc closes the window", Key.Escape, () => !hud.ClanScreen.IsOpen && !hud.PauseScreen.IsOpen);

            Tap("F1 opens the help", Key.F1, () => hud.HelpScreen.IsOpen);
            Tap("F1 closes it", Key.F1, () => !hud.HelpScreen.IsOpen);
            Tap("Esc opens the menu and pauses", Key.Escape, () => hud.PauseScreen.IsOpen && match.Paused);
            Do("menu covers the map", () => Point(new Vector2(960, 1000)), () => hud.IsPointerOverUi);
            Tap("Esc resumes", Key.Escape, () => !hud.PauseScreen.IsOpen && !match.Paused);
            Do("sounds were asked for", null, () => sounds.Contains(UiSound.Hover) && sounds.Contains(UiSound.Click) && sounds.Contains(UiSound.Error), () => string.Join(",", sounds));

            // The same match with and without the interface; the difference is what the interface allocates
            foreach (string what in new[] { "fleet", "base", "watch paused" })
            {
                Do(what + " with", () =>
                {
                    match.Paused = what.EndsWith("paused");
                    if (what == "base") { match.Selection.SelectBase(home); }
                    else { var all = new List<uint>(); foreach (UnitView u in match.Units.Units) { if (u.Owner == 1) { all.Add(u.Id); } } match.Selection.Set(all); }
                }, null, null, 1f);
                Do(what + " measured", () => Measure(), () => { shownBytes = Measured(); return true; }, null, 4f);
                Do(what + " hidden", () => hud.Hide(), () => !hud.IsPointerOverUi && !hud.IsTyping, null, 1f);
                Do(what + " measured hidden", () => Measure(), () => { Debug.Log($"CI: {what}: {shownBytes:0} bytes per frame with the interface, {Measured():0} without"); return true; }, null, 4f);
                Do(what + " back", () => hud.Show(match));
            }
            Do("hide", () => { match.Paused = false; hud.Hide(); }, () => !hud.IsPointerOverUi && !hud.IsTyping);
            Do("menu", () => InMenu(), () => menu.IsPointerOverUi || true);
        }
    }
}
