using System;
using System.Collections.Generic;
using System.Text;
using Rts.Sim;

namespace Rts.Chatter
{
    /// <summary>Prewritten lines for every situation. All a player reads when there is no model.</summary>
    public static partial class ScriptedLines
    {
        internal struct Line
        {
            public string Text;
            public Character Who;
            /// <summary>-1 only in a bad mood, 1 only in a good one, 0 always.</summary>
            public int Mood;
        }

        /// <summary>What can be filled into a line. Null means unknown.</summary>
        public struct Slots
        {
            public string Who;
            public string Side;
            public string Unit;
            /// <summary>The opponent in advice about ships.</summary>
            public string Target;
        }

        private static readonly Dictionary<Topic, Line[]> Lines = new Dictionary<Topic, Line[]>();

        /// <summary>Number of different templates, without counting their variants.</summary>
        public static int Count { get; private set; }

        static ScriptedLines()
        {
            foreach ((Topic topic, string text) in Source)
            {
                var lines = new List<Line>();
                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length > 0) { lines.Add(Parse(line)); }
                }
                if (topic == Topic.AskTip)
                {
                    foreach ((Topic _, string questions) in Questions)
                    {
                        foreach (string q in questions.Split('\n')) { lines.Add(new Line { Text = q, Who = Character.All }); }
                    }
                }
                Lines[topic] = lines.ToArray();
                Count += lines.Count;
            }
        }

        private static Line Parse(string line)
        {
            const string letters = "CTVNQHJ";
            var result = new Line { Text = line, Who = Character.All };
            int colon = line.IndexOf(':');
            if (colon <= 0 || colon > 4) { return result; }
            Character who = Character.None;
            int mood = 0;
            for (int i = 0; i < colon; i++)
            {
                int at = letters.IndexOf(line[i]);
                if (at >= 0) { who |= new[] { Character.Chill, Character.TrashTalker, Character.Veteran, Character.Newbie, Character.Quiet, Character.Tryhard, Character.Joker }[at]; }
                else if (line[i] == '+') { mood = 1; }
                else if (line[i] == '-') { mood = -1; }
                else { return result; }
            }
            result.Text = line.Substring(colon + 1).Trim();
            result.Who = who == Character.None ? Character.All : who;
            result.Mood = mood;
            return result;
        }

        internal static Line[] Of(Topic topic) => Lines.TryGetValue(topic, out Line[] lines) ? lines : Array.Empty<Line>();

        /// <summary>The topic of the answer to a new player's question, or None.</summary>
        internal static Topic AnswerTo(string question)
        {
            foreach ((Topic answer, string questions) in Questions)
            {
                foreach (string q in questions.Split('\n')) { if (q == question) { return answer; } }
            }
            return Topic.None;
        }

        /// <param name="mood">-1 miserable to 1 delighted.</param>
        /// <param name="penalty">0 for a line that is still fresh, up to 1 for one that must not be used.</param>
        /// <returns>The template, or null if nothing fits.</returns>
        internal static string Pick(Topic topic, Persona persona, float mood, in Slots slots, bool brief, bool isPrivate, Func<string, float> penalty, ref SimRandom random)
        {
            Line[] lines = Of(topic);
            float total = 0f;
            Span<float> weights = lines.Length <= 256 ? stackalloc float[lines.Length] : new float[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                Line line = lines[i];
                weights[i] = 0f;
                if ((line.Who & persona.Character) == 0) { continue; }
                if (line.Mood > 0 && mood < 0.15f || line.Mood < 0 && mood > -0.15f) { continue; }
                bool names = line.Text.Contains("{who}");
                if (names && slots.Who == null || line.Text.Contains("{side}") && slots.Side == null || line.Text.Contains("{unit}") && slots.Unit == null || line.Text.Contains("{target}") && slots.Target == null) { continue; }
                float weight = line.Who == Character.All ? 0.8f : line.Mood != 0 ? 4f : 2.5f;
                if (names && isPrivate) { weight *= 0.35f; }
                if (brief && line.Text.Length > 32) { weight *= 0.3f; }
                weight *= 1f - penalty(line.Text);
                weights[i] = weight;
                total += weight;
            }
            if (total <= 0.0001f) { return null; }
            float at = random.NextFloat() * total;
            int last = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (weights[i] <= 0f) { continue; }
                last = i;
                at -= weights[i];
                if (at <= 0f) { break; }
            }
            return lines[last].Text;
        }

        internal static string Fill(string template, in Slots slots, ref SimRandom random)
        {
            var result = new StringBuilder(template.Length + 16);
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (c == '[')
                {
                    int end = template.IndexOf(']', i);
                    string[] choices = template.Substring(i + 1, end - i - 1).Split('|');
                    result.Append(choices[random.NextInt(choices.Length)]);
                    i = end;
                }
                else if (c == '{')
                {
                    int end = template.IndexOf('}', i);
                    switch (template.Substring(i + 1, end - i - 1))
                    {
                        case "who": result.Append(slots.Who); break;
                        case "side": result.Append(slots.Side); break;
                        case "unit": result.Append(slots.Unit); break;
                        case "target": result.Append(slots.Target); break;
                    }
                    i = end;
                }
                else { result.Append(c); }
            }
            return result.ToString().Replace("  ", " ").Replace(" ?", "?").Replace("middle side", "middle").Trim();
        }
    }
}
