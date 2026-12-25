using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>Thousands of billboards or map marks in one draw call. Fill it every frame, then draw.</summary>
    public sealed class QuadBatch : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Quad // Matches Quads.hlsl
        {
            public Vector3 Position;
            public float Rotation;
            /// <summary>Half extents.</summary>
            public Vector2 Size;
            public float Kind;
            public float Progress;
            public Vector4 Color;
            /// <summary>Direction of the long side. Zero faces the camera.</summary>
            public Vector3 Axis;
            public float Seed;
        }

        private static readonly int QuadsId = Shader.PropertyToID("_Quads");

        private readonly Material material;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private GraphicsBuffer buffer;
        private Quad[] quads = new Quad[256];

        public int Count { get; private set; }

        /// <param name="material">Belongs to the batch from now on.</param>
        public QuadBatch(Material material) { this.material = material; }

        public void Clear() => Count = 0;

        public void Add(in Quad quad)
        {
            if (Count == quads.Length) { Array.Resize(ref quads, Count * 2); }
            quads[Count++] = quad;
        }

        public void Draw(Bounds world)
        {
            if (Count == 0) { return; }
            if (buffer == null || buffer.count < Count)
            {
                buffer?.Dispose();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, quads.Length, Marshal.SizeOf<Quad>());
            }
            buffer.SetData(quads, 0, 0, Count);
            block.SetBuffer(QuadsId, buffer);
            var settings = new RenderParams(material) { worldBounds = world, matProps = block };
            Graphics.RenderPrimitives(settings, MeshTopology.Triangles, 6, Count);
        }

        public void Dispose()
        {
            buffer?.Dispose();
            buffer = null;
            if (Application.isPlaying) { UnityEngine.Object.Destroy(material); } else { UnityEngine.Object.DestroyImmediate(material); }
        }
    }
}
