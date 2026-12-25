using Rts.Sim;

namespace Rts.Ai
{
    public enum Difficulty : byte { Easy, Normal, Hard, Brutal }

    /// <summary>How well an AI plays. It never gets extra resources or vision, only faster and better decisions.</summary>
    public sealed class Skill
    {
        /// <summary>Seconds between decisions.</summary>
        public float ReactionTime;
        /// <summary>Share of its income it manages to spend.</summary>
        public float Efficiency;
        /// <summary>Attacks when its army is this many times as strong as what it expects to meet.</summary>
        public float Caution;
        public int MaxFronts;
        public bool Retreats;
        public bool FocusesFire;
        public bool CountersEnemyMix;
        /// <summary>0 builds what it likes to 1 builds what wins: artillery to break bases, few idle turrets.</summary>
        public float Knowledge;

        public static Skill For(Difficulty difficulty)
        {
            switch (difficulty)
            {
                case Difficulty.Easy: return new Skill { ReactionTime = 4f, Efficiency = 0.45f, Caution = 2.2f, MaxFronts = 1, Knowledge = 0.1f };
                case Difficulty.Normal: return new Skill { ReactionTime = 2f, Efficiency = 0.65f, Caution = 1.6f, MaxFronts = 1, Retreats = true, Knowledge = 0.4f };
                case Difficulty.Hard: return new Skill { ReactionTime = 1f, Efficiency = 0.85f, Caution = 1.35f, MaxFronts = 2, Retreats = true, FocusesFire = true, CountersEnemyMix = true, Knowledge = 0.75f };
                default: return new Skill { ReactionTime = 0.5f, Efficiency = 1f, Caution = 1.2f, MaxFronts = 3, Retreats = true, FocusesFire = true, CountersEnemyMix = true, Knowledge = 1f };
            }
        }
    }

    /// <summary>What an AI likes to do. Gives every opponent its own style at the same difficulty.</summary>
    public sealed class Personality
    {
        public string Name = "Commander";
        /// <summary>0 careful to 1 reckless.</summary>
        public float Aggression = 0.5f;
        /// <summary>0 ignores turrets to 1 builds them everywhere.</summary>
        public float Defence = 0.5f;
        /// <summary>0 armies first to 1 upgrades first.</summary>
        public float Growth = 0.5f;
        /// <summary>Wanted share of each unit type, in UnitType order.</summary>
        public float[] Mix = { 0.05f, 0.4f, 0.3f, 0.15f, 0f, 0.1f };

        private static readonly string[] Names =
        {
            "Vex Harrow", "Orla Quint", "Commodore Rusk", "Tamsin Vale", "Iron Mantis", "Sable Okoro", "Dray Kessler",
            "Nova Lindqvist", "The Cartographer", "Juno Marsh", "Admiral Thorne", "Pike Ansari", "Red Calypso", "Wren Halloran",
            "Osei Drummond", "Mirelle Fontaine", "Kaz Volkov", "Echo Talbot", "Bram Sorensen", "Lady Meridian", "Hex Navarro",
            "Silas Crowe", "Ada Winterbourne", "Grim Patel", "Lux Montoya", "Captain Fennick", "Rhea Stroud", "Null Prophet",
            "Ivo Castellan", "Zuri Blackwood", "Old Man Tarkin Reyes", "Petra Voss"
        };

        public static Personality Create(ulong seed, int faction)
        {
            var random = new SimRandom(seed + (ulong)faction * 7919UL, 5);
            var p = new Personality
            {
                Aggression = random.NextFloat(),
                Defence = random.NextFloat(),
                Growth = random.NextFloat(),
                Mix = new[]
                {
                    0.04f,
                    random.Range(0.2f, 0.55f),
                    random.Range(0.15f, 0.45f),
                    random.Range(0.05f, 0.3f),
                    0f,
                    random.Range(0.04f, 0.16f)
                }
            };
            // Neighbouring ids never share a name until the list is used up
            int start = (int)(seed % (ulong)Names.Length), index = start + faction * 5;
            p.Name = Names[index % Names.Length];
            return p;
        }
    }
}
