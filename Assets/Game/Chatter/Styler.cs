using System;
using System.Collections.Generic;
using System.Text;
using Rts.Sim;

namespace Rts.Chatter
{
    /// <summary>Turns a clean sentence into what a certain player would have typed.</summary>
    public static class Styler
    {
        // Longer phrases first
        private static readonly (string Long, string Short, float Level)[] Abbreviations =
        {
            ("i don't know", "idk", 0.35f), ("to be honest", "tbh", 0.3f), ("oh my god", "omg", 0.1f),
            ("right now", "rn", 0.6f), ("good game", "gg", 0.5f), ("well played", "wp", 0.4f), ("going to", "gonna", 0.2f), ("want to", "wanna", 0.35f),
            ("got to", "gotta", 0.35f), ("no problem", "np", 0.4f), ("by the way", "btw", 0.3f), ("for real", "fr", 0.75f),
            ("thank you", "ty", 0.4f), ("thanks", "thx", 0.6f), ("because", "cuz", 0.55f), ("please", "pls", 0.45f),
            ("you're", "ur", 0.7f), ("you", "u", 0.6f), ("your", "ur", 0.65f), ("are", "r", 0.85f), ("people", "ppl", 0.55f),
            ("probably", "prob", 0.5f), ("though", "tho", 0.4f), ("really", "rly", 0.75f), ("about", "bout", 0.9f), ("never mind", "nvm", 0.4f),
            ("with", "w", 0.95f), ("seriously", "srsly", 0.75f), ("resources", "res", 0.6f), ("okay", "ok", 0.1f), ("kind of", "kinda", 0.3f)
        };

        private static readonly HashSet<string> Laughs = new HashSet<string> { "lol", "haha", "hahaha", "xd", "lmao", "hehe", "gg", "ggs", "wp", ":)", ":(", ":d", "ouch", "sorry", "oof", "rip" };

        private const string Neighbours = "q:w,w:e,e:r,r:t,t:r,y:t,u:i,i:o,o:p,p:o,a:s,s:d,d:f,f:g,g:h,h:j,j:k,k:l,l:k,z:x,x:c,c:v,v:b,b:n,n:m,m:n";

        /// <param name="names">Words that stay as they are.</param>
        /// <param name="correction">"*word" to send right afterwards, or null.</param>
        public static string Apply(string text, Persona persona, ref SimRandom random, string names, bool careful, out string correction)
        {
            correction = null;
            string result = text.Trim();
            if (persona.LowerCase) { result = result.ToLowerInvariant(); }
            result = Abbreviate(result, persona, ref random);
            if (!persona.KeepsApostrophes) { result = result.Replace("'", ""); }
            result = Punctuate(result, persona, ref random);
            if (!persona.LowerCase) { result = Capitalise(result); }

            bool plain = result.Length > 14 && !careful;
            if (plain && persona.Habit.Length > 0 && random.NextFloat() < 0.13f && !HasLaugh(result) && !result.EndsWith("?", StringComparison.Ordinal))
            {
                result = result.TrimEnd('.', '!') + " " + persona.Habit;
            }
            if (plain && random.NextFloat() < persona.Typos)
            {
                string typed = Slip(result, names, ref random, out string right);
                if (typed != null)
                {
                    result = typed;
                    if (random.NextFloat() < persona.Corrects) { correction = "*" + right.ToLowerInvariant(); }
                }
            }
            return result;
        }

        private static string Abbreviate(string text, Persona persona, ref SimRandom random)
        {
            if (persona.Abbreviates <= 0.1f) { return text; }
            foreach ((string longForm, string shortForm, float level) in Abbreviations)
            {
                // The same person nearly always uses the same short forms
                if (persona.Abbreviates < level || random.NextFloat() < 0.12f) { continue; }
                int from = 0;
                while (true)
                {
                    int at = text.IndexOf(longForm, from, StringComparison.OrdinalIgnoreCase);
                    if (at < 0) { break; }
                    int end = at + longForm.Length;
                    bool whole = (at == 0 || !IsWord(text[at - 1])) && (end == text.Length || !IsWord(text[end]));
                    if (whole) { text = text.Substring(0, at) + shortForm + text.Substring(end); }
                    from = at + (whole ? shortForm.Length : 1);
                }
            }
            return text;
        }

