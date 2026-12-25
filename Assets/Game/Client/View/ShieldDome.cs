using System;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>Domes over bases. Hits run over them as waves; without hits they are barely there.</summary>
    public sealed class ShieldDome : IDisposable
    {
        private const int Hits = 6;
        private const float HitSeconds = 1.2f;
        private static readonly int ColorId = Shader.PropertyToID("_ShieldColor"), HitsId = Shader.PropertyToID("_ShieldHits"), PowerId = Shader.PropertyToID("_ShieldPower");

        private sealed class State
        {
            public readonly Vector4[] Hits = new Vector4[ShieldDome.Hits];
            public int Next;
            public float LastHit = float.MinValue;

            public State() { for (int i = 0; i < Hits.Length; i++) { Hits[i] = new Vector4(0f, 1f, 0f, float.MinValue); } }
        }

        private readonly State[] states;
        private readonly Vector4[] page = new Vector4[Hits];
        private readonly Material material;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Mesh mesh;
        private readonly Vector3 size;

        /// <param name="radius">On the map.</param>
        public ShieldDome(int bases, float radius, float height)
        {
            states = new State[bases];
            size = new Vector3(radius, height, radius);
            material = new Material(GameAssets.Shader("RTS/Shield")) { renderQueue = 3040 };
            mesh = Half(72, 20);
        }

        /// <param name="from">Where the shot came from.</param>
        public void Hit(int index, Vector3 middle, Vector3 from, float time)
        {
            State state = states[index] ??= new State();
            // More than this many a second only blur into each other
            if (time - state.LastHit < 0.07f) { return; }
            state.LastHit = time;
            Vector3 way = from - middle;
            way.y = 0f;
            way = way.normalized + new Vector3(UnityEngine.Random.Range(-0.35f, 0.35f), UnityEngine.Random.Range(0.15f, 0.9f), UnityEngine.Random.Range(-0.35f, 0.35f));
            state.Hits[state.Next] = new Vector4(way.x, way.y, way.z, time);
            state.Next = (state.Next + 1) % Hits;
        }

        /// <param name="rest">Brightness without any hits.</param>
        /// <param name="power">Share of its hit points that is left.</param>
        public void Draw(int index, Vector3 middle, Color color, float rest, float power, float time, Bounds world)
        {
            State state = states[index];
            bool busy = state != null && time - state.LastHit < HitSeconds;
            if (!busy && rest < 0.01f) { return; }
            for (int i = 0; i < Hits; i++)
            {
                Vector4 hit = state != null ? state.Hits[i] : new Vector4(0f, 1f, 0f, float.MinValue);
                hit.w = Mathf.Min(99f, time - hit.w);
                page[i] = hit;
            }
            Color linear = color.linear;
            block.SetVector(ColorId, new Vector4(linear.r, linear.g, linear.b, rest));
            block.SetVectorArray(HitsId, page);
            block.SetFloat(PowerId, power);
            var settings = new RenderParams(material) { worldBounds = world, matProps = block };
            Graphics.RenderMesh(settings, mesh, 0, Matrix4x4.TRS(middle, Quaternion.identity, size));
        }

        private static Mesh Half(int around, int up)
        {
            var points = new Vector3[(around + 1) * (up + 1)];
            var triangles = new int[around * up * 6];
            int n = 0;
            for (int y = 0; y <= up; y++)
            {
                float high = Mathf.PI * 0.5f * y / up;
                for (int x = 0; x <= around; x++)
                {
                    float angle = Mathf.PI * 2f * x / around;
                    points[y * (around + 1) + x] = new Vector3(Mathf.Cos(high) * Mathf.Sin(angle), Mathf.Sin(high), Mathf.Cos(high) * Mathf.Cos(angle));
                    if (x == around || y == up) { continue; }
                    int i = y * (around + 1) + x, j = i + around + 1;
                    triangles[n++] = i; triangles[n++] = i + 1; triangles[n++] = j;
                    triangles[n++] = i + 1; triangles[n++] = j + 1; triangles[n++] = j;
                }
            }
            return new Mesh { name = "Shield", vertices = points, normals = points, triangles = triangles };
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
