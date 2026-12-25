using System;
using System.Collections.Generic;

namespace Rts.Chatter
{
    /// <summary>What one computer player remembers about another player.</summary>
    internal sealed class Relation
    {
        // Fights, from what the computer player saw itself
        public float DamageTaken, DamageTakenAt = -1000f;
        public float AttackedMeAt = -1000f, RemarkedAt = -1000f, IAttackedAt = -1000f;
        public int Attacks, BasesTheyTook, BasesITook;
        public string AttackedSide;

        // Talk
        /// <summary>-1 enemy to 1 friend, from what was said and done.</summary>
        public float Warmth;
        public bool Greeted;
        public int AskedIfBot;
        public Topic LastTopic;
        public float LastAnswered = -1000f, LastSpokeToMe = -1000f, LastISpoke = -1000f, LastPrivate = -1000f;
        public readonly List<(bool Mine, bool Private, string Text)> Said = new List<(bool, bool, string)>();

        public void Remember(bool mine, bool isPrivate, string text)
        {
            Said.Add((mine, isPrivate, text));
            if (Said.Count > 8) { Said.RemoveAt(0); }
        }

        public string LastFromMe
        {
            get
            {
                for (int i = Said.Count - 1; i >= 0; i--) { if (Said[i].Mine) { return Said[i].Text; } }
                return null;
            }
        }
    }

    /// <summary>Everything that was said, so that nobody says it again.</summary>
    internal sealed class LineMemory
    {
        private const float Forget = 900f;

        private struct Use { public float At; public int Speaker; }

        private readonly Dictionary<string, Use> templates = new Dictionary<string, Use>();
        private readonly Dictionary<string, Use> said = new Dictionary<string, Use>();
        private readonly List<string[]> recent = new List<string[]>();

        public float Penalty(string template, int speaker, float now)
        {
            if (!templates.TryGetValue(template, out Use use)) { return 0f; }
            float age = now - use.At;
            if (use.Speaker == speaker && age < Forget * 2f || age < Forget) { return 1f; }
            return 0.9f;
        }

        /// <summary>When a must-answer has no fresh line left: the longest unused one.</summary>
        public float LastUse(string template) => templates.TryGetValue(template, out Use use) ? use.At : -1f;

        private static string Key(string text) => string.Join(" ", ChatFilter.Split(text));

        public bool IsRepeat(string text, int speaker, float now)
        {
            string key = Key(text);
            if (key.Length == 0) { key = text; }
            return said.TryGetValue(key, out Use use) && (now - use.At < Forget || use.Speaker == speaker && now - use.At < Forget * 2f);
        }

        /// <summary>True if most words of the text were in one of the last lines. For what a model writes.</summary>
        public bool IsSimilar(string text)
        {
            string[] words = ChatFilter.Split(text);
            if (words.Length < 3) { return false; }
            foreach (string[] other in recent)
            {
                int shared = 0;
                foreach (string word in words) { if (Array.IndexOf(other, word) >= 0) { shared++; } }
                if (shared * 10 >= Math.Max(words.Length, other.Length) * 6) { return true; }
            }
            return false;
        }

        public void Add(string text, string template, int speaker, float now)
        {
            string key = Key(text);
            said[key.Length == 0 ? text : key] = new Use { At = now, Speaker = speaker };
            if (template != null) { templates[template] = new Use { At = now, Speaker = speaker }; }
            recent.Add(ChatFilter.Split(text));
            if (recent.Count > 60) { recent.RemoveAt(0); }
        }
    }
}
