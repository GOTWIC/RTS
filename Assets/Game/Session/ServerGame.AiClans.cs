using System;
using System.Collections.Generic;
using Rts.Sim;

namespace Rts.Session
{
    // Computer players who team up with each other. Works from the world alone, so a loaded match goes on the same way.
    public sealed partial class ServerGame
    {
        private const int AiClansFrom = 240, AiClansEvery = 20, AiClansMinPlayers = 5, AiClansMinSides = 3;
        /// <summary>A clan of computer players never grows beyond this share of all owned bases.</summary>
        private const float AiClansMaxShare = 0.45f;

        private static readonly string[] AiClanNames =
        {
            "Night Shift|NS", "Slow Burn|BURN", "Cold Harbour|CH", "The Long Way Home|LWH", "Paper Tigers|TIGR", "Second Breakfast|2BF",
            "Red Shift|RED", "No Refunds|NRF", "Quiet Hours|QH", "The Leftovers|LEFT", "Dead Reckoning|DR", "Low Orbit|LOW",
            "Broken Compass|BC", "Salt and Iron|SALT", "Last Call|LAST", "Ghost Lanterns|GL", "Sunday Drivers|SUN", "Hard Vacuum|VAC",
            "Lucky Thirteen|L13", "Rust Belt|RUST", "Borrowed Time|BT", "Outer Rim Union|ORU", "Moth and Flame|MOTH", "Fuel Gauge|FUEL"
        };

        private readonly List<int> aiSides = new List<int>();

        private static uint Dice(string name, int salt)
        {
            uint hash = 2166136261u ^ (uint)salt;
            foreach (char c in name) { hash = (hash ^ c) * 16777619u; }
            hash ^= hash >> 15;
            hash *= 2246822519u;
            return hash ^ hash >> 13;
        }

        /// <summary>Six in ten like company. Always the same ones, as it is part of who they are.</summary>
        private bool IsSociable(int faction) => Dice(NameOf(faction), 77) % 10 < 6;

        /// <summary>Not a person who is away and has a brain keep their bases: nobody joins a clan in their name.</summary>
        private bool IsAiPlayer(int faction) => players[faction]?.Brain != null && players[faction].TokenHash.Length == 0 && IsAlive(faction);

        private void ConsiderAiClans()
        {
            if (!settings.AllowClans || !settings.AiClans || World.Tick < AiClansFrom * World.TickRate || World.Tick % (AiClansEvery * World.TickRate) != 7 || World.GetMatch().IsOver) { return; }
            int living = 0, owned = 0, most = 0;
            aiSides.Clear();
            for (int f = 1; f < players.Length; f++)
            {
                if (!IsAlive(f)) { continue; }
                living++;
                World.TryGetFaction(f, out FactionInfo info);
                owned += info.BaseCount;
                most = Math.Max(most, info.BaseCount);
                int side = World.GetAlliance(f) != 0 ? -World.GetAlliance(f) : f;
                if (!aiSides.Contains(side)) { aiSides.Add(side); }
            }
            // Nobody needs to help the one who is winning anyway. Without a clear leader everyone is welcome
            if (most * living < owned * 1.3f) { most = int.MaxValue; }
            if (living < AiClansMinPlayers || aiSides.Count - 1 < AiClansMinSides) { return; }

            for (int f = 1; f < players.Length; f++)
            {
                if (!IsAiPlayer(f) || ClanOf(f) != null || IsCoolingDown(f) || !IsSociable(f) || Dice(NameOf(f), World.Tick) % 4 != 0) { continue; }
                if (BasesOf(f) == most) { continue; }
                int friend = NearestFriend(f, most, owned);
                if (friend == 0) { continue; }
                Clan clan = ClanOf(friend) ?? FoundAiClan(friend);
                if (clan == null) { return; }
                AddMember(clan, f);
                SystemMessage(clan.Members.Count == 2 ? $"{NameOf(friend)} and {NameOf(f)} founded the clan {clan.Name}" : $"{NameOf(f)} joined the clan {clan.Name}");
                return;
            }
        }

        private int BasesOf(int faction) => World.TryGetFaction(faction, out FactionInfo info) ? info.BaseCount : 0;

        /// <summary>The closest computer player who would have them, or 0.</summary>
        private int NearestFriend(int faction, int most, int owned)
        {
            Vec2 home = MiddleOf(faction);
            int best = 0;
            float nearest = float.MaxValue;
            for (int g = 1; g < players.Length; g++)
            {
                if (g == faction || !IsAiPlayer(g) || !IsSociable(g) || BasesOf(g) == most) { continue; }
                Clan clan = ClanOf(g);
                int bases = BasesOf(faction);
                if (clan == null) { bases += BasesOf(g); if (IsCoolingDown(g)) { continue; } }
                else
                {
                    if (clan.Members.Count >= MaxClanSize) { continue; }
                    // A person decides about their own clan
                    bool people = false;
                    foreach (int member in clan.Members) { people |= !IsAiPlayer(member); bases += BasesOf(member); }
                    if (people) { continue; }
                }
                if (bases > owned * AiClansMaxShare) { continue; }
                float distance = Vec2.DistanceSquared(home, MiddleOf(g));
                if (distance < nearest) { nearest = distance; best = g; }
            }
            return best;
        }

        private Vec2 MiddleOf(int faction)
        {
            Vec2 sum = Vec2.Zero;
            int count = 0;
            for (int b = 0; b < World.BaseCount; b++)
            {
                if (World.TryGetBase(faction, b, out BaseInfo info) && info.IsExplored && info.Owner == faction) { sum += info.Position; count++; }
            }
            return count > 0 ? sum * (1f / count) : sum;
        }

        private Clan FoundAiClan(int faction)
        {
            uint first = Dice(NameOf(faction), World.Tick + 1);
            for (int i = 0; i < AiClanNames.Length; i++)
            {
                string[] name = AiClanNames[(first + (uint)i) % (uint)AiClanNames.Length].Split('|');
                ClanResult result = Create(faction, null, name[0], name[1]);
                if (result == ClanResult.NameTaken) { continue; }
                if (result != ClanResult.Done) { return null; }
                // Whoever wants to join has to ask
                Clan clan = ClanOf(faction);
                clan.Open = false;
                return clan;
            }
            return null;
        }
    }
}
