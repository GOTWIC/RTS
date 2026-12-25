using System;
using System.Collections.Generic;

namespace Rts.Chatter
{
    /// <summary>One request to a model: fixed instructions and examples, then the situation.</summary>
    public sealed class ChatPrompt
    {
        public string System = "";
        /// <summary>Situation and answer. The same for every request, so that the model only has to read them once.</summary>
        public IReadOnlyList<(string Situation, string Line)> Examples = Array.Empty<(string, string)>();
        public string Situation = "";
        public int Seed;
    }

    /// <summary>
    /// Writes chat lines. Everything but <see cref="IDisposable.Dispose"/> is called from one background thread and may
    /// block there. What it returns is not trusted: the caller checks it.
    /// </summary>
    public interface IChatModel : IDisposable
    {
        /// <summary>Loads the model. False if it can't be used.</summary>
        bool Start();
        /// <summary>False once it has failed for good.</summary>
        bool IsUsable { get; }
        /// <summary>The raw answer, or null after a failure or when the time is up.</summary>
        string Complete(ChatPrompt prompt, int timeoutMilliseconds);
    }
}
