using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// The bubbles around bases and shield ships. They are barely there until something hits them: then the area
    /// around the point of contact lights up.
    /// </summary>
    public sealed class ShieldBubbles : IDisposable
    {
        private const int Hits = 16;
        private const float HitSeconds = 1.3f;
        private static readonly int ColorId = Shader.PropertyToID("_ShieldColor"), HitsId = Shader.PropertyToID("_ShieldHits"), StateId = Shader.PropertyToID("_ShieldState");

        private sealed class State
        {
            // Direction from the middle, as long as the hit was strong
            public readonly Vector3[] Hits = new Vector3[ShieldBubbles.Hits];
            public readonly float[] Times = new float[ShieldBubbles.Hits];
            public int Next;
            public float LastHit = float.MinValue;

            public State() { Array.Fill(Times, float.MinValue); }
        }

        private readonly Dictionary<uint, State> states = new Dictionary<uint, State>();
        private readonly Vector4[] page = new Vector4[Hits];
        private readonly Material material;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Mesh mesh;

        public ShieldBubbles()
        {
            material = new Material(GameAssets.Shader("RTS/Shield")) { renderQueue = 3040 };
            mesh = Sphere(80, 40);
        }

        /// <summary>Where a shot on its way from one point to another meets the bubble.</summary>
        /// <param name="size">Half its extent along each axis.</param>
        public static Vector3 Contact(Vector3 middle, Vector3 size, Vector3 from, Vector3 to)
        {
            // In a space in which the bubble is a unit sphere around zero
            var a = new Vector3((from.x - middle.x) / size.x, (from.y - middle.y) / size.y, (from.z - middle.z) / size.z);
            var b = new Vector3((to.x - middle.x) / size.x, (to.y - middle.y) / size.y, (to.z - middle.z) / size.z);
            Vector3 way = b - a;
            float qa = way.sqrMagnitude, qb = 2f * Vector3.Dot(a, way), qc = a.sqrMagnitude - 1f, inside = qb * qb - 4f * qa * qc;
            Vector3 hit = a;
            if (qa > 1e-6f && inside >= 0f && qc > 0f) { hit = a + way * Mathf.Clamp01((-qb - Mathf.Sqrt(inside)) / (2f * qa)); }
            // From within, or past it: the side the shot came from
            return hit.sqrMagnitude > 1e-6f ? hit.normalized : Vector3.up;
        }

        /// <param name="key">The base or ship.</param>
        /// <param name="contact">From <see cref="Contact"/>.</param>
        /// <param name="strength">About 0.3 for a bullet, 1 for a missile, up to 3.</param>
        public void Hit(uint key, Vector3 contact, float strength, float time)
        {
            if (!states.TryGetValue(key, out State state)) { states.Add(key, state = new State()); }
            state.LastHit = time;
            // Hits of a machine gun land in nearly the same spot: they keep it burning instead of using up all places
            for (int i = 0; i < Hits; i++)
            {
                float age = time - state.Times[i];
                if (age > 0.35f || Vector3.Dot(state.Hits[i].normalized, contact) < 0.988f) { continue; }
                if (age > 0.12f || strength > state.Hits[i].magnitude)
                {
                    state.Hits[i] = contact * Mathf.Max(strength, state.Hits[i].magnitude * 0.9f);
                    state.Times[i] = Mathf.Max(state.Times[i], time - 0.1f);
                }
                return;
            }
            state.Hits[state.Next] = contact * strength;
            state.Times[state.Next] = time;
            state.Next = (state.Next + 1) % Hits;
        }

        /// <param name="rest">Brightness without any hits.</param>
        /// <param name="power">Share of its hit points that is left.</param>
        public void Draw(uint key, Vector3 middle, Vector3 size, Color color, float rest, float power, float time, Bounds world)
        {
            int count = 0;
            if (states.TryGetValue(key, out State state) && time - state.LastHit < HitSeconds)
            {
                for (int i = 0; i < Hits; i++)
                {
                    float age = time - state.Times[i];
                    if (age < HitSeconds) { page[count++] = new Vector4(state.Hits[i].x, state.Hits[i].y, state.Hits[i].z, Mathf.Max(0f, age)); }
                }
            }
            if (count == 0 && rest < 0.01f) { return; }
            Color linear = color.linear;
            block.SetVector(ColorId, new Vector4(linear.r, linear.g, linear.b, rest));
            block.SetVectorArray(HitsId, page);
            block.SetVector(StateId, new Vector4(power, (size.x + size.y + size.z) / 3f, count, 0f));
            var settings = new RenderParams(material) { worldBounds = world, matProps = block };
            Graphics.RenderMesh(settings, mesh, 0, Matrix4x4.TRS(middle, Quaternion.identity, size));
        }

        private static Mesh Sphere(int around, int up)
        {
            var points = new Vector3[(around + 1) * (up + 1)];
            var triangles = new int[around * up * 6];
            int n = 0;
            for (int y = 0; y <= up; y++)
            {
                float high = Mathf.PI * ((float)y / up - 0.5f);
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
