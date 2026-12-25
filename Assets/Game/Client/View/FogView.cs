using System;
using Rts.Session;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>
    /// What the player's side sees. Worked out from its own units and bases with the same rule as the server, only
    /// for display: the server never sends what it hides.
    /// </summary>
    public sealed class FogView : IDisposable
    {
        private const float Interval = 0.2f;
        private static readonly int TextureId = Shader.PropertyToID("_RtsFogTexture"), ParametersId = Shader.PropertyToID("_RtsFog");

        private readonly ClientGame game;
        private readonly GameData data;
        private readonly float half, cell;
        private readonly int width;
        private readonly bool[] visible, explored;
        private readonly float[] shownVisible, shownExplored;
        private readonly Color32[] pixels;
        private readonly Texture2D texture;
        private float timer;

        public Texture Texture => texture;

        public FogView(ClientGame game, GameData data)
        {
            this.game = game;
            this.data = data;
            half = game.MapHalfSize;
            cell = Mathf.Max(new WorldConfig().VisionCellSize, half * 2f / 1024f);
            width = Mathf.CeilToInt(half * 2f / cell);
            visible = new bool[width * width];
            explored = new bool[visible.Length];
            shownVisible = new float[visible.Length];
            shownExplored = new float[visible.Length];
            pixels = new Color32[visible.Length];
            texture = new Texture2D(width, width, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Fog" };
            Shader.SetGlobalTexture(TextureId, texture);
            Shader.SetGlobalVector(ParametersId, new Vector4(1f / (half * 2f), 0f, 0f, 1f));
        }

        public FogState At(Vector3 position)
        {
            int x = Mathf.FloorToInt((position.x + half) / cell), z = Mathf.FloorToInt((position.z + half) / cell);
            if (x < 0 || z < 0 || x >= width || z >= width) { return FogState.Unexplored; }
            int i = z * width + x;
            return visible[i] ? FogState.Visible : explored[i] ? FogState.Explored : FogState.Unexplored;
        }

        public void Update(float deltaTime, UnitTracker units)
        {
            timer -= deltaTime;
            if (timer <= 0f)
            {
                timer = Interval;
                Compute(units);
            }
            // Edges move in steps of a cell; fading hides that
            float step = Mathf.Clamp01(deltaTime * 5f);
            for (int i = 0; i < pixels.Length; i++)
            {
                shownVisible[i] += ((visible[i] ? 1f : 0f) - shownVisible[i]) * step;
                shownExplored[i] += ((explored[i] ? 1f : 0f) - shownExplored[i]) * step;
                pixels[i] = new Color32((byte)(shownVisible[i] * 255f), (byte)(shownExplored[i] * 255f), 0, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        private void Compute(UnitTracker units)
        {
            if (game.IsSpectating)
            {
                Array.Fill(visible, true);
                Array.Fill(explored, true);
                return;
            }
            Array.Clear(visible, 0, visible.Length);
            foreach (UnitView unit in units.Units)
            {
                if (unit.Type < data.Units.Length && game.AreAllied(unit.Owner, game.Faction)) { Reveal(unit.Position.x, unit.Position.z, data.Units[unit.Type].Vision, visible); }
            }
            foreach (BaseView view in game.Bases)
            {
                BaseInfo info = view.Info;
                if (!info.IsExplored) { continue; }
                if (info.Owner != 0 && game.AreAllied(info.Owner, game.Faction))
                {
                    Reveal(info.Position.X, info.Position.Z, data.BaseTiers[Mathf.Clamp(info.Tier - 1, 0, data.BaseTiers.Length - 1)].Vision, visible);
                }
                // After reconnecting, only the bases tell what was explored before
                else { Reveal(info.Position.X, info.Position.Z, 120f, explored); }
            }
            for (int i = 0; i < visible.Length; i++) { explored[i] |= visible[i]; }
        }

        private void Reveal(float x, float z, float radius, bool[] target)
        {
            radius += cell * 0.5f;
            float fx = (x + half) / cell, fz = (z + half) / cell, r = radius / cell;
            int z0 = Mathf.Max(0, Mathf.CeilToInt(fz - r - 0.5f)), z1 = Mathf.Min(width - 1, Mathf.FloorToInt(fz + r - 0.5f));
            for (int row = z0; row <= z1; row++)
            {
                float dz = row + 0.5f - fz;
                float reach = Mathf.Sqrt(Mathf.Max(0f, r * r - dz * dz));
                int x0 = Mathf.Max(0, Mathf.CeilToInt(fx - reach - 0.5f)), x1 = Mathf.Min(width - 1, Mathf.FloorToInt(fx + reach - 0.5f));
                for (int column = x0; column <= x1; column++) { target[row * width + column] = true; }
            }
        }

        public void Dispose()
        {
            Shader.SetGlobalVector(ParametersId, Vector4.zero);
            UnityEngine.Object.Destroy(texture);
        }
    }
}
