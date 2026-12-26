using System;
using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Rts.Client
{
    /// <summary>Draws the ends of all wormholes that the player sees, from opening to collapse.</summary>
    public sealed class WormholeView : IDisposable
    {
        private const float OpenSeconds = 1.1f, CloseSeconds = 0.55f;
        private static readonly int StateId = Shader.PropertyToID("_WormholeState");
        public static readonly Color Violet = new Color(0.45f, 0.18f, 1f), Cyan = new Color(0.25f, 0.75f, 1f);

        private sealed class End
        {
            public Vector3 Place;
            public float Open, Seed, DustTimer;
            public int EndTick;
            public bool Alive;
        }

        private readonly Dictionary<int, End> ends = new Dictionary<int, End>();
        private readonly List<int> gone = new List<int>();
        private readonly Material material;
        private readonly Mesh mesh;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly float radius;

        public WormholeView(float radius)
        {
            this.radius = radius;
            material = new Material(GameAssets.Shader("RTS/Wormhole")) { renderQueue = 3010 };
            mesh = Funnel(96, 40);
        }

        /// <param name="seconds">The whole time a wormhole stays open.</param>
        public void Draw(List<WormholeInfo> holes, BattleEffects effects, MapMarkers markers, float tick, float ticksPerSecond, float seconds, float pixel, float deltaTime, Bounds world)
        {
            foreach (End end in ends.Values) { end.Alive = false; }
            foreach (WormholeInfo hole in holes)
            {
                // Two ends of one wormhole, each on its own
                if (hole.SeesNear) { Keep(hole.Index * 2, hole.Near, hole.EndTick, effects, tick, ticksPerSecond, seconds); }
                if (hole.SeesFar) { Keep(hole.Index * 2 + 1, hole.Far, hole.EndTick, effects, tick, ticksPerSecond, seconds); }
            }
            gone.Clear();
            foreach (KeyValuePair<int, End> pair in ends)
            {
                End end = pair.Value;
                float left = (end.EndTick - tick) / ticksPerSecond;
                bool stays = end.Alive && left > 0f;
                end.Open = Mathf.MoveTowards(end.Open, stays ? 1f : 0f, deltaTime / (stays ? OpenSeconds : CloseSeconds));
                if (!stays && end.Open <= 0f)
                {
                    effects.WormholeFlash(end.Place, radius, 0.6f);
                    gone.Add(pair.Key);
                    continue;
                }
                float wide = end.Open * end.Open * (3f - 2f * end.Open), size = radius * (0.08f + 0.92f * wide);
                block.SetVector(StateId, new Vector4(end.Open, end.Seed, 0f, 0f));
                Graphics.RenderMesh(new RenderParams(material) { worldBounds = world, matProps = block }, mesh, 0, Matrix4x4.TRS(end.Place, Quaternion.identity, new Vector3(size, radius * wide, size)));
                effects.Particles.AddNow(EffectKind.Glow, end.Place - Vector3.up * (radius * 0.5f * wide), Vector3.zero, new Vector2(radius * 0.7f, 1f), new Color(0.35f, 0.4f, 1f, 0.16f * wide), 0f, 0f);
                if (stays) { markers.Arc(end.Place, radius * 1.5f, Mathf.Max(0.12f, pixel * 1.2f), new Color(0.6f, 0.5f, 1f, 0.7f), Mathf.Clamp01(left / Mathf.Max(1f, seconds))); }
                if (deltaTime <= 0f) { continue; }
                for (end.DustTimer += deltaTime; end.DustTimer > 0.03f; end.DustTimer -= 0.03f) { Dust(end, effects); }
                effects.Humming("LoopCapture", end.Place, 0.7f * wide);
            }
            foreach (int key in gone) { ends.Remove(key); }
        }

        private void Keep(int key, Vec2 at, int endTick, BattleEffects effects, float tick, float ticksPerSecond, float seconds)
        {
            var place = new Vector3(at.X, 1f, at.Z);
            if (!ends.TryGetValue(key, out End end) || (end.Place - place).sqrMagnitude > 4f)
            {
                // One that came into view later is open already
                bool fresh = (endTick - tick) / ticksPerSecond > seconds - 1.5f;
                ends[key] = end = new End { Place = place, Seed = Random.value * 50f, Open = fresh ? 0f : 1f };
                if (fresh) { effects.WormholeFlash(place, radius, 1f); }
            }
            end.EndTick = endTick;
            end.Alive = true;
        }

        // Motes that spiral into the hole
        private void Dust(End end, BattleEffects effects)
        {
            float angle = Random.value * Mathf.PI * 2f, away = radius * Random.Range(0.9f, 1.7f);
            var way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 across = Vector3.Cross(Vector3.up, way);
            effects.Particles.Add(new Particle
            {
                Kind = EffectKind.Tracer, Position = end.Place + way * away + Vector3.up * Random.Range(-0.5f, 2.5f), Velocity = across * Random.Range(9f, 17f) - way * Random.Range(9f, 14f),
                StartSize = Random.Range(0.07f, 0.16f), EndSize = 0.04f, Life = Random.Range(0.5f, 1f), Stretch = 0.13f, Color = Color.Lerp(Violet, Cyan, Random.value) * new Color(1f, 1f, 1f, 1.5f)
            });
        }

        // Flat around the hole, falling away steeply towards its middle. Edge at 1
        private static Mesh Funnel(int around, int rings)
        {
            var points = new Vector3[(around + 1) * (rings + 1)];
            var triangles = new int[around * rings * 6];
            int n = 0;
            for (int y = 0; y <= rings; y++)
            {
                float r = Mathf.Lerp(1.45f, 0.001f, (float)y / rings);
                float fall = Mathf.Clamp01((1.05f - r) / 1.05f), deep = -0.85f * fall * fall * (0.35f + 0.65f * fall);
                for (int x = 0; x <= around; x++)
                {
                    float angle = Mathf.PI * 2f * x / around;
                    points[y * (around + 1) + x] = new Vector3(Mathf.Sin(angle) * r, deep, Mathf.Cos(angle) * r);
                    if (x == around || y == rings) { continue; }
                    int i = y * (around + 1) + x, j = i + around + 1;
                    triangles[n++] = i; triangles[n++] = i + 1; triangles[n++] = j;
                    triangles[n++] = i + 1; triangles[n++] = j + 1; triangles[n++] = j;
                }
            }
            return new Mesh { name = "Wormhole", vertices = points, triangles = triangles };
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
