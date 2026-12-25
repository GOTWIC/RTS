using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Rts.Session;
using Rts.Sim;

namespace Rts.Chatter
{
    // Conversations: what people say to the computer players, and what those say to each other.
    public sealed partial class ChatDirector
    {
        private static readonly Regex Yes = new Regex(@"^(yes+|yea+h?|yep|yup|ya|sure|ok(ay)?|k|deal|lets (go|do it)|why not|of course|sounds good|alright|i(m| am) in|absolutely|def(initely)?|please|bet|gladly|count me in|good idea|cool)\b", RegexOptions.CultureInvariant);
        private static readonly Regex Doubt = new Regex(@"\b(really|rly|sure|serious(ly)?|srs|no way|lie|lying|liar|kidding|joking|prove|wait|what|wut|fr|honest(ly)?|wow|cant be|dont believe|not|omg)\b", RegexOptions.CultureInvariant);

        /// <summary>How many answers in public a person still gets before the others find them tiring.</summary>
        private readonly Dictionary<int, (float Budget, float At)> patience = new Dictionary<int, (float, float)>();
        private readonly List<Speaker> shuffled = new List<Speaker>();

        private void OnChat(int from, ChatChannel channel, string text, int to)
        {
            // System messages are news, not talk, and own lines are answered in React
            if (disposed || speaking || channel == ChatChannel.System || from <= 0 || string.IsNullOrEmpty(text) || speakers.TryGetValue(from, out Speaker self) && CanSpeak(self)) { return; }
            people.Add(from);
            if (channel == ChatChannel.Private)
            {
                if (speakers.TryGetValue(to, out Speaker addressee) && CanSpeak(addressee)) { Hear(addressee, from, channel, text, Understanding.Classify(text, addressee.Names), Must); }
                return;
            }
            HearPublic(from, channel, text);
        }

        private List<Speaker> Named(string text)
        {
            var result = new List<Speaker>();
            string[] words = ChatFilter.Split(text);
            foreach (Speaker s in speakerList)
            {
                if (!CanSpeak(s)) { continue; }
                foreach (string name in s.Names)
                {
                    if (!Contains(words, name) || ChatFilter.Titles.Contains(name) && SharesName(s, name)) { continue; }
                    result.Add(s);
                    break;
                }
            }
            return result;
        }

        private bool SharesName(Speaker s, string name)
        {
            foreach (Speaker other in speakerList) { if (other != s && Array.IndexOf(other.Names, name) >= 0) { return true; } }
            return false;
        }

        private static bool Contains(string[] words, string name)
        {
            foreach (string word in words)
            {
                if (word == name || word.Length == name.Length + 1 && word[name.Length] == 's' && word.StartsWith(name, StringComparison.Ordinal)) { return true; }
                if (name.Length >= 6 && Math.Abs(word.Length - name.Length) <= 1 && word[0] == name[0] && IsClose(word, name)) { return true; }
            }
            return false;
        }

        /// <summary>One letter wrong, missing, too many or swapped.</summary>
        private static bool IsClose(string a, string b)
        {
            int start = 0, end = 0, shorter = Math.Min(a.Length, b.Length);
            while (start < shorter && a[start] == b[start]) { start++; }
            while (end < shorter - start && a[a.Length - 1 - end] == b[b.Length - 1 - end]) { end++; }
            int restA = a.Length - start - end, restB = b.Length - start - end;
            return Math.Max(restA, restB) <= 1 || restA == 2 && restB == 2 && a[start] == b[start + 1] && a[start + 1] == b[start];
        }

        private List<Speaker> Shuffled()
        {
            shuffled.Clear();
            foreach (Speaker s in speakerList) { if (CanSpeak(s)) { shuffled.Add(s); } }
            for (int i = shuffled.Count - 1; i > 0; i--) { int j = random.NextInt(i + 1); (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]); }
            return shuffled;
        }

