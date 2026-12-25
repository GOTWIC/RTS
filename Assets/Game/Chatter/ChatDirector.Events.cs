using System;
using Rts.Session;
using Rts.Sim;

namespace Rts.Chatter
{
    // What computer players notice about the match, each through the eyes of their own faction.
    public sealed partial class ChatDirector
    {
        private const float NewAttackAfter = 75f, FightPause = 10f;
        /// <summary>Metal that has to burn before anybody calls it a big fight.</summary>
        private const float BigFight = 900f;

        private readonly EntityId[] unitBuffer = new EntityId[1024];
        private readonly System.Collections.Generic.Dictionary<int, int> alliances = new System.Collections.Generic.Dictionary<int, int>();
        private (int By, int From, float At) lastCapture = (0, 0, -100f);

        private void ReadEvents(ReadOnlySpan<SimEvent> events)
        {
            for (int i = 0; i < events.Length; i++)
            {
                ref readonly SimEvent e = ref events[i];
                switch (e.Type)
                {
                    case SimEventType.Hit: if (e.Faction != 0 && e.OtherFaction != 0) { OnHit(e); } break;
                    case SimEventType.UnitDied: OnUnitDied(e); break;
                    case SimEventType.BaseCaptured: OnBaseCaptured(e); break;
                    case SimEventType.FactionEliminated: OnEliminated(e); break;
                    case SimEventType.AllianceChanged: OnAllianceChanged(e.Faction, e.Item); break;
                    case SimEventType.MatchEnded: OnMatchEnded(e); break;
                }
            }
        }

        private void OnHit(in SimEvent e)
        {
            if (speakers.TryGetValue(e.Faction, out Speaker victim))
            {
                // A victim always learns whose shot it was
                Relation relation = victim.With(e.OtherFaction);
                if (now - relation.DamageTakenAt > 20f) { relation.DamageTaken = 0f; }
                relation.DamageTaken += e.Value;
                relation.DamageTakenAt = now;
                victim.FightLast = now;
                if (relation.DamageTaken > 250f)
                {
                    relation.DamageTaken = 0f;
                    if (IsNearOwnBase(victim.Faction, e.Position)) { OnAttacked(victim, e.OtherFaction, relation, e.Position); }
                }
            }
            if (speakers.TryGetValue(e.OtherFaction, out Speaker shooter))
            {
                SimEvent seen = e;
                if (world.FilterEvent(shooter.Faction, ref seen)) { shooter.With(e.Faction).IAttackedAt = now; shooter.FightLast = now; }
            }
        }

        private void OnAttacked(Speaker s, int by, Relation relation, Vec2 position)
        {
            bool isNew = now - relation.AttackedMeAt > NewAttackAfter;
            relation.AttackedMeAt = now;
            if (!isNew) { return; }
            relation.Attacks++;
            relation.AttackedSide = SideOf(position);
            relation.Warmth = Math.Max(-1f, relation.Warmth - 0.2f);
            Feel(s, -0.12f, 0.2f);

            if (HasHumanAlly(s.Faction, out int ally) && now - s.TargetAt > 25f && Chance() < 0.7f && settings.Talkativeness > 0f)
            {
                s.TargetAt = now;
                Intent help = Plan(s, Topic.TeamAttacked, ally, Remark, s.Persona.Reaction, 12f, ChatChannel.Team);
                help.About = by;
                help.Side = relation.AttackedSide;
                return;
            }
            Topic topic = relation.Attacks > 1 && now - relation.RemarkedAt < 600f ? Topic.AttackedAgain : Topic.Attacked;
            Intent intent = Consider(s, topic, by, IsHuman(by) ? 0.75f : 0.4f, 1.5f, 12f);
            if (intent != null) { intent.Side = relation.AttackedSide; relation.RemarkedAt = now; }
        }

        private bool IsNearOwnBase(int faction, Vec2 position)
        {
            for (int b = 0; b < world.BaseCount; b++)
            {
                if (world.TryGetBase(faction, b, out BaseInfo info) && info.Owner == faction && Vec2.DistanceSquared(info.Position, position) < 250f * 250f) { return true; }
            }
            return false;
        }

