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
        /// <summary>Where craft leave a carrier. Empty for all other models.</summary>
        public Vector3[] Bays = Array.Empty<Vector3>();
        /// <summary>Chimneys, the tips of welding arms, and glowing cores of structures. Empty where there are none.</summary>
        public Vector3[] Smoke = Array.Empty<Vector3>(), Weld = Array.Empty<Vector3>(), Core = Array.Empty<Vector3>();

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
        [Tooltip("Indexed by base kind. Empty where the stations above are used")] public ModelVariants[] SpecialStations = Array.Empty<ModelVariants>();
        [Tooltip("Indexed by base kind. Empty where the station has its own deck")] public ModelVariants[] SpecialRings = Array.Empty<ModelVariants>();
        [Tooltip("Indexed by structure type; its designs are the levels")] public ModelVariants[] Structures = Array.Empty<ModelVariants>();
        [Tooltip("The deck around every station that turrets and structures stand on")] public ModelVariants Ring = new ModelVariants();
        public ModelVariants Asteroids = new ModelVariants();
        public ModelVariants Missiles = new ModelVariants();

        public Model Unit(int type, int owner) => Pick(Units, type, owner);
        public Model Turret(TurretType type, int owner) => Pick(Turrets, (int)type, owner);
        public Model Station(int tier, int owner) => Pick(Stations, Mathf.Clamp(tier - 1, 0, Mathf.Max(0, Stations.Length - 1)), owner);

        /// <summary>The middle of a base. Special ones have their own.</summary>
        public Model Station(BaseKind kind, int tier, int owner) => Pick(SpecialStations, (int)kind, owner) ?? Station(tier, owner);

        /// <summary>The deck with the turret places. Null where it is part of the station.</summary>
        public Model RingOf(BaseKind kind, int owner) =>
            Pick(SpecialRings, (int)kind, owner) ?? (kind == BaseKind.Standard || Pick(SpecialStations, (int)kind, owner) == null ? Ring.For(owner) : null);

        /// <param name="level">1-based. Null when the structure is not built.</param>
        public Model Structure(StructureType type, int level)
        {
            if (level <= 0 || (int)type >= Structures.Length || Structures[(int)type].Designs.Length == 0) { return null; }
            Model[] levels = Structures[(int)type].Designs;
            return levels[Mathf.Min(level, levels.Length) - 1];
        }

        private static Model Pick(ModelVariants[] list, int index, int owner) =>
            index >= 0 && index < list.Length ? list[index].For(owner) : null;
    }
}
