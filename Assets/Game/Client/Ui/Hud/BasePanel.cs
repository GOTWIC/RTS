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
            private readonly Label wait = Ui.Text("", "number slot__wait");
            private int waiting;
            private float ring = -1f;
            private Color ringColor;
            private TurretState state = (TurretState)99;
            private bool own;

            public TurretSlot(Action cancelClicked) : base("slot")
            {
                cancel = UiButton.WithIcon(Icon.Close, "slot__cancel", cancelClicked);
                cancel.Tip("Cancel");
                wait.Show(false);
                this.With(picture, wait, cancel);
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
                int seconds = stands || !own ? 0 : hud.SecondsUntil(turret.BlockedUntil);
                if (seconds != waiting)
                {
                    waiting = seconds;
                    wait.Show(seconds > 0);
                    hud.Text.Clear().Add(seconds).To(wait);
                }
                picture.Set(stands ? hud.Pictures.Turret(turret.Type, owner) : null, stands ? Icons.Of(turret.Type) : own && seconds == 0 ? Icon.Plus : Icon.None);
                float share = turret.State == TurretState.Building ? turret.Progress :
                    turret.State == TurretState.Active && turret.MaxHp > 0f ? turret.Hp / turret.MaxHp : seconds > 0 ? 1f - seconds / Mathf.Max(1f, hud.Data.TurretRebuildDelay) : 0f;
                Color color = !stands ? new Color(0.62f, 0.68f, 0.74f) : turret.State == TurretState.Building ? new Color(0.56f, 0.77f, 0.88f) :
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
                if (state == TurretState.Empty && waiting == 0)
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
            private readonly IconView icon = new IconView(Icon.Station, "ring__station");
            private float capture;
            private Color color, captureColor;

            public Icon Icon { set => icon.Icon = value; }

            public Core()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("ring__core");
                Add(icon);
                generateVisualContent += Draw;
            }

            public void Set(Color owner, float progress, Color by)
            {
                if (owner == color && Mathf.Abs(progress - capture) < 0.003f && by == captureColor) { return; }
                color = owner;
                capture = progress;
                captureColor = by;
                icon.Tint = HudState.Readable(owner);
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
            public readonly Label Number = Ui.Text("", "queue__number number");
            public int Shown = -1, ShownNumber = -1;
            public QueueSlot() : base("queue__slot") { this.With(Picture, Ui.Box("queue__shade"), Number, Progress); this.Show(false); }
        }

        private readonly HudState hud;
        private readonly Label title, owner, kind, tier, metal, energy, voidEnergy, status, statusNumber, building, remaining, total;
        private readonly RelationMark mark = new RelationMark();
        private readonly VisualElement pips, statusRow, production, facts;
        private readonly VisualElement productionLine = Ui.Box("divider");
        private readonly VisualElement voidBox;
        private readonly Bar statusBar = new Bar("base__bar"), shieldBar = new Bar("base__bar"), hullBar = new Bar("base__bar");
        private readonly Label shield = Ui.Text("", "base__status"), shieldNumber = Ui.Text("", "number base__percent");
        private readonly Label hullNumber = Ui.Text("", "number base__percent");
        private readonly VisualElement shieldRow, hullRow;
        private int shownHull = -1;
        private readonly StructureRow structures;
        private readonly StructureLevels levels;
        private int shownShield = -1, shownShieldNumber = -1;
        private uint shownLevels;
        private readonly UiButton cancelUpgrade;
        private readonly TurretSlot[] slots = new TurretSlot[World.TurretSlots];
        private readonly QueueSlot[] queue = new QueueSlot[World.QueueTypes];
        private readonly Core core = new Core();
        private readonly VisualElement ring;
        private readonly TurretPicker picker;
        private readonly SmoothShare capture = new SmoothShare();
        private float captured;
        private bool shownHome, shownSeen;
        private int shownBase = -1, shownTier = -1, shownStatus = -1, shownPercent = -1, shownSeconds = -1, shownOwner = -1, shownNames = -1, shownTotal = -1;
        private BaseView view;

        public BasePanel(HudState hud, VisualElement overlay)
        {
            this.hud = hud;
            this.AddClasses("base");
            title = Ui.Text("", "title");
            owner = Ui.Text("", "base__owner");
            kind = Ui.Text("", "tag");
            tier = Ui.Text("", "base__tier number");
            metal = Ui.Text("", "number");
            energy = Ui.Text("", "number");
            voidEnergy = Ui.Text("", "number");
            voidBox = Ui.Box("amount void").With(new IconView(Icon.VoidEnergy), voidEnergy);
            status = Ui.Text("", "base__status");
            statusNumber = Ui.Text("", "number base__percent");
            cancelUpgrade = UiButton.WithIcon(Icon.Close, "base__cancel", () => { if (view != null && view.Info.IsUpgrading) { hud.ToggleUpgrade(view); } });
            cancelUpgrade.Tip("Cancel upgrade");
            pips = Ui.Box("pips");
            for (int i = 0; i < hud.Data.BaseTiers.Length; i++) { pips.Add(Ui.Box("pip")); }
            facts = Ui.Box("base__facts").With(Ui.Box("base__tierrow").With(pips, tier),
                Ui.Box("base__incomes").With(Ui.Box("amount metal").With(new IconView(Icon.Metal), metal), Ui.Box("amount energy").With(new IconView(Icon.Energy), energy), voidBox));
            hullRow = Ui.Box("base__statusrow").With(Ui.Box("base__statushead").With(Ui.Text("Health", "base__status"), Ui.Box("grow"), hullNumber), hullBar);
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
            total = Ui.Text("", "production__total number");
            remaining = Ui.Text("", "production__time number");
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
                Ui.Box("production__now").With(total, building, Ui.Box("grow"), remaining),
                row);

            this.With(
                Ui.Box("base__info").With(title, Ui.Box("base__ownerrow").With(mark, owner, kind), facts, levels, Ui.Box("grow"), hullRow, shieldRow, statusRow),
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
            bool seen = view.Info.IsVisible, home = seen && view.Info.IsHome;
            if (index != shownBase || home != shownHome || seen != shownSeen)
            {
                shownBase = index;
                shownHome = home;
                shownSeen = seen;
                shownTier = shownStatus = shownPercent = shownSeconds = shownOwner = shownShield = shownShieldNumber = shownHull = -1;
                title.text = Words.BaseName(index);
                BaseKind type = view.Info.Kind;
                // In the fog of war the kind is all there is to tell
                kind.text = home ? "Home base" : type == BaseKind.Standard ? "Standard base" : Words.Name(type);
                kind.Show(home || !seen || type != BaseKind.Standard);
                kind.style.color = home ? HudState.Readable(hud.ColorOf(view.Info)) : HudState.Readable(BaseLayout.ColorOf(type));
                core.Icon = Icons.Of(type);
                voidBox.Show(type == BaseKind.Void);
                picker.Close();
            }
            BaseInfo info = view.Info;
            bool own = hud.OwnsSelectedBase(out _);
            ShowOwner(info);
            captured = capture.Step(info.Index * 100000L + info.CapturingFaction, info.CaptureProgress, Time.unscaledDeltaTime);
            ShowTier(info, own);
            ShowShield(info);
            ShowHull(info);
            ShowStatus(info, own);
            structures.Show(own);
            levels.Show(!own && info.IsVisible);
            if (own) { structures.Refresh(view); } else { levels.Set(info); }

            Color by = info.CapturingFaction > 0 ? hud.TextColorOf(info.CapturingFaction) : Color.white;
            core.Set(info.IsVisible ? hud.ColorOf(info) : new Color(0.4f, 0.44f, 0.48f), info.IsVisible ? captured : 0f, by);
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
            int key = info.IsVisible ? info.Owner : -2;
            Relation side = info.IsVisible ? hud.RelationTo(info.Owner) : Relation.Neutral;
            key = (key * 8 + (int)side) * 2 + (info.IsHome ? 1 : 0);
            if (key == shownOwner && shownNames == hud.NamesVersion) { return; }
            shownOwner = key;
            shownNames = hud.NamesVersion;
            mark.Set(side, info.IsVisible ? hud.ColorOf(info) : HudState.NeutralColor);
            owner.text = !info.IsVisible ? "Unknown" : side == Relation.Neutral ? "Neutral" : hud.TaggedNameOf(info.Owner);
        }

        private void ShowTier(in BaseInfo info, bool own)
        {
            int key = info.IsVisible ? info.Tier * 2 + (own ? 1 : 0) : 0;
            if (key == shownTier && info.Levels == shownLevels) { return; }
            shownTier = key;
            shownLevels = info.Levels;
            facts.Show(info.IsVisible);
            if (!info.IsVisible) { return; }
            for (int i = 0; i < pips.childCount; i++) { pips[i].EnableInClassList("pip--on", i < info.Tier); }
            hud.Text.Clear().Add("Level ").Add(info.Tier).To(tier);
            StructureLevelDef reactor = hud.LevelOf(view, StructureType.Reactor);
            hud.Text.Clear().Add('+').AddShort(hud.LevelOf(view, StructureType.Refinery).MetalPerSecond, 1).To(metal);
            hud.Text.Clear().Add('+').AddShort(reactor.EnergyPerSecond, 1).To(energy);
            hud.Text.Clear().Add('+').AddShort(reactor.VoidPerSecond, 1).To(voidEnergy);
        }

        private void ShowHull(in BaseInfo info)
        {
            bool any = info.IsVisible && info.IsHome && !info.IsSafe;
            hullRow.Show(any);
            parent.EnableInClassList("selection--home", any && !hud.OwnsSelectedBase(out _));
            if (!any) { return; }
            float share = info.HullHp / Mathf.Max(1f, hud.Data.HomeBaseHp);
            hullBar.Value = share;
            int number = Mathf.CeilToInt(info.HullHp);
            if (number == shownHull) { return; }
            shownHull = number;
            hullBar.Tone = Bar.HealthTone(share);
            hud.Text.Clear().Add(number).To(hullNumber);
        }

        private void ShowShield(in BaseInfo info)
        {
            StructureLevelDef def = hud.LevelOf(view, StructureType.Shield);
            bool any = info.IsVisible && def.ShieldHp > 0f;
            shieldRow.Show(any);
            if (!any) { return; }
            int down = hud.SecondsUntil(info.ShieldDownUntil);
            int state = (down > 0 ? 1 : 0) + info.LevelOf(StructureType.Shield) * 2;
            if (state != shownShield)
            {
                shownShield = state;
                shownShieldNumber = -1;
                if (down > 0) { shield.text = "Shield down"; }
                else { hud.Text.Clear().Add("Shield ").Add(Mathf.RoundToInt(def.ShieldReduction * 100f)).Add('%').To(shield); }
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
            if (!info.IsVisible) { state = 0; }
            else if (info.CaptureProgress > 0f) { state = info.IsContested ? 4 : 3; progress = captured; }
            else if (info.IsUpgrading) { state = 5; progress = info.UpgradeProgress; }
            else if (info.IsSafe) { state = 11; }
            else if (safe > 0) { state = 10; progress = safe / hud.Data.CaptureProtection; }
            else if (info.IsConquerable) { state = own || hud.RelationTo(info.Owner) == Relation.Ally ? 6 : hud.IsWatching ? 9 : 7; }
            else { state = 0; }

            int key = state * 1000 + info.CapturingFaction;
            if (key != shownStatus)
            {
                shownStatus = key;
                shownPercent = -1;
                switch (state)
                {
                    case 3: status.text = info.CapturingFaction == hud.Faction ? "Capturing" : hud.NameOf(info.CapturingFaction); break;
                    case 4: status.text = "Contested"; break;
                    case 5: status.text = "Level " + (info.Tier + 1); break;
                    case 6:
                    case 7:
                    case 9: status.text = "Open to capture"; break;
                    case 10: status.text = "Protected"; break;
                    case 11: status.text = "Safe"; break;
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
                int type = i < info.QueueTypes ? (int)view.Queue[i].Type : -1, number = type >= 0 ? view.Queue[i].Count : 0;
                if (type != queue[i].Shown)
                {
                    queue[i].Shown = type;
                    queue[i].Show(type >= 0);
                }
                if (type < 0) { continue; }
                queue[i].Picture.Set(hud.Pictures.Unit((UnitType)type, hud.Faction), Icons.Of((UnitType)type));
                if (number == queue[i].ShownNumber) { continue; }
                queue[i].ShownNumber = number;
                hud.Text.Clear().Add(number).To(queue[i].Number);
            }
            bool busy = info.QueueLength > 0;
            if (info.QueueLength != shownTotal)
            {
                shownTotal = info.QueueLength;
                hud.Text.Clear();
                if (busy) { hud.Text.Add(shownTotal); }
                hud.Text.To(total);
            }
            string waiting = hud.WhyWaiting(view);
            queue[0].Progress.Show(busy);
            queue[0].Progress.Value = busy ? info.ProductionProgress : 0f;
            building.Show(waiting != null);
            remaining.Show(busy && info.IsBuilding);
            if (!busy) { shownSeconds = -1; return; }
            UnitDef unit = hud.Data.Units[(int)view.Queue[0].Type];
            int seconds = Mathf.CeilToInt(unit.BuildTime / hud.BuildSpeedOf(view) * (1f - info.ProductionProgress));
            if (waiting != null && building.text != waiting) { building.text = waiting; }
            if (seconds == shownSeconds) { return; }
            shownSeconds = seconds;
            hud.Text.Clear().AddClock(seconds).To(remaining);
        }

        internal void PressSlot(int slot) => ClickSlot(slot, new UiClick(false, false, 1));

        private void ClickSlot(int slot, UiClick click)
        {
            if (!hud.OwnsSelectedBase(out BaseView own)) { return; }
            TurretState state = own.Turrets[slot].State;
            if (state == TurretState.Building && click.Right) { Cancel(slot); return; }
            if (state != TurretState.Empty || click.Right) { picker.Close(); return; }
            if (picker.IsShown() && picker.Slot == slot) { picker.Close(); return; }
            if (hud.SecondsUntil(own.Turrets[slot].BlockedUntil) > 0) { picker.Close(); hud.Refuse("Turret destroyed, wait"); return; }
            picker.Open(own.Info.Index, slot, slots[slot]);
        }

        private void Cancel(int slot)
        {
            if (view != null && view.Turrets[slot].State == TurretState.Building) { hud.Context.Send(Command.CancelTurret(view.Info.Index, slot)); }
        }

        private void ClickQueue(int position, UiClick click)
        {
            if (view == null || position >= view.Info.QueueTypes) { return; }
            UnitType type = view.Queue[position].Type;
            if (click.Right) { hud.CancelTraining(view, type, click.Amount); } else { hud.Train(view, type, click.Amount); }
        }

        private void FillQueue(Tip t, int position)
        {
            if (view == null) { return; }
            if (position >= view.Info.QueueTypes) { return; }
            UnitDef unit = hud.Data.Units[(int)view.Queue[position].Type];
            t.Title = unit.Name;
            t.HasCost = true;
            t.Cost = unit.Cost;
            t.Body = "Right-click: one less\nShift: 5, Ctrl: 20";
        }

        private void FillSlot(Tip t, int slot)
        {
            if (view == null) { return; }
            TurretInfo turret = view.Turrets[slot];
            if (turret.State == TurretState.Empty)
            {
                bool own = hud.OwnsSelectedBase(out _);
                int seconds = hud.SecondsUntil(turret.BlockedUntil);
                t.Title = !view.Info.IsVisible ? "Unknown" : own ? seconds > 0 ? "Turret destroyed" : "Build turret" : "Empty";
                if (own && seconds > 0) { t.Body = hud.Text.Clear().Add("Free in ").AddClock(seconds).ToString(); }
                return;
            }
            TurretDef def = hud.Data.Turrets[(int)turret.Type];
            t.Title = def.Name + " turret";
            TextBuffer text = hud.Text.Clear();
            if (turret.State == TurretState.Building)
            {
                int seconds = Mathf.CeilToInt(def.BuildTime / hud.BuildSpeedOf(view) * (1f - turret.Progress));
                text.Add(seconds).Add(" s, ");
            }
            text.Add(Mathf.CeilToInt(turret.Hp)).Add(" / ").Add(Mathf.CeilToInt(turret.MaxHp)).Add(" hp");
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
                    t.Body = hud.Text.Clear().Add("Range ").AddShort(def.Weapon.Range, 0).Add(", ").AddShort(def.Weapon.Damage / def.Weapon.Cooldown, 0).Add(" damage /s").ToString();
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
