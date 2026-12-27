using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rts.Client
{
    /// <summary>
    /// Collects model instances during a frame and draws them in as few calls as possible. Picks a level of
    /// detail per instance from its size on screen and skips what the camera can't see.
    /// </summary>
    public sealed class InstancedDrawer
    {
        // Unity's limit per call for matrices plus per-instance properties
        private const int BatchSize = 511;

        private sealed class Batch
        {
            public Mesh Mesh;
            public Material[] Materials;
            public bool Shadows;
            public int Count;
            public Matrix4x4[] Matrices = new Matrix4x4[64];
            public Vector4[] Teams = new Vector4[64];
            public Vector4[] States = new Vector4[64];

            public void Add(in Matrix4x4 matrix, in Vector4 team, in Vector4 state)
            {
                if (Count == Matrices.Length)
                {
                    Array.Resize(ref Matrices, Count * 2);
                    Array.Resize(ref Teams, Count * 2);
                    Array.Resize(ref States, Count * 2);
                }
                Matrices[Count] = matrix;
                Teams[Count] = team;
                States[Count++] = state;
            }
        }

        private static readonly int TeamId = Shader.PropertyToID("_InstanceTeamColor");
        private static readonly int StateId = Shader.PropertyToID("_InstanceState");
        // Share of the screen height a model has to fill for each level of detail
        private static readonly float[] LodHeights = { 0.16f, 0.06f, 0.018f };

        // Outlines of what is not built yet, one per hull material. Kept for the whole session
        private static readonly Dictionary<Material, Material> Holograms = new Dictionary<Material, Material>();

        private readonly Dictionary<(Mesh, Material), Batch> lookup = new Dictionary<(Mesh, Material), Batch>();
        private readonly List<Batch> batches = new List<Batch>();
        private readonly Plane[] planes = new Plane[6];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector4[] teamPage = new Vector4[BatchSize];
        private readonly Vector4[] statePage = new Vector4[BatchSize];
        private Vector3 eye;
        private float screenScale;

        public float LodBias { get; set; } = 1f;
        public int DrawnInstances { get; private set; }
        public int DrawCalls { get; private set; }

        public void Begin(Camera camera)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            eye = camera.transform.position;
            screenScale = 1f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (Batch batch in batches) { batch.Count = 0; }
            DrawnInstances = 0;
            DrawCalls = 0;
        }

        public bool IsVisible(Vector3 position, float radius)
        {
            for (int i = 0; i < 6; i++)
            {
                if (planes[i].GetDistanceToPoint(position) < -radius) { return false; }
            }
            return true;
        }

        /// <param name="state">Hit flash (below 0 for a disabled ship), built share, damage.</param>
        /// <param name="aim">World yaw of parts that follow the weapon, in degrees.</param>
        /// <param name="cloak">0 to 1: how much of it is hidden behind a cloak. Only for ships of the player's own side. Below 0 it is grey and dim, for a base out of sight.</param>
        public void Add(Model model, Vector3 position, Quaternion rotation, float scale, Color team, Vector3 state, float aim, float time, float cloak = 0f)
        {
            float radius = model.Radius * scale;
            // Shadows can fall into view from just outside it
            if (!IsVisible(position, radius * 2f)) { return; }

            float height = radius * screenScale * LodBias / Mathf.Max(0.01f, Vector3.Distance(eye, position));
            int lod = 0;
            while (lod < LodHeights.Length && height < LodHeights[lod]) { lod++; }

            Matrix4x4 root = Matrix4x4.TRS(position, rotation, new Vector3(scale, scale, scale));
            var teamVector = new Vector4(team.r, team.g, team.b, 1f);
            var stateVector = new Vector4(state.x, state.y, state.z, cloak);

            foreach (ModelPart part in model.Parts)
            {
                if (part.Lods.Length == 0) { continue; }
                Matrix4x4 matrix = root;
                if (part.Motion == PartMotion.Aim)
                {
                    float yaw = aim - rotation.eulerAngles.y;
                    matrix = root * Matrix4x4.Rotate(Quaternion.Euler(0f, yaw, 0f));
                }
                matrix *= part.Local;
                if (part.Motion == PartMotion.Spin)
                {
                    matrix *= Matrix4x4.Rotate(Quaternion.Euler(0f, time * part.SpinSpeed % 360f, 0f));
                }
                Mesh mesh = part.Lods[Mathf.Min(lod, part.Lods.Length - 1)];
                if (cloak < 1f) { Get(mesh, part.Materials, lod < 3).Add(matrix, teamVector, stateVector); }
                if (state.y < 1f || cloak > 0f) { Get(mesh, HologramsOf(part), false).Add(matrix, teamVector, stateVector); }
            }
            DrawnInstances++;
        }

        private readonly Dictionary<ModelPart, Material[]> outlines = new Dictionary<ModelPart, Material[]>();

        private Material[] HologramsOf(ModelPart part)
        {
            if (outlines.TryGetValue(part, out Material[] list)) { return list; }
            list = new Material[part.Materials.Length];
            for (int i = 0; i < list.Length; i++)
            {
                Material hull = part.Materials[i];
                if (!Holograms.TryGetValue(hull, out list[i]) || list[i] == null)
                {
                    list[i] = new Material(GameAssets.Shader("RTS/Hologram")) { enableInstancing = true, renderQueue = 3000 };
                    if (hull.HasProperty("_BumpMap")) { list[i].SetTexture("_BumpMap", hull.GetTexture("_BumpMap")); }
                    if (hull.HasProperty("_BuildMin")) { list[i].SetFloat("_BuildMin", hull.GetFloat("_BuildMin")); list[i].SetFloat("_BuildMax", hull.GetFloat("_BuildMax")); }
                    Holograms[hull] = list[i];
                }
            }
            outlines.Add(part, list);
            return list;
        }

        private Batch Get(Mesh mesh, Material[] materials, bool shadows)
        {
            (Mesh, Material) key = (mesh, materials.Length > 0 ? materials[0] : null);
            if (!lookup.TryGetValue(key, out Batch batch))
            {
                batch = new Batch { Mesh = mesh, Materials = materials, Shadows = shadows };
                lookup.Add(key, batch);
                batches.Add(batch);
            }
            return batch;
        }

        public void Draw(Bounds world)
        {
            foreach (Batch batch in batches)
            {
                for (int start = 0; start < batch.Count; start += BatchSize)
                {
                    int count = Mathf.Min(BatchSize, batch.Count - start);
                    Array.Copy(batch.Teams, start, teamPage, 0, count);
                    Array.Copy(batch.States, start, statePage, 0, count);
                    block.SetVectorArray(TeamId, teamPage);
                    block.SetVectorArray(StateId, statePage);

                    for (int sub = 0; sub < batch.Mesh.subMeshCount && sub < batch.Materials.Length; sub++)
                    {
                        var settings = new RenderParams(batch.Materials[sub])
                        {
                            worldBounds = world,
                            matProps = block,
                            receiveShadows = true,
                            shadowCastingMode = batch.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off
                        };
                        Graphics.RenderMeshInstanced(settings, batch.Mesh, sub, batch.Matrices, count, start);
                        DrawCalls++;
                    }
                }
            }
        }
    }
}
