using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rts.Client.Editor
{
    /// <summary>Creates the sky material and a studio-like cube map that metal hulls reflect.</summary>
    public static class SkyBuilder
    {
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Game/Resources");
            const string path = "Assets/Game/Resources/SpaceSky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(Shader.Find("RTS/SpaceSky"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetTexture("_StarMap", AssetDatabase.LoadAssetAtPath<Texture>("Assets/Game/Art/Textures/StarMap.exr"));
            EditorUtility.SetDirty(sky);

            // Real space is black, which makes metal look like coal. Soft panels of light give it shape.
            const int size = 128;
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Vector3 d = Direction((CubemapFace)face, (x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
                        var light = new Color(0.035f, 0.045f, 0.065f) * (1.2f + d.y);
                        light += new Color(1f, 0.93f, 0.82f) * (2.6f * Blob(d, new Vector3(-0.62f, 0.62f, -0.48f), 0.30f));
                        light += new Color(0.35f, 0.55f, 1f) * (0.9f * Blob(d, new Vector3(0.85f, 0.25f, 0.45f), 0.45f));
                        light += new Color(0.8f, 0.85f, 1f) * (0.55f * Blob(d, new Vector3(0.1f, 0.95f, 0.3f), 0.5f));
                        light += new Color(0.9f, 0.45f, 0.35f) * (0.25f * Blob(d, new Vector3(-0.3f, -0.3f, 0.9f), 0.5f));
                        light.a = 1;
                        cube.SetPixel((CubemapFace)face, x, y, light);
                    }
                }
            }
            cube.Apply(true);
            cube.filterMode = FilterMode.Trilinear;
            const string cubePath = "Assets/Game/Resources/SpaceReflections.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Cubemap>(cubePath);
            if (existing != null) { EditorUtility.CopySerialized(cube, existing); } else { AssetDatabase.CreateAsset(cube, cubePath); }
            AssetDatabase.SaveAssets();
        }

        private static float Blob(Vector3 d, Vector3 toward, float width)
        {
            float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, toward.normalized), -1, 1));
            return Mathf.Exp(-angle * angle / (width * width));
        }

        private static Vector3 Direction(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1, -v, -u).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1, -v, u).normalized;
                case CubemapFace.PositiveY: return new Vector3(u, 1, v).normalized;
                case CubemapFace.NegativeY: return new Vector3(u, -1, -v).normalized;
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1).normalized;
                default: return new Vector3(-u, -v, -1).normalized;
            }
        }
    }
}