        private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '\'';

        private static string Punctuate(string text, Persona persona, ref SimRandom random)
        {
            if (persona.KeepsPunctuation)
            {
                char last = text[text.Length - 1];
                return persona.LowerCase || !char.IsLetterOrDigit(last) || text.IndexOf(' ') < 0 ? text : text + ".";
            }
            var result = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool ends = i == text.Length - 1;
                if (c == ';' || c == ',' && random.NextFloat() < 0.55f) { continue; }
                if (c == '.')
                {
                    bool dots = i > 0 && text[i - 1] == '.' || !ends && text[i + 1] == '.';
                    if (dots) { result.Append(c); continue; }
                    // Two sentences in one line keep something between them
                    if (!ends) { result.Append(','); }
                    continue;
                }
                if (c == '!' && random.NextFloat() < 0.6f) { continue; }
                if (c == '?' && ends && random.NextFloat() < 0.25f) { continue; }
                result.Append(c);
            }
            return result.ToString().Trim();
        }

        private static string Capitalise(string text)
        {
            var result = new StringBuilder(text);
            bool start = true;
            for (int i = 0; i < result.Length; i++)
            {
                char c = result[i];
                if (start && char.IsLetter(c))
                {
                    // gl, gg and the like stay small
                    int end = i;
                    while (end < result.Length && char.IsLetter(result[end])) { end++; }
                    if (end - i > 2 || c == 'i' || end - i == 2 && result.Length > i + 12) { result[i] = char.ToUpperInvariant(c); }
                    start = false;
                }
                else if (c == 'i' && (i == 0 || result[i - 1] == ' ') && (i + 1 == result.Length || result[i + 1] == ' ' || result[i + 1] == '\'')) { result[i] = 'I'; }
                if ((c == '.' || c == '?' || c == '!') && !(i > 0 && result[i - 1] == '.')) { start = true; }
                else if (char.IsLetterOrDigit(c)) { start = false; }
            }
            return result.ToString();
        }

        private static bool HasLaugh(string text)
        {
            foreach (string word in text.ToLowerInvariant().Split(' ')) { if (Laughs.Contains(word)) { return true; } }
            return false;
        }

        /// <summary>One slip in one longer word. Null if no word is suitable.</summary>
        private static string Slip(string text, string names, ref SimRandom random, out string right)
        {
            right = null;
            string[] words = text.Split(' ');
            int start = random.NextInt(words.Length);
            for (int k = 0; k < words.Length; k++)
            {
                int w = (start + k) % words.Length;
                string word = words[w];
                if (word.Length < 4 || w == 0 && char.IsUpper(word[0])) { continue; }
                bool letters = true;
                foreach (char c in word) { letters &= c >= 'a' && c <= 'z'; }
                if (!letters || names != null && names.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) { continue; }

                string wrong;
                int i = 1 + random.NextInt(word.Length - 2);
                switch (random.NextInt(5))
                {
                    case 0:
                    case 1: wrong = word.Substring(0, i) + word[i + 1] + word[i] + word.Substring(i + 2); break;
                    case 2: wrong = word.Remove(i, 1); break;
                    case 3: wrong = word.Insert(i, word[i].ToString()); break;
                    default:
                        int at = Neighbours.IndexOf(word[i] + ":", StringComparison.Ordinal);
                        wrong = word.Substring(0, i) + Neighbours[at + 2] + word.Substring(i + 1);
                        break;
                }
                if (wrong == word) { continue; }
                right = word;
                words[w] = wrong;
                string result = string.Join(" ", words);
                return ChatFilter.IsClean(result) ? result : null;
            }
            return null;
        }
    }
}
