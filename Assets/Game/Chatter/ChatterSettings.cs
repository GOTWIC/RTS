using System;
using Rts.Ai;

namespace Rts.Chatter
{
    public sealed class ChatterSettings
    {
        /// <summary>Same seed, same characters and same dice. 0 takes the seed of the world.</summary>
        public ulong Seed;
        /// <summary>0 speaks only when spoken to, 1 is normal, 2 is a chatty lobby. Answers are not affected.</summary>
        public float Talkativeness = 1f;
        /// <summary>Only "en" exists. Other languages are understood well enough to say so.</summary>
        public string Language = "en";
        /// <summary>The personality of a faction. Null uses the same ones as RTS.Net's host: from the world seed.</summary>
        public Func<int, Personality> Personality;
        /// <summary>
        /// Share of the remarks nobody asked for ("my north base is under attack") that the model writes. 0 because the small
        /// models tried so far are clearly worse at these than the prewritten lines. Worth a try with a better one.
        /// </summary>
        public float ModelRemarks;
        /// <summary>Share of the free answers that the model writes. The rest are prewritten.</summary>
        public float ModelAnswers = 0.85f;
        /// <summary>Seconds a line waits for the model before a prewritten one takes its place.</summary>
        public float ModelPatience = 6f;
        /// <summary>
        /// True if whoever runs the match slows down to normal speed while <see cref="ChatDirector.IsWaitingForModel"/>.
        /// Otherwise the model is left out when the match runs too fast for it.
        /// </summary>
        public bool WaitsForModel;
        /// <summary>
        /// Lets a computer player ask a person it gets along with to team up, and send a real clan invitation if they agree.
        /// Turn it off in matches without clans.
        /// </summary>
        public bool ClanInvitations = true;
        /// <summary>Gets a line when the model starts, fails or writes something unusable. Called on the server thread.</summary>
        public Action<string> Log;
    }
}
