using System;
using System.Collections;
using System.Linq;
using Rts.Client.Ui;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace Rts.Client
{
    // Plays with a mouse and a keyboard that don't exist: RTS.exe -selftest [folder] -hands. The events take the same
    // way through the input system as real ones, so this also covers what lies between a click and an order.
    internal sealed partial class SelfTest
    {
        private Mouse mouse;
        private Keyboard keyboard;
        private Vector2 pointer;
        private ushort buttons;

        private IEnumerator Hands(GameApp app)
        {
            // The real ones must not interfere, and the window may be in the background
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.Where(d => d is Pointer || d is Keyboard).ToArray()) { InputSystem.DisableDevice(device); }
            mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            mouse.MakeCurrent();
            keyboard.MakeCurrent();
            report.WriteLine("focused: " + Application.isFocused);
            yield return MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));

            // Menu
            yield return ClickText("Settings");
            Check(Find("Interface size") != null || FindClass("window--settings") != null, "the settings open");
            yield return Tap(Key.Escape);
            Check(FindClass("window--settings") == null, "Esc closes the settings");
            yield return ClickText("Play against AIs");
            Check(Find("Start match") != null, "the match setup opens");
            yield return ClickText("Start match");
            yield return Until(() => app.Match != null && app.Match.Game.IsReady && Own(app.Match) > 3 && Home(app.Match) != null, 25f, "a match starts from the menu");
            if (failed) { yield return Picture("hands_failed"); yield break; }
            MatchView match = app.Match;
            yield return new WaitForSecondsRealtime(1.5f);

            // Selecting with a box around all own ships, then sending them away with the right button
            UnitView[] ships = match.Units.Units.Where(u => u.Owner == match.Game.Faction).ToArray();
            Vector3 middle = ships.Aggregate(Vector3.zero, (sum, u) => sum + u.Position) / ships.Length;
            match.Camera.FocusOn(middle, true);
            match.Camera.SetDistance(170f, true);
            yield return Frames(3);
            Vector2 low = new Vector2(float.MaxValue, float.MaxValue), high = -low;
            foreach (UnitView ship in ships) { Vector2 at = OnScreen(match, ship.Position); low = Vector2.Min(low, at); high = Vector2.Max(high, at); }
            yield return Drag(low - Vector2.one * 40f, high + Vector2.one * 40f, MouseButton.Left);
            Check(match.Selection.Units.Count >= ships.Length, $"a box selects ships ({match.Selection.Units.Count} of {ships.Length})");
            yield return Hold(Key.LeftCtrl, () => Tap(Key.Digit1));
            uint first = ships[0].Id;
            Vector3 start = ships[0].Position, home = Home(match).Info.Position.ToWorld();
            // To the side: below the ships would be the selection panel, and clicks on that are not orders
            Vector3 right = match.Camera.transform.right;
            Vector3 target = middle + right * (Vector3.Dot(middle - home, right) < 0f ? -45f : 45f);
            yield return ClickAt(OnScreen(match, target), MouseButton.Right);
            yield return Picture("hands_order");
            yield return Until(() => match.Units.TryGet(first, out UnitView now) && Vector3.Distance(now.Position, start) > 15f, 10f, "a right click sends them");

            // Pointing at a ship shows how far it shoots
            if (match.Units.TryGet(first, out UnitView pointed))
            {
                match.Camera.FocusOn(pointed.Position, true);
                yield return Frames(3);
                for (int i = 0; i < 20 && match.PointedUnit == 0; i++)
                {
                    if (match.Units.TryGet(first, out pointed)) { yield return MoveTo(OnScreen(match, pointed.Position)); }
                }
                Check(match.PointedUnit != 0, "the pointer finds a ship");
                yield return Frames(3);
                yield return Picture("hands_range");
            }

            // The base, its keys, its buttons and its turret ring
            match.Camera.FocusOn(home, true);
            yield return Frames(3);
            yield return ClickAt(OnScreen(match, home));
            Check(match.Selection.BaseIndex == Home(match).Info.Index, "a click selects the base");
            int queued = Home(match).Info.QueueLength;
            yield return Tap(Key.Q);
            yield return Until(() => Home(match).Info.QueueLength > queued, 5f, "Q builds a scout");
            queued = Home(match).Info.QueueLength;
            yield return ClickElement(FindClass("order--priced"));
            yield return Until(() => Home(match).Info.QueueLength > queued, 5f, "the button builds another");
            yield return ClickElement(FindClass("slot--empty"));
            yield return Frames(4);
            yield return Picture("hands_base");
            VisualElement turret = FindClass("picker__option");
            Check(turret != null, "a free turret slot opens the choice");
            if (turret != null)
            {
                yield return ClickElement(turret);
                yield return Until(() => Home(match).Turrets.Any(t => t.State == TurretState.Building), 8f, "a click builds the turret");
            }

            yield return Tap(Key.Z);
            yield return Until(() => Home(match).Info.IsUpgradingStructure(StructureType.Refinery), 5f, "Z upgrades the refinery");

            // Groups, order modes
            yield return Tap(Key.Digit1);
            Check(match.Selection.Units.Count >= ships.Length, "1 brings the group back");
            yield return Tap(Key.A);
            Check(match.PendingOrder == OrderMode.AttackMove, "A waits for a target");
            yield return Tap(Key.Escape);
            Check(match.PendingOrder == OrderMode.Default && FindClass("window--menu") == null, "Esc cancels it");
            yield return ClickAt(new Vector2(Screen.width * 0.62f, Screen.height * 0.8f));
            Check(match.Selection.Units.Count == 0, "a click on nothing deselects");

            // Camera
            float zoom = match.Camera.ZoomFraction;
            pointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.6f);
            for (int i = 0; i < 4; i++) { yield return Wheel(-1f); }
            yield return new WaitForSecondsRealtime(0.5f);
            if (Application.isFocused)
            {
                Check(match.Camera.ZoomFraction > zoom + 0.02f, "the wheel zooms out");
                Vector3 before = match.Camera.Focus;
                yield return Drag(pointer, pointer + new Vector2(260f, 0f), MouseButton.Middle);
                Check(Vector3.Distance(before, match.Camera.Focus) > 10f, "the middle button drags the map");
                before = match.Camera.Focus;
                yield return Press(Key.LeftArrow);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Press();
                Check(Vector3.Distance(before, match.Camera.Focus) > 10f, "arrow keys move the camera");
            }
            else { report.WriteLine("SKIP camera: the window has no focus"); }
            yield return ClickElement(FindClass("minimap__area"));
            yield return new WaitForSecondsRealtime(0.8f);
            Check(match.Camera.Focus.magnitude < 60f, $"a click in the middle of the minimap goes there ({match.Camera.Focus.magnitude:0} away)");

            // Windows
            yield return Tap(Key.Enter);
            Check(app.Hud.IsTyping, "Enter opens the chat");
            yield return Tap(Key.Escape);
            yield return Frames(3);
            Check(!app.Hud.IsTyping && FindClass("window--menu") == null, "Esc closes only the chat");
            yield return Tap(Key.L);
            Check(Find("Clans") != null, "L opens the clans");
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Picture("hands_clans");
            yield return Tap(Key.Escape);
            yield return Tap(Key.F1);
            Check(FindClass("window--help") != null, "F1 shows the controls");
            yield return Tap(Key.Escape);
            yield return Tap(Key.Escape);
            Check(FindClass("window--menu") != null && match.Paused, "Esc opens the menu and pauses");
            yield return ClickText("Leave match");
            yield return ClickText("Leave match");
            yield return Until(() => app.Match == null && Find("Continue saved match") != null, 10f, "leaving goes back to the menu");
            yield return ClickText("Continue saved match");
            yield return Until(() => app.Match != null && app.Match.Game.IsReady && Own(app.Match) > 3, 25f, "the saved match continues");
        }

        private static BaseView Home(MatchView match) => match.Game.Bases.FirstOrDefault(b => b.IsOwnedBy(match.Game.Faction));

        private static Vector2 OnScreen(MatchView match, Vector3 place) => match.Camera.GetComponent<Camera>().WorldToScreenPoint(place);

        // Finding things as a person does: by what is written on them ------------------------------------------

        private static VisualElement Search(Func<VisualElement, bool> wanted)
        {
            foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                VisualElement found = document.rootVisualElement?.Query<VisualElement>().Where(e => wanted(e) && Visible(e)).First();
                if (found != null) { return found; }
            }
            return null;
        }

        private static VisualElement Find(string text) => Search(e => e is Label label && label.text == text);
        private static VisualElement FindClass(string name) => Search(e => e.ClassListContains(name));

        private static bool Visible(VisualElement element)
        {
            if (element.worldBound.width < 2f || element.resolvedStyle.visibility == Visibility.Hidden) { return false; }
            for (VisualElement e = element; e != null; e = e.parent) { if (e.resolvedStyle.display == DisplayStyle.None) { return false; } }
            return true;
        }

        // Hands ------------------------------------------------------------------------------------------------

        private static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) { yield return null; } }

        private void SendMouse(float wheel = 0f) =>
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, buttons = buttons, scroll = new Vector2(0f, wheel) });

        private IEnumerator MoveTo(Vector2 place) { pointer = place; SendMouse(); yield return Frames(3); }

        private IEnumerator Button(MouseButton button, bool down)
        {
            ushort bit = (ushort)(1 << (int)button);
            buttons = (ushort)(down ? buttons | bit : buttons & ~bit);
            SendMouse();
            yield return Frames(3);
        }

        private IEnumerator ClickAt(Vector2 place, MouseButton button = MouseButton.Left)
        {
            yield return MoveTo(place);
            yield return Button(button, true);
            yield return Button(button, false);
        }

        private IEnumerator Drag(Vector2 from, Vector2 to, MouseButton button)
        {
            yield return MoveTo(from);
            yield return Button(button, true);
            for (int i = 1; i <= 8; i++) { yield return MoveTo(Vector2.Lerp(from, to, i / 8f)); }
            yield return Button(button, false);
        }

        private IEnumerator Wheel(float notches)
        {
            SendMouse(notches * 120f);
            yield return null;
            SendMouse();
            yield return Frames(2);
        }

        private IEnumerator ClickText(string text)
        {
            VisualElement label = null;
            float end = Time.realtimeSinceStartup + 3f;
            while ((label = Find(text)) == null && Time.realtimeSinceStartup < end) { yield return null; }
            if (label == null) { Check(false, $"\"{text}\" is on the screen"); yield break; }
            yield return ClickElement(label);
            yield return Frames(5);
        }

        private IEnumerator ClickElement(VisualElement element)
        {
            if (element == null) { Check(false, "there is something to click"); yield break; }
            Rect all = element.panel.visualTree.layout;
            Vector2 center = element.worldBound.center;
            yield return ClickAt(new Vector2(center.x / all.width * Screen.width, (1f - center.y / all.height) * Screen.height));
        }

        private IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return Frames(3);
        }

        private Key held = Key.None;

        private IEnumerator Tap(Key key)
        {
            yield return held == Key.None ? Press(key) : Press(held, key);
            yield return held == Key.None ? Press() : Press(held);
            yield return Frames(3);
        }

        private IEnumerator Hold(Key key, Func<IEnumerator> meanwhile)
        {
            held = key;
            yield return Press(key);
            yield return meanwhile();
            held = Key.None;
            yield return Press();
        }
    }

    internal static class SelfTestPlaces
    {
        public static Vector3 ToWorld(this Vec2 place) => new Vector3(place.X, 0f, place.Z);
    }
}