        private void HearPublic(int from, ChatChannel channel, string text)
        {
            quietUntil = Math.Max(quietUntil, now + 30f);
            List<Speaker> named = Named(text);
            if (channel == ChatChannel.Team) { named.RemoveAll(s => !world.AreAllied(s.Faction, from)); }
            if (named.Count > 0)
            {
                // "vex and rusk, attack him": both may answer, not the whole list
                for (int i = 0; i < named.Count && i < 2; i++) { Hear(named[i], from, channel, text, Understanding.Classify(text, named[i].Names), Answer); }
                return;
            }

            Topic topic = Understanding.Classify(text);
            // "good luck" right after a question looks as if nobody had read it
            if (topic != Topic.GreetBack && topic != Topic.Laugh) { intents.RemoveAll(i => i.Topic == Topic.Greeting && !i.Writing); }
            Speaker partner = PartnerOf(from, channel);
            bool honest = topic == Topic.Bot;
            if (!honest && !HasPatience(from, false)) { return; }
            if (partner != null && topic != Topic.GreetBack) { Hear(partner, from, channel, text, topic, Answer); return; }

            Speaker first = null, second = null;
            switch (topic)
            {
                case Topic.GreetBack:
                    int count = 0, wanted = now < 60f ? 2 : 1;
                    foreach (Speaker s in Shuffled())
                    {
                        if (channel == ChatChannel.Team && !world.AreAllied(s.Faction, from) || !s.Alive && now > 60f) { continue; }
                        if (s.With(from).Greeted || count >= wanted || Chance() > 0.35f + s.Persona.Talkative * 0.6f) { continue; }
                        // Instead of the greeting they had in mind
                        intents.RemoveAll(i => i.By == s && !i.Writing && i.Topic == Topic.Greeting);
                        Hear(s, from, channel, text, topic, Answer);
                        count++;
                    }
                    return;
                case Topic.WhyAttack:
                    first = Best(from, channel, (s, r) => now - r.IAttackedAt < 180f ? 200f + r.IAttackedAt - now : 0f);
                    break;
                case Topic.Truce:
                    // An open offer hangs in the air until somebody says something to it
                    first = Any(from, channel);
                    if (Chance() < 0.35f) { second = Any(from, channel, first); }
                    break;
                case Topic.Threat: case Topic.Insult: case Topic.Praise: case Topic.Sorry:
                    // Whoever is fighting them takes it personally
                    first = Best(from, channel, (s, r) =>
                    {
                        float last = Math.Max(r.IAttackedAt, r.AttackedMeAt);
                        return (now - last < 200f ? 3f : 0.3f) * (0.3f + s.Persona.Talkative) * (0.5f + Chance());
                    });
                    if (first != null && Chance() > 0.8f) { first = null; }
                    break;
                case Topic.Statement: case Topic.Laugh: case Topic.Nonsense: case Topic.Jailbreak: case Topic.OffLimits: case Topic.Bye: case Topic.Thanks:
                    if (Chance() < (IsModelReady && topic == Topic.Statement ? 0.65f : topic == Topic.Bye ? 0.7f : 0.4f)) { first = Any(from, channel); }
                    break;
                default:
                    first = Any(from, channel);
                    // Now and then a second opinion
                    if (topic >= Topic.TipCapture || topic == Topic.WhoWins || topic == Topic.Question) { if (Chance() < 0.2f) { second = Any(from, channel, first); } }
                    break;
            }
            if (first != null) { Hear(first, from, channel, text, topic, Answer); }
            if (second != null) { Hear(second, from, channel, text, topic, Answer); }
        }

        private Speaker Any(int from, ChatChannel channel, Speaker except = null) =>
            Best(from, channel, (s, r) => s == except ? 0f : (0.2f + s.Persona.Talkative) * (0.3f + Chance()) * (s.Alive ? 1f : 0.3f));

        private Speaker Best(int from, ChatChannel channel, Func<Speaker, Relation, float> score)
        {
            Speaker best = null;
            float top = 0f;
            foreach (Speaker s in speakerList)
            {
                if (!CanSpeak(s) || channel == ChatChannel.Team && !world.AreAllied(s.Faction, from)) { continue; }
                float value = score(s, s.With(from));
                if (value > top) { top = value; best = s; }
            }
            return best;
        }