        private void OnUnitDied(in SimEvent e)
        {
            float value = world.Data.Units[e.Item].Cost.Metal;
            if (speakers.TryGetValue(e.Faction, out Speaker loser))
            {
                BeginFight(loser);
                loser.Lost += value;
                loser.LostType = e.Item;
                loser.FightAt = e.Position;
                if (e.OtherFaction != 0) { loser.Enemy = e.OtherFaction; }
            }
            if (e.OtherFaction != 0 && speakers.TryGetValue(e.OtherFaction, out Speaker killer))
            {
                SimEvent seen = e;
                if (!world.FilterEvent(killer.Faction, ref seen)) { return; }
                BeginFight(killer);
                killer.Killed += value;
                killer.FightAt = e.Position;
                if (e.Faction != 0) { killer.Enemy = e.Faction; }
            }
        }

        private void BeginFight(Speaker s)
        {
            if (now - s.FightLast > FightPause || s.Lost + s.Killed <= 0f) { s.FightStart = now; }
            s.FightLast = now;
        }

        /// <summary>Once the shooting has stopped, people say what they think of it.</summary>
        private void EndFight(Speaker s)
        {
            if (s.Lost + s.Killed <= 0f || now - s.FightLast < FightPause * 0.7f) { return; }
            float lost = s.Lost, killed = s.Killed;
            int enemy = s.Enemy;
            s.Lost = s.Killed = 0f;
            s.Enemy = 0;
            if (lost + killed < BigFight) { return; }
            string side = SideOf(s.FightAt);
            Intent intent = null;
            if (enemy == 0)
            {
                if (lost > 700f && killed < lost * 0.5f) { Feel(s, -0.15f, 0.05f); intent = Consider(s, Topic.NeutralLoss, 0, 0.5f, 1.5f); }
            }
            else if (killed > lost * 1.6f) { Feel(s, 0.3f, -0.1f); intent = Consider(s, Topic.BattleWon, enemy, 0.55f, 1.5f); }
            else if (lost > killed * 1.6f) { Feel(s, -0.3f, 0.15f); intent = Consider(s, Topic.BattleLost, enemy, 0.55f, 1.5f); }
            if (intent == null) { return; }
            intent.Side = side;
            if (s.LostType >= 0) { intent.Unit = Plural((UnitType)s.LostType); }
        }

        private static string Plural(UnitType type)
        {
            switch (type)
            {
                case UnitType.Artillery: return "artillery";
                case UnitType.Support: return "support ships";
                default: return type.ToString().ToLowerInvariant() + "s";
            }
        }

        private static void Feel(Speaker s, float mood, float anger)
        {
            float scale = 0.5f + s.Persona.Temper;
            s.Mood = SimMath.Clamp(s.Mood + mood * scale, -1f, 1f);
            s.Anger = SimMath.Clamp(s.Anger + anger * scale, 0f, 1f);
        }

        private void OnBaseCaptured(in SimEvent e)
        {
            int by = e.Faction, from = e.OtherFaction;
            lastCapture = (by, from, now);
            string side = SideOf(e.Position);
            speakers.TryGetValue(from, out Speaker victim);
            speakers.TryGetValue(by, out Speaker taker);
            if (victim != null)
            {
                Relation relation = victim.With(by);
                relation.BasesTheyTook++;
                relation.Warmth = Math.Max(-1f, relation.Warmth - 0.4f);
                Feel(victim, -0.35f, 0.3f);
            }
            if (taker != null)
            {
                if (from != 0) { taker.With(from).BasesITook++; }
                Feel(taker, from != 0 ? 0.3f : 0.1f, 0f);
            }

            // One of the two brings it up, the other one may answer
            bool victimFirst = Chance() < 0.65f;
            for (int k = 0; k < 2; k++)
            {
                Intent intent = null;
                if ((k == 0) == victimFirst) { if (victim != null && victim.Alive) { intent = Consider(victim, Topic.LostBase, by, 0.8f, 1.5f, 14f, 25f); } }
                else if (taker != null) { intent = from != 0 ? Consider(taker, Topic.TookBase, from, 0.6f, 1.5f, 14f, 25f) : Consider(taker, Topic.TookNeutral, 0, 0.12f, 2f, 14f, 120f); }
                if (intent != null) { intent.Side = side; return; }
            }
        }

