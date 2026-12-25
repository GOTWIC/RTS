using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    internal enum AlertKind { BaseAttacked, BaseLost, BaseThreatened, ShieldBroken, BaseCaptured, BaseOpen, UnitReady, StructureDone, UpgradeDone, PlayerOut, Alliance, ClanNews }

    internal sealed class Alert
    {
        public int Id;
        public AlertKind Kind;
        /// <summary>Base index, unit type or faction, depending on the kind.</summary>
        public int Subject;
        public string Title;
        public int Count;
        public float LastAt;
        public float ShownAt;
        public bool HasPlace;
        public Vector3 Place;
    }

    /// <summary>
    /// Which alerts are on screen. Repeats of the same news join the alert that is already there; when the stack
    /// is full, the least urgent and oldest one goes. No Unity objects, so it can be tested.
    /// </summary>
    internal sealed class AlertQueue
    {
        public const int Capacity = 5;

        private readonly List<Alert> alerts = new List<Alert>();
        private int nextId = 1;

        /// <summary>Newest first.</summary>
        public IReadOnlyList<Alert> Alerts => alerts;
        /// <summary>Changes whenever the list has to be drawn again.</summary>
        public int Version { get; private set; }
        /// <summary>The last news that has a place on the map, even after it left the screen.</summary>
        public Alert Latest { get; private set; }

        public static float Lifetime(AlertKind kind) => kind == AlertKind.UnitReady ? 5f : kind == AlertKind.ClanNews ? 20f : kind <= AlertKind.BaseCaptured ? 12f : 8f;

        // Seconds in which a repeat joins the first one
        private static float MergeWindow(AlertKind kind) => kind == AlertKind.BaseAttacked ? 20f : 10f;

        private static bool IsUrgent(AlertKind kind) => kind <= AlertKind.BaseThreatened;

        /// <returns>True when this is news, false when it joined an alert that is already shown.</returns>
        public bool Add(AlertKind kind, int subject, string title, float now, Vector3? place = null)
        {
            for (int i = 0; i < alerts.Count; i++)
            {
                Alert known = alerts[i];
                if (known.Kind != kind || known.Subject != subject || now - known.LastAt > MergeWindow(kind)) { continue; }
                known.Count++;
                known.LastAt = now;
                if (place != null) { known.Place = place.Value; known.HasPlace = true; Latest = known; }
                // Attacks report every hit; only the first one is worth a redraw
                if (kind != AlertKind.BaseAttacked) { Version++; }
                return false;
            }

            var alert = new Alert { Id = nextId++, Kind = kind, Subject = subject, Title = title, Count = 1, LastAt = now, ShownAt = now };
            if (place != null) { alert.Place = place.Value; alert.HasPlace = true; Latest = alert; }
            alerts.Insert(0, alert);
            if (alerts.Count > Capacity) { alerts.RemoveAt(LeastImportant()); }
            Version++;
            return true;
        }

        private int LeastImportant()
        {
            for (int i = alerts.Count - 1; i > 0; i--) { if (!IsUrgent(alerts[i].Kind)) { return i; } }
            return alerts.Count - 1;
        }

        public void Expire(float now)
        {
            for (int i = alerts.Count - 1; i >= 0; i--)
            {
                if (now - alerts[i].LastAt > Lifetime(alerts[i].Kind)) { alerts.RemoveAt(i); Version++; }
            }
        }

        public void Dismiss(int id)
        {
            for (int i = 0; i < alerts.Count; i++) { if (alerts[i].Id == id) { alerts.RemoveAt(i); Version++; return; } }
        }
    }

    /// <summary>The stack of alerts below the top bar.</summary>
    internal sealed class AlertStack : VisualElement
    {
        private sealed class Card : UiButton
        {
            private readonly PictureView picture = new PictureView("alert__picture", "alert__icon");
            private readonly Label title = Ui.Text("", "alert__title"), count = Ui.Text("", "alert__count number");
            private string tone;
            public int Id = -1;

            public Card() : base("panel alert") { this.With(Ui.Box("alert__edge"), picture, title, count); }

            public void Set(HudState hud, Alert alert)
            {
                bool isNew = alert.Id != Id;
                Id = alert.Id;
                this.Show(true);
                picture.Set(alert.Kind == AlertKind.UnitReady ? hud.Pictures.Unit((UnitType)alert.Subject, hud.Faction) : null, IconOf(alert));
                picture.EnableInClassList("alert__picture--photo", alert.Kind == AlertKind.UnitReady);
                title.text = alert.Title;
                bool many = alert.Count > 1 && alert.Kind != AlertKind.BaseAttacked;
                count.Show(many);
                if (many) { hud.Text.Clear().Add('x').Add(alert.Count).To(count); }
                string next = Tone(alert.Kind);
                if (next != tone)
                {
                    if (tone != null) { RemoveFromClassList(tone); }
                    AddToClassList(tone = next);
                }
                if (!isNew) { return; }
                AddToClassList("alert--entering");
                schedule.Execute(() => RemoveFromClassList("alert--entering")).StartingIn(20);
            }

            public void Hide()
            {
                if (Id < 0) { return; }
                Id = -1;
                this.Show(false);
            }

            private static Icon IconOf(Alert alert)
            {
                switch (alert.Kind)
                {
                    case AlertKind.BaseAttacked: return Icon.Warning;
                    case AlertKind.BaseThreatened: return Icon.Warning;
                    case AlertKind.BaseLost: return Icon.Station;
                    case AlertKind.BaseCaptured: return Icon.Capture;
                    case AlertKind.BaseOpen: return Icon.Capture;
                    case AlertKind.UnitReady: return Icons.Of((UnitType)alert.Subject);
                    case AlertKind.UpgradeDone: return Icon.Upgrade;
                    case AlertKind.StructureDone: return Icons.Of((StructureType)(alert.Subject % World.StructureCount));
                    case AlertKind.ShieldBroken: return Icon.Shield;
                    case AlertKind.PlayerOut: return Icon.Skull;
                    default: return Icon.Clan;
                }
            }

            private static string Tone(AlertKind kind)
            {
                switch (kind)
                {
                    case AlertKind.BaseAttacked:
                    case AlertKind.BaseLost:
                    case AlertKind.BaseThreatened: return "alert--bad";
                    case AlertKind.ShieldBroken: return "alert--bad";
                    case AlertKind.BaseCaptured:
                    case AlertKind.StructureDone:
                    case AlertKind.UpgradeDone: return "alert--good";
                    case AlertKind.BaseOpen: return "alert--warn";
                    case AlertKind.ClanNews: return "alert--news";
                    default: return "alert--plain";
                }
            }
        }

        private readonly HudState hud;
        private readonly AlertQueue queue = new AlertQueue();
        private readonly Action<Vector3, Color> ping;
        private readonly Card[] cards = new Card[AlertQueue.Capacity];
        private readonly Action openClans;
        private readonly HashSet<int> known = new HashSet<int>(), waiting = new HashSet<int>();
        private int shown = -1;

        public AlertStack(HudState hud, Action<Vector3, Color> ping, Action openClans)
        {
            this.hud = hud;
            this.openClans = openClans;
            this.ping = ping;
            pickingMode = PickingMode.Ignore;
            this.AddClasses("alerts");
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i] = new Card();
                card.Clicked += c => Click(card.Id, c.Right);
                card.Show(false);
                card.Tip(t =>
                {
                    Alert alert = Find(card.Id);
                    if (alert == null) { return; }
                    t.Title = alert.Title;
                    t.Key = alert == queue.Latest ? "Space" : null;
                    t.Body = alert.HasPlace ? "Click to go there. Right-click to dismiss." : alert.Kind == AlertKind.ClanNews ? "Click to answer. Right-click to dismiss." : "Right-click to dismiss.";
                });
                Add(card);
            }
            hud.Game.EventArrived += OnEvent;
            hud.Game.ClansChanged += OnClans;
            OnClans();
        }

        public void Dispose()
        {
            hud.Game.EventArrived -= OnEvent;
            hud.Game.ClansChanged -= OnClans;
        }

        // Every invitation and every request is news once
        private void OnClans()
        {
            if (hud.IsWatching) { return; }
            waiting.Clear();
            ClanInfo mine = hud.Game.MyClan;
            if (mine == null)
            {
                foreach (ClanInfo clan in hud.Game.Clans.Values)
                {
                    if (!clan.InvitedMe) { continue; }
                    waiting.Add(-clan.Id);
                    if (!known.Contains(-clan.Id)) { Add(AlertKind.ClanNews, -clan.Id, clan.Name + " invites you to join"); }
                }
            }
            else
            {
                foreach (int faction in mine.Requests)
                {
                    waiting.Add(faction);
                    if (!known.Contains(faction)) { Add(AlertKind.ClanNews, faction, hud.NameOf(faction) + " asks to join your clan"); }
                }
            }
            known.Clear();
            known.UnionWith(waiting);
        }

        private Alert Find(int id)
        {
            foreach (Alert alert in queue.Alerts) { if (alert.Id == id) { return alert; } }
            return null;
        }

        private void Click(int id, bool right)
        {
            Alert alert = Find(id);
            if (alert == null) { return; }
            if (!right && alert.HasPlace) { hud.LookAt(alert.Place); }
            if (!right && alert.Kind == AlertKind.ClanNews) { openClans(); }
            if (right || !alert.HasPlace) { queue.Dismiss(id); }
        }

        /// <summary>Moves the camera to the last alert with a place.</summary>
        public void JumpToLatest()
        {
            if (queue.Latest != null) { hud.LookAt(queue.Latest.Place); }
        }

        public void Refresh()
        {
            queue.Expire(Time.unscaledTime);
            if (queue.Version == shown) { return; }
            shown = queue.Version;
            for (int i = 0; i < cards.Length; i++)
            {
                if (i < queue.Alerts.Count) { cards[i].Set(hud, queue.Alerts[i]); } else { cards[i].Hide(); }
            }
        }

        internal void Add(AlertKind kind, int subject, string title, Vector3? place = null)
        {
            bool isNew = queue.Add(kind, subject, title, Time.unscaledTime, place);
            if (isNew && place != null && kind <= AlertKind.BaseOpen)
            {
                ping(place.Value, kind == AlertKind.BaseCaptured ? new Color(0.62f, 0.86f, 0.70f) : new Color(0.95f, 0.45f, 0.38f));
            }
        }

        private void OnEvent(SimEvent e)
        {
            int me = hud.Faction;
            if (me == 0)
            {
                // Someone who watches only hears about the big moves
                if (e.Type == SimEventType.BaseCaptured && e.OtherFaction > 0)
                {
                    Add(AlertKind.BaseCaptured, e.Source.Index, hud.NameOf(e.Faction) + " took " + Words.BaseName(e.Source.Index) + " from " + hud.NameOf(e.OtherFaction), HudState.ToWorld(e.Position));
                }
                else if (e.Type == SimEventType.FactionEliminated) { Add(AlertKind.PlayerOut, e.Faction, hud.NameOf(e.Faction) + (e.Item == 1 ? " left the match" : " is out")); }
                return;
            }
            switch (e.Type)
            {
                case SimEventType.Hit:
                    if (e.Faction != me) { return; }
                    if (e.Target.Kind == EntityKind.Turret)
                    {
                        int index = e.Target.Index / World.TurretSlots;
                        if (index >= hud.Bases.Length) { return; }
                        Vector3 at = HudState.ToWorld(hud.Bases[index].Info.Position);
                        Add(AlertKind.BaseAttacked, index, Words.BaseName(index) + " is under attack", at);
                        ping(at, new Color(0.95f, 0.45f, 0.38f));
                    }
                    else { ping(HudState.ToWorld(e.Position), new Color(0.95f, 0.70f, 0.38f)); }
                    break;
                case SimEventType.BaseConquerable:
                {
                    int index = e.Source.Index;
                    Relation side = hud.RelationTo(e.Faction);
                    if (side == Relation.Ally) { return; }
                    bool own = side == Relation.Own;
                    Add(own ? AlertKind.BaseThreatened : AlertKind.BaseOpen, index,
                        Words.BaseName(index) + (own ? " has no turrets left" : " can be captured"), HudState.ToWorld(e.Position));
                    break;
                }
                case SimEventType.BaseCaptured:
                {
                    string name = Words.BaseName(e.Source.Index);
                    Vector3 at = HudState.ToWorld(e.Position);
                    if (e.Faction == me) { Add(AlertKind.BaseCaptured, e.Source.Index, name + " is yours", at); }
                    else if (e.OtherFaction == me) { Add(AlertKind.BaseLost, e.Source.Index, name + " was taken by " + hud.NameOf(e.Faction), at); }
                    break;
                }
                case SimEventType.ProductionComplete:
                    if (e.Faction == me && e.Item >= 0 && e.Item < hud.Data.Units.Length)
                    {
                        Add(AlertKind.UnitReady, e.Item, hud.Data.Units[e.Item].Name + " ready", HudState.ToWorld(e.Position));
                    }
                    break;
                case SimEventType.BaseUpgraded:
                    if (e.Faction == me) { Add(AlertKind.UpgradeDone, e.Source.Index, Words.BaseName(e.Source.Index) + " reached tier " + e.Item, HudState.ToWorld(e.Position)); }
                    break;
                case SimEventType.StructureUpgraded:
                    if (e.Faction == me)
                    {
                        string what = Words.Name((StructureType)e.Item) + (e.Value <= 1f ? " built at " : " level " + (int)e.Value + " at ");
                        Add(AlertKind.StructureDone, e.Source.Index * World.StructureCount + e.Item, what + Words.BaseName(e.Source.Index), HudState.ToWorld(e.Position));
                    }
                    break;
                case SimEventType.ShieldDown:
                    if (e.Faction == me) { Add(AlertKind.ShieldBroken, e.Source.Index, "Shield down at " + Words.BaseName(e.Source.Index), HudState.ToWorld(e.Position)); }
                    break;
                case SimEventType.FactionEliminated:
                    if (e.Faction != me) { Add(AlertKind.PlayerOut, e.Faction, hud.NameOf(e.Faction) + (e.Item == 1 ? " left the match" : " is out")); }
                    break;
                case SimEventType.AllianceChanged:
                    if (e.Faction == me) { Add(AlertKind.Alliance, 0, e.Item == 0 ? "You are no longer in a clan" : "You are in a clan now"); }
                    break;
                case SimEventType.OrderRejected:
                    string why = Words.Rejection(e.Reason);
                    if (why != null) { hud.Refuse(why); }
                    break;
            }
        }
    }
}
