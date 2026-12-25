using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rts.Client.Editor
{
    /// <summary>Renders the model set through the real renderer to Logs/shots, to judge looks without playing.</summary>
    public static class Showcase
    {
        [MenuItem("RTS/Render Showcase")]
        public static void Run()
        {
            Render();
            if (Application.isBatchMode) { EditorApplication.Exit(0); }
        }

        public static void Render()
        {
            Directory.CreateDirectory("Logs/shots");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var set = Resources.Load<ModelSet>("ModelSet");
            Camera camera = SpaceLighting.CreateCamera(null);
            SpaceLighting.Apply(null);
            var drawer = new InstancedDrawer();
            Vector3 stage = Vector3.zero;

            for (int k = 0; k < 5; k++)
            {
                using (var planets = new Planets())
                {
                    var kind = (Planets.Kind)k;
                    float radius = kind == Planets.Kind.Mars ? 420 : kind == Planets.Kind.Jupiter ? 620 : kind == Planets.Kind.Ringed ? 400 : 260;
                    planets.Add(kind, new Vector3((k + 1) * 3000 + 250, -2000, 1500), radius, Quaternion.Euler(20, 40, 15), 0.36f, 60);
                    planets.Add(k % 2 == 0 ? Planets.Kind.Moon : Planets.Kind.Ice, new Vector3((k + 1) * 3000 - 700, -1800, 1300), 90, Quaternion.identity, 0.36f, 10);
                    Shot("planet_" + kind, Vector3.zero, 130, 53, () =>
                    {
                        planets.Draw(0);
                        for (int i = 0; i < 6; i++) { Add(set.Unit(i, 1), new Vector3((i - 2.5f) * 26, 0, (i % 2) * 24 - 10), Quaternion.Euler(0, 30, 0), 1, i % 2 == 0 ? new Color(0.1f, 0.45f, 1f) : new Color(1f, 0.25f, 0.1f), new Vector3(0, 1, 0), 0, 0); }
                    });
                }
            }

            Shot("fleet_rts", new Vector3(0, 0, 0), 150, 55, () =>
            {
                for (int type = 0; type < set.Units.Length; type++)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        Color team = i % 2 == 0 ? new Color(0.1f, 0.45f, 1f) : new Color(1f, 0.25f, 0.1f);
                        Add(set.Unit(type, 1), new Vector3((type - 2.5f) * 32, 0, (i - 2) * 26), Quaternion.Euler(0, 20, 0), 1, team, new Vector3(0, 1, i * 0.22f), 0, 0);
                    }
                }
            });
            Shot("fleet_close", new Vector3(16, 0, 0), 34, 30, () =>
            {
                Add(set.Unit(2, 1), new Vector3(16, 0, 0), Quaternion.Euler(0, 40, 0), 1, Color.cyan, new Vector3(0, 1, 0), 0, 0);
                Add(set.Unit(1, 1), new Vector3(4, 0, -9), Quaternion.Euler(0, 40, 0), 1, Color.cyan, new Vector3(0, 1, 0.5f), 0, 0);
            });
            // Seen from above, all bows must point up
            Shot("fleet_top", Vector3.zero, 150, 90, () =>
            {
                for (int type = 0; type < set.Units.Length; type++) { Add(set.Unit(type, 1), new Vector3((type - 2.5f) * 27, 0, 14), Quaternion.identity, 1, Color.cyan, new Vector3(0, 1, 0), 0, 0); }
                for (int type = 0; type < set.Turrets.Length; type++) { Add(set.Turret((Sim.TurretType)type, 1), new Vector3((type - 1f) * 34, 0, -22), Quaternion.identity, 1, Color.cyan, new Vector3(0, 1, 0), 0, 0); }
            });
            for (int tier = 1; tier <= set.Stations.Length; tier++)
            {
                int t = tier;
                Shot("base_t" + tier, Vector3.zero, 130, 45, () =>
                {
                    Add(set.Station(t, 1), Vector3.zero, Quaternion.identity, 1, Color.cyan, new Vector3(0, t == 3 ? 0.6f : 1, 0), 0, 0);
                    for (int slot = 0; slot < 6; slot++)
                    {
                        float a = slot * Mathf.PI / 3;
                        var position = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 34;
                        Add(set.Turret((Sim.TurretType)(slot % 3), 1), position, Quaternion.identity, 1, Color.cyan, new Vector3(0, 1, 0), slot * 60, 0);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        Add(set.Asteroids.Designs[i % set.Asteroids.Designs.Length], new Vector3(-90 + i * 34, 0, 72), Quaternion.Euler(i * 50, i * 80, 0), 9 + i * 3, Color.white, new Vector3(0, 1, 0), 0, 0);
                    }
                });
            }

            foreach (ModelVariants variants in set.Units.Concat(set.Turrets).Concat(set.Stations))
            {
                foreach (Model model in variants.Designs)
                {
                    Shot("close_" + model.Name, Vector3.zero, model.Radius * 2.1f, 38, () =>
                        Add(model, Vector3.zero, Quaternion.Euler(0, 215, 0), 1, new Color(0.1f, 0.45f, 1f), new Vector3(0, 1, 0), 215, 0));
                }
            }

            // What was queued for earlier pictures is still drawn, so every picture has a place of its own
            void Add(Model model, Vector3 position, Quaternion rotation, float scale, Color team, Vector3 state, float aim, float time) =>
                drawer.Add(model, position + stage, rotation, scale, team, state, aim, time);

            void Shot(string name, Vector3 focus, float distance, float pitch, System.Action fill)
            {
                camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                stage += new Vector3(3000, 0, 0);
                camera.transform.position = stage + focus - camera.transform.forward * distance;
                var target = new RenderTexture(1600, 900, 24, GraphicsFormatFor(), 1) { antiAliasing = 4 };
                camera.targetTexture = target;
                // Twice: the first frame uploads meshes and fills the lighting caches
                for (int i = 0; i < 2; i++)
                {
                    drawer.Begin(camera);
                    fill();
                    drawer.Draw(new Bounds(stage, Vector3.one * 5000));
                    camera.Render();
                }
                RenderTexture.active = target;
                var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                File.WriteAllBytes($"Logs/shots/{name}.jpg", pixels.EncodeToJPG(90));
                Debug.Log($"CI: shot {name}: {drawer.DrawnInstances} models, {drawer.DrawCalls} calls");
            }
        }

        private static UnityEngine.Experimental.Rendering.GraphicsFormat GraphicsFormatFor() =>
            UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB;
    }
}
