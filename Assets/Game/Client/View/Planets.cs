using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// Worlds far below the battlefield. They slide past slower than the map when the camera moves, which gives the
    /// empty space its depth. Only for the eyes: they stay dim enough for ships to stand out.
    /// </summary>
    public sealed class Planets : IDisposable
    {
        public enum Kind { Jupiter, Mars, Moon, Ice, Ringed }

        private struct Planet
        {
            public Material Surface, Ring;
            public Vector3 Place;
            public Quaternion Axis;
            public float Size, Spin, Phase;
        }

        // The surface is this large on the ball mesh. What is outside of it carries the air
        private const float Shell = 0.8f;
        private const float RingReach = 2.3f;

        private readonly List<Planet> planets = new List<Planet>();
        private readonly Mesh ball = Ball(48, 24);
        private readonly Mesh disc = Disc(96);
        private readonly GameAssets assets = GameAssets.Get();

        public int Count => planets.Count;

        /// <summary>Spreads planets under a map: one in sight of the player's first base, the others by the seed.</summary>
        public static Planets ForMap(uint seed, float mapHalf, Vector3 home)
        {
            var result = new Planets();
            uint state = seed | 1;
            float Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return (state & 0xFFFFFF) / (float)0x1000000; }

            // The camera looks forward and down, so what is this far below appears about as far ahead
            const float ahead = 1350f, cell = 2300f;
            var first = new Vector3(home.x + (Next() < 0.5f ? -1f : 1f) * Mathf.Lerp(480f, 780f, Next()), -2000f, home.z + ahead + Mathf.Lerp(-100f, 350f, Next()));
            Random(first, (Kind)(int)(Next() * 5f));
            for (float x = -mapHalf; x < mapHalf; x += cell)
            {
                for (float z = -mapHalf; z < mapHalf; z += cell)
                {
                    var place = new Vector3(x + cell * Mathf.Lerp(0.2f, 0.8f, Next()), Mathf.Lerp(-2300f, -1700f, Next()), z + ahead + cell * Mathf.Lerp(0.2f, 0.8f, Next()));
                    var kind = (Kind)(int)(Next() * 5f);
                    bool free = Next() < 0.8f && new Vector2(place.x - first.x, place.z - first.z).magnitude > 2100f;
                    if (free) { Random(place, kind); }
                }
            }
            return result;

            void Random(Vector3 place, Kind kind)
            {
                float radius = kind == Kind.Jupiter || kind == Kind.Ringed ? Mathf.Lerp(520f, 700f, Next()) : kind == Kind.Mars ? Mathf.Lerp(360f, 480f, Next()) : Mathf.Lerp(170f, 300f, Next());
                if (kind == Kind.Ringed) { radius *= 0.62f; }
                Quaternion axis = Quaternion.Euler(Mathf.Lerp(-35f, 35f, Next()), Next() * 360f, Mathf.Lerp(-40f, 40f, Next()));
                result.Add(kind, place, radius, axis, 0.36f, Next() * 360f);
                // Large worlds have a moon more often than not
                if (radius < 340f || Next() < 0.35f) { return; }
                float angle = Next() * Mathf.PI * 2f, far = radius * Mathf.Lerp(1.7f, 2.3f, Next());
                result.Add(Next() < 0.5f ? Kind.Moon : Kind.Ice, place + new Vector3(Mathf.Cos(angle) * far, radius * 0.6f, Mathf.Sin(angle) * far), radius * Mathf.Lerp(0.1f, 0.2f, Next()), Quaternion.Euler(20f, angle * 57f, 8f), 0.36f, Next() * 360f);
            }
        }

        public void Add(Kind kind, Vector3 place, float radius, Quaternion axis, float brightness, float phase)
        {
            var surface = new Material(GameAssets.Shader("RTS/Planet"));
            surface.SetFloat("_Radius", Shell);
            Texture map = kind == Kind.Mars ? assets.PlanetMars : kind == Kind.Moon || kind == Kind.Ice ? assets.PlanetMoon : assets.PlanetJupiter;
            surface.SetTexture("_BaseMap", map);
            bool rocky = kind == Kind.Moon || kind == Kind.Ice;
            if (rocky) { surface.SetTexture("_BumpMap", assets.PlanetMoonRelief); }
            surface.SetFloat("_Relief", rocky ? 1f : 0f);
            surface.SetFloat("_Gas", kind == Kind.Jupiter || kind == Kind.Ringed ? 1f : 0f);
            surface.SetFloat("_Ring", kind == Kind.Ringed ? 1f : 0f);
            surface.SetFloat("_Brightness", brightness);
            switch (kind)
            {
                case Kind.Jupiter: Look(new Color(1f, 0.98f, 0.95f), new Color(0.75f, 0.68f, 0.6f, 0.012f)); break;
                case Kind.Ringed: Look(new Color(0.72f, 0.86f, 1f), new Color(0.5f, 0.68f, 0.95f, 0.014f)); break;
                case Kind.Mars: Look(new Color(1.15f, 1.3f, 1.25f), new Color(0.85f, 0.6f, 0.45f, 0.015f)); break;
                case Kind.Ice: Look(new Color(0.62f, 0.82f, 1.05f), new Color(0.45f, 0.7f, 1f, 0.02f)); break;
                default: Look(new Color(0.9f, 0.9f, 0.9f), new Color(0f, 0f, 0f, 0f)); break;
            }
            Material ring = null;
            if (kind == Kind.Ringed)
            {
                ring = new Material(GameAssets.Shader("RTS/PlanetRing"));
                ring.SetFloat("_Radius", Shell);
                ring.SetFloat("_Brightness", brightness);
            }
            planets.Add(new Planet { Surface = surface, Ring = ring, Place = place, Axis = axis, Size = radius / Shell, Spin = kind == Kind.Moon || kind == Kind.Ice ? 0.05f : 0.35f, Phase = phase });

            void Look(Color tint, Color air) { surface.SetColor("_Tint", tint); surface.SetColor("_Air", air); }
        }

        /// <param name="time">Seconds, for their slow rotation.</param>
        public void Draw(float time, Camera only = null)
        {
            foreach (Planet p in planets)
            {
                Matrix4x4 matrix = Matrix4x4.TRS(p.Place, p.Axis * Quaternion.Euler(0f, p.Phase + time * p.Spin, 0f), Vector3.one * p.Size);
                var bounds = new Bounds(p.Place, Vector3.one * (p.Size * 2f * (p.Ring != null ? RingReach * Shell : 1f)));
                Graphics.RenderMesh(new RenderParams(p.Surface) { worldBounds = bounds, camera = only }, ball, 0, matrix);
                if (p.Ring != null) { Graphics.RenderMesh(new RenderParams(p.Ring) { worldBounds = bounds, camera = only }, disc, 0, matrix); }
            }
        }

        public void Dispose()
        {
            foreach (Planet p in planets) { Remove(p.Surface); if (p.Ring != null) { Remove(p.Ring); } }
            planets.Clear();
            Remove(ball);
            Remove(disc);
        }

        private static void Remove(UnityEngine.Object thing)
        {
            if (Application.isPlaying) { UnityEngine.Object.Destroy(thing); } else { UnityEngine.Object.DestroyImmediate(thing); }
        }

        private static Mesh Ball(int around, int up)
        {
            var points = new Vector3[(around + 1) * (up + 1)];
            var triangles = new int[around * up * 6];
            int n = 0;
            for (int y = 0; y <= up; y++)
            {
                float b = Mathf.PI * y / up;
                for (int x = 0; x <= around; x++)
                {
                    float a = 2f * Mathf.PI * x / around;
                    points[y * (around + 1) + x] = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                    if (x == around || y == up) { continue; }
                    int i = y * (around + 1) + x, j = i + around + 1;
                    triangles[n++] = i; triangles[n++] = i + 1; triangles[n++] = j;
                    triangles[n++] = i + 1; triangles[n++] = j + 1; triangles[n++] = j;
                }
            }
            return new Mesh { name = "Planet", vertices = points, triangles = triangles };
        }

        private static Mesh Disc(int around)
        {
            var points = new Vector3[(around + 1) * 2];
            var triangles = new int[around * 6];
            for (int i = 0; i <= around; i++)
            {
                float a = 2f * Mathf.PI * i / around;
                var direction = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                points[i * 2] = direction * (Shell * 1.2f);
                points[i * 2 + 1] = direction * (Shell * RingReach);
                if (i == around) { break; }
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
            }
            return new Mesh { name = "Planet Ring", vertices = points, triangles = triangles };
        }
    }
}
