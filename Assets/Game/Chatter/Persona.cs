using System;
using Rts.Ai;
using Rts.Sim;

namespace Rts.Chatter
{
    /// <summary>What kind of player somebody is in the chat.</summary>
    [Flags]
    public enum Character
    {
        None = 0,
        /// <summary>Relaxed, takes nothing seriously.</summary>
        Chill = 1,
        /// <summary>Loud, teases everybody.</summary>
        TrashTalker = 2,
        /// <summary>Old hand with manners who writes whole sentences.</summary>
        Veteran = 4,
        /// <summary>New, asks questions.</summary>
        Newbie = 8,
        /// <summary>A word or two at a time.</summary>
        Quiet = 16,
        /// <summary>Knows the numbers and explains them.</summary>
        Tryhard = 32,
        /// <summary>Dry jokes.</summary>
        Joker = 64,
        All = 127
    }

    /// <summary>How a computer player talks. Always the same for the same name, seed and personality.</summary>
    public sealed class Persona
    {
        public string Name { get; private set; } = "";
        public Character Character { get; private set; }

        // Typing
        public bool LowerCase { get; private set; }
        public bool KeepsPunctuation { get; private set; }
        public bool KeepsApostrophes { get; private set; }
        /// <summary>0 writes every word out, 1 abbreviates all it can.</summary>
        public float Abbreviates { get; private set; }
        /// <summary>Chance of a slip in a message.</summary>
        public float Typos { get; private set; }
        /// <summary>Chance that a slip is followed by "*word".</summary>
        public float Corrects { get; private set; }
        public float CharactersPerSecond { get; private set; }
        /// <summary>Seconds until they start to write.</summary>
        public float Reaction { get; private set; }
        /// <summary>What they add to a line now and then. May be empty.</summary>
        public string Habit { get; private set; } = "";

        // Manner
        /// <summary>0 says nothing by themselves, 1 has something to say about everything.</summary>
        public float Talkative { get; private set; }
        /// <summary>How quickly their mood turns.</summary>
        public float Temper { get; private set; }

        /// <summary>A few words for the model.</summary>
        public string Description
        {
            get
            {
                switch (Character)
                {
                    case Character.Chill: return "laid back, friendly";
                    case Character.TrashTalker: return "cocky, teases everyone";
                    case Character.Veteran: return "calm, polite old hand";
                    case Character.Newbie: return "new to the game, unsure, curious";
                    case Character.Quiet: return "quiet, answers with very few words";
                    case Character.Tryhard: return "serious, thinks about tactics";
                    default: return "dry humour, never serious";
                }
            }
        }

        public static Persona Create(string name, ulong seed, Personality personality)
        {
            ulong hash = 14695981039346656037UL ^ seed;
            foreach (char c in name) { hash = (hash ^ c) * 1099511628211UL; }
            var random = new SimRandom(hash, 31);
            float aggression = personality.Aggression, defence = personality.Defence, growth = personality.Growth;

            var weights = new (Character Character, float Weight)[]
            {
                (Character.Chill, 0.9f + 0.5f * (1f - aggression)),
                (Character.TrashTalker, 2.4f * aggression * aggression),
                (Character.Veteran, 0.3f + 1.0f * defence),
                (Character.Newbie, 0.9f * (1f - aggression)),
                (Character.Quiet, 0.3f + 0.4f * defence * (1f - aggression)),
                (Character.Tryhard, 0.3f + 1.1f * growth),
                (Character.Joker, 0.8f)
            };
            float total = 0f;
            foreach (var w in weights) { total += w.Weight; }
            float at = random.NextFloat() * total;
            Character character = Character.Chill;
            foreach (var w in weights)
            {
                character = w.Character;
                at -= w.Weight;
                if (at <= 0f) { break; }
            }

            var p = new Persona { Name = name, Character = character };
            switch (character)
            {
                case Character.Chill: p.Set(ref random, 0.85f, 0.15f, 0.3f, 0.5f, 0.10f, 0.55f, 0.35f); break;
                case Character.TrashTalker: p.Set(ref random, 0.9f, 0.05f, 0.1f, 0.8f, 0.14f, 0.85f, 0.9f); break;
                case Character.Veteran: p.Set(ref random, 0.05f, 0.95f, 1f, 0.05f, 0.03f, 0.5f, 0.2f); break;
                case Character.Newbie: p.Set(ref random, 0.6f, 0.3f, 0.5f, 0.3f, 0.12f, 0.75f, 0.5f); break;
                case Character.Quiet: p.Set(ref random, 0.95f, 0.05f, 0.3f, 0.5f, 0.05f, 0.25f, 0.3f); break;
                case Character.Tryhard: p.Set(ref random, 0.55f, 0.3f, 0.6f, 0.45f, 0.08f, 0.5f, 0.6f); break;
                default: p.Set(ref random, 0.75f, 0.35f, 0.6f, 0.3f, 0.08f, 0.65f, 0.3f); break;
            }
            string[] habits = character == Character.Veteran ? new[] { "", "", ":)" }
                : character == Character.Quiet ? new[] { "" }
                : character == Character.TrashTalker ? new[] { "lol", "xd", "lmao", "" }
                : new[] { "lol", "haha", ":)", "", "xd", "hehe" };
            p.Habit = habits[random.NextInt(habits.Length)];
            return p;
        }

        private void Set(ref SimRandom random, float lower, float punctuation, float apostrophes, float abbreviates, float typos,
            float talkative, float temper)
        {
            LowerCase = random.NextFloat() < lower;
            KeepsPunctuation = random.NextFloat() < punctuation;
            KeepsApostrophes = random.NextFloat() < apostrophes;
            Abbreviates = SimMath.Clamp(abbreviates + random.Range(-0.2f, 0.2f), 0f, 1f);
            Typos = typos * random.Range(0.5f, 1.4f);
            Corrects = random.Range(0.2f, 0.7f);
            CharactersPerSecond = random.Range(4.5f, 8.5f);
            Reaction = random.Range(0.8f, 2.2f);
            Talkative = SimMath.Clamp(talkative + random.Range(-0.15f, 0.15f), 0.05f, 1f);
            Temper = temper;
        }
    }
}
