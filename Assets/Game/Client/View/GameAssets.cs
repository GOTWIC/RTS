using System;
using UnityEngine;

namespace Rts.Client
{
    /// <summary>Shaders and textures that code needs by name. As an asset in Resources, it also keeps them in builds.</summary>
    public sealed class GameAssets : ScriptableObject
    {
        public Shader[] Shaders = Array.Empty<Shader>();
        public Texture3D EffectNoise;
        public Texture2D PlanetJupiter, PlanetMars, PlanetMoon, PlanetMoonRelief;

        private static GameAssets instance;

        public static GameAssets Get()
        {
            if (instance == null) { instance = Resources.Load<GameAssets>("GameAssets"); }
            if (instance == null) { throw new InvalidOperationException("Resources/GameAssets is missing. Run the menu RTS/Build Game Assets."); }
            return instance;
        }

        public static Shader Shader(string name)
        {
            foreach (Shader shader in Get().Shaders)
            {
                if (shader != null && shader.name == name) { return shader; }
            }
            throw new InvalidOperationException($"Shader {name} is not listed in GameAssets");
        }
    }
}
