using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Rts.Client.Editor
{
    /// <summary>
    /// Rocks shaped by layered noise and craters. Several shapes at four levels of detail, one shared material.
    /// </summary>
    internal static class AsteroidBuilder
    {
        private const int Shapes = 5;

        public static ModelVariants Build(string folder)
        {
            string path = folder + "/Asteroid.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("RTS/Rock")) { enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }
            const string textures = "Assets/Game/Art/Textures/Rock_";
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture>(textures + "BaseColor.jpg"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture>(textures + "Normal.jpg"));
            material.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture>(textures + "Mask.jpg"));
            material.SetColor("_BaseColor", new Color(2.1f, 1.9f, 1.7f));
            EditorUtility.SetDirty(material);

            var designs = new Model[Shapes];
            for (int i = 0; i < Shapes; i++)
            {
                var lods = new List<Mesh>();
                foreach (int detail in new[] { 48, 22, 10, 4 })
                {
                    Mesh mesh = Rock(i * 17 + 3, detail);
                    mesh.name = $"Asteroid{i}_LOD{lods.Count}";
                    lods.Add(ModelSetBuilder.Save(mesh, $"{folder}/{mesh.name}.asset"));
                }
                designs[i] = new Model
                {
                    Name = "Asteroid" + i, Radius = 1.25f,
                    Parts = new[] { new ModelPart { Name = "Rock", Lods = lods.ToArray(), Materials = new[] { material } } }
                };
            }
            return new ModelVariants { Designs = designs };
        }

        // A cube blown up to a sphere: even triangles, no poles
        private static Mesh Rock(int seed, int detail)
        {
            var random = new System.Random(seed);
            Vector3 offset = new Vector3(Next(random), Next(random), Next(random)) * 50f;
            var stretch = new Vector3(1f, 0.62f + 0.25f * (float)random.NextDouble(), 0.7f + 0.3f * (float)random.NextDouble());
            var craters = new (Vector3 Direction, float Size)[7];
            for (int i = 0; i < craters.Length; i++)
            {
                craters[i] = (new Vector3(Next(random), Next(random), Next(random)).normalized, 0.18f + 0.3f * (float)random.NextDouble());
            }

            var vertices = new List<Vector3>();
            var lookup = new Dictionary<Vector3Int, int>();
            var triangles = new List<int>();
            for (int face = 0; face < 6; face++)
            {
                int axis = face / 2, sign = face % 2 * 2 - 1;
                for (int y = 0; y < detail; y++)
                {
                    for (int x = 0; x < detail; x++)
                    {
                        int a = Corner(x, y), b = Corner(x + 1, y), c = Corner(x + 1, y + 1), d = Corner(x, y + 1);
                        if (sign > 0) { triangles.AddRange(new[] { a, b, c, a, c, d }); }
                        else { triangles.AddRange(new[] { a, c, b, a, d, c }); }
                    }
                }

                int Corner(int x, int y)
                {
                    var key = new Vector3Int();
                    key[axis] = sign * detail;
                    key[(axis + 1) % 3] = 2 * x - detail;
                    key[(axis + 2) % 3] = 2 * y - detail;
                    if (lookup.TryGetValue(key, out int index)) { return index; }
                    lookup.Add(key, vertices.Count);
                    vertices.Add(Surface(((Vector3)key).normalized));
                    return vertices.Count - 1;
                }
            }

            Vector3 Surface(Vector3 direction)
            {
                Vector3 p = direction * 1.3f + offset;
                float height = 0.78f + 0.5f * (Noise(p) - 0.5f) + 0.24f * (Noise(p * 2.3f) - 0.5f);
                // Ridges
                height += 0.12f * (1f - Mathf.Abs(Noise(p * 3.7f) * 2f - 1f)) + 0.05f * (Noise(p * 9f) - 0.5f);
                foreach ((Vector3 center, float size) in craters)
                {
                    float r = Mathf.Acos(Mathf.Clamp(Vector3.Dot(direction, center), -1f, 1f)) / size;
                    if (r < 1f) { height -= size * 0.35f * (1f - r * r); }
                    else if (r < 1.35f) { height += size * 0.09f * (1f - Mathf.Abs(r - 1.12f) / 0.23f) * (r < 1.35f ? 1f : 0f); }
                }
                return Vector3.Scale(direction * height, stretch);
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            return mesh;
        }

        private static float Next(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        private static float Noise(Vector3 p)
        {
            Vector3Int i = Vector3Int.FloorToInt(p);
            Vector3 f = p - i;
            f = Vector3.Scale(Vector3.Scale(f, f), Vector3.one * 3f - 2f * f);
            float Value(int x, int y, int z)
            {
                unchecked
                {
                    uint h = (uint)((i.x + x) * 374761393 + (i.y + y) * 668265263 + (i.z + z) * 2147483647);
                    h = (h ^ (h >> 13)) * 1274126177;
                    return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
                }
            }
            float Row(int y, int z) => Mathf.Lerp(Value(0, y, z), Value(1, y, z), f.x);
            return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), f.y), Mathf.Lerp(Row(0, 1), Row(1, 1), f.y), f.z);
        }
    }
}