        private void OnEliminated(in SimEvent e)
        {
            int faction = e.Faction;
            bool left = e.Item == 1;
            if (speakers.TryGetValue(faction, out Speaker s))
            {
                s.Alive = false;
                // Nothing from before matters to them any more
                intents.RemoveAll(i => i.By == s && !i.Writing && i.Priority < Answer);
                if (left) { s.Gone = true; return; }
                Feel(s, -0.3f, 0f);
                int killer = lastCapture.From == faction && now - lastCapture.At < 5f ? lastCapture.By : 0;
                Intent farewell = Plan(s, Topic.SelfOut, killer, Must, random.Range(1.2f, 3f), 30f);
                if (world.TryGetBase(faction, 0, out _)) { farewell.Side = SideOf(e.Position); }
            }
            // Whatever somebody was going to tell them is too late now
            intents.RemoveAll(i => i.Other == faction && i.Priority < Answer);
            if (left || settings.Talkativeness <= 0f) { return; }

            int said = 0;
            if (lastCapture.From == faction && now - lastCapture.At < 5f && speakers.TryGetValue(lastCapture.By, out Speaker winner) && winner.Alive && Chance() < 0.6f)
            {
                Plan(winner, Topic.FinishedThem, faction, FollowUp, random.Range(4f, 7f), 20f);
                said++;
            }
            foreach (Speaker other in Shuffled())
            {
                if (other.Faction == faction || !other.Alive || other.Faction == lastCapture.By || said >= 2) { continue; }
                if (Chance() > 0.35f * other.Persona.Talkative * settings.Talkativeness + 0.05f) { continue; }
                Intent intent = Plan(other, Topic.OtherOut, faction, FollowUp, random.Range(4f, 9f), 20f);
                // They only know where the bases were if they have seen them
                intent.Side = KnownSideOf(other.Faction, faction);
                said++;
            }
        }

        /// <summary>Where the viewer last saw a base of this faction, or null.</summary>
        private string KnownSideOf(int viewer, int owner)
        {
            for (int b = 0; b < world.BaseCount; b++)
            {
                if (world.TryGetBase(viewer, b, out BaseInfo info) && info.IsExplored && info.Owner == owner) { return SideOf(info.Position); }
            }
            return null;
        }

        private void OnMatchEnded(in SimEvent e)
        {
            over = true;
            intents.RemoveAll(i => !i.Writing && i.Priority < Answer);
            float at = random.Range(1f, 2.5f);
            int count = 0;
            foreach (Speaker s in Shuffled())
            {
                bool won = s.Faction == e.Faction || e.Item != 0 && world.GetAlliance(s.Faction) == e.Item;
                if (!won && (count >= 4 || Chance() > 0.3f + s.Persona.Talkative)) { continue; }
                Plan(s, won ? Topic.GgWin : Topic.GgLose, won ? 0 : e.Faction, Answer, at, 40f);
                at += random.Range(0.8f, 2.5f);
                count++;
            }
        }

        // Own state ------------------------------------------------------------------------------

        private void LookAtOwnState(Speaker s)
        {
            if (!world.TryGetFaction(s.Faction, out FactionInfo own)) { return; }
            if (now > 90f && now - s.LowResourcesAt > 260f && (own.Metal < 40f || own.Energy < 15f) && Chance() < 0.02f)
            {
                s.LowResourcesAt = now;
                Consider(s, own.Metal < 40f ? Topic.LowResources : Topic.LowEnergy, 0, 0.6f, 1f, 14f, 120f);
            }
            if (HasHumanAlly(s.Faction, out int ally))
            {
                if (now - s.TargetAt > 80f && Chance() < 0.05f && settings.Talkativeness > 0f)
                {
                    s.TargetAt = now;
                    if (FindTarget(s, out int owner, out string side)) { TellTarget(s, ally, owner, side, Remark, 1f); }
                }
            }
            else if (settings.ClanInvitations && settings.Talkativeness > 0f && now > 150f && own.Alliance == 0 && s.AskedTeam == 0 && Chance() < 0.02f) { AskToTeamUp(s); }
        }

        private Intent TellTarget(Speaker s, int ally, int owner, string side, int priority, float delay)
        {
            Intent intent = Plan(s, owner == 0 ? Topic.TeamTargetNeutral : Topic.TeamTarget, ally, priority, delay, 15f, ChatChannel.Team);
            intent.About = owner;
            intent.Side = side;
            return intent;
        }

