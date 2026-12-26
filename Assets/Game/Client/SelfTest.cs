using System;
using System.Collections;
using System.IO;
using System.Linq;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using EntityId = Rts.Sim.EntityId;

namespace Rts.Client
{
    /// <summary>
    /// Checks a finished build without a person: RTS.exe -selftest [folder]. Watches a battle, plays a few seconds,
    /// saves pictures and a report, and ends with exit code 0 if everything worked.
    /// </summary>
    internal sealed partial class SelfTest : MonoBehaviour
    {
        private string folder;
        private StreamWriter report;
        private bool failed, ending;
        private int errors;

        // Tests may run at night
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Mute()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-selftest") >= 0) { AudioListener.volume = 0f; AudioDirector.Muted = true; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-selftest");
            if (at < 0) { return; }
            var test = new GameObject("Self Test").AddComponent<SelfTest>();
            test.folder = at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : "selftest";
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            report = new StreamWriter(Path.Combine(folder, "report.txt")) { AutoFlush = true };
            Application.logMessageReceived += OnLog;
            QualitySettings.vSyncCount = 0;
            report.WriteLine($"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}, {(Application.isEditor ? "editor" : "player")}");
            var app = FindFirstObjectByType<GameApp>();
            Check(app != null, "game starts");
            if (app == null) { yield return End(); yield break; }
            yield return new WaitForSecondsRealtime(4f);
            yield return Picture("menu");
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-hands") >= 0) { yield return Hands(app); yield return End(); yield break; }
            if (Array.IndexOf(args, "-soak") >= 0) { yield return Soak(app); yield return End(); yield break; }
            if (Array.IndexOf(args, "-continue") >= 0) { yield return Continue(app); yield return End(); yield break; }
            int join = Array.IndexOf(args, "-join");
            if (join >= 0) { yield return Network(app, ushort.Parse(args[join + 1])); yield return End(); yield break; }