        /// <summary>The one this person is in the middle of a conversation with, or who has just asked everybody something.</summary>
        private Speaker PartnerOf(int from, ChatChannel channel)
        {
            Speaker best = null;
            float at = now - 25f;
            foreach (Speaker s in speakerList)
            {
                if (!CanSpeak(s) || channel == ChatChannel.Team && !world.AreAllied(s.Faction, from)) { continue; }
                float last = Math.Max(s.With(from).LastISpoke, s.QuestionAt);
                if (s.With(from).LastPrivate == last) { continue; }
                if (last > at) { at = last; best = s; }
            }
            return best;
        }

        private bool HasPatience(int from, bool spend)
        {
            (float budget, float at) = patience.TryGetValue(from, out var known) ? known : (6f, now);
            budget = Math.Min(6f, budget + (now - at) / 7f);
            bool enough = budget >= 1f;
            patience[from] = (spend && enough ? budget - 1f : budget, now);
            return enough;
        }

        private void Hear(Speaker s, int from, ChatChannel channel, string text, Topic topic, int priority)
        {
            Relation relation = s.With(from);
            bool isPrivate = channel == ChatChannel.Private;
            // Bad language is not remembered: it would come back in the next question to the model
            bool fit = topic != Topic.OffLimits && topic != Topic.Jailbreak;
            if (fit) { relation.Remember(false, isPrivate, text); }
            relation.LastSpokeToMe = now;
            React(s, relation, topic);

            if (topic == Topic.Bot) { priority = Must; if (relation.AskedIfBot++ > 0 && relation.LastTopic >= Topic.Bot && relation.LastTopic <= Topic.BotAgain) { topic = Topic.BotAgain; } }
            else if ((relation.LastTopic == Topic.Bot || relation.LastTopic == Topic.BotAgain) && now - relation.LastISpoke < 60f && ChatFilter.Split(text).Length <= 6 &&
                     Doubt.IsMatch(Understanding.Normalize(text))) { topic = Topic.BotAgain; priority = Must; }
            else { topic = Refine(s, from, relation, topic, text); }
            if (topic == Topic.None) { return; }
            if (!isPrivate && priority < Must && !HasPatience(from, true)) { return; }

            // People type in bursts. All of it gets one answer
            Intent waiting = null;
            foreach (Intent i in intents) { if (i.By == s && i.Other == from && i.Heard != null && !i.Writing && i.Channel == channel) { waiting = i; break; } }
            if (waiting != null)
            {
                if (waiting.Topic != Topic.Bot && waiting.Topic != Topic.BotAgain && !(topic == Topic.Statement || topic == Topic.Laugh || topic == Topic.NameCalled))
                {
                    waiting.Topic = topic;
                    waiting.About = 0;
                    waiting.Side = null;
                    if (fit) { waiting.Heard = text; }
                    Detail(waiting, from);
                }
                else if (fit && waiting.Topic < Topic.TipCapture) { waiting.Heard = text; }
                waiting.Priority = Math.Max(waiting.Priority, priority);
                waiting.Due = Math.Min(now + s.Persona.Reaction, waiting.Due + 2f);
                return;
            }

            float delay = s.Persona.Reaction * random.Range(0.7f, 1.4f) * (s.InFight(now) ? 1.4f : 1f) + Math.Min(text.Length, 100) / 45f;
            Intent intent = Plan(s, topic, from, priority, delay, 25f, channel, isPrivate ? from : 0);
            intent.Heard = text;
            Detail(intent, from);
        }

        /// <summary>What was said changes how they feel about the person.</summary>
        private static void React(Speaker s, Relation relation, Topic topic)
        {
            float warmth = 0f;
            switch (topic)
            {
                case Topic.Insult: warmth = -0.25f; Feel(s, -0.05f, 0.2f); break;
                case Topic.Threat: warmth = -0.12f; Feel(s, 0f, 0.1f); break;
                case Topic.OffLimits: warmth = -0.3f; break;
                case Topic.Praise: warmth = 0.2f; Feel(s, 0.12f, -0.1f); break;
                case Topic.Thanks: case Topic.Sorry: case Topic.Truce: warmth = 0.12f; Feel(s, 0.03f, -0.1f); break;
                case Topic.GreetBack: case Topic.HowAreYou: case Topic.GgReply: case Topic.Laugh: warmth = 0.08f; break;
                case Topic.Question: case Topic.Statement: case Topic.YesNo: warmth = 0.02f; break;
            }
            relation.Warmth = SimMath.Clamp(relation.Warmth + warmth, -1f, 1f);
            if (topic == Topic.GreetBack) { relation.Greeted = true; s.Greeted = true; }
        }

