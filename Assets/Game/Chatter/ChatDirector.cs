using System;
using System.Collections.Generic;
using System.Diagnostics;
using Rts.Ai;
using Rts.Session;
using Rts.Sim;

namespace Rts.Chatter
{
    /// <summary>
    /// Lets the computer players of a match chat. Decides who says something, when and about what, and gets the words from
    /// a model or from <see cref="ScriptedLines"/>. Lives on the server thread: create it, call <see cref="Tick"/> after every
    /// step of the world and dispose of it there. Never waits for anything.
    /// </summary>
    public sealed partial class ChatDirector : IDisposable
    {
        private const int Remark = 0, FollowUp = 1, Answer = 2, Must = 3;

        /// <summary>A computer player with a voice.</summary>
        private sealed class Speaker
        {
            public int Faction;
            public string Name, Short;
            public string[] Names;
            public Persona Persona;
            public bool Alive = true, Gone;
            /// <summary>-1 miserable to 1 delighted.</summary>
            public float Mood;
            public float Anger;
            public float LastRemark = -1000f, LastSaid = -1000f;
            public bool Greeted;
            public float LowResourcesAt = -1000f, QuestionAt = -1000f, TargetAt = -1000f, AskedTeamAt = -1000f;
            public int AskedTeam;
            public readonly Dictionary<int, Relation> Relations = new Dictionary<int, Relation>();

            // The fight they are in, as far as they can see it
            public int Enemy;
            public float FightStart, FightLast = -1000f, Lost, Killed;
            public Vec2 FightAt;
            public int LostType = -1;

            public bool InFight(float now) => now - FightLast < 10f;

            public Relation With(int other)
            {
                if (!Relations.TryGetValue(other, out Relation relation)) { Relations.Add(other, relation = new Relation()); }
                return relation;
            }
        }

        /// <summary>Something a computer player is about to say.</summary>
        private sealed class Intent
        {
            public Speaker By;
            public Topic Topic;
            /// <summary>Who it is about or meant for, 0 for nobody.</summary>
            public int Other;
            public ChatChannel Channel;
            public int To;
            public int Priority;
            /// <summary>Who the line talks about when that is somebody else.</summary>
            public int About;
            public string Side, Unit, Target, Heard;
            public float Due, Expires;
            /// <summary>How many lines this exchange between computer players already has.</summary>
            public int Depth;

            // Once it is being written
            public bool Writing;
            public int Request;
            public float StartedAt, SpeakAt, ModelUntil;
            public string Text, Template, Correction;
            /// <summary>The text without typing errors, or a model copies them.</summary>
            public string Meant;
        }

        private readonly ServerGame game;
        private readonly World world;
        private readonly Counters counters;
        private readonly ChatterSettings settings;
        private readonly ModelWorker worker;
        private readonly Dictionary<int, Speaker> speakers = new Dictionary<int, Speaker>();
        private readonly List<Speaker> speakerList = new List<Speaker>();
        /// <summary>Factions that a person has played. A stand-in must not talk in their name.</summary>
        private readonly HashSet<int> people = new HashSet<int>();
        private readonly HashSet<int> newcomers = new HashSet<int>();
        private readonly List<Intent> intents = new List<Intent>();
        private readonly LineMemory memory = new LineMemory();
        private readonly double startedAt;
        private long secondStarted;
        private float measuredSpeed = 1f, modelSeconds = 1.5f;
        /// <summary>Seconds of the match per second on the clock.</summary>
        private float Speed => settings.WaitsForModel ? 1f : measuredSpeed;
        private SimRandom random;
        private int ticks, nextRequest = 1;
        private float now, lastPublic = -1000f, quietUntil, remarkBudget = 2f;
        private bool speaking, over, disposed, logged;
        private readonly bool joinedLate;

        public int LinesSaid { get; private set; }
        public int LinesFromModel { get; private set; }
        /// <summary>Lines of the model that were thrown away, and times it was too late.</summary>
        public int ModelRejected { get; private set; }
        public int ModelLate { get; private set; }
        /// <summary>True while a line waits for the model. For tools that run faster than real time.</summary>
        public bool IsWaitingForModel => worker != null && worker.Waiting > 0;
        public bool IsModelReady => worker != null && worker.IsReady;
        /// <summary>Speaker, channel, addressee, text and whether the model wrote it. For tools and tests.</summary>
        public event Action<int, ChatChannel, int, string, bool> Said;
        /// <summary>What the last line with this text was about. For tests.</summary>
        internal Topic TopicOf(string text) => topics.TryGetValue(text, out Topic topic) ? topic : Topic.None;
        private readonly Dictionary<string, Topic> topics = new Dictionary<string, Topic>();
        /// <summary>What the model wrote and why it was refused.</summary>
        public event Action<string, string> Refused;

