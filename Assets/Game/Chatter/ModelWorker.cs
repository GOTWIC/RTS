using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;

namespace Rts.Chatter
{
    /// <summary>Runs a model on its own thread. The server thread only puts requests in and takes results out.</summary>
    internal sealed class ModelWorker : IDisposable
    {
        public struct Request { public int Id; public ChatPrompt Prompt; public int TimeoutMilliseconds; public long Queued; }
        public struct Result { public int Id; public string Text; public double Milliseconds; }

        private readonly IChatModel model;
        private readonly BlockingCollection<Request> requests = new BlockingCollection<Request>(new ConcurrentQueue<Request>());
        private readonly ConcurrentQueue<Result> results = new ConcurrentQueue<Result>();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Thread thread;
        private volatile bool ready;
        private int waiting;

        /// <summary>Loaded and working.</summary>
        public bool IsReady => ready && model.IsUsable;
        /// <summary>Requests without a result yet.</summary>
        public int Waiting => Volatile.Read(ref waiting);

        public ModelWorker(IChatModel model)
        {
            this.model = model;
            thread = new Thread(Run) { Name = "RTS chatter", IsBackground = true, Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        public void Ask(int id, ChatPrompt prompt, int timeoutMilliseconds)
        {
            Interlocked.Increment(ref waiting);
            requests.Add(new Request { Id = id, Prompt = prompt, TimeoutMilliseconds = timeoutMilliseconds, Queued = Stopwatch.GetTimestamp() });
        }

        public bool TryGetResult(out Result result) => results.TryDequeue(out result);

        private void Run()
        {
            try
            {
                bool started = model.Start();
                if (started) { model.Complete(PromptBuilder.WarmUp, 60000); }
                ready = started;
                foreach (Request request in requests.GetConsumingEnumerable(stop.Token))
                {
                    double waited = Since(request.Queued);
                    int left = request.TimeoutMilliseconds - (int)waited;
                    string text = null;
                    // Nobody waits for a line that comes too late
                    if (ready && left > 200) { text = model.Complete(request.Prompt, left); }
                    results.Enqueue(new Result { Id = request.Id, Text = text, Milliseconds = Since(request.Queued) });
                    Interlocked.Decrement(ref waiting);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                // Whatever a model does wrong, the match goes on with prewritten lines
                ready = false;
                Volatile.Write(ref waiting, 0);
            }
        }

        private static double Since(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

        public void Dispose()
        {
            ready = false;
            stop.Cancel();
            // Ends a request that is running, too
            model.Dispose();
            if (Thread.CurrentThread != thread) { thread.Join(2000); }
        }
    }
}
