using UnityEngine;

namespace Rts.Client
{
    /// <summary>Rings, bars, lines and icons drawn on the map.</summary>
    public sealed class MapMarkers : System.IDisposable
    {
        private enum Kind { Ring, Arc, Bar, Ping, Line, Disc, Selection, Icon, Sector }

        private struct Ping
        {
            public Vector3 Position;
            public Color Color;
            public float Start, Size;
        }

        private const float PingSeconds = 0.5f;
        // Above the grid, below the ships. Marks for things that have a height stay at that height.
        private const float Ground = -5f;

        private readonly QuadBatch ground;
        private readonly QuadBatch top;
        private readonly System.Collections.Generic.List<Ping> pings = new System.Collections.Generic.List<Ping>();

        public MapMarkers()
        {
            Shader shader = GameAssets.Shader("RTS/Markers");
            ground = new QuadBatch(new Material(shader) { renderQueue = 2990 });
            var above = new Material(shader) { renderQueue = 3100 };
            above.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            top = new QuadBatch(above);
        }

        public void Begin()
        {
            ground.Clear();
            top.Clear();
        }

        /// <param name="dashes">0 for a closed ring.</param>
        public void Ring(Vector3 center, float radius, float width, Color color, int dashes = 0) =>
            Flat(Kind.Ring, center, radius, width, color, 0, dashes);

        public void Arc(Vector3 center, float radius, float width, Color color, float progress) =>
            Flat(Kind.Arc, center, radius, width, color, progress, 0);

        public void Selection(Vector3 center, float radius, float width, Color color) =>
            Flat(Kind.Selection, center, radius, width, color, 0, 0);

        public void Disc(Vector3 center, float radius, Color color) => Flat(Kind.Disc, center, radius, 0, color, 0, 0);

        /// <summary>The area a weapon covers.</summary>
        /// <param name="nearest">Shortest range, or 0.</param>
        /// <param name="yaw">Middle of the arc, in degrees clockwise from +Z.</param>
        /// <param name="arc">Full angle in degrees. 360 for all around.</param>
        public void Sector(Vector3 center, float radius, float nearest, float yaw, float arc, float width, Color color)
        {
            ground.Add(new QuadBatch.Quad
            {
                Kind = (float)Kind.Sector, Position = center.y == 0f ? new Vector3(center.x, Ground, center.z) : center, Size = new Vector2(radius + width * 2f, width), Color = color.linear,
                Rotation = yaw * Mathf.Deg2Rad, Progress = arc >= 359f ? 1f : arc / 360f, Seed = nearest / Mathf.Max(0.01f, radius)
            });
        }

        private void Flat(Kind kind, Vector3 center, float radius, float width, Color color, float progress, float seed)
        {
            ground.Add(new QuadBatch.Quad
            {
                Kind = (float)kind, Position = center.y == 0f ? new Vector3(center.x, Ground, center.z) : center, Size = new Vector2(radius + width * 2f, width), Color = color.linear,
                Progress = progress, Seed = seed
            });
        }

        public void Line(Vector3 from, Vector3 to, float width, Color color)
        {
            Vector3 along = to - from;
            along.y = 0;
            float length = along.magnitude;
            if (length < 0.5f) { return; }
            Vector3 middle = (from + to) * 0.5f;
            ground.Add(new QuadBatch.Quad
            {
                Kind = (float)Kind.Line, Position = new Vector3(middle.x, Ground, middle.z), Size = new Vector2(width, length * 0.5f), Axis = along / length, Color = color.linear
            });
        }

        public void Bar(Vector3 position, float halfWidth, float halfHeight, float fraction, Color color) => top.Add(new QuadBatch.Quad
        {
            Kind = (float)Kind.Bar, Position = position, Size = new Vector2(halfWidth, halfHeight), Progress = fraction, Color = color.linear
        });

        /// <param name="shape">1 arrow, 3 diamond, 4 square.</param>
        /// <param name="yaw">Degrees on screen, clockwise from up.</param>
        public void Icon(Vector3 position, float halfSize, float yaw, Color color, int shape) => top.Add(new QuadBatch.Quad
        {
            Kind = (float)Kind.Icon, Position = position, Size = new Vector2(halfSize, halfSize), Rotation = yaw * Mathf.Deg2Rad, Color = color.linear, Seed = shape
        });

        /// <summary>A circle that grows and fades, to confirm an order.</summary>
        public void AddPing(Vector3 position, Color color, float size) =>
            pings.Add(new Ping { Position = position, Color = color, Size = size, Start = Time.unscaledTime });

        public void Draw(Bounds world)
        {
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                float age = (Time.unscaledTime - pings[i].Start) / PingSeconds;
                if (age >= 1f) { pings.RemoveAt(i); continue; }
                Flat(Kind.Ping, pings[i].Position, pings[i].Size, 0, pings[i].Color, age, 0);
            }
            ground.Draw(world);
            top.Draw(world);
        }

        public void Dispose() { ground.Dispose(); top.Dispose(); }
    }
}
