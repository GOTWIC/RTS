using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rts.Client.Editor
{
    /// <summary>Collects shaders, bakes the noise for fire and smoke, and turns the sound manifest into an asset.</summary>
    public static class GameAssetsBuilder
    {
        private const string Resources = "Assets/Game/Resources/";
        private const int Size = 64;

        [MenuItem("RTS/Build Game Assets")]
        public static void Run()
        {
            var assets = Load<GameAssets>(Resources + "GameAssets.asset");
            assets.Shaders = AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Game/Art/Shaders" })
                .Select(g => AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            foreach (Shader shader in assets.Shaders)
            {
                if (ShaderUtil.ShaderHasError(shader)) { throw new InvalidOperationException("shader error in " + shader.name); }
            }

            const string noisePath = Resources + "EffectNoise.asset";
            assets.EffectNoise = AssetDatabase.LoadAssetAtPath<Texture3D>(noisePath);
            if (assets.EffectNoise == null)
            {
                assets.EffectNoise = BakeNoise();
                AssetDatabase.CreateAsset(assets.EffectNoise, noisePath);
            }
            Texture2D Planet(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/Planet_{name}.jpg");
            assets.PlanetJupiter = Planet("Jupiter");
            assets.PlanetMars = Planet("Mars");
            assets.PlanetMoon = Planet("Moon");
            assets.PlanetMoonRelief = Planet("Moon_Normal");
            EditorUtility.SetDirty(assets);
            BuildAudio();
            AssetDatabase.SaveAssets();
            Debug.Log($"CI: PASS game assets, {assets.Shaders.Length} shaders");
        }

        private static T Load<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        // Audio ----------------------------------------------------------------------------------

        [Serializable] private sealed class Manifest { public Entry[] sfx = null; public Track[] music = null; }
        [Serializable] private sealed class Entry { public string name = null, category = null; public bool loop = false; public float volume = 0; public string[] files = null; }
        [Serializable] private sealed class Track { public string name = null, file = null; public string[] files = null; public float volume = 0; }

        private static void BuildAudio()
        {
            const string root = "Assets/Game/Audio/";
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(root + "AudioManifest.json"));
            var bank = Load<AudioBank>(Resources + "AudioBank.asset");
            bank.Sounds = manifest.sfx.Select(e => new AudioBank.Sound
            {
                Name = e.name, Category = e.category, Loop = e.loop, Volume = e.volume,
                Clips = e.files.Select(f => Clip($"{root}Sfx/{f}.wav", false)).ToArray()
            }).ToArray();
            bank.Music = manifest.music.Select(t =>
            {
                string file = !string.IsNullOrEmpty(t.file) ? t.file : t.files != null && t.files.Length > 0 ? t.files[0] : t.name;
                string path = Directory.GetFiles(root + "Music", "*.ogg").Select(p => p.Replace('\\', '/')).First(p => Path.GetFileNameWithoutExtension(p) == Path.GetFileNameWithoutExtension(file));
                return new AudioBank.Sound { Name = t.name.Replace("Music_", ""), Category = "Music", Loop = true, Volume = t.volume, Clips = new[] { Clip(path, true) } };
            }).ToArray();
            EditorUtility.SetDirty(bank);
        }

        private static AudioClip Clip(string path, bool music)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { throw new FileNotFoundException(path); }
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType load = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            AudioCompressionFormat format = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            if (settings.loadType != load || settings.compressionFormat != format)
            {
                settings.loadType = load;
                settings.compressionFormat = format;
                settings.quality = 0.7f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        // Noise ----------------------------------------------------------------------------------

        /// <summary>R: soft clouds, G: billows with fine creases. Both tile in every direction.</summary>
        private static Texture3D BakeNoise()
        {
            var soft = new float[Size * Size * Size];
            var billow = new float[soft.Length];
            System.Threading.Tasks.Parallel.For(0, Size, z =>
            {
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var p = new Vector3(x, y, z) / Size;
                        int i = x + Size * (y + Size * z);
                        soft[i] = Gradient(p, 4) * 0.55f + Gradient(p, 8) * 0.28f + Gradient(p, 16) * 0.17f;
                        billow[i] = -(Cells(p, 4) * 0.5f + Cells(p, 9) * 0.32f + Cells(p, 18) * 0.18f);
                    }
                }
            });
            Normalize(soft);
            Normalize(billow);
            var pixels = new Color32[soft.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                float mixed = Mathf.Clamp01(soft[i] * 0.6f + billow[i] * 0.4f);
                pixels[i] = new Color32((byte)(mixed * 255), (byte)(billow[i] * 255), (byte)(soft[i] * 255), 255);
            }
            var texture = new Texture3D(Size, Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void Normalize(float[] values)
        {
            float[] sorted = values.OrderBy(v => v).ToArray();
            float low = sorted[sorted.Length / 100], high = sorted[sorted.Length * 99 / 100];
            for (int i = 0; i < values.Length; i++) { values[i] = Mathf.Clamp01((values[i] - low) / (high - low)); }
        }

        private static uint Hash(int x, int y, int z, int period)
        {
            unchecked
            {
                uint h = (uint)((x % period + period) % period) * 374761393u + (uint)((y % period + period) % period) * 668265263u + (uint)((z % period + period) % period) * 2147483647u + (uint)period * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return h ^ (h >> 13);
            }
        }

        private static float Gradient(Vector3 p, int period)
        {
            p *= period;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z, sum = 0;
            float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            for (int i = 0; i < 8; i++)
            {
                int dx = i & 1, dy = (i >> 1) & 1, dz = i >> 2;
                uint h = Hash(x + dx, y + dy, z + dz, period);
                var g = new Vector3((h & 1023) / 511.5f - 1, ((h >> 10) & 1023) / 511.5f - 1, ((h >> 20) & 1023) / 511.5f - 1).normalized;
                float weight = (dx == 1 ? u : 1 - u) * (dy == 1 ? v : 1 - v) * (dz == 1 ? w : 1 - w);
                sum += weight * Vector3.Dot(g, new Vector3(fx - dx, fy - dy, fz - dz));
            }
            return sum;
        }

        /// <summary>Distance to the nearest random point.</summary>
        private static float Cells(Vector3 p, int period)
        {
            p *= period;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float best = 9;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        uint h = Hash(x + dx, y + dy, z + dz, period);
                        var point = new Vector3(x + dx + (h & 1023) / 1023f, y + dy + ((h >> 10) & 1023) / 1023f, z + dz + ((h >> 20) & 1023) / 1023f);
                        best = Mathf.Min(best, (point - p).sqrMagnitude);
                    }
                }
            }
            return Mathf.Sqrt(best);
        }
    }
}
