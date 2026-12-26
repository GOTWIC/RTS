using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Picture of a ship, in its owner's colours and with its damage. Falls back to the icon on a drafting grid.</summary>
    internal sealed class Portrait : VisualElement
    {
        private readonly PortraitStudio studio = new PortraitStudio();
        private readonly IconView icon;
        private readonly VisualElement picture;
        private int shown = -1, retakes;
        private float nextTake;

        public Portrait(string classes = null)
        {
            pickingMode = PickingMode.Ignore;
            this.AddClasses("portrait").AddClasses(classes);
            picture = Ui.Box("portrait__picture");
            icon = new IconView(Icon.None, "portrait__icon");
            this.With(picture, icon);
            generateVisualContent += DrawGrid;
            RegisterCallback<DetachFromPanelEvent>(_ => { studio.Dispose(); shown = -1; });
        }

        public void Set(int type, int owner, Color color, float hull)
        {
            // Damage shows in steps, so the picture isn't taken again for every hit
            int damage = Mathf.CeilToInt((1f - hull) * 6f), key = (type * 1000 + owner) * 8 + damage;
            if (key != shown) { retakes = 3; nextTake = 0f; }
            // Meshes and textures that were never drawn arrive a few frames late, so a new picture is taken again
            if (retakes == 0 || Time.unscaledTime < nextTake) { return; }
            retakes--;
            nextTake = Time.unscaledTime + 0.15f;
            shown = key;
            bool taken = studio.Take(type, owner, color, damage / 6f);
            picture.style.backgroundImage = taken ? new StyleBackground(Background.FromRenderTexture(studio.Picture)) : new StyleBackground(StyleKeyword.None);
            icon.Icon = taken ? Icon.None : Icons.Of((UnitType)type);
            icon.Tint = Color.Lerp(HudState.Readable(color), Color.white, 0.35f);
            MarkDirtyRepaint();
        }

        private void DrawGrid(MeshGenerationContext context)
        {
            if (icon.Icon == Icon.None) { return; }
            Painter2D p = context.painter2D;
            Rect r = contentRect;
            Vector2 c = r.center;
            p.lineWidth = 1f;
            p.strokeColor = new Color(0.72f, 0.84f, 0.95f, 0.055f);
            p.BeginPath();
            const float cell = 16f;
            for (float x = c.x % cell; x < r.width; x += cell) { p.MoveTo(new Vector2(x, 0f)); p.LineTo(new Vector2(x, r.height)); }
            for (float y = c.y % cell; y < r.height; y += cell) { p.MoveTo(new Vector2(0f, y)); p.LineTo(new Vector2(r.width, y)); }
            p.Stroke();
            p.strokeColor = new Color(0.72f, 0.84f, 0.95f, 0.13f);
            p.BeginPath();
            p.Arc(c, Mathf.Min(r.width, r.height) * 0.42f, 0f, 360f);
            p.Stroke();
        }
    }

    /// <summary>Everything about one selected ship.</summary>
    internal sealed class UnitCard : VisualElement
    {
        private sealed class Stat : VisualElement
        {
            public readonly Label Value;
            public readonly IconView Icon;

            public Stat(Icon icon)
            {
                AddToClassList("fact");
                Value = Ui.Text("", "fact__value number");
                this.With(Icon = new IconView(icon), Value);
            }
        }

        private readonly HudState hud;
        private readonly Portrait portrait = new Portrait("portrait--large");
        private readonly Label title, role, health, order;
        private readonly Bar bar = new Bar("bar--health");
        private readonly RelationMark mark = new RelationMark();
        private readonly Stat damage, range, speed, armour, vision, population;
        // What only some ships have: craft aboard, a shield, the wormhole
        private readonly Label extra = Ui.Text("", "number unitcard__health");
        private readonly Bar extraBar = new Bar("bar--health");
        private readonly VisualElement extraRow;
        private int shownType = -1, shownHp = -1, shownOrder = -1, shownExtra = -1;

        public UnitCard(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("unitcard");
            title = Ui.Text("", "title");
            role = Ui.Text("", "subtitle");
            health = Ui.Text("", "number unitcard__health");
            order = Ui.Text("", "unitcard__order");
            extraRow = Ui.Box("unitcard__hull unitcard__hull--extra").With(extraBar, extra);

            damage = new Stat(Icon.Damage);
            range = new Stat(Icon.Range);
            speed = new Stat(Icon.Speed);
            armour = new Stat(Icon.Armour);
            vision = new Stat(Icon.Vision);
            population = new Stat(Icon.Population);
            damage.Tip(FillDamage);
            range.Tip(t =>
            {
                t.Title = "Range";
                WeaponDef weapon = shownType >= 0 ? Unit.Weapon : null;
                if (weapon == null) { return; }
                TextBuffer text = hud.Text.Clear().AddShort(weapon.FireArcDegrees, 0).Add(" degrees");
                if (weapon.MinRange > 0f) { text.Add(", from ").AddShort(weapon.MinRange, 0); }
                t.Body = text.ToString();
            });
            speed.Tip("Speed");
            armour.Tip(FillArmour);
            vision.Tip("Vision");
            population.Tip("Population");

            this.With(portrait,
                Ui.Box("unitcard__main").With(
                    Ui.Box("unitcard__head").With(mark, title, role, Ui.Box("grow"), order),
                    Ui.Box("unitcard__hull").With(bar, health),
                    extraRow,
                    Ui.Box("grow"),
                    Ui.Box("unitcard__facts").With(damage, range, speed, armour, vision, population)));
        }

        private UnitDef Unit => hud.Data.Units[shownType];

        public void Refresh(uint id)
        {
            if (!hud.Context.Units.TryGet(id, out UnitView unit) || unit.Type >= hud.Data.Units.Length) { return; }
            if (unit.Type != shownType) { shownType = unit.Type; ShowType(); }
            mark.Set(hud.RelationTo(unit.Owner), hud.ColorOf(unit.Owner));
            portrait.Set(unit.Type, unit.Owner, hud.ColorOf(unit.Owner), unit.Hp);

            int hp = Mathf.CeilToInt(unit.Hp * Unit.MaxHp);
            if (hp != shownHp)
            {
                shownHp = hp;
                bar.Value = unit.Hp;
                bar.Tone = Bar.HealthTone(unit.Hp);
                hud.Text.Clear().Add(hp).Add(" / ").Add(Mathf.RoundToInt(Unit.MaxHp)).To(health);
            }
            ShowExtra(unit);
            int doing = unit.Flags & 127;
            if (doing == shownOrder) { return; }
            shownOrder = doing;
            var type = UnitBits.OrderOf((byte)doing);
            bool busy = UnitBits.HasTarget((byte)doing);
            order.text = UnitBits.IsDisabled(unit.Flags) ? "Disabled" : busy ? Unit.RepairPerSecond > 0f ? "Repairing" : "Firing" : Words.Name(type) + (UnitBits.IsCloaked(unit.Flags) ? ", cloaked" : "");
            order.EnableInClassList("unitcard__order--busy", busy);
        }

        private void ShowType()
        {
            shownHp = shownOrder = shownExtra = -1;
            UnitDef unit = Unit;
            TextBuffer text = hud.Text;
            title.text = unit.Name;
            string kind = Words.Name(unit.Class);
            role.text = (kind == unit.Name ? "" : kind + "  ") + Words.Name(unit.Size);
            extraRow.Show(unit.Hangar != null || unit.Shield != null || unit.OpensWormholes);
            damage.Icon.Icon = unit.RepairPerSecond > 0f ? Icon.Repair : unit.Hangar != null ? Icon.Craft : Icon.Damage;
            damage.Show(unit.Weapon != null || unit.RepairPerSecond > 0f || unit.Hangar != null);
            range.Show(damage.IsShown() || unit.Shield != null || unit.JamRadius > 0f);
            if (unit.Weapon != null)
            {
                float perSecond = unit.Weapon.Damage / unit.Weapon.Cooldown + (unit.Secondary != null ? unit.Secondary.Damage / unit.Secondary.Cooldown : 0f);
                text.Clear().AddShort(perSecond, 1).Add(" /s").To(damage.Value);
                text.Clear().AddShort(unit.Weapon.Range, 0).To(range.Value);
            }
            else if (unit.RepairPerSecond > 0f)
            {
                text.Clear().AddShort(unit.RepairPerSecond, 1).Add(" /s").To(damage.Value);
                text.Clear().AddShort(unit.RepairRange, 0).To(range.Value);
            }
            else if (unit.Hangar != null)
            {
                text.Clear().Add(unit.Hangar.Capacity).To(damage.Value);
                text.Clear().AddShort(unit.Hangar.Range, 0).To(range.Value);
            }
            else if (range.IsShown()) { text.Clear().AddShort(unit.Shield != null ? unit.Shield.Radius : unit.JamRadius, 0).To(range.Value); }
            text.Clear().AddShort(unit.Speed, 0).To(speed.Value);
            armour.Value.text = Words.Name(unit.Armour);
            text.Clear().AddShort(unit.Vision, 0).To(vision.Value);
            text.Clear().Add(unit.Population).To(population.Value);
        }

        // Read from the damage table, so it stays true when the balance changes
        private string Against(UnitDef unit, bool good)
        {
            string result = "";
            if (unit.Weapon == null) { return result; }
            for (int a = 0; a < GameData.ArmourClassCount; a++)
            {
                float multiplier = hud.Data.DamageTable[(int)unit.Weapon.DamageType, a];
                if (good ? multiplier < 1.2f : multiplier > 0.65f) { continue; }
                string name = Words.Name((ArmourClass)a);
                result += result.Length == 0 ? name : ", " + name.ToLowerInvariant();
            }
            return result;
        }

        private void ShowExtra(in UnitView unit)
        {
            if (unit.Extra == shownExtra || !extraRow.IsShown()) { return; }
            shownExtra = unit.Extra;
            hud.Text.Clear();
            if (Unit.Hangar != null)
            {
                int total = UnitBits.CraftTotal(unit.Extra);
                extraBar.Value = total / (float)Unit.Hangar.Capacity;
                hud.Text.Add(total).Add(" / ").Add(Unit.Hangar.Capacity);
            }
            else if (Unit.Shield != null)
            {
                extraBar.Value = UnitBits.Shield(unit.Extra);
                hud.Text.Add(Mathf.CeilToInt(extraBar.Value * Unit.Shield.Hp)).Add(" / ").Add((int)Unit.Shield.Hp);
            }
            else
            {
                extraBar.Value = UnitBits.Readiness(unit.Extra);
                if (extraBar.Value < 1f) { hud.Text.AddClock(Mathf.CeilToInt((1f - extraBar.Value) * hud.Data.WormholeCooldown)); }
            }
            hud.Text.To(extra);
        }

        private void FillDamage(Tip t)
        {
            if (shownType < 0) { return; }
            WeaponDef weapon = Unit.Weapon;
            if (weapon == null) { t.Title = Unit.RepairPerSecond > 0f ? "Repair" : Unit.Hangar != null ? hud.Data.Units[(int)Unit.Hangar.Craft].Name : "Unarmed"; return; }
            t.Title = "Damage";
            TextBuffer text = hud.Text.Clear().AddShort(weapon.Damage, 1).Add(" every ").AddShort(weapon.Cooldown, 2).Add(" s");
            if (weapon.SplashRadius > 0f) { text.Add(", splash ").AddShort(weapon.SplashRadius, 0); }
            string good = Against(Unit, true), bad = Against(Unit, false);
            t.Body = text.ToString() + (good.Length > 0 ? "\n+ " + good : "") + (bad.Length > 0 ? "\n- " + bad : "");
        }

        private void FillArmour(Tip t)
        {
            if (shownType < 0) { return; }
            t.Title = Words.Name(Unit.Armour) + " armour";
        }
    }

    /// <summary>A mixed fleet: one tile per ship type.</summary>
    internal sealed class FleetView : VisualElement
    {
        /// <summary>One thin column per ship, sorted, so the state of a whole group shows at a glance.</summary>
        private sealed class HullChart : VisualElement
        {
            private const int MaxColumns = 40;
            private readonly List<float> values = new List<float>();
            private int drawn;

            public HullChart()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("tile__chart");
                generateVisualContent += Draw;
            }

            public void Set(List<float> hulls)
            {
                int hash = hulls.Count;
                foreach (float hull in hulls) { hash = hash * 31 + (int)(hull * 40f); }
                if (hash == drawn) { return; }
                drawn = hash;
                values.Clear();
                values.AddRange(hulls);
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                int columns = Mathf.Min(values.Count, MaxColumns);
                if (columns == 0) { return; }
                Painter2D p = context.painter2D;
                Rect r = contentRect;
                float pitch = Mathf.Min(14f, r.width / columns), width = Mathf.Max(1f, pitch - (pitch > 3f ? 1.5f : 0.75f));
                for (int i = 0; i < columns; i++)
                {
                    float value = values[i * values.Count / columns], x = i * pitch, top = r.height * (1f - value);
                    p.fillColor = new Color(0.75f, 0.85f, 0.95f, 0.10f);
                    Column(p, x, 0f, width, r.height);
                    p.fillColor = value > 0.6f ? new Color(0.49f, 0.76f, 0.61f) : value > 0.3f ? new Color(0.90f, 0.68f, 0.32f) : new Color(0.89f, 0.44f, 0.38f);
                    Column(p, x, top, width, r.height - top);
                }
            }

            private static void Column(Painter2D p, float x, float y, float w, float h)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y));
                p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
                p.ClosePath();
                p.Fill();
            }
        }

        private sealed class Tile : UiButton
        {
            public readonly List<float> Hulls = new List<float>();
            public readonly Label Count = Ui.Text("", "tile__count number");
            public readonly HullChart Chart = new HullChart();
            public readonly PictureView Picture = new PictureView("tile__picture", "tile__icon");
            public int Shown = -1;

            public Tile() : base("tile")
            {
                this.With(Picture, Ui.Box("tile__shade"), Ui.Box("tile__head").With(Ui.Box("grow"), Count), Ui.Box("grow"), Chart);
            }
        }

        private readonly HudState hud;
        private readonly Tile[] tiles;
        private readonly Label total, population;
        private readonly List<uint> picked = new List<uint>();
        private int shownTotal = -1, shownPopulation = -1, version = -1;

        public FleetView(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("fleet");
            total = Ui.Text("", "title");
            population = Ui.Text("", "fleet__fact number");
            VisualElement row = Ui.Box("fleet__tiles");
            tiles = new Tile[hud.Data.Units.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                int type = i;
                tiles[i] = new Tile();
                tiles[i].Clicked += c => { if (!c.Right) { Pick(type, c.Shift); } };
                tiles[i].Tip(t => { t.Title = hud.Data.Units[type].Name; });
                row.Add(tiles[i]);
            }
            this.With(Ui.Box("fleet__head").With(total, new IconView(Icon.Population, "fleet__icon"), population), row);
        }

        private void Pick(int type, bool remove)
        {
            picked.Clear();
            foreach (uint id in hud.Selection.Units)
            {
                if (hud.Context.Units.TryGet(id, out UnitView unit) && unit.Type == type != remove) { picked.Add(id); }
            }
            // The last of them may be gone
            if (picked.Count > 0) { hud.Selection.Set(picked); }
        }

        public void Refresh()
        {
            foreach (Tile tile in tiles) { tile.Hulls.Clear(); }
            int count = 0, used = 0;
            IReadOnlyList<uint> selected = hud.Selection.Units;
            for (int i = 0; i < selected.Count; i++)
            {
                if (!hud.Context.Units.TryGet(selected[i], out UnitView unit) || unit.Type >= tiles.Length) { continue; }
                UnitDef def = hud.Data.Units[unit.Type];
                tiles[unit.Type].Hulls.Add(unit.Hp);
                count++;
                used += def.Population;
            }

            // A type that was lost keeps its place: the others must not slide away under the pointer
            bool fresh = version != hud.Selection.Version;
            version = hud.Selection.Version;
            TextBuffer text = hud.Text;
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = tiles[i];
                int n = tile.Hulls.Count;
                if (n > 0 || fresh) { tile.Show(n > 0); }
                if (n != tile.Shown)
                {
                    tile.Shown = n;
                    tile.EnableInClassList("tile--lost", n == 0);
                    text.Clear().Add(n).To(tile.Count);
                    if (n == 0) { tile.Chart.Set(tile.Hulls); }
                }
                if (n == 0) { continue; }
                tile.Picture.Set(hud.Pictures.Unit((UnitType)i, hud.Faction), Icons.Of((UnitType)i));
                tile.Hulls.Sort(Descending);
                tile.Chart.Set(tile.Hulls);
            }
            if (count != shownTotal) { shownTotal = count; text.Clear().Add(count).To(total); }
            if (used != shownPopulation) { shownPopulation = used; text.Clear().Add(used).To(population); }
        }

        private static readonly System.Comparison<float> Descending = (a, b) => b.CompareTo(a);
    }
}
