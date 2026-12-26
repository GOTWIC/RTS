using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Rts.Client
{
    /// <summary>Mouse and keyboard on the battlefield: selecting, and turning clicks into orders.</summary>
    public sealed class PlayerInput
    {
        private const float DragPixels = 7f, PickPixels = 16f, DoubleClick = 0.32f;

        private static readonly Color MoveColor = new Color(0.45f, 1f, 0.55f), AttackColor = new Color(1f, 0.32f, 0.22f), CaptureColor = new Color(1f, 0.82f, 0.3f), PatrolColor = new Color(0.45f, 0.75f, 1f), WormholeColor = new Color(0.62f, 0.42f, 1f);

        private readonly MatchView match;
        private readonly Camera camera;
        private readonly List<uint> picked = new List<uint>();
        private EntityId[] ids = new EntityId[64];
        private EntityId[] some = new EntityId[64];
        private Vector2 dragStart;
        private bool pressed;
        private float lastClick = -1f, lastRecall = -1f;
        private int lastGroup = -1;
        private uint lastClicked;

        /// <summary>The rectangle being dragged, in screen pixels.</summary>
        public Rect? DragBox { get; private set; }
        /// <summary>Under the pointer: a unit id, or 0.</summary>
        public uint HoveredUnit { get; private set; }
        /// <summary>Under the pointer: a base index, or -1.</summary>
        public int HoveredBase { get; private set; } = -1;
        /// <summary>Under the pointer: base index times six plus the slot of a turret, or -1.</summary>
        public int HoveredTurret { get; private set; } = -1;

        public PlayerInput(MatchView match, Camera camera)
        {
            this.match = match;
            this.camera = camera;
        }

        private Selection Selection => match.Selection;
        private ClientGame Game => match.Game;

        public void Update(bool pointerOverUi, bool typing)
        {
            Mouse mouse = Mouse.current;
            Keyboard keys = Keyboard.current;
            bool shift = keys != null && keys.shiftKey.isPressed;

            if (keys != null && !typing) { Keys(keys, shift); }
            if (mouse == null) { return; }

            Vector2 pointer = mouse.position.ReadValue();
            HoveredUnit = 0;
            HoveredBase = HoveredTurret = -1;
            if (!pointerOverUi) { Hover(pointer); }

            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (match.PendingOrder != OrderMode.Default)
                {
                    TargetedOrder(pointer, shift);
                    if (!shift) { match.PendingOrder = OrderMode.Default; }
                }
                else { pressed = true; dragStart = pointer; }
            }
            if (pressed && mouse.leftButton.isPressed && (pointer - dragStart).magnitude > DragPixels)
            {
                Vector2 min = Vector2.Min(pointer, dragStart), max = Vector2.Max(pointer, dragStart);
                DragBox = new Rect(min, max - min);
            }
            if (pressed && !mouse.leftButton.isPressed)
            {
                pressed = false;
                if (DragBox.HasValue) { SelectBox(DragBox.Value, shift); }
                else { Click(shift, keys != null && keys.ctrlKey.isPressed); }
                DragBox = null;
            }
            if (mouse.rightButton.wasPressedThisFrame && !pointerOverUi)
            {
                if (match.PendingOrder != OrderMode.Default) { match.PendingOrder = OrderMode.Default; }
                else { SmartOrder(pointer, shift); }
            }
        }

        // Keys -----------------------------------------------------------------------------------

        private void Keys(Keyboard keys, bool shift)
        {
            for (int digit = 0; digit <= 9; digit++)
            {
                KeyControl key = keys[Key.Digit1 + (digit + 9) % 10];
                if (!key.wasPressedThisFrame) { continue; }
                if (keys.ctrlKey.isPressed)
                {
                    if (Selection.Units.Count > 0) { Selection.StoreGroup(digit); match.PlayUi("GroupSelect"); }
                    continue;
                }
                bool again = lastGroup == digit && Time.unscaledTime - lastRecall < DoubleClick;
                if (!Selection.RecallGroup(digit)) { continue; }
                if (again) { match.FocusOnSelection(); }
                lastGroup = digit;
                lastRecall = Time.unscaledTime;
                match.PlayUi("GroupSelect");
            }

            if (Selection.Units.Count == 0) { return; }
            if (keys.aKey.wasPressedThisFrame) { match.PendingOrder = OrderMode.AttackMove; }
            if (keys.mKey.wasPressedThisFrame) { match.PendingOrder = OrderMode.Move; }
            if (keys.pKey.wasPressedThisFrame) { match.PendingOrder = OrderMode.Patrol; }
            if (keys.cKey.wasPressedThisFrame && Has(UnitType.Conqueror)) { match.PendingOrder = OrderMode.Capture; }
            if (keys.wKey.wasPressedThisFrame && Has(UnitType.Wormhole)) { match.PendingOrder = OrderMode.Wormhole; }
            if (keys.sKey.wasPressedThisFrame) { match.StopSelected(); }
            if (keys.hKey.wasPressedThisFrame) { match.HoldSelected(); }
        }

        private bool Has(UnitType type)
        {
            foreach (uint id in Selection.Units) { if (match.Units.TryGet(id, out UnitView unit) && unit.Type == (int)type) { return true; } }
            return false;
        }

        // Picking --------------------------------------------------------------------------------

        private void Hover(Vector2 pointer)
        {
            float best = float.MaxValue;
            float pixelsPerUnit = Screen.height * 0.5f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (UnitView unit in match.Units.Units)
            {
                Vector3 screen = camera.WorldToScreenPoint(unit.Position);
                if (screen.z <= 0f || unit.Type >= match.Data.Units.Length) { continue; }
                float reach = Mathf.Max(PickPixels, match.Data.Units[unit.Type].Radius * 1.7f * pixelsPerUnit / screen.z);
                float distance = ((Vector2)screen - pointer).magnitude / reach;
                if (distance < 1f && distance < best) { best = distance; HoveredUnit = unit.Id; }
            }
            if (HoveredUnit != 0 || !match.Camera.TryGetGroundPoint(pointer, out Vector3 ground)) { return; }
            HoveredBase = BaseAt(ground);
            if (HoveredBase < 0) { return; }
            TurretInfo[] turrets = Game.Bases[HoveredBase].Turrets;
            for (int slot = 0; slot < turrets.Length; slot++)
            {
                if (turrets[slot].State == TurretState.Empty) { continue; }
                // Turrets stand up, and people point at the middle of what they see
                Vector2 screen = camera.WorldToScreenPoint(new Vector3(turrets[slot].Position.X, 2.5f, turrets[slot].Position.Z));
                Vector2 edge = camera.WorldToScreenPoint(new Vector3(turrets[slot].Position.X, 2.5f, turrets[slot].Position.Z) + camera.transform.right * 4.2f);
                if ((screen - pointer).magnitude < Mathf.Max(PickPixels * 0.6f, (edge - screen).magnitude)) { HoveredTurret = HoveredBase * 6 + slot; return; }
            }
        }

        private int BaseAt(Vector3 ground)
        {
            foreach (BaseView view in Game.Bases)
            {
                float radius = match.Data.RadiusOf(view.Info.Kind) + 8f;
                float dx = view.Info.Position.X - ground.x, dz = view.Info.Position.Z - ground.z;
                if (dx * dx + dz * dz < radius * radius) { return view.Info.Index; }
            }
            return -1;
        }

        private void Click(bool shift, bool control)
        {
            if (HoveredUnit != 0 && match.Units.TryGet(HoveredUnit, out UnitView unit))
            {
                bool twice = control || lastClicked == unit.Id && Time.unscaledTime - lastClick < DoubleClick;
                lastClicked = unit.Id;
                lastClick = Time.unscaledTime;
                bool own = unit.Owner == Game.Faction;
                if (twice && own && !IsCraft(unit))
                {
                    // Everything of this type on screen
                    SelectWhere(new Rect(0, 0, Screen.width, Screen.height), shift, unit.Type);
                    return;
                }
                if (own && shift && !IsCraft(unit)) { Selection.Toggle(unit.Id); }
                else
                {
                    picked.Clear();
                    // Nobody commands the craft of a carrier
                    if (IsCraft(unit)) { Selection.Clear(); return; }
                    picked.Add(unit.Id);
                    Selection.Set(picked);
                }
                match.PlayUi("UnitSelect");
                return;
            }
            if (HoveredBase >= 0) { Selection.SelectBase(HoveredBase); match.PlayUi("UnitSelect"); }
            else if (!shift) { Selection.Clear(); }
        }

        private bool IsCraft(in UnitView unit) => unit.Type < match.Data.Units.Length && match.Data.Units[unit.Type].IsCraft;

        /// <summary>The end of a wormhole at a point on the map.</summary>
        private bool TryGetWormhole(Vector3 ground, out Vec2 end)
        {
            float reach = match.Data.WormholeRadius * 1.2f;
            var at = new Vec2(ground.x, ground.z);
            foreach (WormholeInfo hole in Game.Wormholes)
            {
                end = hole.Near;
                if (hole.SeesNear && Vec2.Distance(at, end) < reach) { return true; }
                end = hole.Far;
                if (hole.SeesFar && Vec2.Distance(at, end) < reach) { return true; }
            }
            end = default;
            return false;
        }

        private void SelectBox(Rect box, bool add) => SelectWhere(box, add, -1);

        private void SelectWhere(Rect box, bool add, int type)
        {
            picked.Clear();
            foreach (UnitView unit in match.Units.Units)
            {
                if (unit.Owner != Game.Faction || type >= 0 && unit.Type != type || IsCraft(unit)) { continue; }
                Vector3 screen = camera.WorldToScreenPoint(unit.Position);
                if (screen.z > 0f && box.Contains((Vector2)screen)) { picked.Add(unit.Id); }
            }
            if (picked.Count > 0)
            {
                Selection.Set(picked, add);
                match.PlayUi(picked.Count > 1 ? "GroupSelect" : "UnitSelect");
            }
            else if (!add) { Selection.Clear(); }
        }

        // Orders ---------------------------------------------------------------------------------

        private int OwnSelected()
        {
            // A foreign unit can be selected to look at it, but not commanded
            int count = Selection.CopyTo(ref ids);
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (match.Units.TryGet(ids[i].Value, out UnitView unit) && unit.Owner == Game.Faction) { ids[kept++] = ids[i]; }
            }
            return kept;
        }

        private void SmartOrder(Vector2 pointer, bool queue)
        {
            if (!match.Camera.TryGetGroundPoint(pointer, out Vector3 ground)) { return; }
            var place = new Vec2(ground.x, ground.z);

            if (Selection.BaseIndex >= 0)
            {
                BaseView own = Game.Bases[Selection.BaseIndex];
                if (!own.IsOwnedBy(Game.Faction)) { return; }
                match.Send(HoveredBase == Selection.BaseIndex ? Command.ClearRally(Selection.BaseIndex) : Command.SetRally(Selection.BaseIndex, place));
                Confirm(ground, MoveColor, "OrderMove");
                return;
            }

            int count = OwnSelected();
            if (count == 0) { return; }
            if (TryGetWormhole(ground, out Vec2 end))
            {
                match.Send(Command.Move(ids, count, end, queue));
                Confirm(new Vector3(end.X, 0f, end.Z), WormholeColor, "OrderMove", 30f);
                return;
            }
            if (HoveredUnit != 0 && match.Units.TryGet(HoveredUnit, out UnitView unit))
            {
                var target = new EntityId(unit.Id);
                if (!Game.AreAllied(unit.Owner, Game.Faction))
                {
                    match.Send(Command.Attack(ids, count, target, queue));
                    Confirm(unit.Position, AttackColor, "OrderAttack");
                    return;
                }
                if (!Selection.Contains(unit.Id))
                {
                    match.Send(Command.Follow(ids, count, target, queue));
                    Confirm(unit.Position, MoveColor, "OrderMove");
                    return;
                }
            }
            if (HoveredBase >= 0)
            {
                BaseInfo info = Game.Bases[HoveredBase].Info;
                if (info.IsExplored && !Game.AreAllied(info.Owner, Game.Faction) || !info.IsExplored) { AttackBase(HoveredBase, count, queue); return; }
            }
            match.Send(Command.Move(ids, count, place, queue));
            Confirm(ground, MoveColor, "OrderMove");
        }

        /// <summary>Conquerors go to take the base, everyone else fights the way free.</summary>
        private void AttackBase(int index, int count, bool queue)
        {
            BaseInfo info = Game.Bases[index].Info;
            int conquerors = 0, fighters = 0;
            if (some.Length < count) { some = new EntityId[ids.Length]; }
            for (int i = 0; i < count; i++)
            {
                match.Units.TryGet(ids[i].Value, out UnitView unit);
                if (match.Data.Units[unit.Type].CanCapture) { some[conquerors++] = ids[i]; } else { ids[fighters++] = ids[i]; }
            }
            Vector3 place = new Vector3(info.Position.X, 0f, info.Position.Z);
            if (fighters > 0) { match.Send(Command.AttackMove(ids, fighters, info.Position, queue)); }
            if (conquerors > 0) { match.Send(Command.Capture(some, conquerors, index, queue)); }
            Confirm(place, conquerors > 0 ? CaptureColor : AttackColor, "OrderAttack", match.Data.RadiusOf(info.Kind) + 14f);
        }

        private void TargetedOrder(Vector2 pointer, bool queue)
        {
            if (!match.Camera.TryGetGroundPoint(pointer, out Vector3 ground)) { return; }
            var place = new Vec2(ground.x, ground.z);
            if (match.PendingOrder == OrderMode.Rally)
            {
                if (Selection.BaseIndex >= 0) { match.Send(Command.SetRally(Selection.BaseIndex, place)); Confirm(ground, MoveColor, "OrderMove"); }
                return;
            }
            int count = OwnSelected();
            if (count == 0) { return; }
            switch (match.PendingOrder)
            {
                case OrderMode.Move:
                    match.Send(Command.Move(ids, count, place, queue));
                    Confirm(ground, MoveColor, "OrderMove");
                    break;
                case OrderMode.AttackMove:
                    if (HoveredUnit != 0 && match.Units.TryGet(HoveredUnit, out UnitView unit) && unit.Owner != Game.Faction && !Game.AreAllied(unit.Owner, Game.Faction))
                    {
                        match.Send(Command.Attack(ids, count, new EntityId(unit.Id), queue));
                        Confirm(unit.Position, AttackColor, "OrderAttack");
                        break;
                    }
                    match.Send(Command.AttackMove(ids, count, place, queue));
                    Confirm(ground, AttackColor, "OrderAttack");
                    break;
                case OrderMode.Patrol:
                    match.Send(Command.Patrol(ids, count, place, queue));
                    Confirm(ground, PatrolColor, "OrderMove");
                    break;
                case OrderMode.Wormhole:
                    match.Send(Command.OpenWormhole(ids, count, place));
                    Confirm(ground, WormholeColor, "OrderMove", 40f);
                    break;
                case OrderMode.Capture:
                    int target = HoveredBase >= 0 ? HoveredBase : BaseAt(ground);
                    if (target < 0) { match.PlayUi("UiError"); break; }
                    AttackBase(target, count, queue);
                    break;
            }
        }

        private void Confirm(Vector3 place, Color color, string sound, float size = 9f)
        {
            // Readable at every zoom
            float pixels = 2f * Vector3.Distance(camera.transform.position, place) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            match.Markers.AddPing(place, color, Mathf.Max(size, pixels * 34f));
            match.PlayUi(sound);
        }
    }
}
