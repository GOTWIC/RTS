using System;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client
{
    public enum PartMotion : byte
    {
        Fixed,
        /// <summary>Turns with the weapon: turret heads.</summary>
        Aim,
        /// <summary>Spins slowly by itself: station rings, radar dishes.</summary>
        Spin
    }

    /// <summary>One mesh of a model at every level of detail.</summary>
    [Serializable]
    public sealed class ModelPart
    {
        public string Name;
        public PartMotion Motion;
        /// <summary>Degrees per second for Spin.</summary>
        public float SpinSpeed;
        public Matrix4x4 Local = Matrix4x4.identity;
        /// <summary>Most detailed first.</summary>
        public Mesh[] Lods = Array.Empty<Mesh>();
        /// <summary>One per submesh.</summary>
        public Material[] Materials = Array.Empty<Material>();
    }

    [Serializable]
    public sealed class Model
    {
        public string Name;
        public ModelPart[] Parts = Array.Empty<ModelPart>();
        /// <summary>Around the origin, in world units.</summary>
        public float Radius = 5f;
        public Vector3[] Muzzles = Array.Empty<Vector3>();
        /// <summary>Tips of the arms that hold a station during a capture. Left first, empty for most models.</summary>
        public Vector3[] Grips = Array.Empty<Vector3>();
        public Vector3[] Engines = Array.Empty<Vector3>();

        public bool IsUsable => Parts.Length > 0;
    }

    [Serializable]
    public sealed class ModelVariants
    {
        /// <summary>Several designs for the same role. Each player gets one of them.</summary>
        public Model[] Designs = Array.Empty<Model>();

        public Model For(int owner) => Designs.Length == 0 ? null : Designs[(int)((uint)owner % (uint)Designs.Length)];
    }

    /// <summary>
    /// Every model in the game, flattened from prefabs into meshes and materials for instanced drawing.
    /// Built by the menu RTS/Build Model Set; never edited by hand.
    /// </summary>
    public sealed class ModelSet : ScriptableObject
    {
        [Tooltip("Indexed by unit type")] public ModelVariants[] Units = Array.Empty<ModelVariants>();
        [Tooltip("Indexed by turret type")] public ModelVariants[] Turrets = Array.Empty<ModelVariants>();
        [Tooltip("Indexed by base tier, tier 1 first")] public ModelVariants[] Stations = Array.Empty<ModelVariants>();
        public ModelVariants Asteroids = new ModelVariants();
        public ModelVariants Missiles = new ModelVariants();

        public Model Unit(int type, int owner) => Pick(Units, type, owner);
        public Model Turret(TurretType type, int owner) => Pick(Turrets, (int)type, owner);
        public Model Station(int tier, int owner) => Pick(Stations, Mathf.Clamp(tier - 1, 0, Mathf.Max(0, Stations.Length - 1)), owner);

        private static Model Pick(ModelVariants[] list, int index, int owner) =>
            index >= 0 && index < list.Length ? list[index].For(owner) : null;
    }
}
