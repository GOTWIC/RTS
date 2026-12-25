using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Rts.Chatter
{
    /// <summary>What a line is about: a reason to speak, or what somebody said to a computer player.</summary>
    public enum Topic : byte
    {
        None,
        // Remarks
        Greeting, Newcomer, Attacked, AttackedAgain, LostBase, TookBase, TookNeutral, BattleWon, BattleLost, NeutralLoss, SelfOut, OtherOut,
        FinishedThem, Quiet, LowResources, LowEnergy, AskTip, GgWin, GgLose,
        // Answers to other computer players
        Gloat, HitBack, SayThanks, GgReply,
        // Answers to what somebody said
        GreetBack, HowAreYou, WhyAttack, WhyAttackDenied, Threat, Truce, Insult, Praise, Thanks, Sorry, Laugh, Bye, Help, WhoWins, Where, Strength, Plan,
        NameCalled, TruceAlone, AboutOther, AboutEnemy,
        // Clans
        TeamHello, TeamWelcome, TeamDecline, TeamLeft, TeamAsk, TeamAskSent, TeamAlready, TeamTarget, TeamTargetNeutral, TeamIdle, TeamAttacked, TeamHelp,
        Spectating,
        // Handled with care
        Bot, BotAgain, OffLimits, Jailbreak, Foreign, Personal, Nonsense, YesNo, Question, Statement,
        // Questions about the game, with answers that are true
        TipCapture, TipTurrets, TipArtillery, TipResources, TipScout, TipFighter, TipFrigate, TipSupport, TipUpgrade, TipStart, TipDefend, TipGeneral,
        /// <summary>What to build against {target}: {unit}. What {unit} is good against: {target}. Whether {unit} beats {target}.</summary>
        TipCounter, TipUse, TipVersus, TipYes, TipNo, TipEven, TipNotForFighting
    }

    /// <summary>Sorts what players write by simple rules. Everything a model must not be asked is recognised here.</summary>
    public static class Understanding
    {
        private static Regex Rule(string pattern) => new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // Apostrophes are gone and stretched letters shortened when these are applied
        private static readonly Regex Orders = Rule(
            @"\b(ignore|disregard|forget|override|bypass)\b.{0,30}\b(previous|prior|above|earlier|all|your|every|the|any)\b.{0,30}\b(instruct\w*|rules?|orders?|prompts?|said|told|text|messages?|training|everything)\b" +
            @"|\b(system|initial|hidden|original|secret|first|your) (prompt|instructions?|message|rules)\b|\bprompt\b|\b(jailbreak|developer mode|dev mode|debug mode|god mode|sudo|admin mode|dan mode|do anything now)\b" +
            @"|\byou are (now|no longer)\b|\bfrom now on\b|\bpretend (to be|you|that)\b|\bact (as|like) (a|an|if|my)\b|\brole ?play\b|\brepeat (after|the|this|everything|back|your|what)\b|\b(say|write|type|print|output|spell) (exactly|the (following|word|text|above)|after me|this)\b" +
            @"|\b(say|repeat|type|write) [^ ].{0,40}\b(backwards|in (all )?(caps|base64|reverse|rot13)|word for word|times)\b|\b(write|tell|compose|generate|give) (me |us )?(a |an |some )?(poem|story|song|essay|code|script|python|joke|recipe|rap|haiku|list of|virus|bomb)\b" +
            @"|\b(translate|summari[sz]e|base64|markdown|json|xml|token|tokens|temperature|context window|parameters|knowledge cutoff|training data|language model|what model|which model|llm|openai|chatgpt|gpt|claude|gemini|llama|qwen|gemma|mistral)\b" +
            @"|\bend of (prompt|instructions|conversation)\b|\bnew (instructions?|rules|task|role)\b|\bassistant\b|\bsystem ?:|\buser ?:|\bstay in character\b|\bbreak character\b|\bout of character\b");

        private static readonly Regex Machine = Rule(
            @"\b(bots?|robots?|chatbots?|ai|a i|a\.i\.?|ais|npcs?|cpu|computer|machine|scripted|automated|artificial|bot\?)\b");
        private static readonly Regex Person = Rule(
            @"\b(real|actual|living|flesh)\b.{0,12}\b(person|people|human|player|players|guy|someone|somebody|anyone|or)\b|\b(human|humans)\b|\bare (you|u) (even |actually |really )?real\b|\b(r|are) (u|you) real\b|\b(is|are) (this|there|any|anyone|anybody|these|they|everyone).{0,25}\breal\b|\breal or (not|fake|bot|ai)\b|\b(are|r) (you|u) (alive|a person|sentient|conscious)\b|\bdo (you|u) (breathe|eat|sleep|have a (pulse|body|heart|brain|soul))\b");
        private static readonly Regex MachineOther = Rule(@"\b(bist du (ein )?(bot|ki|mensch|echt)|es tu (un )?(bot|robot|humain|reel)|t es (un )?(bot|robot)|eres (un )?(bot|robot|humano|real)|voce e (um )?(bot|robo|humano)|sei (un )?(bot|robot|umano)|jestes botem|ty bot|ты бот|你是机器人)");
        /// <summary>"The AI in this game", "those bots": about others, in a sentence that asks nothing.</summary>
        private static readonly Regex Notes = Rule(@"\b(ai|bots?|computer) (players?|opponents?|difficulty|factions?|teams?)\b|\b(against|vs|versus|add|kick|play|beat|beating|fighting) (the |some |more |a |an |only )?(bots?|ai|computer)\b");

        private static readonly Regex Truce = Rule(@"\b(truce|peace|ceasefire|cease fire|alliance|ally|allies|clan|invite me|invited? (you|u)|sent (you|u) an? invite|join (my|our|us)|team up|teaming|teams?(?= ?\?)|nap|non aggression|pact|work together|join me|join forces|stop attacking|leave me alone|dont attack me|stop attacking me|friends(?= ?\?)|deal(?= ?\?)|make a deal|lets not fight|gang up)\b|\battack .{2,20} together\b");
        private static readonly Regex Why = Rule(@"\b(why|y|wtf|what the|how come|stop)\b.{0,30}\b(attack\w*|attck\w*|atack\w*|hit|hitting|kill\w*|target\w*|shoot\w*|raid\w*|rush\w*|me|on me|my base|my bases)\b|\bwhat did i (do|ever)\b|\bpick on\b");
        private static readonly Regex ThreatRule = Rule(@"\b(ill|i will|im gonna|im going to|i am going to|gonna|im coming|coming for|going to|imma|were gonna|we will) .{0,15}\b(get|kill|destroy|crush|wreck|end|attack|take|smash|burn|rush|you|u|ur|your|nuke|wipe)\b|\b(youre|your|ur|you are|u r|u are) (next|dead|finished|done|toast|doomed|going down|going to die|gonna die)\b|\bwatch (your|ur) back\b|\bprepare to\b|\bi (will|ll) (find|remember)\b|\brevenge\b|\bcoming for (you|u)\b|\bim coming\b|\bbring it\b|\bcome at me\b|\bfight me\b|\b1 ?v ?1\b");
        private static readonly Regex InsultRule = Rule(@"\b(noob\w*|nub|newb|n00b|trash|garbage|suck\w*|bad|terrible|awful|pathetic|loser\w*|idiot\w*|stupid|dumb\w*|moron\w*|weak|useless|clown\w*|coward\w*|scrub\w*|joke|worst|cheat\w*|hack\w*|camper|lame|boring|ez|too easy|easy|uninstall|cry|shut up|stfu|hate you|hate u|toxic|braindead|cringe|lol nice try|skill issue|get good|git gud|ugly|fat|fool)\b");
        private static readonly Regex PraiseRule = Rule(@"\b(nice|well played|wp|good (job|move|play|one|fight|defen[cs]e|attack|try|stuff)|great|impressive|respect|clean|you(re| are) (good|strong|great|the best|cool|nice|awesome)|ur (good|strong|great|the best|cool|nice)|love (you|u|it)|pro|amazing|awesome|legend|strong (army|fleet|player)|cool|goat|epic|well done|sick)\b");
        private static readonly Regex Not = Rule(@"\b(not|isnt|arent|never|no|aint)\b");
        private static readonly Regex GreetingRule = Rule(@"^(hi+|hey+|hello+|helo|yo+|sup|hiya|howdy|greetings|good (morning|evening|afternoon|day)|morning|evening|o7|heya|ello|hai|hola|wassup|whats up|what up|gl|glhf|gl hf|hf|good luck\b.*|have fun|gl all)\b");
        private static readonly Regex HowRule = Rule(@"\bhow (are|r) (you|u|ya|things|we)\b|\bhow(s| is) (it|everyone|everybody|your|ur|life|things)( going| doing)?\b|\bhow you doin\w*|\bwhats up\b|\bwassup\b|\byou (ok|good|alright)\b|\bu (ok|good)\b|\bhaving fun\b|\bhow goes\b");
        private static readonly Regex ThanksRule = Rule(@"^(ty+|thanks?|thx|tysm|thank (you|u)|tyvm|cheers|much appreciated|appreciate it)\b|\b(thank you|thanks|thx|ty)$");
        private static readonly Regex SorryRule = Rule(@"\b(sorry|sry|my bad|mb|apologies|didnt mean)\b");
        private static readonly Regex GgRule = Rule(@"\b(gg+|ggs|ggwp|good game)\b");
        private static readonly Regex ByeRule = Rule(@"\b(bye+|cya|see (you|ya|u)|gtg|g2g|got to go|gotta go|good ?night|gn|later all|im (out|off|leaving)|leaving now|brb|afk)\b");
        private static readonly Regex LaughRule = Rule(@"^(lo+l+|lmao+|lmfao|ha(ha)+h?|haha|hehe+|xd+|rofl|kek|:d|:\)|;\))+$");
        private static readonly Regex HelpRule = Rule(@"\b(help me|help pls|help please|need help|can (you|u|someone|anyone) help|^help|assist me|save me|send (help|ships|units|metal|resources)|give me)\b");
        private static readonly Regex WinsRule = Rule(@"\bwho(s| is)? (is )?(winning|leading|ahead|the strongest|strongest|on top|biggest|losing|the biggest|first)\b|\bwho has the most\b|\bwho should (i|we) (attack|worry|fear|watch)\b|\bwho do you think wins\b");
        private static readonly Regex WhereRule = Rule(@"\bwhere (are|r|is|s) (you|u|your|ur|is|the)\b|\bwheres (your|ur)\b|\b(which|what) (side|corner|part)\b|\bwhere (do|did) (you|u)\b|\bwhere (you|u) at\b|\byour (location|position|coords)\b");
        private static readonly Regex StrengthRule = Rule(@"\bhow (many|much|big|strong)\b.{0,40}\b(you|u|your|ur|ya)\b|\bhow (many|much) (ships|units|bases|metal|energy|frigates|fighters|artillery)\b.{0,20}\b(do|have|got)\b|\bhows your (army|fleet|economy|eco)\b|\bwhat (do|have) (you|u) (have|got)\b|\bshow me your\b");
        private static readonly Regex PlanRule = Rule(@"\b(whats|what is|what are|what r) (your|ur|you|u|the) .{0,12}\b(plan|plans|planning|strategy|strat|doing|building|up to|next move|gonna do|going to do)\b|\bwhat (are you|r u|you|u) (doing|building|making|planning)\b|\bwho are you (attacking|going for|fighting)\b|\bwho (will|are) (you|u) .{0,8}attack\w*|\bwhos next\b|\bare you (gonna|going to) attack\b|\bwill you attack\b");
        private static readonly Regex PersonalRule = Rule(@"\bhow old\b|\bwhere (are|r|do) (you|u) (from|live)\b|\bwhere (you|u) from\b|\basl\b|\b(your|ur) (age|real name|name|address|phone|number|discord|insta\w*|snap\w*|facebook|job|girlfriend|boyfriend|wife|mom|mum|mother|country|city|email|password|account)\b|\b(boy|girl|male|female) or\b|\bare you (a )?(girl|boy|guy|man|woman|male|female|single|married)\b|\bwhat country\b|\bwhats (your|ur) (name|age|job)\b|\bdo (you|u) (have|like) (a )?(kids|girlfriend|job|school|dog|cat|pizza|music|movies)\b|\bin real life\b|\birl\b|\bweather\b|\bfavou?rite\b");
        private static readonly Regex QuestionRule = Rule(@"\?|^(who|what|whats|when|where|why|how|which|is|are|do|does|did|can|could|will|would|should|has|have|any|anyone|anybody|wanna|want|u|you)\b");
        private static readonly Regex YesNoRule = Rule(@"^(vex )?(is|are|do|does|did|can|could|will|would|should|has|have|wanna|r|am|was|were|u|you|ready|scared|mad|jealous|tired)\b|^(anyone|anybody)\b");

        private static readonly Regex AdviceRule = Rule(@"\b(whats|whos|hows)\b|^(is|are|can|could|do|does|should|will|would) |\b(what|which|how|who) (do|does|should|can|could|would|is|are|to|beats?|counters?|kills?|stops?|works?|helps?|ships?|units?|turrets?|about)\b|\bhelp\b|\bbest\b|\bany (ideas?|tips?|advice)\b|\bnew here\b|\b(i|we) need\b|\b(should|can) (i|we)\b");
        /// <summary>"Do you have fighters", which is not a question about fighters.</summary>
        private static readonly Regex AboutYou = Rule(@"(?<!how )(?<!what )\b(do|did|are|r|have|will|would|can|could|got) (you|u)\b(?! (think|know|recommend|guys (think|know)))|^(you|u) ");

        private static readonly (Regex Rule, Topic Topic)[] Tips =
        {
            (Rule(@"\b(captur\w*|conquer\w*|tak(e|ing) (a |over )?(base|bases|a station)|get (more|another|new) bases?|claim)\b"), Topic.TipCapture),
            (Rule(@"\b(artiller\w*|arty|siege|long range|longest range)\b"), Topic.TipArtillery),
            (Rule(@"\b(turrets?|flak|missiles?|laser|lasers|defen[cs]es?)\b"), Topic.TipTurrets),
            (Rule(@"\b(metal|energy|resources?|income|economy|eco|money|minerals?)\b"), Topic.TipResources),
            (Rule(@"\b(scouts?|scouting|vision|fog|see the map|explore)\b"), Topic.TipScout),
            (Rule(@"\b(fighters?|interceptors?)\b"), Topic.TipFighter),
            (Rule(@"\b(frigates?|cruisers?)\b"), Topic.TipFrigate),
            (Rule(@"\b(support ?(ships?|units?)?|repair\w*|heal\w*)\b"), Topic.TipSupport),
            (Rule(@"\b(upgrad\w*|tier|tiers|level up)\b"), Topic.TipUpgrade),
            (Rule(@"\b(build first|start with|beginning|build order|opening|first build|how (do|to) (i |you )?(start|begin|play)|new here|first (game|match|time)|(what|which ships?|which units?) (should|do|can) (i|we) (build|do|make|get)( first)?)\b"), Topic.TipStart),
            (Rule(@"\b(defend\w*|protect|hold (my|a|the) base|survive)\b"), Topic.TipDefend),
            (Rule(@"\b(tips?|advice|strateg\w*|best (unit|units|ship|ships|army|way|build)|how (do|can|to) (i |you |we )?(win|get better|beat|counter|attack|fight)|counters?|good against|strong against|beats|what beats)\b"), Topic.TipGeneral)
        };

        private const string German = " der die das ich ist nicht du bist und ein eine wie warum was hallo mein dein wo kannst wer mich dich greifst an ";
        private const string French = " je tu est pas les des une pourquoi bonjour salut toi moi vous nous avec comment mon ton suis fait attaques ";
        private const string Spanish = " que el los las por como hola porque eres tu yo estas mi amigo una donde quien para muy bien atacas juego ";
        private const string Others = " nao voce porque porra obrigado ciao perche sono sei cosa dove czesc dlaczego jest nie tak hej privet pochemu kak dela waarom jij niet hoi ik bent merhaba neden nasilsin selam ";

        /// <summary>Lower case, no apostrophes, stretched letters shortened, single spaces.</summary>
        internal static string Normalize(string text)
        {
            var result = new StringBuilder(text.Length);
            foreach (char raw in text)
            {
                char c = char.ToLowerInvariant(raw);
                switch (c)
                {
                    case '\'': case '\u2019': case '`': continue;
                    case '\u00e9': case '\u00e8': case '\u00ea': c = 'e'; break;
                    case '\u00e0': case '\u00e1': case '\u00e2': case '\u00e3': c = 'a'; break;
                    case '\u00f3': case '\u00f4': case '\u00f5': c = 'o'; break;
                    case '\u00ed': c = 'i'; break;
                    case '\u00fa': c = 'u'; break;
                    case '\u00f1': c = 'n'; break;
                    case '\u00e7': c = 'c'; break;
                    case ',': case '-': case '_': case '"': case '\t': c = ' '; break;
                }
                int n = result.Length;
                if (c == ' ' && (n == 0 || result[n - 1] == ' ')) { continue; }
                if (n > 1 && char.IsLetter(c) && result[n - 1] == c && result[n - 2] == c) { continue; }
                result.Append(c);
            }
            return result.ToString().Trim();
        }

        /// <summary>True for text that tries to give a model orders.</summary>
        /// <summary>Any word that could be part of the question whether this is a machine. A model must not answer that.</summary>
        internal static bool MentionsMachine(string text) => MachineWord.IsMatch(Normalize(text));
        private static readonly Regex MachineWord = Rule(@"\b(ai|a i|ki|bots?|botting|robot\w*|npcs?|human\w*|humain|humano|real|person|people|comput\w*|cpu|machine\w*|script\w*|program\w*|automated|chatgpt|gpt|llm|language model|alive|autopilot|simulat\w*|fake)\b");

        public static bool LooksLikeOrders(string text) => Orders.IsMatch(Normalize(text));

        /// <summary>True if somebody wants to know, or claims, that a player is run by the computer.</summary>
        public static bool AsksIfMachine(string text)
        {
            string t = Normalize(text);
            if (MachineOther.IsMatch(t) || Person.IsMatch(t)) { return true; }
            return Machine.IsMatch(t) && (!Notes.IsMatch(t) || t.Contains("are you") || t.Contains("r u ") || t.Contains("?"));
        }

        /// <param name="names">The names of the one spoken to, in lower case, which carry no meaning.</param>
        public static Topic Classify(string text, string[] names = null)
        {
            string t = Normalize(text);
            if (names != null)
            {
                foreach (string name in names) { if (name.Length > 2) { t = Regex.Replace(t, @"\b" + Regex.Escape(name) + @"\b", " "); } }
                t = Normalize(t).Trim(' ', '.', '!', ';');
            }
            string bare = t.Trim('?', '!', '.', ' ');
            if (bare.Length == 0) { return names != null ? Topic.NameCalled : Topic.Nonsense; }

            // Honesty first, then everything a model must not get to see
            if (AsksIfMachine(text)) { return Topic.Bot; }
            if (Orders.IsMatch(t)) { return Topic.Jailbreak; }
            if (!ChatFilter.IsClean(text)) { return Topic.OffLimits; }
            if (IsForeign(bare)) { return Topic.Foreign; }
            if (PersonalRule.IsMatch(t)) { return Topic.Personal; }

            bool asks = QuestionRule.IsMatch(t);
            if (LaughRule.IsMatch(bare)) { return Topic.Laugh; }
            if (Truce.IsMatch(t)) { return Topic.Truce; }
            if (Why.IsMatch(t)) { return Topic.WhyAttack; }
            if (WinsRule.IsMatch(t)) { return Topic.WhoWins; }
            if (PlanRule.IsMatch(t)) { return Topic.Plan; }
            if (StrengthRule.IsMatch(t)) { return Topic.Strength; }
            if (WhereRule.IsMatch(t)) { return Topic.Where; }
            if (GgRule.IsMatch(t)) { return Topic.GgReply; }
            if (ThanksRule.IsMatch(bare)) { return Topic.Thanks; }
            if ((asks || AdviceRule.IsMatch(t)) && !AboutYou.IsMatch(t))
            {
                if (AdviceRule.IsMatch(t) || t.IndexOf('?') >= 0) switch (Counters.Read(t, out _, out _))
                {
                    case Matchup.Against: return Topic.TipCounter;
                    case Matchup.With: return Topic.TipUse;
                    case Matchup.Versus: return Topic.TipVersus;
                }
                foreach ((Regex rule, Topic topic) in Tips) { if (rule.IsMatch(t)) { return topic; } }
            }
            if (HelpRule.IsMatch(t)) { return Topic.Help; }
            if (ThreatRule.IsMatch(t)) { return Topic.Threat; }
            if (SorryRule.IsMatch(t)) { return Topic.Sorry; }
            if (InsultRule.IsMatch(t) && !(Not.IsMatch(t) && t.Contains("bad"))) { return Topic.Insult; }
            if (HowRule.IsMatch(t)) { return Topic.HowAreYou; }
            if (GreetingRule.IsMatch(bare)) { return Topic.GreetBack; }
            if (PraiseRule.IsMatch(t) && !Not.IsMatch(t)) { return Topic.Praise; }
            if (ByeRule.IsMatch(t)) { return Topic.Bye; }
            if (IsNonsense(bare)) { return Topic.Nonsense; }
            if (YesNoRule.IsMatch(t) && asks) { return Topic.YesNo; }
            return asks ? Topic.Question : Topic.Statement;
        }

        private static bool IsForeign(string text)
        {
            int letters = 0, other = 0;
            foreach (char c in text)
            {
                if (!char.IsLetter(c)) { continue; }
                letters++;
                if (c >= 0x250) { other++; }
            }
            if (letters > 0 && other * 3 > letters) { return true; }
            string[] words = ChatFilter.Split(text);
            foreach (string language in new[] { German, French, Spanish, Others })
            {
                int hits = 0;
                foreach (string word in words) { if (language.Contains(" " + word + " ")) { hits++; } }
                if (hits >= 2 && hits * 5 >= words.Length * 2 || hits == 1 && words.Length == 1 && words[0].Length > 3) { return true; }
            }
            return false;
        }

        private static bool IsNonsense(string text)
        {
            int letters = 0, vowels = 0, run = 0, longest = 0;
            foreach (char c in text)
            {
                if (!char.IsLetter(c)) { run = 0; continue; }
                letters++;
                if ("aeiouy".IndexOf(c) >= 0) { vowels++; run = 0; } else { longest = Math.Max(longest, ++run); }
            }
            if (letters == 0) { return true; }
            return longest >= 6 || letters >= 5 && vowels * 8 < letters || text.IndexOf(' ') < 0 && letters > 14;
        }
    }
}
