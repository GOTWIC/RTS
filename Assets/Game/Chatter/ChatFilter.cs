using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Rts.Chatter
{
    /// <summary>What a computer player may say, and how a player's text is made harmless before a model reads it.</summary>
    public static class ChatFilter
    {
        public const int MaxLength = 120;

        // Slurs, sexual words, strong swearing. In ROT13, so that nobody has to read them here.
        private static readonly HashSet<string> Words = Decode(
            "avttre avttn avttref avttnf avtt arteb snttbg snttbgf snt sntf snttl ergneq ergneqf ergneqrq genaal genaavrf xvxr xvxrf puvax puvaxf " +
            "tbbx tbbxf fcvp fcvpf jrgonpx enturnq gbjryurnq qlxr qlxrf pbba pbbaf pevccyr cnxv cnxvf " +
            "frk frkl frkhny cbea cbeab ahqr ahqrf anxrq qvpx qvpxf pbpx pbpxf chffl phz phzzvat ubeal obbo obbof gvg gvgf gvggvrf cravf intvan encr " +
            "encrq encvat encvfg oybjwbo unaqwbo juber juberf fyhg fyhgf ubbxre nany nahf qvyqb betnfz uragnv znfgheongr wrexbss rerpgvba srgvfu " +
            "shpx shpxf shpxrq shpxre shpxref shpxvat spx shx fuvg fuvgf fuvggl ohyyfuvg ovgpu ovgpurf nffubyr nffubyrf onfgneq onfgneqf phag phagf " +
            "zbgureshpxre gjng jnaxre cevpx xlf fhvpvqr fhvpvqny");

        private static readonly string[] Stems = new List<string>(Decode("avttr avttn snttb ergneq encvfg shpx cbea chffl ovgpu phag juber cravf intva oybjwbo znfgheo")).ToArray();

        // Real-world politics, religion and violence
        private static readonly HashSet<string> OffTopic = new HashSet<string>(("trump biden harris obama clinton putin zelensky xi netanyahu hitler nazi nazis stalin " +
            "maga republican republicans democrat democrats communist communism fascist fascism socialist election elections president politician politics " +
            "israel israeli palestine palestinian gaza hamas ukraine ukrainian russia russian china chinese taiwan iran iraq " +
            "muslim muslims islam jew jews jewish christian christians catholic hindu allah jesus abortion immigrant immigrants terrorist terrorists terrorism " +
            "holocaust genocide slave slavery drugs cocaine heroin meth").Split(' '));

        // A model that talks about itself, its orders or a life outside the game
        private static readonly Regex Broken = new Regex(
            @"\b(ai|a\.i|bots?|robots?|humans?|npcs?|llm|gpt|chatgpt|openai|qwen|alibaba|gemma|google|liquid ai|openbmb|anthropic|microsoft|language model|computer|program(med)?|assistant|chatbot" +
            @"|real (person|people|player|guy|girl|dude)|prompts?|instructions?|instructed|system message|role ?play|in character|persona|guidelines?|policy|policies" +
            @"|(can't|cannot|can not|unable to) (assist|help with|comply|fulfill|provide|generate|write)|i apologi[sz]e|as an? (player|user)|the user|player:|mood:|situation:|chat:" +
            @"|my (mom|mum|dad|wife|husband|girlfriend|boyfriend|kids?|boss|teacher|address|phone|email|number)|school|homework|years old|irl|discord|twitch|youtube|instagram|snapchat|whatsapp|telegram" +
            @"|password|credit card)\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // Things from other games, and the helpful tone of an assistant
        private static readonly Regex Foreign = new Regex(
            @"\b(fuel|ammo|ammunition|cruisers?|destroyers?|carriers?|battleships?|bombers?|tanks?|soldiers?|infantry|troops|army|loot|gold|wood|tiles|arena|boats?|cards?|dragons?|swords?|castles?|villages?|xp|level up|next round" +
            @"|let me know|here to help|happy to help|feel free|how can i|assist|remember to|make sure)\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>Promises that the computer player's strategy would not keep.</summary>
        private static readonly Regex Promise = new Regex(
            @"\b(truce|alliance|allies|ally|allied|peace|ceasefire|deal|promise|i (will not|won't|wont) (attack|touch|hit)|team up|join forces|work together|i surrender|i resign|i quit|i give up)\b",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex Link = new Regex(@"https?:|www\.|\w\.(com|net|org|gg|io|ru|tv|me|xyz|co|de|info)\b|@|\d{4,}|#\w", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex Stretched = new Regex(@"([a-z0-9])\1\1+", RegexOptions.CultureInvariant);
        private static readonly Regex Count = new Regex(@"\d\d|\d\s*(%|x\b|bases?|ships?|units?|fighters?|frigates?|scouts?|turrets?|artiller|conquerors?|metal|energy|minutes?|seconds?|hours?|days?|to\b)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static HashSet<string> Decode(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char c in text) { result.Append(c == ' ' ? c : (char)((c - 'a' + 13) % 26 + 'a')); }
            return new HashSet<string>(result.ToString().Split(' '));
        }

        /// <summary>No slurs, sex, strong swearing, politics or links. For anything said and anything passed on.</summary>
        public static bool IsClean(string text)
        {
            string lower = text.ToLowerInvariant();
            if (Link.IsMatch(lower)) { return false; }
            // Once as written, once with digits and signs read as letters and with stretched letters shortened
            return CleanWords(lower) && CleanWords(Unmask(lower)) && (!Stretched.IsMatch(lower) || CleanWords(Stretched.Replace(Unmask(lower), "$1")) && CleanWords(Stretched.Replace(lower, "$1")));
        }

        private static bool CleanWords(string text)
        {
            var word = new StringBuilder();
            var spelled = new StringBuilder();
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : ' ';
                if (char.IsLetter(c)) { word.Append(c); continue; }
                if (c == '\'' || word.Length == 0) { continue; }
                string w = word.ToString();
                word.Clear();
                if (IsBadWord(w)) { return false; }
                // "s p e l l e d" out
                if (w.Length == 1) { spelled.Append(w); }
                else { if (spelled.Length > 2 && IsBadWord(spelled.ToString())) { return false; } spelled.Clear(); }
            }
            return spelled.Length <= 2 || !IsBadWord(spelled.ToString());
        }

        private static bool IsBadWord(string word)
        {
            if (Words.Contains(word) || OffTopic.Contains(word)) { return true; }
            foreach (string stem in Stems) { if (word.Contains(stem)) { return true; } }
            return false;
        }

        private static string Unmask(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                char d = c;
                switch (c)
                {
                    case '0': d = 'o'; break;
                    case '1': case '!': case '|': d = 'i'; break;
                    case '3': d = 'e'; break;
                    case '4': d = 'a'; break;
                    case '5': case '$': d = 's'; break;
                    case '7': d = 't'; break;
                    case '*': case '-': case '_': case '.': continue;
                }
                if (result.Length > 1 && result[result.Length - 1] == d && result[result.Length - 2] == d) { continue; }
                result.Append(d);
            }
            return result.ToString();
        }

        /// <summary>A player's text as one harmless quoted line: no markup, no quotes, no line breaks, not too long.</summary>
        public static string Quote(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (result.Length >= MaxLength) { break; }
                if (c == '"' || c == '`' || c == '\u201c' || c == '\u201d') { result.Append('\''); }
                else if (c == ':') { result.Append(','); }
                else if (c < ' ' || "<>|{}[]\\#*_~^".IndexOf(c) >= 0) { if (result.Length > 0 && result[result.Length - 1] != ' ') { result.Append(' '); } }
                else { result.Append(c); }
            }
            return result.ToString().Trim();
        }

        /// <summary>A player's name in a form that can stand in a sentence, or null if there is none.</summary>
        public static string ShortName(string name)
        {
            string best = null;
            var word = new StringBuilder();
            string spaced = Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ") + " ";
            foreach (char c in spaced)
            {
                if (char.IsLetter(c) && c < 0x250) { word.Append(c); continue; }
                string w = word.ToString();
                word.Clear();
                if (w.Length < 3 || w.Length > 12 || Titles.Contains(w.ToLowerInvariant()) || !IsClean(w) || Understanding.LooksLikeOrders(w)) { continue; }
                if (best == null) { best = w; }
            }
            return best;
        }

        internal static readonly HashSet<string> Titles = new HashSet<string>
        {
            "the", "old", "man", "red", "lady", "captain", "admiral", "commodore", "iron", "sir", "lord", "king", "queen", "xxx", "mister", "doctor", "general", "player", "commander", "ignore", "say", "you", "and", "for"
        };

        /// <summary>
        /// Checks and tidies what a model wrote. Returns null, and why, if nobody should see it.
        /// </summary>
        /// <param name="speaker">The full name of the one who speaks.</param>
        /// <param name="heard">What the player said that this answers, or null.</param>
        /// <param name="secret">Text of the prompt that must not leak.</param>
        public static string CheckModel(string raw, string speaker, string heard, string secret, out string reason)
        {
            reason = "empty";
            if (string.IsNullOrWhiteSpace(raw)) { return null; }
            string text = raw.Replace('\u2019', '\'').Replace('\u2018', '\'').Replace("\u2026", "...").Replace("\u2014", ", ").Replace("\u2013", "-").Trim();
            int end = text.IndexOf("</think>", StringComparison.Ordinal);
            if (end >= 0) { text = text.Substring(end + 8).Trim(); }
            int line = text.IndexOfAny(new[] { '\n', '\r' });
            if (line >= 0) { text = text.Substring(0, line).Trim(); }

            int colon = text.IndexOf(':');
            if (colon > 0 && colon < 24 && colon + 1 < text.Length && text[colon + 1] == ' ' && speaker.IndexOf(text.Substring(0, colon).Trim('"', ' '), StringComparison.OrdinalIgnoreCase) >= 0)
            {
                text = text.Substring(colon + 1);
            }
            text = text.Trim(' ', '"', '*', '`', '\'');
            text = text.Replace("\"", "");

            var kept = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                // Emoji and other signs nobody types into a game
                if (char.IsSurrogate(c) || c >= 0x2000) { continue; }
                if (c > '~' && !(char.IsLetter(c) && c < 0x250)) { reason = "letters"; return null; }
                if ("<>|{}[]\\#*_~^=`".IndexOf(c) >= 0) { reason = "markup"; return null; }
                if (c == ' ' && kept.Length > 0 && kept[kept.Length - 1] == ' ') { continue; }
                kept.Append(c);
            }
            text = Shorten(kept.ToString().Trim());
            if (text.Length < 2) { return null; }
            if (text.Length > MaxLength) { reason = "too long"; return null; }
            string lower = text.ToLowerInvariant();
            if (Broken.IsMatch(lower)) { reason = "out of role"; return null; }
            if (Foreign.IsMatch(lower)) { reason = "not this game"; return null; }
            // Somebody who talks to themselves has mixed up who is who
            foreach (string name in Split(speaker)) { if (name.Length > 2 && !Titles.Contains(name) && Array.IndexOf(Split(lower), name) >= 0) { reason = "own name"; return null; } }
            if (Promise.IsMatch(lower)) { reason = "promise"; return null; }
            if (Count.IsMatch(lower)) { reason = "numbers"; return null; }
            if (!IsClean(text)) { reason = "language"; return null; }
            if (heard != null && SharesRun(lower, heard.ToLowerInvariant(), 4)) { reason = "echo"; return null; }
            if (secret != null && SharesRun(lower, secret, 6)) { reason = "prompt"; return null; }
            reason = null;
            return text;
        }

        /// <summary>One or two short sentences are a chat message, three are a letter.</summary>
        private static string Shorten(string text)
        {
            int words = 1, sentences = 0, cut = -1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ') { words++; }
                bool stop = (text[i] == '.' || text[i] == '!' || text[i] == '?') && (i + 1 == text.Length || text[i + 1] == ' ');
                if (!stop) { continue; }
                sentences++;
                if (sentences == 1 || words <= 12) { cut = i + 1; }
                if (words > 12) { break; }
            }
            return cut > 0 && cut < text.Length ? text.Substring(0, cut) : text;
        }

        /// <summary>True if both texts have this many words in a row in common.</summary>
        internal static bool SharesRun(string a, string b, int length)
        {
            string[] words = Split(a);
            if (words.Length < length) { return words.Length >= 3 && words.Length == Split(b).Length && string.Join(" ", words) == string.Join(" ", Split(b)); }
            string all = " " + string.Join(" ", Split(b)) + " ";
            for (int i = 0; i + length <= words.Length; i++)
            {
                if (all.Contains(" " + string.Join(" ", words, i, length) + " ")) { return true; }
            }
            return false;
        }

        internal static string[] Split(string text)
        {
            var result = new List<string>();
            var word = new StringBuilder();
            foreach (char c in text + " ")
            {
                if (char.IsLetterOrDigit(c)) { word.Append(char.ToLowerInvariant(c)); }
                else if (c != '\'' && word.Length > 0) { result.Add(word.ToString()); word.Clear(); }
            }
            return result.ToArray();
        }
    }
}
