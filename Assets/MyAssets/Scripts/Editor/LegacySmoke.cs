using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Plays the original game without a person: hosts a match, then checks combat and base capture.
// Tools/unity.sh run LegacySmoke.Run
[InitializeOnLoad]
public static class LegacySmoke
{
    private const string Key = "LegacySmoke.Running";
    private static readonly List<string> errors = new List<string>();
    private static int step;
    private static double stepStart;
    private static bool failed;
    private static Spawner home, target;
    private static Unit enemy, friend, apc;
    private static int enemyStartHealth;

    static LegacySmoke()
    {
        if (!SessionState.GetBool(Key, false)) { return; }
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    public static void Run()
    {
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/SCENES/MenuScene.unity");
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type == LogType.Log || type == LogType.Warning) { return; }
        if (stack.Contains("UnityEditor.Search")) { return; } // the editor's own indexer
        string line = text.Split('\n')[0] + " @ " + stack.Split('\n').FirstOrDefault(s => s.Contains("Assets/"));
        if (!errors.Contains(line)) { errors.Add(line); }
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) { return; }
        try { Step(); }
        catch (Exception e) { Report(false, "script threw " + e.GetType().Name + " " + e.Message + e.StackTrace.Split('\n')[0]); Finish(); }
    }

    private static double Elapsed => EditorApplication.timeSinceStartup - stepStart;

    private static void Next() { step++; stepStart = EditorApplication.timeSinceStartup; }

    private static void Report(bool ok, string what)
    {
        if (!ok) { failed = true; }
        Debug.Log($"CI: {(ok ? "PASS" : "FAIL")} {what}");
    }

    private static int HealthOf(Component c)
    {
        return (int)typeof(Health).GetField("currentHealth", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c.GetComponent<Health>());
    }

    private static Unit SpawnUnit(int index, Vector3 position, NetworkConnectionToClient owner)
    {
        var units = (GameObject[])typeof(Spawner).GetField("spawnableUnits", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(home);
        GameObject instance = UnityEngine.Object.Instantiate(units[index], position, Quaternion.identity);
        if (owner == null) { NetworkServer.Spawn(instance); } else { NetworkServer.Spawn(instance, owner); }
        return instance.GetComponent<Unit>();
    }

    private static void Shot(string name)
    {
        Directory.CreateDirectory("Logs/shots");
        ScreenCapture.CaptureScreenshot($"Logs/shots/{name}.png");
    }

    private static void Step()
    {
        switch (step)
        {
            case 0:
                if (stepStart == 0) { stepStart = EditorApplication.timeSinceStartup; }
                if (NetworkManager.singleton == null) { if (Elapsed > 20) { Report(false, "network manager exists"); Finish(); } return; }
                NetworkManager.singleton.StartHost();
                Next();
                return;

            case 1: // match starts
                Spawner[] spawners = UnityEngine.Object.FindObjectsByType<Spawner>();
                home = spawners.FirstOrDefault(s => s.isOwned);
                if ((home == null || Elapsed < 4) && Elapsed < 40) { return; }
                Report(home != null, $"player owns a home base ({spawners.Length} bases on the map)");
                if (home == null) { Finish(); return; }
                int turrets = home.getTurrets().Count(t => t != null);
                Report(turrets == 1 && home.getTurrets().Where(t => t != null).All(t => t.GetComponent<NetworkIdentity>().isOwned), "home turret belongs to the player");
                Vector3 cam = Camera.main.transform.position, b = home.transform.position;
                Report(Mathf.Abs(cam.x - b.x) < 1 && Mathf.Abs(cam.z - b.z - 100) < 1, "camera moved to the home base");
                target = spawners.Where(s => s != home).OrderBy(s => (s.transform.position - b).sqrMagnitude).First();
                home.CmdSpawnUnit(-5);
                home.CmdSpawnUnit(999);
                home.CmdSpawnUnit(0);
                Shot("1-home");
                enemy = SpawnUnit(0, home.transform.position + new Vector3(80, 0, 0), null);
                Next();
                return;

            case 2: // turret fights the intruder
                if (enemyStartHealth == 0) { enemyStartHealth = HealthOf(enemy); }
                bool hurt = enemy == null || HealthOf(enemy) < enemyStartHealth;
                if (!hurt && Elapsed < 15) { return; }
                Report(hurt, "home turret damages an enemy unit");
                Shot("2-turret");
                Next();
                return;

            case 3: // units fight each other
                if (friend == null)
                {
                    Vector3 empty = home.transform.position + new Vector3(0, 0, -200);
                    friend = SpawnUnit(0, empty, NetworkServer.localConnection);
                    if (enemy != null) { NetworkServer.Destroy(enemy.gameObject); }
                    enemy = SpawnUnit(0, empty + new Vector3(35, 0, 0), null);
                    enemyStartHealth = 0;
                    return;
                }
                if (enemyStartHealth == 0) { enemyStartHealth = HealthOf(enemy); return; }
                bool shot = HealthOf(enemy) < enemyStartHealth;
                if (!shot && Elapsed < 15) { return; }
                Report(shot, "units attack enemies in range on their own");
                Next();
                return;

            case 4: // empty base becomes conquerable, APC takes it
                if (apc == null && Elapsed < 1)
                {
                    foreach (GameObject t in target.getTurrets()) { if (t != null) { t.GetComponent<Health>().dealDamage(100000); } }
                    apc = SpawnUnit(2, target.transform.position + new Vector3(60, 0, 0), NetworkServer.localConnection);
                    return;
                }
                if (apc != null && Elapsed > 1.5 && Elapsed < 1.7) { apc.getTargeter().CmdSetTarget(target.gameObject); }
                if (!target.isOwned && Elapsed < 25) { return; }
                Report(target.isOwned, $"APC captures a defenceless base (state '{target.GetComponent<BaseState>().getBaseState()}')");
                Report(target.getTurrets().Count(t => t != null) == 1, "captured base gets exactly one turret");
                Shot("3-capture");
                Next();
                return;

            case 5:
                if (Elapsed < 2) { return; }
                Report(errors.Count == 0, $"no errors logged ({errors.Count})");
                foreach (string e in errors.Take(12)) { Debug.Log("CI: error: " + e); }
                Finish();
                return;
        }
    }

    private static void Finish()
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(failed ? 1 : 0);
    }
}