        /// <param name="model">Null uses only prewritten lines. The director owns it and disposes of it.</param>
        public ChatDirector(ServerGame game, IChatModel model = null, ChatterSettings settings = null)
        {
            this.game = game;
            this.settings = settings ?? new ChatterSettings();
            world = game.World;
            counters = new Counters(world.Data);
            startedAt = world.Time;
            ulong seed = this.settings.Seed != 0 ? this.settings.Seed : world.Config.Seed;
            random = new SimRandom(seed * 31 + 7, 77);
            if (model != null) { worker = new ModelWorker(model); }
            // A match that goes on after loading needs no second welcome
            joinedLate = world.Time > 20;
            game.ChatReceived += OnChat;
            game.InvitationDeclined += OnInvitationDeclined;
            // Lines and expressions are prepared on first use. Better now than in the middle of a fight
            Understanding.AsksIfMachine("zorp blarg");
            Understanding.Classify("zorp blarg", new[] { "zorp" });
            Understanding.LooksLikeOrders("zorp");
            Doubt.IsMatch("zorp");
            Yes.IsMatch("zorp");
            ChatFilter.CheckModel("hello there", "Jo", null, PromptBuilder.Secret, out _);
            ScriptedLines.AnswerTo("");
            FindSpeakers();
            if (!joinedLate) { PlanGreetings(); }
            quietUntil = random.Range(50f, 90f);
        }

        /// <summary>How a computer player talks, or null if the faction has no voice.</summary>
        public Persona PersonaOf(int faction) => speakers.TryGetValue(faction, out Speaker s) && !s.Gone ? s.Persona : null;

        /// <summary>Call after every step of the world with its events.</summary>
        public void Tick(ReadOnlySpan<SimEvent> events)
        {
            if (disposed) { return; }
            ticks++;
            now = (float)(world.Time - startedAt);
            ReadEvents(events);
            if (ticks % world.TickRate == 0) { EverySecond(); }
            if (worker != null) { TakeResults(); }
            if (intents.Count > 0) { Advance(); }
        }

        private void EverySecond()
        {
            long clock = Stopwatch.GetTimestamp();
            if (secondStarted != 0) { measuredSpeed += ((float)(Stopwatch.Frequency / (double)Math.Max(1, clock - secondStarted)) - measuredSpeed) * 0.5f; }
            secondStarted = clock;
            FindSpeakers();
            if (!logged && worker != null && worker.IsReady) { logged = true; settings.Log?.Invoke("chatter: the model is ready"); }
            float talk = Math.Max(0f, settings.Talkativeness);
            remarkBudget = Math.Min(2f, remarkBudget + talk / 13f);
            foreach (Speaker s in speakerList)
            {
                s.Mood *= 0.992f;
                s.Anger *= 0.985f;
                if (s.Gone || !s.Alive || over) { continue; }
                EndFight(s);
                LookAtOwnState(s);
            }
            if (!over && talk > 0f && now > quietUntil && now - lastPublic > 25f && intents.Count == 0) { BreakTheSilence(talk); }
        }

        // Who may speak -------------------------------------------------------------------------

        private void FindSpeakers()
        {
            for (int f = 1; f <= world.MaxFactionId; f++)
            {
                if (!world.TryGetFaction(f, out FactionInfo info) || info.State == FactionState.Unused) { continue; }
                speakers.TryGetValue(f, out Speaker known);
                if (info.Controller == FactionController.Human || game.IsConnected(f))
                {
                    if (people.Add(f) && now > 5f && !over) { newcomers.Add(f); }
                    if (known != null) { known.Gone = true; }
                    if (newcomers.Contains(f) && game.NameOf(f).Length > 0) { newcomers.Remove(f); WelcomeNewcomer(f); }
                    continue;
                }
                if (known != null) { known.Alive = info.State == FactionState.Alive; continue; }
                if (info.Controller != FactionController.Ai || people.Contains(f) || info.State != FactionState.Alive) { continue; }

                string name = game.NameOf(f);
                Personality personality = settings.Personality != null ? settings.Personality(f) : Personality.Create(world.Config.Seed, f);
                // An AI that looks after the bases of a missing person carries that person's name. It keeps quiet
                if (personality == null || name.Length == 0 || !name.StartsWith(personality.Name, StringComparison.OrdinalIgnoreCase)) { continue; }
                ulong seed = settings.Seed != 0 ? settings.Seed : world.Config.Seed;
                var s = new Speaker { Faction = f, Name = name, Persona = Persona.Create(name, seed, personality), Names = NamesOf(name) };
                s.Short = ChatFilter.ShortName(name) ?? name;
                speakers.Add(f, s);
                speakerList.Add(s);
            }
        }

        private static string[] NamesOf(string name)
        {
            var result = new List<string>();
            foreach (string word in ChatFilter.Split(name)) { if (word.Length > 2 && word != "the" && word != "old" && word != "man" && word != "red") { result.Add(word); } }
            return result.ToArray();
        }

        private bool CanSpeak(Speaker s) => !s.Gone && speakers.ContainsKey(s.Faction);

        private static bool IsPlayer(int faction) => faction > 0;

        /// <summary>What to call somebody in a sentence, or null.</summary>
        private string Call(int faction)
        {
            if (faction <= 0) { return null; }
            if (speakers.TryGetValue(faction, out Speaker s)) { return s.Short; }
            return ChatFilter.ShortName(game.NameOf(faction));
        }

        private bool IsHuman(int faction) => people.Contains(faction);

