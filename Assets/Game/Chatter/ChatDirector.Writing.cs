using System;
using System.Collections.Generic;
using System.Text;
using Rts.Session;
using Rts.Sim;

namespace Rts.Chatter
{
    // From something to say to the words.
    public sealed partial class ChatDirector
    {
        private void Write(Intent intent)
        {
            Speaker s = intent.By;
            intent.StartedAt = now;
            if (MayUseModel(intent))
            {
                intent.Request = nextRequest++;
                intent.Writing = true;
                intent.ModelUntil = now + settings.ModelPatience;
                worker.Ask(intent.Request, MakePrompt(intent), (int)(settings.ModelPatience * 1000f / Math.Max(1f, Speed)));
                return;
            }
            WriteScripted(intent);
        }

        private bool MayUseModel(Intent intent)
        {
            // At a higher speed than normal the match may be over before the model has read the question
            if (worker == null || !worker.IsReady || worker.Waiting >= 2 || modelSeconds * Speed > settings.ModelPatience * 0.6f) { return false; }
            if (intent.Heard != null && Understanding.MentionsMachine(intent.Heard)) { return false; }
            switch (intent.Topic)
            {
                // Remarks about what just happened
                case Topic.Attacked: case Topic.AttackedAgain: case Topic.LostBase: case Topic.TookBase: case Topic.BattleWon: case Topic.BattleLost:
                case Topic.Gloat: case Topic.HitBack:
                    return IsPlayer(intent.Other) && Chance() < settings.ModelRemarks;
                // Free talk. Everything that needs a true or a careful answer is prewritten
                case Topic.HowAreYou: case Topic.WhyAttack: case Topic.Threat: case Topic.Insult:
                    // The prewritten ones are good here, the model only adds variety
                    return intent.Heard != null && Chance() < settings.ModelAnswers * 0.45f;
                case Topic.YesNo: case Topic.Question: case Topic.Statement:
                    return intent.Heard != null && Chance() < settings.ModelAnswers;
                default: return false;
            }
        }

        private void WriteScripted(Intent intent)
        {
            Speaker s = intent.By;
            var slots = new ScriptedLines.Slots { Who = Call(intent.About != 0 ? intent.About : intent.Other), Side = intent.Side, Unit = intent.Unit, Target = intent.Target };
            bool isPrivate = intent.Channel == ChatChannel.Private;
            string template = null, text = null, correction = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                template = ScriptedLines.Pick(intent.Topic, s.Persona, s.Mood, slots, s.InFight(now), isPrivate, line => memory.Penalty(line, s.Faction, now), ref random);
                if (template == null) { break; }
                intent.Meant = ScriptedLines.Fill(template, slots, ref random);
                text = Styler.Apply(intent.Meant, s.Persona, ref random, slots.Who, IsCareful(intent.Topic), out correction);
                if (!memory.IsRepeat(text, s.Faction, now)) { break; }
                text = null;
            }
            // In public, silence is better than the same line again
            if (text == null && intent.Priority == Must) { text = Oldest(intent, slots, out template); correction = null; }
            if (text == null || text.Length == 0) { intent.Writing = false; return; }
            Finish(intent, text, template, correction);
        }

        private static bool IsCareful(Topic topic) => topic == Topic.Bot || topic == Topic.BotAgain || topic >= Topic.TipCapture;

        /// <summary>Somebody waits for an answer and every line was used: take the one that was used longest ago.</summary>
        private string Oldest(Intent intent, in ScriptedLines.Slots slots, out string template)
        {
            template = null;
            float best = float.MaxValue;
            foreach (ScriptedLines.Line line in ScriptedLines.Of(intent.Topic))
            {
                if ((line.Who & intent.By.Persona.Character) == 0 || line.Text.Contains("{who}") && slots.Who == null || line.Text.Contains("{side}") && slots.Side == null) { continue; }
                float used = memory.LastUse(line.Text) + Chance();
                if (used < best) { best = used; template = line.Text; }
            }
            return template == null ? null : Styler.Apply(ScriptedLines.Fill(template, slots, ref random), intent.By.Persona, ref random, slots.Who, true, out _);
        }

        /// <summary>The words are there. Now they have to be typed.</summary>
        private void Finish(Intent intent, string text, string template, string correction)
        {
            Speaker s = intent.By;
            if (text.Length > ChatFilter.MaxLength) { text = text.Substring(0, ChatFilter.MaxLength).TrimEnd(); }
            intent.Writing = true;
            intent.Text = text;
            intent.Template = template;
            intent.Correction = correction;
            float typing = 0.5f + text.Length / (s.Persona.CharactersPerSecond * (s.InFight(now) ? 1.15f : 1f));
            intent.SpeakAt = Math.Max(now + 0.1f, intent.StartedAt + Math.Min(typing, 9f) * random.Range(0.85f, 1.2f));
        }

        // The model ------------------------------------------------------------------------------

