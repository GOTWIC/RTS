using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

namespace Rts.Client
{
    // Starts and leaves one match after another and counts what stays behind: RTS.exe -selftest [folder] -soak
    internal sealed partial class SelfTest
    {
        private const int WarmUp = 3, Matches = 12;

        private IEnumerator Soak(GameApp app)
        {
            Dictionary<string, int> before = null;
            long memoryBefore = 0, heapBefore = 0;
            for (int i = 0; i < Matches; i++)
            {
                app.StartMatch(new MatchOptions { Spectate = i % 2 == 0, PlayerName = "Tester", Opponents = 6, Bases = 30, Difficulty = 2, Seed = (ulong)(20 + i) });
                yield return Until(() => app.Match != null && app.Match.Units.Units.Count > 0, 20f, "match " + (i + 1) + " starts");
                if (failed) { yield break; }
                app.Host.Speed = 20f;
                yield return new WaitForSecondsRealtime(4f);
                app.Match.Leave();
                yield return Until(() => app.Match == null, 10f, "match " + (i + 1) + " ends");
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Resources.UnloadUnusedAssets();
                System.GC.Collect();
                yield return null;
                Dictionary<string, int> now = Count();
                long memory = Profiler.GetTotalAllocatedMemoryLong() >> 20, heap = System.GC.GetTotalMemory(true) >> 20;
                report.WriteLine($"{i + 1}: {memory} MB, scripts {heap} MB, {string.Join(", ", now.Select(p => p.Key + " " + p.Value))}");
                if (i == WarmUp - 1) { before = now; memoryBefore = memory; heapBefore = heap; }
                if (i < Matches - 1 || before == null) { continue; }
                foreach (KeyValuePair<string, int> kind in now) { Check(kind.Value - before[kind.Key] <= 6, $"no {kind.Key} left behind ({before[kind.Key]} to {kind.Value})"); }
                Check(memory - memoryBefore < 60, $"memory stays level ({memoryBefore} to {memory} MB)");
                Check(heap - heapBefore < 30, $"script memory stays level ({heapBefore} to {heap} MB)");
            }
        }

        private static Dictionary<string, int> Count() => new Dictionary<string, int>
        {
            ["objects"] = Resources.FindObjectsOfTypeAll<GameObject>().Length,
            ["meshes"] = Resources.FindObjectsOfTypeAll<Mesh>().Length,
            ["materials"] = Resources.FindObjectsOfTypeAll<Material>().Length,
            ["textures"] = Resources.FindObjectsOfTypeAll<Texture>().Length,
            ["sounds"] = Resources.FindObjectsOfTypeAll<AudioSource>().Length,
            ["settings"] = Resources.FindObjectsOfTypeAll<ScriptableObject>().Length
        };
    }
}
