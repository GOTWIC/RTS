using UnityEngine;

namespace Rts.Client
{
    public enum EffectKind { Glow, Fire, Smoke, Tracer, Shock, Beam, Exhaust }

    public struct Particle
    {
        public EffectKind Kind;
        public Vector3 Position, Velocity;
        /// <summary>Share of the speed lost per second.</summary>
        public float Drag;
        public float Life, Age;
        public float StartSize, EndSize;
        public float Rotation, Spin;
        /// <summary>Alpha is the strength.</summary>
        public Color Color;
        public float Seed;
        /// <summary>Above 0: drawn along its motion, this many seconds long.</summary>
        public float Stretch;
        /// <summary>For beams and tracers that don't move: half of the line.</summary>
        public Vector3 HalfLine;
    }

    /// <summary>A plain particle system on the CPU for all combat effects, drawn in one call.</summary>
    public sealed class Particles : System.IDisposable
    {
        private const int Limit = 16000;

        private readonly QuadBatch batch;
        private Particle[] items = new Particle[1024];
        private int count;

        public int Count => count;

        public Particles()
        {
            var material = new Material(GameAssets.Shader("RTS/Effects")) { renderQueue = 3050 };
            material.SetTexture("_Noise", GameAssets.Get().EffectNoise);
            batch = new QuadBatch(material);
        }

        public void Add(in Particle particle)
        {
            if (count >= Limit) { return; }
            if (count == items.Length) { System.Array.Resize(ref items, count * 2); }
            items[count] = particle;
            items[count++].Seed = Random.value;
        }

        /// <summary>Something that is only there this frame, such as an engine flame.</summary>
        public void AddNow(EffectKind kind, Vector3 position, Vector3 axis, Vector2 size, Color color, float progress, float seed)
        {
            batch.Add(new QuadBatch.Quad
            {
                Kind = (float)kind, Position = position, Axis = axis, Size = size, Color = new Vector4(color.r, color.g, color.b, color.a), Progress = progress, Seed = seed
            });
        }

        /// <summary>Call before adding this frame's particles.</summary>
        public void Begin() => batch.Clear();

        public void UpdateAndDraw(float deltaTime, Bounds world)
        {
            for (int i = 0; i < count; i++)
            {
                ref Particle p = ref items[i];
                p.Age += deltaTime;
                if (p.Age >= p.Life)
                {
                    items[i--] = items[--count];
                    continue;
                }
                if (p.Drag > 0f) { p.Velocity *= Mathf.Exp(-p.Drag * deltaTime); }
                p.Position += p.Velocity * deltaTime;
                p.Rotation += p.Spin * deltaTime;

                float t = p.Age / p.Life;
                // Expands quickly at first, as hot gas does
                float size = Mathf.Lerp(p.StartSize, p.EndSize, 1f - (1f - t) * (1f - t));
                var quad = new QuadBatch.Quad
                {
                    Kind = (float)p.Kind, Position = p.Position, Rotation = p.Rotation, Size = new Vector2(size, size), Progress = t, Seed = p.Seed,
                    Color = new Vector4(p.Color.r, p.Color.g, p.Color.b, p.Color.a)
                };
                if (p.Stretch > 0f)
                {
                    float length = Mathf.Max(size, p.Velocity.magnitude * p.Stretch * 0.5f);
                    quad.Axis = p.Velocity;
                    quad.Size = new Vector2(size, length);
                    quad.Color.w *= 1f - t * t;
                }
                else if (p.HalfLine.sqrMagnitude > 0f)
                {
                    quad.Axis = p.HalfLine;
                    quad.Size = new Vector2(size, p.HalfLine.magnitude);
                }
                else if (p.Kind == EffectKind.Glow) { quad.Color.w *= (1f - t) * (1f - t); }
                batch.Add(quad);
            }
            batch.Draw(world);
        }

        public void Clear() => count = 0;
        public void Dispose() => batch.Dispose();
    }
}
