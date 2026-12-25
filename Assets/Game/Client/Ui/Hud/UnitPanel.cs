using System.Collections.Generic;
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
            private readonly Label caption;

            public Stat(Icon icon, string title)
            {
                AddToClassList("fact");
                caption = Ui.Text(title, "fact__name");
                Value = Ui.Text("", "fact__value number");
                this.With(new IconView(icon), caption, Value);
            }

            public string Name { set { if (caption.text != value) { caption.text = value; } } }
        }

        private readonly HudState hud;
        private readonly Portrait portrait = new Portrait("portrait--large");
        private readonly Label title, role, health, order, strong, weak;
        private readonly Bar bar = new Bar("bar--health");
        private readonly RelationMark mark = new RelationMark();
        private readonly Stat damage, range, speed, armour, vision, population;
        private readonly VisualElement strongRow, weakRow;
        private int shownType = -1, shownHp = -1, shownOrder = -1;

        public UnitCard(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("unitcard");
            title = Ui.Text("", "title");
            role = Ui.Text("", "subtitle");
            health = Ui.Text("", "number unitcard__health");
            order = Ui.Text("", "unitcard__order");
            strong = Ui.Text("", "matchup__value");
            weak = Ui.Text("", "matchup__value");
            strongRow = Ui.Box("matchup").With(Ui.Text("Strong against", "matchup__name"), strong);
            weakRow = Ui.Box("matchup").With(Ui.Text("Weak against", "matchup__name"), weak);

            damage = new Stat(Icon.Damage, "Damage");
            range = new Stat(Icon.Range, "Range");
            speed = new Stat(Icon.Speed, "Speed");
            armour = new Stat(Icon.Armour, "Armour");
            vision = new Stat(Icon.Vision, "Vision");
            population = new Stat(Icon.Population, "Population");
            damage.Tip(FillDamage);
            range.Tip(t => { t.Title = "Range"; t.Body = shownType >= 0 && Unit.Weapon != null && Unit.Weapon.MinRange > 0f
                ? $"Can't hit anything closer than {Unit.Weapon.MinRange:0}. Fires {Unit.Weapon.FireArcDegrees:0} degrees around its bow." : Unit.Weapon != null
                ? $"Measured to the edge of the target. Fires {Unit.Weapon.FireArcDegrees:0} degrees around its bow." : "Measured to the edge of the target."; });
            speed.Tip("Speed", "Distance per second. A group moves at the pace of its slowest ship.");
            armour.Tip(FillArmour);
            vision.Tip("Vision", "How far it sees through the fog.");
            population.Tip("Population", "Its share of the population limit.");

            this.With(portrait,
                Ui.Box("unitcard__main").With(
                    Ui.Box("unitcard__head").With(mark, title, role),
                    Ui.Box("unitcard__hull").With(bar, health),
                    order,
                    Ui.Box("grow"),
                    strongRow, weakRow),
                Ui.Box("divider"),
                Ui.Box("unitcard__facts").With(damage, range, speed, armour, vision, population));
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
            int doing = unit.Flags & 15;
            if (doing == shownOrder) { return; }
            shownOrder = doing;
            var type = (OrderType)(doing & 7);
            bool busy = (doing & 8) != 0;
            string word = Words.Name(type);
            if (busy && type != OrderType.Attack) { word += Unit.RepairPerSecond > 0f ? ", repairing" : ", firing"; }
            order.text = word;
            order.EnableInClassList("unitcard__order--busy", busy);
        }

        private void ShowType()
        {
            shownHp = shownOrder = -1;
            UnitDef unit = Unit;
            TextBuffer text = hud.Text;
            title.text = unit.Name;
            role.text = Words.Role((UnitType)shownType);
            if (unit.Weapon != null)
            {
                damage.Name = "Damage";
                text.Clear().AddShort(unit.Weapon.Damage / unit.Weapon.Cooldown, 1).Add(" /s").To(damage.Value);
                text.Clear().AddShort(unit.Weapon.Range, 0).To(range.Value);
            }
            else if (unit.RepairPerSecond > 0f)
            {
                damage.Name = "Repair";
                text.Clear().AddShort(unit.RepairPerSecond, 1).Add(" /s").To(damage.Value);
                text.Clear().AddShort(unit.RepairRange, 0).To(range.Value);
            }
            else
            {
                damage.Name = "Damage";
                damage.Value.text = "Unarmed";
                range.Value.text = "None";
            }
            text.Clear().AddShort(unit.Speed, 0).To(speed.Value);
            armour.Value.text = Words.Name(unit.Armour);
            text.Clear().AddShort(unit.Vision, 0).To(vision.Value);
            text.Clear().Add(unit.Population).To(population.Value);

            strong.text = Against(unit, true);
            weak.text = Against(unit, false);
            strongRow.Show(strong.text.Length > 0);
            weakRow.Show(weak.text.Length > 0);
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

        private void FillDamage(Tip t)
        {
            if (shownType < 0) { return; }
            WeaponDef weapon = Unit.Weapon;
            if (weapon == null)
            {
                t.Title = Unit.RepairPerSecond > 0f ? "Repair" : "Unarmed";
                t.Body = Unit.RepairPerSecond > 0f ? "Hull points restored per second." : Words.About((UnitType)shownType);
                return;
            }
            t.Title = "Damage";
            TextBuffer text = hud.Text.Clear().AddShort(weapon.Damage, 1).Add(" per shot, one every ").AddShort(weapon.Cooldown, 2).Add(" s.");
            if (weapon.SplashRadius > 0f) { text.Add(" Also hits everything within ").AddShort(weapon.SplashRadius, 0).Add('.'); }
            t.Body = text.ToString();
        }

        private void FillArmour(Tip t)
        {
            if (shownType < 0) { return; }
            t.Title = Words.Name(Unit.Armour) + " armour";
            t.Body = "Decides which weapons hurt it most.";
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
            public readonly Label Count = Ui.Text("", "tile__count number"), Name = Ui.Text("", "tile__name");
            public readonly HullChart Chart = new HullChart();
            public readonly PictureView Picture = new PictureView("tile__picture", "tile__icon");
            public int Shown = -1;

            public Tile(string name) : base("tile")
            {
                Name.text = name;
                this.With(Picture, Ui.Box("tile__shade"), Ui.Box("tile__head").With(Name, Count), Ui.Box("grow"), Chart);
            }
        }

        private readonly HudState hud;
        private readonly Tile[] tiles;
        private readonly Label total, population, hull, orders;
        private readonly int[] orderCount = new int[8];
        private readonly List<uint> picked = new List<uint>();
        private int shownTotal = -1, shownPopulation = -1, shownHull = -1, shownOrders = -1;

        public FleetView(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("fleet");
            total = Ui.Text("", "title");
            population = Ui.Text("", "fleet__fact number");
            hull = Ui.Text("", "fleet__fact number");
            orders = Ui.Text("", "fleet__orders number");
            VisualElement row = Ui.Box("fleet__tiles");
            tiles = new Tile[hud.Data.Units.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                int type = i;
                tiles[i] = new Tile(hud.Data.Units[i].Name);
                tiles[i].Clicked += c => { if (!c.Right) { Pick(type, c.Shift); } };
                tiles[i].Tip(t => { t.Title = hud.Data.Units[type].Name; t.Body = "Click to select only these. Shift-click to leave them out."; });
                row.Add(tiles[i]);
            }
            this.With(Ui.Box("fleet__head").With(total, population, hull, Ui.Box("grow"), orders), row);
        }

        private void Pick(int type, bool remove)
        {
            picked.Clear();
            foreach (uint id in hud.Selection.Units)
            {
                if (hud.Context.Units.TryGet(id, out UnitView unit) && unit.Type == type != remove) { picked.Add(id); }
            }
            hud.Selection.Set(picked);
        }

        public void Refresh()
        {
            foreach (Tile tile in tiles) { tile.Hulls.Clear(); }
            System.Array.Clear(orderCount, 0, orderCount.Length);
            int count = 0, used = 0;
            float hp = 0f, maxHp = 0f;
            IReadOnlyList<uint> selected = hud.Selection.Units;
            for (int i = 0; i < selected.Count; i++)
            {
                if (!hud.Context.Units.TryGet(selected[i], out UnitView unit) || unit.Type >= tiles.Length) { continue; }
                UnitDef def = hud.Data.Units[unit.Type];
                tiles[unit.Type].Hulls.Add(unit.Hp);
                orderCount[unit.Flags & 7]++;
                count++;
                used += def.Population;
                hp += unit.Hp * def.MaxHp;
                maxHp += def.MaxHp;
            }

            TextBuffer text = hud.Text;
            for (int i = 0; i < tiles.Length; i++)
            {
                Tile tile = tiles[i];
                int n = tile.Hulls.Count;
                if (n != tile.Shown) { tile.Shown = n; tile.Show(n > 0); text.Clear().Add(n).To(tile.Count); }
                if (n == 0) { continue; }
                tile.Picture.Set(hud.Pictures.Unit((UnitType)i, hud.Faction), Icons.Of((UnitType)i));
                tile.Hulls.Sort(Descending);
                tile.Chart.Set(tile.Hulls);
            }
            if (count != shownTotal) { shownTotal = count; text.Clear().Add(count).Add(" ").Add(Words.Plural(count, "ship")).To(total); }
            if (used != shownPopulation) { shownPopulation = used; text.Clear().Add("Population ").Add(used).To(population); }
            int percent = maxHp > 0f ? Mathf.CeilToInt(hp / maxHp * 100f) : 0;
            if (percent != shownHull) { shownHull = percent; text.Clear().Add("Hull ").Add(percent).Add('%').To(hull); }

            int hash = 17;
            foreach (int n in orderCount) { hash = hash * 1031 + n; }
            if (hash == shownOrders) { return; }
            shownOrders = hash;
            text.Clear();
            for (int shown = 0; shown < 2; shown++)
            {
                int best = 0;
                for (int i = 1; i < orderCount.Length; i++) { if (orderCount[i] > orderCount[best]) { best = i; } }
                if (orderCount[best] == 0) { break; }
                if (shown > 0) { text.Add(", "); }
                text.Add(orderCount[best]).Add(' ').Add(Words.Doing((OrderType)best));
                orderCount[best] = 0;
            }
            text.To(orders);
        }

        private static readonly System.Comparison<float> Descending = (a, b) => b.CompareTo(a);
    }
}
