using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using EntityId = Rts.Sim.EntityId;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Other: any player, seen by someone who only watches.</summary>
    internal enum Relation { Neutral, Own, Ally, Enemy, Other }

    /// <summary>What the parts of the HUD share: the match, and small questions about it.</summary>
    internal sealed class HudState
    {
        public static readonly Color NeutralColor = new Color(0.62f, 0.66f, 0.70f);

        private EntityId[] ids = new EntityId[64];

        public readonly IGameContext Context;
        public readonly TextBuffer Text = new TextBuffer();

        /// <summary>A short message above the selection panel, for things that went wrong.</summary>
        public Action<string> Notice = _ => { };

        private readonly Dictionary<int, string> taggedNames = new Dictionary<int, string>();

        public HudState(IGameContext context)
        {
            Context = context;
            Game.ClansChanged += OnNames;
            Game.PlayersChanged += OnNames;
            Pictures = new Pictures(this);
        }

        public readonly Pictures Pictures;

        public void Dispose()
        {
            Game.ClansChanged -= OnNames;
            Game.PlayersChanged -= OnNames;
            Pictures.Dispose();
        }

        /// <summary>Changes whenever a name or a clan may read differently.</summary>
        public int NamesVersion { get; private set; }

        private void OnNames()
        {
            NamesVersion++;
            taggedNames.Clear();
        }

        public ClientGame Game => Context.Game;
        public GameData Data => Context.Data;
        public Selection Selection => Context.Selection;
        public int Faction => Context.Game.Faction;
        public BaseView[] Bases => Context.Game.Bases;

        /// <summary>Someone who only watches has no resources and gives no orders.</summary>
        public bool IsPlaying => Faction > 0 && Game.Economy.State != FactionState.Eliminated;
        public bool IsWatching => Faction == 0;

        public float MatchSeconds => Tick / (float)Game.TickRate;

        /// <summary>The latest one the server told us about.</summary>
        public int Tick
        {
            get
            {
                IReadOnlyList<ClientGame.Frame> frames = Game.Frames;
                return frames.Count == 0 ? 0 : (int)frames[frames.Count - 1].Tick;
            }
        }

        /// <summary>Whole seconds until a tick, 0 when it has passed.</summary>
        public int SecondsUntil(int tick) => Mathf.Max(0, Mathf.CeilToInt((tick - Tick) / (float)Game.TickRate));

        public Relation RelationTo(int faction) =>
            faction == 0 ? Relation.Neutral : IsWatching ? Relation.Other : faction == Faction ? Relation.Own :
            Game.AreAllied(faction, Faction) ? Relation.Ally : Relation.Enemy;

        public static string Name(Relation relation)
        {
            switch (relation)
            {
                case Relation.Own: return "You";
                case Relation.Ally: return "Ally";
                case Relation.Enemy: return "Enemy";
                case Relation.Other: return "Player";
                default: return "Neutral";
            }
        }

        public string NameOf(int faction)
        {
            if (faction == 0) { return "Neutral"; }
            string name = Context.NameOf(faction);
            return string.IsNullOrEmpty(name) ? "Player " + faction : name;
        }

        /// <summary>The name with the clan's tag before it: "[NW] Ann".</summary>
        public string TaggedNameOf(int faction)
        {
            if (taggedNames.TryGetValue(faction, out string known)) { return known; }
            ClanInfo clan = Game.ClanOf(faction);
            string name = clan == null ? NameOf(faction) : "[" + clan.Tag + "] " + NameOf(faction);
            taggedNames[faction] = name;
            return name;
        }

        public Color ColorOf(int faction) => faction == 0 ? NeutralColor : Context.ColorOf(faction);

        /// <summary>Bases show whose they are and whether they are a home base.</summary>
        public Color ColorOf(in BaseInfo info) => BaseColors.Of(Game, info, ColorOf(info.Owner));

        /// <summary>The player's colour, light enough to read as text on a dark panel.</summary>
        public Color TextColorOf(int faction) => Readable(ColorOf(faction));

        public static Color Readable(Color color)
        {
            float brightness = 0.299f * color.r + 0.587f * color.g + 0.114f * color.b;
            const float wanted = 0.62f;
            return brightness >= wanted ? color : Color.Lerp(color, Color.white, (wanted - brightness) / (1f - brightness));
        }

        public bool OwnsSelectedBase(out BaseView view)
        {
            int index = Selection.BaseIndex;
            view = index >= 0 && index < Bases.Length ? Bases[index] : null;
            return view != null && IsPlaying && view.IsOwnedBy(Faction) && view.Info.HasPrivateInfo;
        }

        public static Vector3 ToWorld(Vec2 p) => new Vector3(p.X, 0f, p.Z);

        public bool CanAfford(Cost cost) => Game.Economy.Metal >= cost.Metal && Game.Economy.Energy >= cost.Energy;

        /// <summary>Null when the order can go through, otherwise the reason it can't.</summary>
        public string WhyNotAfford(Cost cost)
        {
            bool metal = Game.Economy.Metal < cost.Metal, energy = Game.Economy.Energy < cost.Energy;
            return metal && energy ? "Metal and energy missing" : metal ? "Metal missing" : energy ? "Energy missing" : null;
        }

        public string WhyNotTrain(BaseView view, UnitType type)
        {
            UnitDef unit = Data.Units[(int)type];
            FactionInfo e = Game.Economy;
            if (e.Population + e.PopulationQueued + unit.Population > e.PopulationCap) { return "Population full"; }
            return null;
        }

        /// <summary>What the ship on the pad waits for, null while it grows.</summary>
        public string WhyWaiting(BaseView view)
        {
            if (view.Info.QueueLength == 0) { return null; }
            if (!view.Info.IsBuilding) { return "Population full"; }
            Cost cost = Data.Units[(int)view.Info.Building].Cost;
            // Everything that comes in is spent at once, so there is never quite nothing
            FactionInfo e = Game.Economy;
            if (cost.Metal > 0 && e.Metal < 1f + e.MetalPerSecond * 0.2f) { return "Metal missing"; }
            return cost.Energy > 0 && e.Energy < 1f + e.EnergyPerSecond * 0.2f ? "Energy missing" : null;
        }

        public string WhyNotUpgrade(BaseView view)
        {
            if (view.Info.Tier >= Data.BaseTiers.Length) { return "Highest level"; }
            return view.Info.IsUpgrading ? null : WhyNotAfford(Data.BaseTiers[Mathf.Max(0, view.Info.Tier - 1)].UpgradeCost);
        }

        public string WhyNotUpgrade(BaseView view, StructureType type)
        {
            int level = view.Info.LevelOf(type);
            if (view.Info.IsUpgradingStructure(type)) { return null; }
            if (level >= Data.Structures[(int)type].Levels.Length) { return "Highest level"; }
            if (level >= Data.LevelLimit(type, view.Info.Tier)) { return "Needs station level " + (view.Info.Tier + 1) + " (U)"; }
            return WhyNotAfford(Data.Level(type, level).UpgradeCost);
        }

        public StructureLevelDef LevelOf(BaseView view, StructureType type) => Data.Level(type, view.Info.LevelOf(type));

        /// <summary>How fast a base builds ships and turrets. Never 0, so it is safe to divide by.</summary>
        public float BuildSpeedOf(BaseView view) => Mathf.Max(0.1f, LevelOf(view, StructureType.Shipyard).BuildSpeed);

        public BaseTierDef TierOf(BaseView view) => Data.BaseTiers[Mathf.Clamp(view.Info.Tier - 1, 0, Data.BaseTiers.Length - 1)];

        public void Refuse(string why)
        {
            UiSounds.Play(UiSound.Error);
            Notice(why);
        }

        public void Train(BaseView view, UnitType type, int count)
        {
            if (view.Queued(type) >= World.MaxQueued) { Refuse("Queue full"); return; }
            Context.Send(Command.Train(view.Info.Index, type, count));
        }

        public void CancelTraining(BaseView view, UnitType type, int count)
        {
            if (view.Queued(type) > 0) { Context.Send(Command.CancelTraining(view.Info.Index, type, count)); }
        }

        public void CancelUpgrade(BaseView view)
        {
            if (view.Info.IsUpgrading) { Context.Send(Command.CancelUpgrade(view.Info.Index)); }
        }

        /// <summary>Does nothing while one is under way, so a second click never throws minutes of work away.</summary>
        public void Upgrade(BaseView view)
        {
            if (view.Info.IsUpgrading) { return; }
            string problem = WhyNotUpgrade(view);
            if (problem != null) { Refuse(problem); return; }
            Context.Send(Command.UpgradeBase(view.Info.Index));
        }

        /// <summary>An order for the selection at a place on the map, as if the player had clicked there.</summary>
        public void OrderAt(Vector3 world, OrderMode mode, bool queued)
        {
            var position = new Vec2(world.x, world.z);
            if (Selection.BaseIndex >= 0)
            {
                if ((mode == OrderMode.Rally || mode == OrderMode.Default) && OwnsSelectedBase(out BaseView view))
                {
                    Context.Send(Command.SetRally(view.Info.Index, position));
                }
                return;
            }
            int count = Selection.CopyTo(ref ids);
            if (count == 0 || !IsPlaying) { return; }
            switch (mode)
            {
                case OrderMode.AttackMove: Context.Send(Command.AttackMove(ids, count, position, queued)); break;
                case OrderMode.Patrol: Context.Send(Command.Patrol(ids, count, position, queued)); break;
                case OrderMode.Capture:
                    int target = NearestBase(world, 200f);
                    if (target < 0) { Refuse("No base there"); return; }
                    Context.Send(Command.Capture(ids, count, target, queued));
                    break;
                case OrderMode.Rally: break;
                case OrderMode.Wormhole: Context.Send(Command.OpenWormhole(ids, count, position)); break;
                default: Context.Send(Command.Move(ids, count, position, queued)); break;
            }
        }

        public int NearestBase(Vector3 world, float within)
        {
            int best = -1;
            float nearest = within * within;
            for (int i = 0; i < Bases.Length; i++)
            {
                Vec2 p = Bases[i].Info.Position;
                float dx = p.X - world.x, dz = p.Z - world.z, d = dx * dx + dz * dz;
                if (d < nearest) { nearest = d; best = i; }
            }
            return best;
        }

        public bool SelectionCanCapture()
        {
            foreach (uint id in Selection.Units)
            {
                if (Context.Units.TryGet(id, out UnitView unit) && unit.Type < Data.Units.Length && Data.Units[unit.Type].CanCapture) { return true; }
            }
            return false;
        }

        /// <summary>The selected wormhole ship that is ready first. False when none is selected.</summary>
        /// <param name="readiness">1 when it can open a wormhole now.</param>
        public bool SelectionOpensWormholes(out float readiness)
        {
            readiness = -1f;
            foreach (uint id in Selection.Units)
            {
                if (Context.Units.TryGet(id, out UnitView unit) && unit.Owner == Faction && unit.Type < Data.Units.Length && Data.Units[unit.Type].OpensWormholes) { readiness = Mathf.Max(readiness, UnitBits.Readiness(unit.Extra)); }
            }
            return readiness >= 0f;
        }

        /// <summary>Null when a wormhole can be opened now, otherwise what is in the way.</summary>
        public string WhyNotWormhole(float readiness)
        {
            if (Game.Economy.WormholePrice <= 0f) { return "No void base"; }
            if (readiness < 1f) { return "Not ready"; }
            return Game.Economy.Void < Game.Economy.WormholePrice ? "Void energy missing" : null;
        }

        public void LookAt(Vector3 position)
        {
            if (Context.Camera != null) { Context.Camera.FocusOn(position); }
        }

        /// <summary>Moves the camera to the middle of the selected units.</summary>
        public void LookAtSelection()
        {
            if (Selection.BaseIndex >= 0) { LookAt(ToWorld(Bases[Selection.BaseIndex].Info.Position)); return; }
            Vector3 sum = Vector3.zero;
            int found = 0;
            foreach (uint id in Selection.Units)
            {
                if (Context.Units.TryGet(id, out UnitView unit)) { sum += unit.Position; found++; }
            }
            if (found > 0) { LookAt(sum / found); }
        }
    }

    /// <summary>
    /// Player colour plus a shape that says which side it is on: a filled square is yours, a circle an ally,
    /// a diamond an enemy, a ring neutral. Someone who only watches sees a hexagon for every player.
    /// </summary>
    internal sealed class RelationMark : VisualElement
    {
        private Relation relation;
        private Color color = HudState.NeutralColor;

        public RelationMark(string classes = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("mark");
            this.AddClasses(classes);
            generateVisualContent += c => Draw(c.painter2D, contentRect.center, contentRect.width * 0.5f, relation, color);
        }

        public void Set(Relation newRelation, Color newColor)
        {
            if (relation == newRelation && color == newColor) { return; }
            relation = newRelation;
            color = newColor;
            MarkDirtyRepaint();
        }

        public static void Draw(Painter2D p, Vector2 c, float r, Relation relation, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            switch (relation)
            {
                case Relation.Own:
                    float s = r * 0.82f;
                    p.MoveTo(c + new Vector2(-s, -s)); p.LineTo(c + new Vector2(s, -s));
                    p.LineTo(c + new Vector2(s, s)); p.LineTo(c + new Vector2(-s, s));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Relation.Ally:
                    p.Arc(c, r * 0.95f, 0f, 360f);
                    p.ClosePath();
                    p.Fill();
                    break;
                case Relation.Enemy:
                    float d = r * 1.12f;
                    p.MoveTo(c + new Vector2(0, -d)); p.LineTo(c + new Vector2(d, 0));
                    p.LineTo(c + new Vector2(0, d)); p.LineTo(c + new Vector2(-d, 0));
                    p.ClosePath();
                    p.Fill();
                    break;
                case Relation.Other:
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = Mathf.PI / 3f * i;
                        Vector2 corner = c + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * r;
                        if (i == 0) { p.MoveTo(corner); } else { p.LineTo(corner); }
                    }
                    p.ClosePath();
                    p.Fill();
                    break;
                default:
                    p.strokeColor = color;
                    p.lineWidth = Mathf.Max(1.2f, r * 0.34f);
                    p.Arc(c, r * 0.72f, 0f, 360f);
                    p.ClosePath();
                    p.Stroke();
                    break;
            }
        }
    }
}
