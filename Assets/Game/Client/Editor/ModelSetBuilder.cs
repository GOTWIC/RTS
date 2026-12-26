using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rts.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Rts.Client.Editor
{
    /// <summary>
    /// Turns prefabs into the meshes and materials the instanced renderer draws: one combined mesh per moving
    /// part, sized for its role, with automatically reduced levels of detail.
    /// </summary>
    public static class ModelSetBuilder
    {
        private const string Output = "Assets/Game/Art/ModelSet";
        private const string AssetPath = "Assets/Game/Resources/ModelSet.asset";
        private const string Prefabs = "Assets/MyAssets/PREFABS/";
        private const string Finished = "Assets/Game/Art/Models/";

        private static readonly int[] ShipBudget = { 60000, 14000, 3500, 700 };
        private static readonly int[] TurretBudget = { 24000, 7000, 1800, 400 };
        private static readonly int[] StationBudget = { 160000, 45000, 11000, 2200 };

        private sealed class Source
        {
            public string Name;
            public string Path;
            /// <summary>Name of our own model in Art/Models. Used as soon as it and its textures exist.</summary>
            public string FinishedName => Name.StartsWith("Turret") ? "Turret_" + Name.Substring(6) : Name.StartsWith("Station") ? "Station_T" + Name.Substring(7) : Name == "Missile" ? null : "Ship_" + Name;
            /// <summary>Longest horizontal side after scaling, in world units.</summary>
            public float Size;
            /// <summary>Above 0: the model is scaled by this instead. Keeps the levels of a structure in proportion.</summary>
            public float Scale;
            /// <summary>Name of the textures, where several models share them.</summary>
            public string Textures;
            public int[] Budget;
            public Color Tint = Color.white;
            /// <summary>Unit whose model is used at another size while there is none of its own.</summary>
            public string StandIn;
            /// <summary>Property of TurretMovement that points at the part that turns.</summary>
            public string AimProperty;
        }

        // Until every role has its own finished model, some share one at another size
        private static readonly Source[] Units =
        {
            new Source { Name = "Scout", Path = Prefabs + "Unit1.prefab", Size = 3.75f, Budget = ShipBudget, Tint = new Color(0.75f, 0.85f, 1f) },
            new Source { Name = "Fighter", Path = Prefabs + "Unit1.prefab", Size = 5.5f, Budget = ShipBudget },
            new Source { Name = "Frigate", Path = Prefabs + "Unit2.prefab", Size = 11f, Budget = ShipBudget },
            new Source { Name = "Artillery", Path = Prefabs + "Unit2.prefab", Size = 10.5f, Budget = ShipBudget, Tint = new Color(1f, 0.82f, 0.7f) },
            new Source { Name = "Conqueror", Path = Prefabs + "Unit3.prefab", Size = 10f, Budget = ShipBudget },
            new Source { Name = "Support", Path = Prefabs + "Unit3.prefab", Size = 6.5f, Budget = ShipBudget, Tint = new Color(0.8f, 1f, 0.9f) },
            new Source { Name = "HeavyFighter", Size = 7.5f, Budget = ShipBudget, StandIn = "Fighter" },
            new Source { Name = "Interceptor", Size = 3.6f, Budget = ShipBudget, StandIn = "Scout" },
            new Source { Name = "Dreadnought", Size = 44f, Budget = ShipBudget, StandIn = "Frigate" },
            new Source { Name = "SuperDreadnought", Size = 48f, Budget = ShipBudget, StandIn = "Artillery" },
            new Source { Name = "Carrier", Size = 50f, Budget = ShipBudget, StandIn = "Conqueror" },
            new Source { Name = "CarrierHeavy", Size = 48.3f, Budget = ShipBudget, StandIn = "Conqueror" },
            new Source { Name = "Wormhole", Size = 13f, Budget = ShipBudget, StandIn = "Support" },
            new Source { Name = "VoidFighter", Size = 6f, Budget = ShipBudget, StandIn = "Fighter" },
            new Source { Name = "VoidArtillery", Size = 12f, Budget = ShipBudget, StandIn = "Artillery" },
            new Source { Name = "VoidDestroyer", Size = 17f, Budget = ShipBudget, StandIn = "Frigate" },
            new Source { Name = "Jammer", Size = 4.6f, Budget = ShipBudget, StandIn = "Scout" },
            new Source { Name = "RadarShip", Size = 4.6f, Budget = ShipBudget, StandIn = "Scout" },
            new Source { Name = "ShieldShip", Size = 8.5f, Budget = ShipBudget, StandIn = "Support" },
            new Source { Name = "Stealth", Size = 8.5f, Budget = ShipBudget, StandIn = "Fighter" }
        };

        private static readonly Source[] Turrets =
        {
            new Source { Name = "TurretMissile", Path = Prefabs + "Turret1.prefab", Size = 7.5f, Budget = TurretBudget, AimProperty = "horizontalModule", Tint = new Color(1f, 0.85f, 0.75f) },
            new Source { Name = "TurretLaser", Path = Prefabs + "Turret1.prefab", Size = 6.5f, Budget = TurretBudget, AimProperty = "horizontalModule" },
            new Source { Name = "TurretFlak", Path = Prefabs + "Turret1.prefab", Size = 5.5f, Budget = TurretBudget, AimProperty = "horizontalModule", Tint = new Color(0.85f, 1f, 0.9f) }
        };

        private static readonly Source[] Stations =
        {
            new Source { Name = "Station1", Path = Prefabs + "Station1.prefab", Size = 54f, Budget = StationBudget },
            new Source { Name = "Station2", Path = Prefabs + "Station3.prefab", Size = 60f, Budget = StationBudget },
            new Source { Name = "Station3", Path = Prefabs + "Station2.prefab", Size = 63f, Budget = StationBudget }
        };

        private static readonly Source Missile = new Source { Name = "Missile", Path = "Assets/MyAssets/ImportedAssets/heatseeker-air-air-missile/source/Heatseeker AA missile/Heatseeker AA missile_FBX.fbx", Size = 2.3f, Budget = new[] { 900, 300 } };

        private static readonly Dictionary<(Material, Color), Material> Converted = new Dictionary<(Material, Color), Material>();

        [MenuItem("RTS/Build Model Set")]
        public static void Run()
        {
            try
            {
                Build();
                if (Application.isBatchMode) { EditorApplication.Exit(0); }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.Log("CI: FAIL model set: " + e.Message);
                if (Application.isBatchMode) { EditorApplication.Exit(1); }
            }
        }

        public static void Build()
        {
            Converted.Clear();
            SkyBuilder.Build();
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            AssetDatabase.Refresh();

            var set = AssetDatabase.LoadAssetAtPath<ModelSet>(AssetPath);
            bool created = set == null;
            if (created) { set = ScriptableObject.CreateInstance<ModelSet>(); }

            set.Units = new ModelVariants[Units.Length];
            for (int i = 0; i < Units.Length; i++) { set.Units[i] = One(Units[i]) ?? StandIn(Units[i], set.Units[Array.FindIndex(Units, u => u.Name == Units[i].StandIn)]); }
            set.Turrets = Turrets.Select(One).ToArray();
            set.Stations = Stations.Select(One).ToArray();
            set.Missiles = One(Missile);
            set.Structures = Structures.Select(Levels).ToArray();
            set.Ring = Deck("Station_Ring", RingScale);
            set.SpecialStations = SpecialStations.Select(name => name == null ? new ModelVariants() : Deck(name, RingScale)).ToArray();
            set.SpecialRings = SpecialStations.Select(name => name == null ? new ModelVariants() : Deck(name + "Ring", RingScale)).ToArray();
            set.Asteroids = AsteroidBuilder.Build(Output);

            if (created) { AssetDatabase.CreateAsset(set, AssetPath); }
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            Debug.Log("CI: PASS model set built");
        }

        // Indexed by structure type. The scale turns the units of the model files into those of the game
        private static readonly (string Name, float Scale)[] Structures =
        {
            ("Struct_Refinery", 2.5f), ("Struct_Reactor", 2.5f), ("Struct_Storage", 2.5f), ("Struct_Shield", 2.5f), ("Struct_Shipyard", 2.5f), ("Struct_Radar", 2.5f)
        };
        private const float RingScale = 2.5f;
        // Indexed by base kind
        private static readonly string[] SpecialStations = { null, "Station_Capital", "Station_Void", "Station_Support" };

        /// <summary>Every level of a structure is a model of its own; they share their textures.</summary>
        private static ModelVariants Levels((string Name, float Scale) structure)
        {
            var levels = new List<Model>();
            for (int level = 1; File.Exists($"{Finished}{structure.Name}_L{level}.fbx"); level++)
            {
                levels.Add(Import(new Source { Name = structure.Name, Size = 14f, Scale = structure.Scale, Textures = structure.Name }, $"{Finished}{structure.Name}_L{level}.fbx"));
            }
            if (levels.Count == 0) { Debug.LogWarning("no model for " + structure.Name); }
            return new ModelVariants { Designs = levels.ToArray() };
        }

        private static ModelVariants Deck(string name, float scale)
        {
            string path = Finished + name + ".fbx";
            if (!File.Exists(path)) { Debug.LogWarning("no model for " + name); return new ModelVariants(); }
            return new ModelVariants { Designs = new[] { Import(new Source { Name = name, Size = 110f, Scale = scale }, path) } };
        }

        /// <summary>The model of another ship at the size this one will have.</summary>
        private static ModelVariants StandIn(Source source, ModelVariants other)
        {
            Debug.LogWarning("no model for " + source.Name);
            return new ModelVariants
            {
                Designs = other.Designs.Select(m =>
                {
                    float longest = m.Parts.Max(p => Mathf.Max(p.Lods[0].bounds.size.x, p.Lods[0].bounds.size.z)), scale = source.Size / longest;
                    Vector3[] Scaled(Vector3[] points) => points.Select(p => p * scale).ToArray();
                    return new Model
                    {
                        Name = source.Name, Radius = m.Radius * scale, Muzzles = Scaled(m.Muzzles), Engines = Scaled(m.Engines), Grips = Scaled(m.Grips),
                        Parts = m.Parts.Select(p => new ModelPart { Name = p.Name, Motion = p.Motion, SpinSpeed = p.SpinSpeed, Local = Matrix4x4.Scale(Vector3.one * scale) * p.Local, Lods = p.Lods, Materials = p.Materials }).ToArray()
                    };
                }).ToArray()
            };
        }

        /// <summary>Our own finished designs replace the placeholder. Several of them alternate between the players.</summary>
        private static ModelVariants One(Source source)
        {
            var designs = new List<Model>();
            foreach (string suffix in new[] { "", "_B", "_C", "_D" })
            {
                string path = $"{Finished}{source.FinishedName}{suffix}.fbx";
                if (source.FinishedName != null && File.Exists(path) && File.Exists(path.Replace(".fbx", "_Mask.png"))) { designs.Add(Import(source, path)); }
            }
            if (designs.Count == 0 && source.StandIn != null) { return null; }
            if (designs.Count == 0) { designs.Add(Convert(source)); }
            return new ModelVariants { Designs = designs.ToArray() };
        }

        /// <summary>
        /// A model from Tools/Blender: meshes named _LOD0 and up, points named Muzzle and Engine, one set of textures.
        /// Turrets have their turning part below an object called Head.
        /// </summary>
        private static Model Import(Source source, string path)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject instance = Object.Instantiate(root);
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                MeshFilter[] meshes = instance.GetComponentsInChildren<MeshFilter>();
                // Turrets have a Head that aims, radars a part called Spin that goes round by itself
                Transform head = instance.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Head" || t.name == "Spin");
                bool spins = head != null && head.name == "Spin";
                Bounds bounds = default;
                foreach (MeshFilter m in meshes.Where(m => m.name.EndsWith("_LOD0")))
                {
                    Bounds b = m.GetComponent<MeshRenderer>().bounds;
                    if (bounds.size == Vector3.zero) { bounds = b; } else { bounds.Encapsulate(b); }
                }
                float scale = source.Scale > 0f ? source.Scale : source.Size / Mathf.Max(bounds.size.x, bounds.size.z);
                Vector3 origin = head != null && source.Scale <= 0f ? new Vector3(head.position.x, 0f, head.position.z) : Vector3.zero;
                Matrix4x4 toModel = Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(-origin);
                Material material = FinishedMaterial(source, name, source.Textures ?? name, bounds.min.y * scale, bounds.max.y * scale);

                var parts = new List<ModelPart>();
                foreach (bool aims in new[] { false, true })
                {
                    var lods = new List<Mesh>();
                    for (int level = 0; level < 6; level++)
                    {
                        CombineInstance[] pieces = meshes.Where(m => m.name.EndsWith("_LOD" + level) && (head != null && m.transform.IsChildOf(head)) == aims)
                            .Select(m => new CombineInstance { mesh = m.sharedMesh, transform = (aims && spins ? Matrix4x4.Translate(-toModel.MultiplyPoint3x4(head.position)) : Matrix4x4.identity) * toModel * m.transform.localToWorldMatrix }).ToArray();
                        if (pieces.Length == 0) { continue; }
                        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = $"{name}_{(aims ? "Head" : "Body")}_LOD{lods.Count}" };
                        mesh.CombineMeshes(pieces, true, true);
                        MeshUtility.Optimize(mesh);
                        lods.Add(Save(mesh, $"{Output}/{mesh.name}.asset"));
                    }
                    if (lods.Count > 0) { parts.Add(new ModelPart { Name = aims ? "Head" : "Body", Motion = !aims ? PartMotion.Fixed : spins ? PartMotion.Spin : PartMotion.Aim, SpinSpeed = 26f, Local = aims && spins ? Matrix4x4.Translate(toModel.MultiplyPoint3x4(head.position)) : Matrix4x4.identity, Lods = lods.ToArray(), Materials = new[] { material } }); }
                }
                Vector3[] Points(string kind) => instance.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(kind)).OrderBy(t => t.name).Select(t => toModel.MultiplyPoint3x4(t.position)).ToArray();
                Vector3[] muzzles = Points("Muzzle"), engines = Points("Engine"), grips = Points("Grip");
                Debug.Log($"CI: finished model {name}: {string.Join(", ", parts.Select(p => p.Name + " " + string.Join("/", p.Lods.Select(Triangles)) + " tris"))}, {muzzles.Length} muzzles, {engines.Length} engines");
                return new Model
                {
                    Name = name, Parts = parts.ToArray(), Radius = Mathf.Max(bounds.extents.magnitude, new Vector3(bounds.center.x, 0f, bounds.center.z).magnitude) * scale,
                    Muzzles = muzzles.Length > 0 ? muzzles : new[] { new Vector3(0f, 0f, source.Size * 0.45f) }, Engines = engines, Grips = grips,
                    Bays = Points("Bay"), Smoke = Points("Smoke"), Weld = Points("Weld"), Core = Points("Core")
                };
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static Material FinishedMaterial(Source source, string name, string textures, float lowest, float highest)
        {
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Finished}{textures}_{kind}.png");
            var material = new Material(Shader.Find("RTS/Hull")) { enableInstancing = true, name = name };
            material.SetTexture("_BaseMap", Map("BaseColor"));
            material.SetTexture("_BumpMap", Map("Normal"));
            material.SetTexture("_MaskMap", Map("Mask"));
            Texture2D glow = Map("Emission");
            if (glow != null) { material.SetTexture("_EmissionMap", glow); material.SetColor("_EmissionColor", Color.white * 2.5f); }
            material.SetFloat("_DamageScale", Mathf.Clamp(14f / source.Size, 0.25f, 1.5f));
            material.SetFloat("_BuildMin", lowest);
            material.SetFloat("_BuildMax", highest);
            string path = $"{Output}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null) { AssetDatabase.CreateAsset(material, path); return material; }
            EditorUtility.CopySerialized(material, existing);
            Object.DestroyImmediate(material);
            return existing;
        }

        private static Model Convert(Source source)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source.Path);
            if (prefab == null) { throw new FileNotFoundException(source.Path); }
            GameObject instance = Object.Instantiate(prefab);
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                FreezeSkinned(instance);
                Transform aim = FindAim(instance, source.AimProperty);
                List<MeshRenderer> renderers = instance.GetComponentsInChildren<MeshRenderer>().Where(IsHull).ToList();
                if (renderers.Count == 0) { throw new InvalidOperationException(source.Name + " has nothing to draw"); }

                Bounds bounds = renderers[0].bounds;
                foreach (MeshRenderer r in renderers) { bounds.Encapsulate(r.bounds); }
                float scale = source.Size / Mathf.Max(bounds.size.x, bounds.size.z);
                // Turrets turn around their pivot and stand on the ground; everything else is centred
                Vector3 pivot = aim != null ? new Vector3(aim.position.x, bounds.min.y, aim.position.z) : bounds.center;
                Matrix4x4 toModel = Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(-pivot);

                var parts = new List<ModelPart>();
                List<MeshRenderer> aiming = renderers.Where(r => aim != null && r.transform.IsChildOf(aim)).ToList();
                AddPart(parts, source, "Body", PartMotion.Fixed, renderers.Except(aiming).ToList(), toModel, bounds, scale);
                AddPart(parts, source, "Head", PartMotion.Aim, aiming, toModel, bounds, scale);

                float height = bounds.size.y * scale;
                var model = new Model
                {
                    Name = source.Name,
                    Parts = parts.ToArray(),
                    Radius = bounds.extents.magnitude * scale,
                    Muzzles = new[] { new Vector3(0f, aim != null ? height * 0.6f : 0f, source.Size * (aim != null ? 0.55f : 0.45f)) },
                    Engines = new[] { new Vector3(0f, 0f, -source.Size * 0.48f) }
                };
                Debug.Log($"CI: model {source.Name}: {string.Join(", ", parts.Select(p => p.Name + " " + string.Join("/", p.Lods.Select(Triangles)) + " tris, " + p.Materials.Length + " materials"))}");
                return model;
            }
            finally { Object.DestroyImmediate(instance); }
        }

        /// <summary>Models from character tools come with bones. Only their pose at rest matters here.</summary>
        private static void FreezeSkinned(GameObject instance)
        {
            foreach (SkinnedMeshRenderer skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh { name = skinned.sharedMesh.name };
                skinned.BakeMesh(mesh, true);
                var still = new GameObject(skinned.name);
                still.transform.SetParent(skinned.transform, false);
                still.AddComponent<MeshFilter>().sharedMesh = mesh;
                still.AddComponent<MeshRenderer>().sharedMaterials = skinned.sharedMaterials;
            }
        }

        private static Transform FindAim(GameObject instance, string property)
        {
            if (property == null) { return null; }
            foreach (MonoBehaviour script in instance.GetComponentsInChildren<MonoBehaviour>())
            {
                if (script == null) { continue; }
                SerializedProperty found = new SerializedObject(script).FindProperty(property);
                if (found != null && found.propertyType == SerializedPropertyType.ObjectReference) { return found.objectReferenceValue as Transform; }
            }
            throw new InvalidOperationException($"{instance.name} has no {property}");
        }

        private static bool IsHull(MeshRenderer r)
        {
            string name = r.name.ToLowerInvariant();
            if (name.Contains("radar") || name.Contains("bounds") || name.Contains("minimap") || name.Contains("select")) { return false; }
            Transform t = r.transform;
            while (t != null)
            {
                if (t.name.Contains("Radar") || t.name.Contains("Minimap") || t.name.Contains("Selected")) { return false; }
                t = t.parent;
            }
            var filter = r.GetComponent<MeshFilter>();
            return r.enabled && filter != null && filter.sharedMesh != null && r.gameObject.layer != 5 && r.gameObject.layer != 12;
        }

        private static int Triangles(Mesh mesh)
        {
            long count = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) { count += mesh.GetIndexCount(i) / 3; }
            return (int)count;
        }

        private static void AddPart(List<ModelPart> parts, Source source, string name, PartMotion motion,
            List<MeshRenderer> renderers, Matrix4x4 toModel, Bounds bounds, float scale)
        {
            if (renderers.Count == 0) { return; }

            // One submesh per material keeps the number of draw calls at the number of materials
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (MeshRenderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Material[] materials = r.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount && materials.Length > 0; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles || mesh.GetIndexCount(sub) == 0) { continue; }
                    Material material = materials[Mathf.Min(sub, materials.Length - 1)];
                    if (material == null) { continue; }
                    if (!byMaterial.TryGetValue(material, out List<CombineInstance> list)) { byMaterial[material] = list = new List<CombineInstance>(); }
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = toModel * r.localToWorldMatrix });
                }
            }

            // Reducing millions of triangles takes minutes, so only do it once per source and size
            string label = source.Name + "_" + name;
            Material[] converted = byMaterial.Keys.Select(m => ConvertMaterial(m, source, bounds.size.y * scale)).ToArray();
            string stamp = $"{AssetDatabase.GetAssetDependencyHash(source.Path)}_{source.Size}_{string.Join("-", source.Budget)}_v1";
            Mesh[] cached = Cached(label, stamp);
            if (cached != null)
            {
                parts.Add(new ModelPart { Name = name, Motion = motion, Materials = converted, Lods = cached });
                return;
            }

            var merged = new List<CombineInstance>();
            foreach (KeyValuePair<Material, List<CombineInstance>> pair in byMaterial)
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                merged.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.identity });
            }
            var combined = new Mesh { indexFormat = IndexFormat.UInt32 };
            combined.CombineMeshes(merged.ToArray(), false, false);
            foreach (CombineInstance c in merged) { Object.DestroyImmediate(c.mesh); }
            if (!combined.HasVertexAttribute(VertexAttribute.Normal)) { combined.RecalculateNormals(); }
            if (!combined.HasVertexAttribute(VertexAttribute.Tangent)) { combined.RecalculateTangents(); }

            parts.Add(new ModelPart
            {
                Name = name,
                Motion = motion,
                Materials = converted,
                Lods = MakeLods(combined, source.Budget, label)
            });
            Object.DestroyImmediate(combined);
            Stamp(label, stamp);
        }

        private static Mesh[] Cached(string label, string stamp)
        {
            AssetImporter importer = AssetImporter.GetAtPath($"{Output}/{label}_LOD0.asset");
            if (importer == null || importer.userData != stamp) { return null; }
            var lods = new List<Mesh>();
            for (int i = 0; i < 8; i++)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{Output}/{label}_LOD{i}.asset");
                if (mesh != null) { lods.Add(mesh); }
            }
            return lods.ToArray();
        }

        private static void Stamp(string label, string stamp)
        {
            AssetDatabase.SaveAssets();
            AssetImporter importer = AssetImporter.GetAtPath($"{Output}/{label}_LOD0.asset");
            importer.userData = stamp;
            importer.SaveAndReimport();
        }

        /// <summary>Reduces the mesh step by step and saves the most detailed step within each budget.</summary>
        private static Mesh[] MakeLods(Mesh mesh, int[] budgets, string name)
        {
            MeshLodUtility.GenerateMeshLods(mesh, -1);
            int levels = mesh.lodCount;
            var sizes = new long[levels];
            for (int level = 0; level < levels; level++)
            {
                for (int sub = 0; sub < mesh.subMeshCount; sub++) { sizes[level] += mesh.GetIndices(sub, Mathf.Min(level, levels - 1), true).Length / 3; }
            }

            var result = new List<Mesh>();
            int last = -1;
            foreach (int budget in budgets)
            {
                int level = Array.FindIndex(sizes, s => s <= budget);
                if (level < 0) { level = levels - 1; }
                if (level == last) { continue; }
                last = level;
                Mesh lod = Extract(mesh, level);
                lod.name = name + "_LOD" + result.Count;
                result.Add(Save(lod, $"{Output}/{lod.name}.asset"));
            }
            return result.ToArray();
        }

        /// <summary>Copies one level into its own mesh with only the vertices it uses.</summary>
        private static Mesh Extract(Mesh source, int level)
        {
            Vector3[] positions = source.vertices, normals = source.normals;
            Vector4[] tangents = source.tangents;
            Vector2[] uvs = source.uv;
            bool hasUv = uvs.Length == positions.Length;
            var map = new int[positions.Length];
            Array.Fill(map, -1);
            var p = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>(); var u = new List<Vector2>();
            var subs = new List<int[]>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                int[] indices = source.GetIndices(sub, level, true);
                for (int i = 0; i < indices.Length; i++)
                {
                    int old = indices[i];
                    if (map[old] < 0)
                    {
                        map[old] = p.Count;
                        p.Add(positions[old]); n.Add(normals[old]); t.Add(tangents[old]); u.Add(hasUv ? uvs[old] : Vector2.zero);
                    }
                    indices[i] = map[old];
                }
                subs.Add(indices);
            }

            var mesh = new Mesh { indexFormat = p.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetTangents(t); mesh.SetUVs(0, u);
            mesh.subMeshCount = subs.Count;
            for (int sub = 0; sub < subs.Count; sub++) { mesh.SetTriangles(subs[sub], sub, false); }
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            return mesh;
        }

        internal static Mesh Save(Mesh mesh, string path)
        {
            // Overwrite in place, so references from other assets survive a rebuild
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        private static Material ConvertMaterial(Material original, Source source, float height)
        {
            if (Converted.TryGetValue((original, source.Tint), out Material done)) { return done; }

            bool transparent = original.renderQueue >= (int)RenderQueue.Transparent;
            Material result;
            if (transparent)
            {
                // Glass keeps its own shader
                result = new Material(original) { enableInstancing = true };
            }
            else
            {
                result = new Material(Shader.Find("RTS/Hull")) { enableInstancing = true };
                CopyTexture(original, result, "_BaseMap");
                CopyTexture(original, result, "_BumpMap");
                CopyTexture(original, result, "_EmissionMap");
                bool metal = CopyTexture(original, result, "_MetallicGlossMap");
                CopyTexture(original, result, "_OcclusionMap");
                Color color = original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.white;
                result.SetColor("_BaseColor", color * source.Tint);
                result.SetFloat("_SeparateMaps", 1f);
                result.EnableKeyword("_SEPARATE_MAPS");
                float smoothness = Get(original, "_Smoothness", 0.4f);
                // Perfectly matte surfaces look like cardboard under a hard sun
                result.SetFloat("_Smoothness", Mathf.Max(0.35f, smoothness));
                result.SetFloat("_Metallic", metal ? 1f : Mathf.Max(0.3f, Get(original, "_Metallic", 0f)));
                result.SetFloat("_BumpScale", Get(original, "_BumpScale", 1f));
                result.SetFloat("_Cull", Get(original, "_Cull", 2f));
                bool glows = original.IsKeywordEnabled("_EMISSION") && original.HasProperty("_EmissionColor");
                result.SetColor("_EmissionColor", glows ? original.GetColor("_EmissionColor") : Color.black);
                // The pattern grows with the model, so a station shows patches instead of speckles
                result.SetFloat("_DamageScale", Mathf.Clamp(14f / source.Size, 0.25f, 1.5f));
                result.SetFloat("_BuildMin", -height);
                result.SetFloat("_BuildMax", height);
            }

            string safe = new string(original.name.Select(c => char.IsLetterOrDigit(c) && c < 128 ? c : '_').ToArray());
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original));
            string path = $"{Output}/{source.Name}_{safe}_{(guid.Length >= 6 ? guid.Substring(0, 6) : "0")}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                result.name = existing.name;
                EditorUtility.CopySerialized(result, existing);
                Object.DestroyImmediate(result);
                result = existing;
            }
            else { AssetDatabase.CreateAsset(result, path); }
            Converted[(original, source.Tint)] = result;
            return result;
        }

        private static bool CopyTexture(Material from, Material to, string property)
        {
            if (!from.HasProperty(property) || !to.HasProperty(property)) { return false; }
            Texture texture = from.GetTexture(property);
            if (texture == null) { return false; }
            to.SetTexture(property, texture);
            if (property == "_BaseMap")
            {
                to.SetTextureScale(property, from.GetTextureScale(property));
                to.SetTextureOffset(property, from.GetTextureOffset(property));
            }
            return true;
        }

        private static float Get(Material material, string property, float fallback) =>
            material.HasProperty(property) ? material.GetFloat(property) : fallback;
    }
}
