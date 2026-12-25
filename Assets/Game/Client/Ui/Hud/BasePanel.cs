using System;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>The selected base: who owns it, its turret ring and what it builds.</summary>
    internal sealed class BasePanel : VisualElement
    {
        /// <summary>One turret position. Sits where the turret stands in the world, seen from above.</summary>
        private sealed class TurretSlot : UiButton
        {
            private readonly PictureView picture = new PictureView("slot__picture", "slot__icon");
            private readonly UiButton cancel;
            private float ring = -1f;
            private Color ringColor;
            private TurretState state = (TurretState)99;
            private bool own;

            public TurretSlot(Action cancelClicked) : base("slot")
            {
                cancel = UiButton.WithIcon(Icon.Close, "slot__cancel", cancelClicked);
                cancel.Tip("Cancel construction", "Refunds the full cost.");
                this.With(picture, cancel);
                generateVisualContent += Draw;
            }

            public void Set(HudState hud, in TurretInfo turret, int owner, bool isOwn, bool visible)
            {
                if (state != turret.State || own != isOwn)
                {
                    state = turret.State;
                    own = isOwn;
                    EnableInClassList("slot--empty", state == TurretState.Empty);
                    EnableInClassList("slot--building", state == TurretState.Building);
                    EnableInClassList("slot--own", own);
                    cancel.Show(own && state == TurretState.Building);
                    MarkDirtyRepaint();
                }
                bool stands = turret.State != TurretState.Empty;
                picture.Set(stands ? hud.Pictures.Turret(turret.Type, owner) : null, stands ? Icons.Of(turret.Type) : own ? Icon.Plus : Icon.None);
                float share = turret.State == TurretState.Building ? turret.Progress :
                    turret.State == TurretState.Active && turret.MaxHp > 0f ? turret.Hp / turret.MaxHp : 0f;
                Color color = turret.State == TurretState.Building ? new Color(0.56f, 0.77f, 0.88f) :
                    share > 0.6f ? new Color(0.49f, 0.76f, 0.61f) : share > 0.3f ? new Color(0.90f, 0.68f, 0.32f) : new Color(0.89f, 0.44f, 0.38f);
                if (Mathf.Abs(share - ring) < 0.004f && color == ringColor) { return; }
                ring = share;
                ringColor = color;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D p = context.painter2D;
                Vector2 c = contentRect.center;
                float r = contentRect.width * 0.5f - 2f;
                p.lineWidth = 2.5f;
                p.lineCap = LineCap.Butt;
                p.strokeColor = new Color(0.75f, 0.85f, 0.95f, state == TurretState.Empty ? 0.16f : 0.14f);
                if (state == TurretState.Empty)
                {
                    p.lineWidth = 1.25f;
                    for (int i = 0; i < 12; i++) { p.BeginPath(); p.Arc(c, r, i * 30f + 4f, i * 30f + 22f); p.Stroke(); }
                    return;
                }
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Stroke();
                if (ring <= 0f) { return; }
                p.strokeColor = ringColor;
                p.BeginPath();
                p.Arc(c, r, -90f, -90f + 360f * Mathf.Min(ring, 0.9999f));
                p.Stroke();
            }
        }

        /// <summary>The station in the middle of the ring, with the capture progress around it.</summary>
        private sealed class Core : VisualElement
        {
            private float capture;
            private Color color, captureColor;

            public Core()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("ring__core");
                Add(new IconView(Icon.Station, "ring__station"));
                generateVisualContent += Draw;
            }

            public void Set(Color owner, float progress, Color by)
            {
                if (owner == color && Mathf.Abs(progress - capture) < 0.003f && by == captureColor) { return; }
                color = owner;
                capture = progress;
                captureColor = by;
                this.Q<IconView>().Tint = HudState.Readable(owner);
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                Painter2D p = context.painter2D;
                Vector2 c = contentRect.center;
                float r = contentRect.width * 0.5f - 2f;
                Color line = color;
                line.a = 0.5f;
                p.lineWidth = 1.25f;
                p.strokeColor = line;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Stroke();
                if (capture <= 0f) { return; }
                p.lineWidth = 4f;
                p.lineCap = LineCap.Butt;
                p.strokeColor = captureColor;
                p.BeginPath();
                p.Arc(c, r, -90f, -90f + 360f * Mathf.Min(capture, 0.9999f));
                p.Stroke();
            }
        }

        private sealed class QueueSlot : UiButton
        {
            public readonly PictureView Picture = new PictureView("queue__picture", "queue__icon");
            public readonly Bar Progress = new Bar("queue__bar");
            public int Shown = -2;
            public QueueSlot() : base("queue__slot") { this.With(Picture, Progress); }
        }

        private readonly HudState hud;
        private readonly Label title, owner, relation, tier, income, status, statusNumber, building, remaining, hint;
        private readonly RelationMark mark = new RelationMark();
        private readonly VisualElement pips, statusRow, production, facts;
        private readonly VisualElement productionLine = Ui.Box("divider");
        private readonly VisualElement whileBusy = Ui.Box("production__facts");
        private readonly Label allDone = Ui.Text("", "number"), meeting = Ui.Text("");
        private int shownAllDone = -1, shownMeeting = -1;
        private readonly Bar statusBar = new Bar("base__bar"), shieldBar = new Bar("base__bar");
        private readonly Label shield = Ui.Text("", "base__status"), shieldNumber = Ui.Text("", "number base__percent"), growth = Ui.Text("", "base__income number");
        private readonly VisualElement shieldRow;
        private readonly StructureRow structures;
        private readonly StructureLevels levels;
        private int shownShield = -1, shownShieldNumber = -1;
        private uint shownLevels;
        private readonly UiButton cancelUpgrade;
        private readonly TurretSlot[] slots = new TurretSlot[World.TurretSlots];
        private readonly QueueSlot[] queue = new QueueSlot[BaseView.QueueSlots];
        private readonly Core core = new Core();
        private readonly VisualElement ring;
        private readonly TurretPicker picker;
        private int shownBase = -1, shownTier = -1, shownStatus = -1, shownPercent = -1, shownSeconds = -1, shownOwner = -1, shownNames = -1;
        private BaseView view;

        public BasePanel(HudState hud, VisualElement overlay)
        {
            this.hud = hud;
            this.AddClasses("base");
            title = Ui.Text("", "title");
            owner = Ui.Text("", "base__owner");
            relation = Ui.Text("", "tag");
            tier = Ui.Text("", "base__tier number");
            income = Ui.Text("", "base__income number");
            status = Ui.Text("", "base__status");
            statusNumber = Ui.Text("", "number base__percent");
            cancelUpgrade = UiButton.WithIcon(Icon.Close, "base__cancel", () => { if (view != null && view.Info.IsUpgrading) { hud.ToggleUpgrade(view); } });
            cancelUpgrade.Tip("Cancel upgrade", "Refunds the full cost.");
            pips = Ui.Box("pips");
            for (int i = 0; i < hud.Data.BaseTiers.Length; i++) { pips.Add(Ui.Box("pip")); }
            facts = Ui.Box("base__facts").With(Ui.Box("base__tierrow").With(pips, tier), income, growth);
            shieldRow = Ui.Box("base__statusrow").With(Ui.Box("base__statushead").With(shield, Ui.Box("grow"), shieldNumber), shieldBar);
            structures = new StructureRow(hud);
            levels = new StructureLevels(hud);
            statusRow = Ui.Box("base__statusrow").With(
                Ui.Box("base__statushead").With(status, Ui.Box("grow"), statusNumber, cancelUpgrade), statusBar);

            ring = Ui.Box("ring");
            ring.generateVisualContent += DrawSpokes;
            ring.Add(core);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                slots[i] = new TurretSlot(() => Cancel(slot));
                float angle = i * 60f * Mathf.Deg2Rad;
                slots[i].style.left = Length.Percent(50f + Mathf.Sin(angle) * 38f);
                slots[i].style.top = Length.Percent(50f - Mathf.Cos(angle) * 38f);
                slots[i].Clicked += c => ClickSlot(slot, c);
                slots[i].Tip(t => FillSlot(t, slot));
                ring.Add(slots[i]);
            }

            building = Ui.Text("", "production__name");
            remaining = Ui.Text("", "production__time number");
            hint = Ui.Text("Nothing in production", "production__idle");
            VisualElement row = Ui.Box("queue");
            for (int i = 0; i < queue.Length; i++)
            {
                int position = i;
                queue[i] = new QueueSlot();
                queue[i].Clicked += c => ClickQueue(position, c);
                queue[i].Tip(t => FillQueue(t, position));
                row.Add(queue[i]);
            }
            production = Ui.Box("production").With(
                Ui.Text("Production", "heading"), row,
                Ui.Box("production__now").With(building, hint, Ui.Box("grow"), remaining),
                whileBusy.With(
                    Ui.Box("production__fact").With(Ui.Text("Queue finished in"), allDone),
                    Ui.Box("production__fact").With(Ui.Text("New ships"), meeting)));

            this.With(
                Ui.Box("base__info").With(title, Ui.Box("base__ownerrow").With(mark, owner, relation), facts, levels, Ui.Box("grow"), shieldRow, statusRow),
                Ui.Box("divider"),
                Ui.Box("base__main").With(Ui.Box("base__top").With(ring, productionLine, production), structures));

            picker = new TurretPicker(hud);
            overlay.Add(picker);
        }

        public bool PickerOpen => picker.IsShown();
        public void ClosePicker() => picker.Close();

        public void HandleKeys(UnityEngine.InputSystem.Keyboard keys)
        {
            if (hud.OwnsSelectedBase(out _) && !keys.ctrlKey.isPressed && !keys.altKey.isPressed) { structures.HandleKeys(keys); }
        }

        internal void PressStructure(StructureType type) => structures.Press(type);

        public void Refresh(int index)
        {
            view = hud.Bases[index];
            if (index != shownBase)
            {
                shownBase = index;
                shownTier = shownStatus = shownPercent = shownSeconds = shownOwner = shownShield = shownShieldNumber = -1;
                title.text = Words.BaseName(index);
                picker.Close();
            }
            BaseInfo info = view.Info;
            bool own = hud.OwnsSelectedBase(out _);
            ShowOwner(info);
            ShowTier(info, own);
            ShowShield(info);
            ShowStatus(info, own);
            structures.Show(own);
            levels.Show(!own && info.IsExplored);
            if (own) { structures.Refresh(view); } else { levels.Set(info); }

            Color by = info.CapturingFaction > 0 ? hud.TextColorOf(info.CapturingFaction) : Color.white;
            core.Set(info.IsExplored ? hud.ColorOf(info.Owner) : new Color(0.4f, 0.44f, 0.48f), info.IsVisible ? info.CaptureProgress : 0f, by);
            EnableInClassList("base--unseen", !info.IsVisible);
            for (int i = 0; i < slots.Length; i++) { slots[i].Set(hud, view.Turrets[i], info.Owner, own, info.IsVisible); }
            if (picker.IsShown())
            {
                if (own && view.Turrets[picker.Slot].State == TurretState.Empty) { picker.Refresh(); } else { picker.Close(); }
            }
            production.Show(own);
            productionLine.Show(own);
            parent.EnableInClassList("selection--compact", !own);
            parent.EnableInClassList("selection--base", own);
            EnableInClassList("base--foreign", !own);
            if (own) { ShowQueue(info); }
        }

        private void ShowOwner(in BaseInfo info)
        {
            int key = info.IsExplored ? info.Owner : -2;
            Relation side = info.IsExplored ? hud.RelationTo(info.Owner) : Relation.Neutral;
            key = key * 8 + (int)side;
            if (key == shownOwner && shownNames == hud.NamesVersion) { return; }
            shownOwner = key;
            shownNames = hud.NamesVersion;
            mark.Set(side, info.IsExplored ? hud.ColorOf(info.Owner) : HudState.NeutralColor);
            owner.text = !info.IsExplored ? "Unknown" : side == Relation.Neutral ? "No owner" : hud.TaggedNameOf(info.Owner);
            relation.text = HudState.Name(side);
            relation.Show(info.IsExplored && side != Relation.Other && side != Relation.Neutral);
            relation.EnableInClassList("tag--own", side == Relation.Own);
            relation.EnableInClassList("tag--ally", side == Relation.Ally);
            relation.EnableInClassList("tag--enemy", side == Relation.Enemy);
        }

        private void ShowTier(in BaseInfo info, bool own)
        {
            int key = info.IsExplored ? info.Tier * 2 + (own ? 1 : 0) : 0;
            if (key == shownTier && info.Levels == shownLevels) { return; }
            shownTier = key;
            shownLevels = info.Levels;
            facts.Show(info.IsExplored);
            if (!info.IsExplored) { return; }
            for (int i = 0; i < pips.childCount; i++) { pips[i].EnableInClassList("pip--on", i < info.Tier); }
            hud.Text.Clear().Add("Tier ").Add(info.Tier).To(tier);
            hud.Text.Clear().Add('+').AddShort(hud.LevelOf(view, StructureType.Refinery).MetalPerSecond, 1).Add(" metal, +")
                .AddShort(hud.LevelOf(view, StructureType.Reactor).EnergyPerSecond, 1).Add(" energy per second").To(income);
            hud.Text.Clear().Add("Structures up to level ").Add(hud.TierOf(view).MaxStructureLevel).To(growth);
            growth.Show(own);
        }

        private void ShowShield(in BaseInfo info)
        {
            StructureLevelDef def = hud.LevelOf(view, StructureType.Shield);
            bool any = info.IsExplored && def.ShieldHp > 0f;
            shieldRow.Show(any);
            if (!any) { return; }
            int down = hud.SecondsUntil(info.ShieldDownUntil);
            int state = (down > 0 ? 1 : 0) + info.LevelOf(StructureType.Shield) * 2;
            if (state != shownShield)
            {
                shownShield = state;
                shownShieldNumber = -1;
                if (down > 0) { shield.text = "Shield down, back in"; }
                else { hud.Text.Clear().Add("Shield, ").Add(Mathf.RoundToInt(def.ShieldReduction * 100f)).Add("% less damage").To(shield); }
                shieldBar.Tone = down > 0 ? "bad" : "";
                shieldRow.EnableInClassList("base__statusrow--danger", down > 0);
            }
            shieldBar.Value = down > 0 ? 1f - down / hud.Data.ShieldDownTime : info.ShieldHp / def.ShieldHp;
            int number = down > 0 ? down : Mathf.CeilToInt(info.ShieldHp);
            if (number == shownShieldNumber) { return; }
            shownShieldNumber = number;
            hud.Text.Clear();
            if (down > 0) { hud.Text.AddClock(number); } else { hud.Text.Add(number); }
            hud.Text.To(shieldNumber);
        }

        private void ShowStatus(in BaseInfo info, bool own)
        {
            int state;
            float progress = 0f;
            int safe = hud.SecondsUntil(info.ProtectedUntil);
            if (!info.IsExplored) { state = 1; }
            else if (!info.IsVisible) { state = 2; }
            else if (info.CaptureProgress > 0f) { state = info.IsContested ? 4 : 3; progress = info.CaptureProgress; }
            else if (info.IsUpgrading) { state = 5; progress = info.UpgradeProgress; }
            else if (info.IsHome) { state = 11; }
            else if (safe > 0) { state = 10; progress = safe / hud.Data.CaptureProtection; }
            else if (info.IsConquerable) { state = own || hud.RelationTo(info.Owner) == Relation.Ally ? 6 : hud.IsWatching ? 9 : 7; }
            else if (!hud.IsWatching && (info.Owner == 0 || hud.RelationTo(info.Owner) == Relation.Enemy)) { state = 8; }
            else { state = 0; }

            int key = state * 1000 + info.CapturingFaction;
            if (key != shownStatus)
            {
                shownStatus = key;
                shownPercent = -1;
                switch (state)
                {
                    case 1: status.text = "Not explored yet. Send a scout."; break;
                    case 2: status.text = "Out of sight. This is what you last saw."; break;
                    case 3: status.text = info.CapturingFaction == hud.Faction ? "You are capturing it" : hud.NameOf(info.CapturingFaction) + " is capturing it"; break;
                    case 4: status.text = "Capture blocked, both sides are here"; break;
                    case 5: status.text = "Upgrading to tier " + (info.Tier + 1); break;
                    case 6: status.text = "No turrets left. Any conqueror can take it."; break;
                    case 7: status.text = "No turrets left. Send a conqueror."; break;
                    case 8: status.text = "Destroy the turrets, then send a conqueror."; break;
                    case 9: status.text = "No turrets left"; break;
                    case 10: status.text = own ? "Just captured. Turrets can't be hurt for" : "Just captured. Its turrets can't be hurt for"; break;
                    case 11: status.text = own ? "Your home base. It can't be damaged or taken." : "A home base. It can't be damaged or taken."; break;
                    default: status.text = ""; break;
                }
                bool bar = state >= 3 && state <= 5 || state == 10;
                statusRow.Show(state != 0);
                statusBar.Show(bar);
                statusNumber.Show(bar);
                cancelUpgrade.Show(state == 5 && own);
                bool danger = own && (state == 3 || state == 4 || state == 6);
                statusRow.EnableInClassList("base__statusrow--danger", danger);
                statusBar.Tone = danger ? "bad" : state == 4 ? "warn" : "";
            }
            statusBar.Value = progress;
            int percent = state == 10 ? safe : Mathf.FloorToInt(progress * 100f);
            if (percent == shownPercent) { return; }
            shownPercent = percent;
            hud.Text.Clear();
            if (state == 10) { hud.Text.AddClock(safe); } else { hud.Text.Add(percent).Add('%'); }
            hud.Text.To(statusNumber);
        }

        private void ShowQueue(in BaseInfo info)
        {
            for (int i = 0; i < queue.Length; i++)
            {
                int type = i < info.QueueLength ? (int)view.Queue[i] : -1;
                if (type != queue[i].Shown)
                {
                    queue[i].Shown = type;
                    queue[i].Picture.Set(type >= 0 ? hud.Pictures.Unit((UnitType)type, hud.Faction) : null, type >= 0 ? Icons.Of((UnitType)type) : Icon.None);
                    queue[i].EnableInClassList("queue__slot--empty", type < 0);
                }
            }
            bool busy = info.QueueLength > 0;
            float work = 0f;
            for (int i = 0; i < info.QueueLength && i < queue.Length; i++) { work += hud.Data.Units[(int)view.Queue[i]].BuildTime * (i == 0 ? 1f - info.ProductionProgress : 1f); }
            int total = Mathf.CeilToInt(work / hud.BuildSpeedOf(view));
            if (total != shownAllDone)
            {
                shownAllDone = total;
                hud.Text.Clear();
                if (total > 0) { hud.Text.AddClock(total); } else { hud.Text.Add('-'); }
                hud.Text.To(allDone);
            }
            int rally = info.HasRally ? 1 : 0;
            if (rally != shownMeeting) { shownMeeting = rally; meeting.text = rally == 1 ? "Go to the rally point" : "Wait at the base"; }
            queue[0].Progress.Show(busy);
            queue[0].Progress.Value = busy ? info.ProductionProgress : 0f;
            building.Show(busy);
            remaining.Show(busy);
            hint.Show(!busy);
            whileBusy.Show(busy);
            if (!busy) { shownSeconds = -1; return; }
            UnitDef unit = hud.Data.Units[(int)view.Queue[0]];
            int seconds = Mathf.CeilToInt(unit.BuildTime / hud.BuildSpeedOf(view) * (1f - info.ProductionProgress));
            if (building.text != unit.Name) { building.text = unit.Name; }
            if (seconds == shownSeconds) { return; }
            shownSeconds = seconds;
            hud.Text.Clear().Add(seconds).Add(" s left").To(remaining);
        }

        internal void PressSlot(int slot) => ClickSlot(slot, new UiClick(false, false, 1));

        private void ClickSlot(int slot, UiClick click)
        {
            if (!hud.OwnsSelectedBase(out BaseView own)) { return; }
            TurretState state = own.Turrets[slot].State;
            if (state == TurretState.Building && click.Right) { Cancel(slot); return; }
            if (state != TurretState.Empty || click.Right) { picker.Close(); return; }
            if (picker.IsShown() && picker.Slot == slot) { picker.Close(); return; }
            picker.Open(own.Info.Index, slot, slots[slot]);
        }

        private void Cancel(int slot)
        {
            if (view != null && view.Turrets[slot].State == TurretState.Building) { hud.Context.Send(Command.CancelTurret(view.Info.Index, slot)); }
        }

        private void ClickQueue(int position, UiClick click)
        {
            if (click.Right && view != null && position < view.Info.QueueLength) { hud.Context.Send(Command.CancelTraining(view.Info.Index, position)); }
        }

        private void FillQueue(Tip t, int position)
        {
            if (view == null) { return; }
            if (position >= view.Info.QueueLength) { t.Title = "Free slot"; t.Body = "Order ships with the buttons on the right."; return; }
            UnitDef unit = hud.Data.Units[(int)view.Queue[position]];
            t.Title = unit.Name;
            t.HasCost = true;
            t.Cost = unit.Cost;
            t.Body = "Right-click to cancel and get the full cost back.";
        }

        private void FillSlot(Tip t, int slot)
        {
            if (view == null) { return; }
            TurretInfo turret = view.Turrets[slot];
            if (turret.State == TurretState.Empty)
            {
                bool own = hud.OwnsSelectedBase(out _);
                t.Title = !view.Info.IsVisible ? "Unknown" : own ? "Build a turret" : "Empty slot";
                t.Body = !view.Info.IsVisible ? "You need to see the base to know its turrets." : own ? "Click to choose one." : null;
                return;
            }
            TurretDef def = hud.Data.Turrets[(int)turret.Type];
            t.Title = def.Name + " turret";
            TextBuffer text = hud.Text.Clear();
            if (turret.State == TurretState.Building)
            {
                int seconds = Mathf.CeilToInt(def.BuildTime / hud.BuildSpeedOf(view) * (1f - turret.Progress));
                text.Add("Under construction, ").Add(seconds).Add(" s left. ");
            }
            text.Add("Hull ").Add(Mathf.CeilToInt(turret.Hp)).Add(" / ").Add(Mathf.CeilToInt(turret.MaxHp)).Add(". Range ").AddShort(def.Weapon.Range, 0).Add('.');
            t.Body = text.ToString();
        }

        private static void DrawSpokes(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Rect r = context.visualElement.contentRect;
            Vector2 c = r.center;
            float reach = r.width * 0.38f;
            p.lineWidth = 1f;
            p.strokeColor = new Color(0.75f, 0.85f, 0.95f, 0.12f);
            p.BeginPath();
            p.Arc(c, reach, 0f, 360f);
            p.Stroke();
            for (int i = 0; i < World.TurretSlots; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                p.BeginPath();
                p.MoveTo(c + d * 33f);
                p.LineTo(c + d * (reach - 21f));
                p.Stroke();
            }
        }
    }

    /// <summary>The small menu that opens on an empty turret slot.</summary>
    internal sealed class TurretPicker : VisualElement
    {
        private readonly HudState hud;
        private readonly UiButton[] options;
        private readonly PictureView[] pictures;
        private int baseIndex;
        private VisualElement anchor;

        public int Slot { get; private set; }

        public TurretPicker(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("panel picker");
            Add(Ui.Text("Build a turret", "heading"));
            options = new UiButton[hud.Data.Turrets.Length];
            pictures = new PictureView[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                var type = (TurretType)i;
                TurretDef def = hud.Data.Turrets[i];
                var button = new UiButton("picker__option", c => { if (!c.Right) { Build(type); } });
                pictures[i] = new PictureView("picker__picture", "picker__icon");
                button.With(pictures[i],
                    Ui.Box("picker__text").With(Ui.Text(def.Name, "picker__name"), CostView.Create(def.Cost)));
                button.Tip(t =>
                {
                    t.Title = def.Name + " turret";
                    t.HasCost = true;
                    t.Cost = def.Cost;
                    t.Seconds = def.BuildTime / hud.BuildSpeedOf(hud.Bases[baseIndex]);
                    t.Body = hud.Text.Clear().Add(Words.About(type)).Add(" Range ").AddShort(def.Weapon.Range, 0).Add(", ")
                        .AddShort(def.Weapon.Damage / def.Weapon.Cooldown, 0).Add(" damage per second.").ToString();
                    t.Problem = hud.WhyNotAfford(def.Cost);
                });
                options[i] = button;
                Add(button);
            }
            RegisterCallback<GeometryChangedEvent>(_ => Place());
            this.Show(false);
        }

        public void Open(int index, int slot, VisualElement at)
        {
            baseIndex = index;
            Slot = slot;
            anchor = at;
            this.Show(true);
            Refresh();
            Place();
        }

        public void Close() => this.Show(false);

        public void Refresh()
        {
            for (int i = 0; i < options.Length; i++)
            {
                options[i].Blocked = !hud.CanAfford(hud.Data.Turrets[i].Cost);
                pictures[i].Set(hud.Pictures.Turret((TurretType)i, hud.Faction), Icons.Of((TurretType)i));
            }
        }

        private void Build(TurretType type)
        {
            string problem = hud.WhyNotAfford(hud.Data.Turrets[(int)type].Cost);
            if (problem != null) { hud.Refuse(problem); return; }
            hud.Context.Send(Command.BuildTurret(baseIndex, Slot, type));
            Close();
        }

        private void Place()
        {
            if (anchor == null || parent == null || !this.IsShown()) { return; }
            Rect at = parent.WorldToLocal(anchor.worldBound), screen = parent.contentRect;
            style.left = Mathf.Round(Mathf.Clamp(at.center.x - layout.width * 0.5f, 8f, Mathf.Max(8f, screen.width - layout.width - 8f)));
            // Above the whole panel, so the other slots and the queue stay in sight
            VisualElement panel = anchor.FirstOfType<BasePanel>()?.parent ?? anchor;
            style.top = Mathf.Round(Mathf.Max(8f, parent.WorldToLocal(panel.worldBound).yMin - layout.height - 6f));
        }
    }

    internal static class CostView
    {
        public static VisualElement Create(Cost cost)
        {
            VisualElement box = Ui.Box("cost");
            var text = new TextBuffer();
            if (cost.Metal > 0) { box.Add(Ui.Box("amount metal").With(new IconView(Icon.Metal), Ui.Text(text.Clear().Add(cost.Metal).ToString(), "number"))); }
            if (cost.Energy > 0) { box.Add(Ui.Box("amount energy").With(new IconView(Icon.Energy), Ui.Text(text.Clear().Add(cost.Energy).ToString(), "number"))); }
            return box;
        }
    }
}