        private float Chance() => random.NextFloat();

        // The queue ------------------------------------------------------------------------------

        private Intent Plan(Speaker by, Topic topic, int other, int priority, float delay, float lifetime, ChatChannel channel = ChatChannel.All, int to = 0)
        {
            var intent = new Intent
            {
                By = by, Topic = topic, Other = other, Priority = priority, Channel = channel, To = to, Due = now + delay, Expires = now + delay + lifetime
            };
            intents.Add(intent);
            return intent;
        }

        /// <summary>Something nobody asked for. Often dropped: people don't comment on everything.</summary>
        private Intent Consider(Speaker by, Topic topic, int other, float chance, float delay, float lifetime = 14f, float pause = 40f)
        {
            float talk = settings.Talkativeness;
            if (talk <= 0f || over || !CanSpeak(by) || remarkBudget < 1f || now - by.LastRemark < pause / Math.Max(0.3f, talk)) { return null; }
            if (Chance() > chance * talk * (0.35f + by.Persona.Talkative)) { return null; }
            foreach (Intent i in intents) { if (i.By == by && i.Channel == ChatChannel.All || i.Priority == Remark && i.Channel == ChatChannel.All && !i.Writing) { return null; } }
            by.LastRemark = now;
            return Plan(by, topic, other, Remark, delay * by.Persona.Reaction * 0.7f, lifetime);
        }

        private void Advance()
        {
            Intent open = null;
            for (int i = intents.Count - 1; i >= 0; i--)
            {
                Intent intent = intents[i];
                if (!CanSpeak(intent.By) || !intent.Writing && intent.Priority < Must && now > intent.Expires) { intents.RemoveAt(i); continue; }
                if (!intent.Writing) { continue; }
                if (intent.Text == null)
                {
                    if (now < intent.ModelUntil) { if (intent.Channel != ChatChannel.Private) { open = intent; } continue; }
                    ModelLate++;
                    intent.Request = 0;
                    WriteScripted(intent);
                    if (intent.Text == null) { intents.RemoveAt(i); continue; }
                }
                if (now >= intent.SpeakAt) { intents.RemoveAt(i); Speak(intent); return; }
                if (intent.Channel != ChatChannel.Private) { open = intent; }
            }

            // In public one after the other, in private everybody for themselves
            Intent next = null;
            foreach (Intent intent in intents)
            {
                if (intent.Writing || now < intent.Due || IsTyping(intent.By)) { continue; }
                if (intent.Channel != ChatChannel.Private)
                {
                    float gap = intent.Priority >= Answer ? 0.8f : intent.Priority == FollowUp ? 1.5f : 4f;
                    if (open != null || now - lastPublic < gap) { continue; }
                }
                if (next == null || intent.Priority > next.Priority || intent.Priority == next.Priority && intent.Due < next.Due) { next = intent; }
            }
            if (next != null) { Write(next); if (next.Writing == false) { intents.Remove(next); } }
        }

        private bool IsTyping(Speaker s)
        {
            foreach (Intent i in intents) { if (i.Writing && i.By == s) { return true; } }
            return false;
        }

        private void Speak(Intent intent)
        {
            Speaker s = intent.By;
            bool fromModel = intent.Request != 0;
            speaking = true;
            try { game.Say(s.Faction, intent.Channel, intent.Text, intent.To); }
            finally { speaking = false; }

            LinesSaid++;
            topics[intent.Text] = intent.Topic;
            if (fromModel) { LinesFromModel++; }
            s.LastSaid = now;
            if (intent.Channel != ChatChannel.Private) { lastPublic = now; quietUntil = now + random.Range(55f, 120f) / Math.Max(0.4f, settings.Talkativeness); }
            if (intent.Priority == Remark && intent.Channel == ChatChannel.All) { remarkBudget -= 1f; }
            memory.Add(intent.Text, intent.Template, s.Faction, now);
            if (IsPlayer(intent.Other))
            {
                Relation relation = s.With(intent.Other);
                relation.LastISpoke = now;
                relation.LastTopic = intent.Topic;
                if (intent.Heard != null) { relation.LastAnswered = now; }
                if (intent.Channel == ChatChannel.Private) { relation.LastPrivate = now; }
                relation.Remember(true, intent.Channel == ChatChannel.Private, intent.Meant ?? intent.Text);
            }
            Said?.Invoke(s.Faction, intent.Channel, intent.To, intent.Text, fromModel);

            if (intent.Correction != null)
            {
                // Same person, same breath: nobody gets in between
                intents.Add(new Intent
                {
                    By = s, Topic = Topic.None, Channel = intent.Channel, To = intent.To, Priority = Must, Text = intent.Correction, Writing = true,
                    Due = now, Expires = now + 5f, SpeakAt = now + random.Range(1.2f, 2.6f), ModelUntil = now
                });
            }
            else if (intent.Topic != Topic.None) { React(intent); }
        }

        public void Dispose()
        {
            if (disposed) { return; }
            disposed = true;
            game.ChatReceived -= OnChat;
            game.InvitationDeclined -= OnInvitationDeclined;
            intents.Clear();
            worker?.Dispose();
        }
    }
}