        private Topic Refine(Speaker s, int from, Relation relation, Topic topic, string text)
        {
            bool allied = world.AreAllied(s.Faction, from);
            if (s.AskedTeam == from && now - s.AskedTeamAt < 120f && !allied && s.Alive && Yes.IsMatch(Understanding.Normalize(text).Trim('!', '.', ' ')))
            {
                s.AskedTeamAt = -1000f;
                return SendInvitation(s, from) ? Topic.TeamAskSent : Topic.Statement;
            }
            // The answer to a new player's question
            if (now - s.QuestionAt < 30f && topic != Topic.OffLimits && topic != Topic.Jailbreak && topic != Topic.Insult && !text.EndsWith("?", StringComparison.Ordinal))
            {
                s.QuestionAt = -1000f;
                return Topic.SayThanks;
            }
            if (!s.Alive)
            {
                switch (topic)
                {
                    case Topic.Threat: case Topic.Truce: case Topic.Plan: case Topic.Strength: case Topic.Where: case Topic.Help: case Topic.WhyAttack: return Topic.Spectating;
                }
            }
            if ((topic == Topic.Question || topic == Topic.YesNo) && Opinion.IsMatch(Understanding.Normalize(text)))
            {
                int about = OtherIn(text, s.Faction, from);
                if (about != 0) { return s.With(about).BasesTheyTook > 0 || now - s.With(about).AttackedMeAt < 300f ? Topic.AboutEnemy : Topic.AboutOther; }
            }
            switch (topic)
            {
                case Topic.WhyAttack: return allied || now - relation.IAttackedAt > 240f ? Topic.WhyAttackDenied : topic;
                case Topic.Truce: return allied ? Topic.TeamAlready : settings.ClanInvitations ? topic : Topic.TruceAlone;
                case Topic.Help: return allied ? Topic.TeamHelp : topic;
                case Topic.Plan: return allied ? Topic.TeamIdle : topic;
                default: return topic;
            }
        }

        private static readonly Regex Opinion = new Regex(@"\b(think|like|trust|about|opinion|know|friends?|good|strong|weak|dangerous|scared)\b", RegexOptions.CultureInvariant);

        /// <summary>A third player who is named in the text, or 0.</summary>
        private int OtherIn(string text, int speaker, int from)
        {
            foreach (Speaker other in Named(text)) { if (other.Faction != speaker && other.Faction != from) { return other.Faction; } }
            return 0;
        }

        /// <summary>Fills in what the answer needs to know.</summary>
        private void Detail(Intent intent, int from)
        {
            Speaker s = intent.By;
            switch (intent.Topic)
            {
                case Topic.AboutOther: case Topic.AboutEnemy:
                    intent.About = OtherIn(intent.Heard ?? "", s.Faction, from);
                    break;
                case Topic.TipCounter: case Topic.TipUse: case Topic.TipVersus:
                    Advise(intent);
                    break;
                case Topic.Where:
                case Topic.GreetBack:
                    intent.Side = KnownSideOf(s.Faction, s.Faction);
                    break;
                case Topic.WhyAttack:
                case Topic.HitBack:
                    intent.Side = KnownSideOf(s.Faction, from);
                    break;
                case Topic.WhoWins:
                    int leader = Strongest(s.Faction);
                    // Nobody says "you" with a name, and only the loud ones say "me"
                    intent.About = leader == s.Faction || leader == from || leader == 0 ? -1 : leader;
                    break;
                case Topic.TeamIdle:
                    if (FindTarget(s, out int owner, out string side))
                    {
                        intent.Topic = owner == 0 ? Topic.TeamTargetNeutral : Topic.TeamTarget;
                        intent.About = owner;
                        intent.Side = side;
                    }
                    break;
            }
        }