            app.StartMatch(new MatchOptions { Spectate = true, Opponents = 8, Bases = 40, Difficulty = 2, Seed = 11 });
            yield return Until(() => app.Match != null && app.Match.Units.Units.Count > 0, 20f, "a watched match starts");
            app.Host.Speed = 25f;
            yield return Until(() => app.Host.Current.Tick > 20 * 60 * 9 && Hot(app.Match).HasValue, 60f, "a battle develops");
            app.Host.Speed = 1f;
            float slowest = 0f, total = 0f;
            int frames = 0;
            for (float t = 0f; t < 8f; t += Time.unscaledDeltaTime)
            {
                Vector3? hot = Hot(app.Match);
                if (hot.HasValue) { app.Match.Camera.FocusOn(hot.Value); }
                app.Match.Camera.SetDistance(170f);
                if (t > 1f) { slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); total += Time.unscaledDeltaTime; frames++; }
                yield return null;
            }
            yield return Picture("battle");
            report.WriteLine($"battle: {app.Match.Units.Units.Count} ships, {frames / total:0} frames per second, slowest frame {slowest * 1000f:0.0} ms, server {app.Host.Current.MeanTickMs:0.00} ms per tick, worst {app.Host.Current.WorstTickMs:0.0}");
            Check(frames / total > 30f, "smooth enough");

            yield return HugeBattle(app, 1000, "huge");
            yield return HugeBattle(app, GameData.CreateDefault().MaxPopulation, "full");

            app.StartMatch(new MatchOptions { PlayerName = "Tester", Opponents = 3, Bases = 24, Difficulty = 1, Seed = 5 });
            yield return Until(() => app.Match != null && !app.Match.Game.IsSpectating && app.Match.Game.IsReady && Own(app.Match) > 3 && app.Match.Game.Bases.Any(b => b.IsOwnedBy(app.Match.Game.Faction)), 20f, "an own match starts");
            MatchView match = app.Match;
            var heard = new System.Collections.Generic.List<string>();
            match.Game.ChatArrived += m => { if (m.From != 0 && m.From != match.Game.Faction) { heard.Add(match.NameOf(m.From) + ": " + m.Text); } };
            match.Game.SendChat(ChatChannel.All, "hi everyone, who wants to team up?");
            int home = match.Game.Bases.First(b => b.IsOwnedBy(match.Game.Faction)).Info.Index, before = Own(match);
            match.Send(Command.Train(home, UnitType.Scout));
            match.Selection.SelectBase(home);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Picture("station");
            yield return Until(() => Own(match) > before, 15f, "ships can be built");
            Vec2 port = match.Game.Bases[home].Info.Position + new Vec2(0f, -95f);
            int me = match.Game.Faction;
            app.Host.Post(game =>
            {
                game.World.SpawnUnit(UnitType.Support, me, port);
                game.World.SetUnitHp(game.World.SpawnUnit(UnitType.Frigate, me, port + new Vec2(48f, 10f)), 60f);
            });
            match.Selection.Clear();
            match.Camera.FocusOn(new Vector3(port.X + 24f, 0f, port.Z), true);
            match.Camera.SetDistance(95f);
            yield return new WaitForSecondsRealtime(3f);
            yield return Picture("repair");
            BaseView free = match.Game.Bases.Where(b => b.Info.Index != home).OrderBy(b => (b.Info.Position - match.Game.Bases[home].Info.Position).Length).First();
            Vec2 there = free.Info.Position;
            // Neutral stations defend themselves
            app.Host.Post(game =>
            {
                var fleet = new EntityId[16];
                for (int i = 0; i < fleet.Length; i++) { fleet[i] = game.World.SpawnUnit(i < 8 ? UnitType.Artillery : UnitType.Frigate, me, there + new Vec2(-130f + i % 8 * 14f, -120f + i / 8 * 16f)); }
                game.World.Submit(me, Command.AttackMove(fleet, fleet.Length, there));
            });
            match.Camera.FocusOn(new Vector3(there.X, 0f, there.Z), true);
            match.Camera.SetDistance(150f);
            yield return Until(() => free.Info.IsConquerable, 40f, "a neutral station can be disarmed");
            app.Host.Post(game =>
            {
                EntityId taker = game.World.SpawnUnit(UnitType.Conqueror, me, there + new Vec2(-40f, -30f));
                game.World.Submit(me, Command.Capture(new[] { taker }, 1, free.Info.Index));
            });
            yield return Until(() => free.Info.CapturingFaction == me && free.Info.CaptureProgress > 0.4f, 25f, "a base can be captured");
            yield return Picture("capture");
            if (GameSettings.AiChat > 0)
            {
                yield return Until(() => heard.Count > 0, 25f, "computer players answer in the chat");
                match.Game.SendChat(ChatChannel.All, "which ship should I build against fighters?");
                yield return new WaitForSecondsRealtime(12f);
                yield return Picture("chat");
                foreach (string line in heard) { report.WriteLine("chat: " + line); }
            }
            match.Leave();
            yield return Until(() => app.Match == null && app.HasSavedMatch, 10f, "leaving saves the match");
            yield return Continue(app);
            yield return End();
        }

        // Alone it opens whatever test.save holds, such as a copy of a match from an older build
        private IEnumerator Continue(GameApp app)
        {
            app.ContinueSavedMatch();
            yield return Until(() => app.Match != null && app.Match.Game.IsReady && app.Match.Game.Bases.Any(b => b.IsOwnedBy(app.Match.Game.Faction)), 20f, "a saved match continues");
            if (app.Match == null) { yield break; }
            yield return new WaitForSecondsRealtime(5f);
            MatchView match = app.Match;
            int start = match.Game.Bases.First(b => b.IsOwnedBy(match.Game.Faction)).Info.Index;
            match.Camera.FocusOn(new Vector3(match.Game.Bases[start].Info.Position.X, 0f, match.Game.Bases[start].Info.Position.Z), true);
            yield return new WaitForSecondsRealtime(1f);
            yield return Picture("continued");
            var server = app.Host.Current;
            report.WriteLine($"continued: minute {server.Tick / 1200f:0.0}, {match.Game.Bases.Count(b => b.IsOwnedBy(match.Game.Faction))} bases, {Own(match)} ships, population {match.Game.Economy.Population} / {match.Game.Economy.PopulationCap}, server {server.MeanTickMs:0.00} ms per tick");
            match.Leave();
            yield return Until(() => app.Match == null && app.HasSavedMatch, 10f, "it is saved again");
        }

        // More ships in one place than a match normally sees, then two of the largest fleets there can be
        private IEnumerator HugeBattle(GameApp app, int fleet, string name)
        {
            app.StartMatch(new MatchOptions { Spectate = true, Opponents = 2, Bases = 12, Difficulty = 2, Seed = 3 });
            yield return Until(() => app.Match != null && app.Match.Units.Units.Count > 0, 20f, name + " battle starts");
            if (app.Match == null) { yield break; }
            app.Host.Post(game =>
            {
                UnitType[] kinds = { UnitType.Fighter, UnitType.Frigate, UnitType.Fighter, UnitType.Artillery, UnitType.Frigate, UnitType.Support };
                for (int side = 0; side < 2; side++)
                {
                    for (int i = 0; i < fleet; i++)
                    {
                        float x = (i % 40 - 19.5f) * 13f, z = 45f + i / 40 * 13f;
                        game.World.SpawnUnit(kinds[(i / 40 + i) % kinds.Length], side + 1, new Vec2(x, side == 0 ? z : -z));
                    }
                }
            });
            foreach ((float distance, string view) in new[] { (170f, name + "_close"), (420f, name + "_far") })
            {
                float total = 0f, slowest = 0f;
                int frames = 0, most = 0;
                for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime)
                {
                    app.Match.Camera.FocusOn(Vector3.zero, true);
                    app.Match.Camera.SetDistance(distance);
                    most = Mathf.Max(most, app.Match.Units.Units.Count);
                    if (t > 2f) { total += Time.unscaledDeltaTime; frames++; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); }
                    yield return null;
                }
                yield return Picture(view);
                var server = app.Host.Current;
                report.WriteLine($"{view}: up to {most} ships, {frames / total:0} frames per second, slowest frame {slowest * 1000f:0.0} ms, {app.Match.Effects.Particles.Count} particles, server {server.MeanTickMs:0.00} ms per tick, worst {server.WorstTickMs:0.0}, {server.KilobytesPerSecond:0} KB/s");
                Check(frames / total > 30f, view + " is smooth enough");
            }
        }

        // Tools/nettest.sh stops the server in the middle of this and starts it again
        private IEnumerator Network(GameApp app, ushort port)
        {
            bool Playing() => app.Match != null && app.Match.Game.IsReady && app.Match.Game.Bases.Any(b => b.IsOwnedBy(app.Match.Game.Faction));
            app.Join("127.0.0.1", port, "Tester");
            yield return Until(Playing, 20f, "joins a server");
            if (failed) { yield break; }
            int faction = app.Match.Game.Faction, ships = Own(app.Match);
            MatchView first = app.Match;
            app.Match.Send(Command.Train(app.Match.Game.Bases.First(b => b.IsOwnedBy(faction)).Info.Index, UnitType.Scout));
            yield return Until(() => Own(app.Match) > ships, 20f, "orders reach the server");
            yield return Picture("online");
            yield return Until(() => app.Match != first, 60f, "notices that the server is gone");
            yield return new WaitForSecondsRealtime(1f);
            yield return Picture("lost");
            yield return Until(Playing, 70f, "comes back when the server does");
            Check(app.Match != null && app.Match.Game.Faction == faction, "gets the same faction back");
            yield return new WaitForSecondsRealtime(1.5f);
            Check(app.Match != null && Own(app.Match) > ships, "gets the ships back");
            yield return Picture("back");
        }

        private static int Own(MatchView match) => match.Units.Units.Count(u => u.Owner == match.Game.Faction);

        private static Vector3? Hot(MatchView match)
        {
            var units = match.Units.Units;
            for (int i = 0; i < units.Count; i += 2)
            {
                int foreign = units.Count(o => o.Owner != units[i].Owner && (o.Position - units[i].Position).sqrMagnitude < 8000f);
                if (foreign > 1) { return units[i].Position; }
            }
            return null;
        }

        private IEnumerator Until(Func<bool> condition, float limit, string what)
        {
            float end = Time.realtimeSinceStartup + limit;
            while (!condition() && Time.realtimeSinceStartup < end) { yield return null; }
            Check(condition(), what);
        }

        private IEnumerator Picture(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), shot.EncodeToJPG(90));
            Destroy(shot);
        }

        private void Check(bool ok, string what)
        {
            failed |= !ok;
            report.WriteLine((ok ? "PASS " : "FAIL ") + what);
        }

        private void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning || errors++ > 20) { return; }
            failed = true;
            report.WriteLine("FAIL error: " + text + " @ " + string.Join(" < ", stack.Split('\n').Take(4)));
            // It may have been the test itself that stopped
            if (type == LogType.Exception && !ending) { StartCoroutine(End()); }
        }

        private IEnumerator End()
        {
            if (ending) { yield break; }
            ending = true;
            report.WriteLine(failed ? "FAILED" : "PASSED");
            report.Dispose();
            yield return null;
            Application.Quit(failed ? 1 : 0);
        }
    }
}
