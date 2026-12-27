using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Rts.Sim;

namespace Rts.Chatter
{
    /// <summary>What a question about fighting is about: "what beats X", "what is X good against" or "is X good against Y".</summary>
    internal enum Matchup : byte { None, Against, With, Versus }

    /// <summary>
    /// Who beats whom for the same price, worked out from the numbers of the game, so that advice stays true when the balance changes. Also finds out
    /// which way round a question is meant.
    /// </summary>
    internal sealed class Counters
    {
        /// <summary>What people talk about. The first six are the values of <see cref="UnitType"/>.</summary>
        internal const int Scout = 0, Fighter = 1, Frigate = 2, Artillery = 3, Conqueror = 4, Support = 5, Turret = 6, Missile = 7, Laser = 8, Flak = 9;

        private static readonly string[] Names =
            { "scouts", "fighters", "frigates", "artillery", "conquerors", "support ships", "turrets", "missile turrets", "laser turrets", "flak turrets" };

        private readonly GameData data;

        public Counters(GameData data) { this.data = data; }

        public static string NameOf(int thing) => Names[thing];

        private WeaponDef WeaponOf(int thing) =>
            thing < Turret ? data.Units[thing].Weapon : thing == Turret ? null : data.Turrets[thing - Missile].Weapon;

        private (Cost Cost, float Hp) BodyOf(int thing) =>
            thing < Turret ? (data.Units[thing].Cost, data.Units[thing].MaxHp) : (data.Turrets[thing - Missile].Cost, data.Turrets[thing - Missile].MaxHp);

        /// <summary>
        /// How strong a group of these is against the target: damage times hit points, for the square of what one costs,
        /// because twice as many deal twice the damage and last twice as long. 0 without a weapon.
        /// </summary>
        internal float Strength(int attacker, int target)
        {
            if (attacker == Turret) { attacker = BestTurret(target); }
            WeaponDef weapon = WeaponOf(attacker);
            if (weapon == null) { return 0f; }
            (Cost cost, float hp) = BodyOf(attacker);
            float price = Math.Max(1f, cost.Metal + cost.Energy), damage = weapon.Damage / Math.Max(0.05f, weapon.Cooldown);
            // Some of what flies arrives too late, at something that is gone
            if (weapon.Kind != ProjectileKind.Instant) { damage *= 0.7f; }
            return (target >= Turret ? damage * weapon.TurretDamage : damage) * hp / (price * price);
        }

        // Shoots at turrets from where they cannot shoot back
        private bool Outranges(int attacker, int target)
        {
            if (attacker >= Turret || target < Turret || WeaponOf(attacker) == null) { return false; }
            foreach (TurretDef turret in data.Turrets) { if (turret.Weapon.Range >= WeaponOf(attacker).Range) { return false; } }
            return true;
        }

        private int Best(int target, int from, int to)
        {
            int best = from;
            for (int i = from + 1; i <= to; i++)
            {
                bool far = Outranges(i, target), bestFar = Outranges(best, target);
                if (far == bestFar ? Strength(i, target) > Strength(best, target) : far) { best = i; }
            }
            return best;
        }

        /// <summary>The ship to build against something.</summary>
        public int BestShip(int target) => Best(target, Scout, Support);

        /// <summary>The turret to build against something.</summary>
        public int BestTurret(int target) => Best(target, Missile, Flak);

        /// <summary>1 if the first beats the second, -1 if it is the other way round, 0 if neither.</summary>
        public int Compare(int first, int second)
        {
            if (Outranges(first, second)) { return 1; }
            if (Outranges(second, first)) { return -1; }
            float there = Strength(first, second), back = Strength(second, first);
            return there == 0f || back > there * 1.25f ? -1 : there > back * 1.25f ? 1 : 0;
        }

        /// <summary>What something is made for: up to two of the usual opponents it beats. Null if there are none.</summary>
        public string GoodAgainst(int thing)
        {
            if (thing == Turret) { return null; }
            var found = new List<string>();
            foreach (int target in new[] { Fighter, Frigate, Artillery, Turret })
            {
                if (target != thing && Compare(thing, target) > 0) { found.Add(Names[target]); }
            }
            return found.Count == 0 ? null : found.Count == 1 ? found[0] : found[0] + " and " + found[1];
        }

        // The question ---------------------------------------------------------------------------