        /// <summary>Works out the answer to a question about who beats whom.</summary>
        private void Advise(Intent intent)
        {
            Matchup matchup = Counters.Read(Understanding.Normalize(intent.Heard ?? ""), out int first, out int second);
            switch (matchup)
            {
                case Matchup.Against:
                    intent.Topic = Topic.TipCounter;
                    intent.Unit = Counters.NameOf(first == Counters.Turret ? counters.BestTurret(second) : counters.BestShip(second));
                    intent.Target = Counters.NameOf(second);
                    break;
                case Matchup.With:
                    intent.Unit = Counters.NameOf(first);
                    intent.Target = counters.GoodAgainst(first);
                    intent.Topic = first == Counters.Turret ? Topic.TipTurrets : intent.Target != null ? Topic.TipUse :
                        first == Counters.Conqueror ? Topic.TipCapture : first == Counters.Support ? Topic.TipSupport : first == Counters.Scout ? Topic.TipScout : Topic.TipNotForFighting;
                    break;
                case Matchup.Versus:
                    int result = counters.Compare(first, second);
                    intent.Topic = result > 0 ? Topic.TipYes : result < 0 ? Topic.TipNo : Topic.TipEven;
                    // For a no, the answer names what does work
                    intent.Unit = Counters.NameOf(result > 0 ? first : first >= Counters.Turret ? counters.BestTurret(second) : counters.BestShip(second));
                    intent.Target = Counters.NameOf(second);
                    break;
                default: intent.Topic = Topic.TipGeneral; break;
            }
        }

        /// <summary>Who has the most bases as far as this player has seen.</summary>
        private int Strongest(int viewer)
        {
            var counts = new Dictionary<int, int>();
            int best = 0, most = 1;
            for (int b = 0; b < world.BaseCount; b++)
            {
                if (!world.TryGetBase(viewer, b, out BaseInfo info) || !info.IsExplored || info.Owner == 0) { continue; }
                counts.TryGetValue(info.Owner, out int n);
                counts[info.Owner] = ++n;
                if (n > most) { most = n; best = info.Owner; }
            }
            return best;
        }

        // Among themselves -----------------------------------------------------------------------

        private void PlanGreetings()
        {
            if (settings.Talkativeness <= 0f) { return; }
            int count = 0, wanted = Math.Max(1, (int)Math.Round(Math.Min(4f, speakerList.Count * 0.45f) * Math.Min(1.5f, settings.Talkativeness)));
            float at = random.Range(2f, 5f);
            foreach (Speaker s in Shuffled())
            {
                if (count >= wanted) { break; }
                if (Chance() > 0.3f + s.Persona.Talkative) { continue; }
                s.Greeted = true;
                Plan(s, Topic.Greeting, 0, FollowUp, at, 40f);
                at += random.Range(2.5f, 9f);
                count++;
            }
        }

        private void WelcomeNewcomer(int faction)
        {
            if (settings.Talkativeness <= 0f || over) { return; }
            foreach (Speaker s in Shuffled())
            {
                if (!s.Alive || s.With(faction).Greeted) { continue; }
                s.With(faction).Greeted = true;
                Plan(s, Topic.Newcomer, faction, FollowUp, random.Range(3f, 7f), 25f);
                return;
            }
        }

        private void BreakTheSilence(float talk)
        {
            quietUntil = now + random.Range(50f, 110f) / Math.Max(0.4f, talk);
            Speaker best = null;
            float top = 0f;
            foreach (Speaker s in speakerList)
            {
                if (!CanSpeak(s) || !s.Alive || now - s.LastSaid < 60f) { continue; }
                float value = (0.15f + s.Persona.Talkative) * (0.2f + Chance());
                if (value > top) { top = value; best = s; }
            }
            if (best == null) { return; }
            bool asks = best.Persona.Character == Character.Newbie && Chance() < 0.6f;
            Plan(best, asks ? Topic.AskTip : Topic.Quiet, 0, FollowUp, 0.5f, 15f);
        }