        private void TakeResults()
        {
            while (worker.TryGetResult(out ModelWorker.Result result))
            {
                if (result.Text != null) { modelSeconds += ((float)result.Milliseconds / 1000f - modelSeconds) * 0.2f; }
                Intent intent = null;
                foreach (Intent i in intents) { if (i.Request == result.Id) { intent = i; break; } }
                if (intent == null || intent.Text != null) { continue; }

                string reason = "no answer", text = null;
                if (result.Text != null)
                {
                    text = ChatFilter.CheckModel(result.Text, intent.By.Name, intent.Heard, PromptBuilder.Secret, out reason);
                    if (text != null) { text = DropName(text, Call(intent.Other)); }
                    if (text != null && memory.IsSimilar(text)) { text = null; reason = "repeats"; }
                    if (text != null)
                    {
                        intent.Meant = text;
                        text = Styler.Apply(text, intent.By.Persona, ref random, Call(intent.Other), false, out string correction);
                        if (memory.IsRepeat(text, intent.By.Faction, now)) { text = null; reason = "repeats"; }
                        else { Finish(intent, text, null, correction); }
                    }
                }
                if (text != null) { continue; }
                ModelRejected++;
                Refused?.Invoke(result.Text, reason);
                settings.Log?.Invoke("chatter: line refused (" + reason + ")");
                intent.Request = 0;
                WriteScripted(intent);
                if (!intent.Writing || intent.Text == null) { intents.Remove(intent); }
            }
        }

        /// <summary>Models end every other line with ", Sam". People hardly do that.</summary>
        private string DropName(string text, string name)
        {
            if (name == null || Chance() < 0.25f) { return text; }
            string bare = text.TrimEnd('.', '!', '?', ' ');
            if (!bare.EndsWith(", " + name, StringComparison.OrdinalIgnoreCase)) { return text; }
            return bare.Substring(0, bare.Length - name.Length - 2) + text.Substring(bare.Length);
        }

        private ChatPrompt MakePrompt(Intent intent)
        {
            Speaker s = intent.By;
            string other = Call(intent.Other) ?? "Someone";
            Relation relation = s.With(intent.Other);
            List<string> history = null;
            if (intent.Heard != null)
            {
                // What was said in private stays in private
                bool isPrivate = intent.Channel == ChatChannel.Private;
                history = new List<string>();
                int last = relation.Said.Count - 1;
                for (int i = Math.Max(0, last - 4); i < last; i++)
                {
                    (bool mine, bool wasPrivate, string text) = relation.Said[i];
                    if (wasPrivate && !isPrivate) { continue; }
                    history.Add((mine ? "You: " : other + ": ") + ChatFilter.Quote(text));
                }
            }
            return PromptBuilder.Build(s.Short, s.Persona, PromptBuilder.Mood(s.Mood, s.Anger), Facts(intent, relation, other), history, other,
                intent.Heard != null ? ChatFilter.Quote(intent.Heard) : null, random.NextInt(int.MaxValue));
        }

        /// <summary>What the speaker knows, in plain words. Only things their own faction can see.</summary>
        private string Facts(Intent intent, Relation relation, string other)
        {
            Speaker s = intent.By;
            var facts = new StringBuilder();
            void Add(string fact) { if (facts.Length > 0) { facts.Append(' '); } facts.Append(fact).Append('.'); }

            string where = intent.Side != null ? intent.Side == "middle" ? " in the middle" : " in the " + intent.Side : "";
            switch (intent.Topic)
            {
                case Topic.Attacked: Add($"{other} is attacking you{where}"); break;
                case Topic.AttackedAgain: Add($"{other} is attacking you again{where}"); break;
                case Topic.LostBase: Add($"{other} just took a base from you{where}"); break;
                case Topic.TookBase: Add($"You just took a base from {other}{where}"); break;
                case Topic.BattleWon: Add($"You won a big fight against {other}"); break;
                case Topic.BattleLost: Add($"You lost a big fight against {other}"); break;
                case Topic.Gloat: Add($"You just took a base from {other}"); break;
                case Topic.HitBack: Add($"You are attacking {other}"); break;
                default:
                    if (world.AreAllied(s.Faction, intent.Other) && s.Faction != intent.Other) { Add($"You and {other} are on the same team"); break; }
                    if (now - relation.AttackedMeAt < 120f) { Add($"{other} is attacking you"); }
                    if (now - relation.IAttackedAt < 120f) { Add($"You are attacking {other}"); }
                    if (relation.BasesTheyTook > 0) { Add($"{other} took a base from you"); }
                    if (relation.BasesITook > 0) { Add($"You took a base from {other}"); }
                    break;
            }
            if (!s.Alive) { Add("You are out of the match and only watching"); }
            else if (facts.Length < 60 && world.TryGetFaction(s.Faction, out FactionInfo own))
            {
                if (own.Metal < 60f) { Add("You are low on metal"); }
                else if (own.Energy < 30f) { Add("You are low on energy"); }
                else if (facts.Length == 0) { Add(own.BaseCount < 3 ? "You are building up" : "You are growing well"); }
            }
            return facts.ToString();
        }

        // Places ---------------------------------------------------------------------------------

        /// <summary>"north", "southeast" or "middle".</summary>
        private string SideOf(Vec2 p)
        {
            float half = world.MapHalfSize, x = p.X / half, z = p.Z / half;
            if (x * x + z * z < 0.07f) { return "middle"; }
            string vertical = Math.Abs(z) * 2.2f < Math.Abs(x) ? "" : z > 0 ? "north" : "south";
            string horizontal = Math.Abs(x) * 2.2f < Math.Abs(z) ? "" : x > 0 ? "east" : "west";
            return vertical + horizontal;
        }
    }
}