        private static readonly Regex Thing = new Regex(
            @"\b(?:(?<s0>scouts?)|(?<s1>fighters?|interceptors?)|(?<s2>frigates?|frigs?)|(?<s3>artiller\w*|arty|artys|arties|siege ships?)|(?<s4>conquerors?)|(?<s5>support ?(?:ships?|units?)|supports|repair ships?|healers?)" +
            @"|(?<s7>missile turrets?|missiles?)|(?<s8>laser turrets?|lasers?)|(?<s9>flak turrets?|flaks?|anti air)|(?<s6>turrets?|towers?|defen[cs]es))\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private const string Few = @"(?:\b(?:all|the|his|her|their|those|these|enemy|so many|too many|many|a lot of|lots of|a bunch of|mass|massed|some|any|a|an|big|other|only|just|spamming|spam|sb|someone|somebody|elses)\b ?)*";

        // The thing comes right after these when it is the opponent
        private static readonly Regex OpponentNext = new Regex(
            @"(?:\b(?:against|versus|vs|v|beats?|beating|counters?|countering|counter to|counter for|answer to|answer for|kills?|killing|stops?|stopping|destroys?|destroying|deals? with|dealing with|handle|handles|fight|fighting|fight off|hunts?|crush|defeat|defend from|protect from|safe from" +
            @"|sends?|sending|sent|has|have|makes?|building me|attacked by|killed by|rushed by|attacks? me with|attacking me with|lost to|losing to|lose to|dying to|die to|takes? out|taking out|get rid of|scared of|hates?|do about|do to)\b ?)" + Few + "$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // ... unless the one who has them is asking
        private static readonly Regex Own = new Regex(@"\b(?:i|we) (?:only |just |already |still )?(?:have|has|make|send|sent)\b ?" + Few + "$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // "fighters are weak to?", "frigate counter?"
        private static readonly Regex OpponentBefore = new Regex(
            @"^ ?(?:(?:is|are|get|gets|r) )?(?:really |so )?(?:weak|weakness\w*|counters?\b(?= ?(?:\?|$|pls|please))|afraid|vulnerable|bad against|die to|dies to|lose to|loses to|beaten|countered|killed|hard to|keep killing|keeps killing|are killing|kill me|kill my|keep attacking|are attacking|everywhere)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // "what do frigates counter" has it the other way round
        private static readonly Regex Asked = new Regex(@"\b(?:do|does|can|could|will|would|should) (?:the |my |our )?$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex Purpose = new Regex(
            @"\b(?:good|great|strong|best|useful|effective|worth|used?|use|better) (?:against|versus|vs|v|for|at)\b|\b(?:beat|counter|kill|fight|attack|destroy|hunt|do)\b|\bfor\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly Regex Reason = new Regex(@"\bwhy\b", RegexOptions.CultureInvariant);
        private static readonly Regex Choice = new Regex(@"\b(?:which|what|best)\b", RegexOptions.CultureInvariant);

        /// <param name="text">Normalised.</param>
        /// <param name="first">The own ships, or -1.</param>
        /// <param name="second">The opponent, or -1.</param>
        public static Matchup Read(string text, out int first, out int second)
        {
            first = second = -1;
            // "why do my frigates die" asks for the general picture
            if (Reason.IsMatch(text)) { return Matchup.None; }
            int turretAt = -1;
            var others = new List<int>();
            foreach (System.Text.RegularExpressions.Match m in Thing.Matches(text))
            {
                int thing = -1;
                for (int i = 0; i <= Flak; i++) { if (m.Groups["s" + i].Success) { thing = i; } }
                string before = text.Substring(0, m.Index), after = text.Substring(m.Index + m.Length);
                bool opponent = OpponentNext.IsMatch(before) && !Own.IsMatch(before) || OpponentBefore.IsMatch(after) && !Asked.IsMatch(before);
                if (opponent && second < 0) { second = thing; }
                else if (thing != second && !others.Contains(thing)) { others.Add(thing); }
                if (thing == Turret && !opponent) { turretAt = m.Index; }
            }
            if (second >= 0)
            {
                // "fighters or frigates against artillery" asks for the best one, like "what against artillery"
                if (others.Count == 1 && !(others[0] == Turret && Choice.IsMatch(text))) { first = others[0]; return Matchup.Versus; }
                if (turretAt >= 0) { first = Turret; }
                return Matchup.Against;
            }
            if (others.Count == 1 && Purpose.IsMatch(text)) { first = others[0]; return Matchup.With; }
            return Matchup.None;
        }
    }
}
