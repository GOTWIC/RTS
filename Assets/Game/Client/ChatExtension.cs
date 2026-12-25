using System;
using Rts.Chatter;
using Rts.Net;
using Rts.Session;

namespace Rts.Client
{
    /// <summary>Lets the computer players of a hosted match talk. Also compiled into the dedicated server.</summary>
    public sealed class ChatExtension : IServerExtension
    {
        private readonly ServerGame game;
        private readonly ChatDirector director;

        /// <param name="modelFolder">Folder with the language model, or null for prewritten lines only.</param>
        public static Func<ServerGame, IServerExtension> Create(string modelFolder, bool clans, Action<string> log) =>
            game => new ChatExtension(game, modelFolder, clans, log);

        private ChatExtension(ServerGame game, string modelFolder, bool clans, Action<string> log)
        {
            this.game = game;
            LocalModel model = modelFolder != null ? new LocalModel(new LocalModel.Options { Folder = modelFolder, Threads = Math.Max(1, Math.Min(3, Environment.ProcessorCount / 3)) }) : null;
            director = new ChatDirector(game, model, new ChatterSettings { ClanInvitations = clans, Log = log });
        }

        public void AfterStep() => director.Tick(game.World.Events);
        public void Dispose() => director.Dispose();
    }
}
