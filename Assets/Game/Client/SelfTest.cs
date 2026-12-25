using System;
using System.Collections;
using System.IO;
using System.Linq;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// Checks a finished build without a person: RTS.exe -selftest [folder]. Watches a battle, plays a few seconds,
    /// saves pictures and a report, and ends with exit code 0 if everything worked.
    /// </summary>
    internal sealed class SelfTest : MonoBehaviour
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

            app.StartMatch(new MatchOptions { PlayerName = "Tester", Opponents = 3, Bases = 24, Difficulty = 1, Seed = 5 });
            yield return Until(() => app.Match != null && !app.Match.Game.IsSpectating && app.Match.Game.IsReady && Own(app.Match) > 3 && app.Match.Game.Bases.Any(b => b.IsOwnedBy(app.Match.Game.Faction)), 20f, "an own match starts");
            MatchView match = app.Match;
            int home = match.Game.Bases.First(b => b.IsOwnedBy(match.Game.Faction)).Info.Index, before = Own(match);
            match.Send(Command.Train(home, UnitType.Scout));
            match.Selection.SelectBase(home);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Picture("station");
            yield return Until(() => Own(match) > before, 15f, "ships can be built");
            match.Leave();
            yield return Until(() => app.Match == null && app.HasSavedMatch, 10f, "leaving saves the match");
            yield return End();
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
