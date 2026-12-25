using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rts.Client.Ui.Editor
{
    /// <summary>
    /// Renders every screen of the interface to Logs/ui, driven by a real match in play mode. Run with
    /// Tools/unity.sh run Rts.Client.Ui.Editor.Preview.Run, or from the menu. RTS_UI_SHOTS limits it to screens
    /// whose name contains one of the comma-separated words.
    /// </summary>
    public static partial class Preview
    {
        private sealed class Shot
        {
            public string Name;
            public int Width = 1920, Height = 1080, Wait = 12;
            public Action Prepare, Then;
        }

        private static readonly List<Shot> shots = new List<Shot>();
        private static int index, waited, lastFrame = -1;
        private static bool prepared;
        private static float preparedAt;
        private static RenderTexture target, scene;
        private static double startedAt;

        [MenuItem("RTS/Interface/Render Previews")]
        public static void Run() => Start(Step);

        private static EditorApplication.CallbackFunction tick;

        private static void Start(EditorApplication.CallbackFunction run)
        {
            tick = run;
            Directory.CreateDirectory("Logs/ui");
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            // A picture must not be taken while a shader is still missing
            ShaderUtil.allowAsyncCompilation = false;
            shots.Clear();
            index = waited = 0;
            prepared = false;
            startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Step()
        {
            if (!EditorApplication.isPlaying) { if (EditorApplication.timeSinceStartup - startedAt > 120) { Finish(1); } return; }
            try
            {
                if (shots.Count == 0) { Setup(); AddShots(); Filter(); if (shots.Count == 0) { Finish(0); return; } }
                if (EditorApplication.timeSinceStartup - startedAt > 1500) { Debug.Log("CI: preview timed out"); Finish(1); return; }
                // The editor can tick several times per frame of the game
                if (Time.frameCount == lastFrame) { return; }
                lastFrame = Time.frameCount;
                Shot shot = shots[index];
                if (!prepared)
                {
                    GameSettings.InterfaceScale = 1f;
                    SetSize(shot.Width, shot.Height);
                    shot.Prepare?.Invoke();
                    prepared = true;
                    waited = 0;
                }
                // What a player would do once the screen is there
                if (waited == 4) { shot.Then?.Invoke(); }
                if (waited == 0) { preparedAt = Time.realtimeSinceStartup; }
                if (++waited < shot.Wait || Time.realtimeSinceStartup - preparedAt < 0.7f)
                {
                    // The interface draws over this later in the frame
                    Graphics.Blit(scene, target);
                    return;
                }
                waited = 0;
                prepared = false;
                Save(shot.Name + "_" + shot.Width + "x" + shot.Height);
                if (++index >= shots.Count) { Debug.Log($"CI: {shots.Count} previews in Logs/ui"); Finish(0); }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.Log("CI: preview failed: " + e.Message);
                Finish(1);
            }
        }

        private static void Filter()
        {
            string only = Environment.GetEnvironmentVariable("RTS_UI_SHOTS");
            if (string.IsNullOrEmpty(only)) { return; }
            string[] words = only.Split(',');
            shots.RemoveAll(s => !Array.Exists(words, w => s.Name.Contains(w)));
        }

        private static void SetSize(int width, int height)
        {
            if (target != null && target.width == width && target.height == height) { return; }
            if (target != null) { target.Release(); scene.Release(); }
            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Interface" };
            scene = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Scene" };
            target.Create();
            scene.Create();
            UiRoot.PreviewTarget = target;
            if (view != null) { view.targetTexture = scene; }
        }

        private static void Save(string name)
        {
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes("Logs/ui/" + name + ".png", image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            Debug.Log("CI: shot " + name);
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= tick;
            UiRoot.PreviewTarget = null;
            if (Application.isBatchMode) { EditorApplication.Exit(code); } else { EditorApplication.ExitPlaymode(); }
        }
    }
}