        /// <summary>What a line of a computer player sets off among the others.</summary>
        private void React(Intent said)
        {
            if (said.Channel != ChatChannel.All) { return; }
            float talk = Math.Min(1.5f, settings.Talkativeness);
            speakers.TryGetValue(said.Other, out Speaker other);
            bool canAnswer = other != null && other.Alive && CanSpeak(other) && said.Depth < 2 && !over;
            switch (said.Topic)
            {
                case Topic.AskTip:
                    said.By.QuestionAt = now;
                    Topic answer = Understanding.Classify(said.Meant ?? said.Text);
                    if (answer != Topic.TipCounter && answer != Topic.TipUse && answer != Topic.TipVersus) { answer = ScriptedLines.AnswerTo(said.Template); }
                    Speaker expert = Expert(said.By);
                    if (expert != null && answer != Topic.None && Chance() < 0.8f) { Detail(Reply(expert, answer, said, 3f), said.By.Faction); }
                    break;
                case Topic.Attacked:
                case Topic.AttackedAgain:
                    if (canAnswer && Chance() < 0.55f * talk * (0.4f + other.Persona.Talkative)) { Reply(other, Topic.HitBack, said, 2f).Side = said.Side; }
                    break;
                case Topic.LostBase:
                    if (canAnswer && Chance() < 0.55f * talk * (0.4f + other.Persona.Talkative)) { Reply(other, Topic.Gloat, said, 2f); }
                    break;
                case Topic.TookBase:
                    if (canAnswer && Chance() < 0.4f * talk * (0.4f + other.Persona.Talkative)) { Reply(other, Topic.LostBase, said, 2f).Side = said.Side; }
                    break;
                case Topic.BattleWon:
                    if (canAnswer && Chance() < 0.35f * talk * (0.4f + other.Persona.Talkative)) { Reply(other, Topic.BattleLost, said, 2f).Side = said.Side; }
                    break;
                case Topic.SelfOut:
                    if (Chance() < 0.4f * talk) { Speaker mourner = Expert(said.By); if (mourner != null) { Reply(mourner, Topic.GgReply, said, 2f); } }
                    break;
                case Topic.Quiet:
                    Topic about = Understanding.Classify(said.Text);
                    Speaker someone = Expert(said.By);
                    if (someone == null || Chance() > 0.5f * talk) { break; }
                    if (about == Topic.WhoWins || about == Topic.YesNo || IsModelReady && (about == Topic.Statement || about == Topic.Question)) { Detail(Reply(someone, about, said, 2.5f), said.By.Faction); }
                    break;
            }
            if (said.Topic >= Topic.TipCapture && speakers.TryGetValue(said.Other, out Speaker asker) && now - asker.QuestionAt < 40f)
            {
                asker.QuestionAt = -1000f;
                if (Chance() < 0.65f) { Reply(asker, Topic.SayThanks, said, 2f); }
            }
        }

        private Intent Reply(Speaker by, Topic topic, Intent to, float delay)
        {
            by.LastRemark = now;
            Intent intent = Plan(by, topic, to.By.Faction, FollowUp, by.Persona.Reaction + delay * random.Range(0.5f, 1.2f), 15f);
            intent.Heard = to.Meant ?? to.Text;
            intent.Depth = to.Depth + 1;
            by.With(to.By.Faction).Remember(false, false, to.Meant ?? to.Text);
            return intent;
        }

        /// <summary>Somebody else who likes to explain things.</summary>
        private Speaker Expert(Speaker except)
        {
            Speaker best = null;
            float top = 0f;
            foreach (Speaker s in speakerList)
            {
                if (s == except || !CanSpeak(s) || !s.Alive) { continue; }
                Character c = s.Persona.Character;
                float value = (c == Character.Veteran || c == Character.Tryhard ? 2f : c == Character.Newbie ? 0.1f : 1f) * (0.2f + s.Persona.Talkative) * (0.2f + Chance());
                if (value > top) { top = value; best = s; }
            }
            return best;
        }
    }
}
