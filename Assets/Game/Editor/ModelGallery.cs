using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rts.EditorTools
{
    /// <summary>Renders models to Logs/gallery and prints their size, triangles and materials.</summary>
    public static class ModelGallery
    {
        private static readonly string[] Folders = { "Assets/MyAssets/ImportedAssets", "Assets/MyAssets/ExtraModels", "Assets/MyAssets/PREFABS", "Assets/Game/Art/Models" };

        [MenuItem("RTS/Render Model Gallery")]
        public static void Run()
        {
            Directory.CreateDirectory("Logs/gallery");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(42, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.28f);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.08f);
            camera.fieldOfView = 30;
            var target = new RenderTexture(800, 600, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            var pixels = new Texture2D(800, 600, TextureFormat.RGB24, false);

            foreach (string path in AssetDatabase.FindAssets("t:GameObject", Folders).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { continue; }
                GameObject instance = Object.Instantiate(asset);
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                if (renderers.Length == 0) { Object.DestroyImmediate(instance); continue; }

                Bounds bounds = renderers[0].bounds;
                long triangles = 0;
                var materials = new HashSet<Material>();
                foreach (Renderer r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    foreach (Material m in r.sharedMaterials) { materials.Add(m); }
                    Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
                    if (mesh == null) { continue; }
                    for (int i = 0; i < mesh.subMeshCount; i++) { triangles += mesh.GetIndexCount(i) / 3; }
                }

                float distance = bounds.extents.magnitude / Mathf.Sin(15 * Mathf.Deg2Rad) * 0.95f;
                camera.transform.rotation = Quaternion.Euler(28, 215, 0);
                camera.transform.position = bounds.center - camera.transform.forward * distance;
                camera.nearClipPlane = distance * 0.01f;
                camera.farClipPlane = distance * 3;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 800, 600), 0, 0);
                string name = Path.GetFileNameWithoutExtension(path).Replace(' ', '_') + (path.EndsWith(".prefab") ? "_P" : "");
                File.WriteAllBytes($"Logs/gallery/{name}.png", pixels.EncodeToPNG());
                Debug.Log($"CI: {name} tris={triangles} parts={renderers.Length} mats={materials.Count} size={bounds.size} shaders={string.Join("/", materials.Select(m => m ? m.shader.name : "none").Distinct())}");
                Object.DestroyImmediate(instance);
            }
            if (Application.isBatchMode) { EditorApplication.Exit(0); }
        }
    }
}