        /// <summary>The base most of the fleet is on its way to, from the speaker's own orders.</summary>
        private bool FindTarget(Speaker s, out int owner, out string side)
        {
            owner = 0;
            side = null;
            int count = world.GetFactionUnits(s.Faction, unitBuffer), asked = 0, best = -1, votes = 0;
            for (int i = 0; i < count && asked < 8; i += Math.Max(1, count / 12))
            {
                if (!world.TryGetUnit(s.Faction, unitBuffer[i], out UnitInfo unit) || unit.Order != OrderType.AttackMove && unit.Order != OrderType.Attack && unit.Order != OrderType.Capture) { continue; }
                asked++;
                int near = -1;
                float distance = 330f * 330f;
                for (int b = 0; b < world.BaseCount; b++)
                {
                    if (!world.TryGetBase(s.Faction, b, out BaseInfo info) || !info.IsExplored || world.AreAllied(s.Faction, info.Owner)) { continue; }
                    float d = Vec2.DistanceSquared(info.Position, unit.OrderPosition);
                    if (d < distance) { distance = d; near = b; }
                }
                if (near < 0) { continue; }
                if (near == best) { votes++; } else if (votes == 0) { best = near; votes = 1; } else { votes--; }
            }
            if (best < 0 || votes < 2 || !world.TryGetBase(s.Faction, best, out BaseInfo target)) { return false; }
            owner = target.Owner;
            side = SideOf(target.Position);
            return true;
        }

        // Clans ----------------------------------------------------------------------------------

        private bool HasHumanAlly(int faction, out int ally)
        {
            ally = 0;
            if (world.GetAlliance(faction) == 0) { return false; }
            foreach (int person in people) { if (person != faction && game.IsConnected(person) && world.AreAllied(faction, person)) { ally = person; return true; } }
            return false;
        }

        private void OnAllianceChanged(int faction, int alliance)
        {
            alliances.TryGetValue(faction, out int before);
            alliances[faction] = alliance;
            if (over || !world.TryGetFaction(faction, out FactionInfo info) || info.State != FactionState.Alive) { return; }
            if (alliance != 0)
            {
                if (speakers.TryGetValue(faction, out Speaker joined) && CanSpeak(joined))
                {
                    if (HasHumanAlly(faction, out int ally)) { Plan(joined, Topic.TeamHello, ally, Answer, joined.Persona.Reaction + 1f, 20f, ChatChannel.Team); }
                    return;
                }
                Speaker host = Mate(alliance, faction);
                if (host != null && IsHuman(faction)) { Plan(host, Topic.TeamWelcome, faction, Answer, host.Persona.Reaction + 1f, 20f, ChatChannel.Team); }
                return;
            }
            if (before == 0) { return; }
            Speaker left = Mate(before, faction);
            if (left != null && HasHumanAlly(left.Faction, out _)) { Plan(left, Topic.TeamLeft, faction, FollowUp, left.Persona.Reaction + 1f, 15f, ChatChannel.Team); }
        }

        private Speaker Mate(int alliance, int except)
        {
            foreach (Speaker s in Shuffled()) { if (s.Faction != except && s.Alive && CanSpeak(s) && world.GetAlliance(s.Faction) == alliance) { return s; } }
            return null;
        }

        /// <summary>A computer player turned down an invitation. They say why. Joining is noticed in the events.</summary>
        private void OnInvitationDeclined(int invited, int inviter)
        {
            if (disposed || !speakers.TryGetValue(invited, out Speaker s) || !CanSpeak(s) || !IsHuman(inviter)) { return; }
            Plan(s, Topic.TeamDecline, inviter, Answer, s.Persona.Reaction, 30f, ChatChannel.Private, inviter);
        }

        private void AskToTeamUp(Speaker s)
        {
            foreach (int person in people)
            {
                if (!game.IsConnected(person) || world.GetAlliance(person) != 0 || !world.TryGetFaction(person, out FactionInfo info) || info.State != FactionState.Alive) { continue; }
                Relation relation = s.With(person);
                if (relation.Warmth < 0.3f || now - relation.AttackedMeAt < 200f || now - relation.IAttackedAt < 200f) { continue; }
                // One of them at a time
                foreach (Speaker other in speakerList) { if (other.AskedTeam == person && now - other.AskedTeamAt < 400f) { return; } }
                s.AskedTeam = person;
                s.AskedTeamAt = now;
                Plan(s, Topic.TeamAsk, person, FollowUp, 1f, 30f, ChatChannel.Private, person);
                return;
            }
        }

        /// <summary>They said yes: found a clan if needed and send the real invitation.</summary>
        private bool SendInvitation(Speaker s, int person)
        {
            if (world.GetAlliance(s.Faction) == 0)
            {
                string tag = s.Short.Length > 3 ? s.Short.Substring(0, 3) : s.Short;
                if (game.Apply(s.Faction, ClanAction.Create, 0, s.Short + " and friends", tag) != ClanResult.Done &&
                    game.Apply(s.Faction, ClanAction.Create, 0, "Team " + s.Short, tag + s.Faction % 10) != ClanResult.Done) { return false; }
            }
            return game.Apply(s.Faction, ClanAction.Invite, person) == ClanResult.Done;
        }
    }
}
