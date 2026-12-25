using System;
using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;

namespace Rts.Client
{
    /// <summary>Tells the player by sound what happened to their empire. Rare and important news comes first.</summary>
    public sealed class Announcer : IDisposable
    {
        private readonly MatchView match;
        private readonly AudioDirector sound;
        private readonly Dictionary<string, float> next = new Dictionary<string, float>();
        private float quietUntil;

        public Announcer(MatchView match, AudioDirector sound)
        {
            this.match = match;
            this.sound = sound;
            match.Game.EventArrived += OnEvent;
        }

        public void Dispose() => match.Game.EventArrived -= OnEvent;

        private void Say(string name, float pause, bool important)
        {
            float now = Time.unscaledTime;
            if (next.TryGetValue(name, out float at) && now < at || !important && now < quietUntil) { return; }
            next[name] = now + pause;
            if (important) { quietUntil = now + 1.2f; }
            sound.Play(name);
        }

        private bool IsOwnBase(EntityId id) =>
            id.Kind == EntityKind.Base && id.Index < match.Game.Bases.Length && match.Game.Bases[id.Index].IsOwnedBy(match.Game.Faction);

        private void OnEvent(SimEvent e)
        {
            int me = match.Game.Faction;
            if (me == 0) { return; }
            switch (e.Type)
            {
                case SimEventType.Hit:
                    if (e.Faction == me && e.OtherFaction != me && e.Target.Kind == EntityKind.Turret) { Say("AlertBaseAttack", 25f, true); }
                    break;
                case SimEventType.BaseConquerable: if (e.Faction == me) { Say("AlertBaseAttack", 10f, true); } break;
                case SimEventType.BaseCaptured:
                    if (e.Faction == me) { Say("AlertBaseCaptured", 2f, true); }
                    else if (e.OtherFaction == me) { Say("AlertBaseLost", 2f, true); }
                    break;
                case SimEventType.TurretBuilt:
                case SimEventType.BaseUpgraded: if (e.Faction == me) { Say("AlertConstruction", 3f, false); } break;
                case SimEventType.ProductionComplete: if (e.Faction == me) { Say("AlertUnitReady", 4f, false); } break;
                case SimEventType.OrderRejected:
                    if (e.Faction == me) { Say(e.Reason == RejectReason.InsufficientResources ? "AlertLowResources" : "UiError", 2.5f, false); }
                    break;
                case SimEventType.FactionEliminated: if (e.Faction == me) { Say("AlertDefeat", 60f, true); } break;
                case SimEventType.MatchEnded:
                    Say(e.Faction == me || e.Faction != 0 && match.Game.AreAllied(e.Faction, me) ? "AlertVictory" : "AlertDefeat", 60f, true);
                    break;
            }
        }
    }
}
