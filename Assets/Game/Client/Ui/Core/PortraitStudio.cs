using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rts.Client.Ui
{
    /// <summary>
    /// Photographs ships, turrets and structures for the interface: the same models and light as in the match, far below the map.
    /// Works only when asked, so a picture costs one small render when the selection changes.
    /// </summary>
    internal sealed class PortraitStudio : IDisposable
    {
        private const int Large = 384;
        private static readonly Vector3 Place = new Vector3(0f, -9000f, 0f);
        private static readonly int TeamId = Shader.PropertyToID("_InstanceTeamColor"), StateId = Shader.PropertyToID("_InstanceState"), FogId = Shader.PropertyToID("_RtsFog");

        private readonly ModelSet models;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector4[] teams = new Vector4[1], states = new Vector4[1];
        private readonly Matrix4x4[] one = new Matrix4x4[1];
        private Camera camera;

        public PortraitStudio() { models = Resources.Load<ModelSet>("ModelSet"); }

        public ModelSet Models => models;
        public RenderTexture Picture { get; private set; }

        public static RenderTexture CreatePicture(int size) =>
            new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Portrait", antiAliasing = 4, useMipMap = false };

        /// <returns>False when there is no model to show.</returns>
        public bool Take(int unitType, int owner, Color team, float damage)
        {
            Model model = models != null ? models.Unit(unitType, owner) : null;
            if (model == null || !model.IsUsable) { return false; }
            if (Picture == null) { Picture = CreatePicture(Large); }
            Take(model, team, damage, Picture);
            return true;
        }

        public void Take(Model model, Color team, float damage, RenderTexture into)
        {
            if (camera == null) { Build(); }
            camera.targetTexture = into;
            Matrix4x4 root = Matrix4x4.TRS(Place, Quaternion.Euler(0f, 142f, 0f), Vector3.one);
            // Turrets and structures stand on their origin, so aim at the middle of what there is to see
            var box = new Bounds(Place, Vector3.zero);
            bool any = false;
            foreach (ModelPart part in model.Parts)
            {
                if (part.Lods.Length == 0) { continue; }
                Bounds mesh = part.Lods[0].bounds;
                Matrix4x4 place = root * part.Local;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = place.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                    if (any) { box.Encapsulate(corner); } else { box = new Bounds(corner, Vector3.zero); any = true; }
                }
            }
            float radius = Mathf.Max(0.1f, Mathf.Min(model.Radius, box.extents.magnitude) * 0.94f);
            float distance = radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            camera.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            camera.transform.position = box.center - camera.transform.forward * distance;
            camera.nearClipPlane = Mathf.Max(0.1f, distance - radius * 3f);
            camera.farClipPlane = distance + radius * 3f;

            teams[0] = new Vector4(team.r, team.g, team.b, 1f);
            states[0] = new Vector4(0f, 1f, damage, 0f);
            block.SetVectorArray(TeamId, teams);
            block.SetVectorArray(StateId, states);
            foreach (ModelPart part in model.Parts)
            {
                if (part.Lods.Length == 0) { continue; }
                Mesh mesh = part.Lods[0];
                for (int sub = 0; sub < mesh.subMeshCount && sub < part.Materials.Length; sub++)
                {
                    var settings = new RenderParams(part.Materials[sub])
                    {
                        camera = camera, matProps = block, receiveShadows = false, shadowCastingMode = ShadowCastingMode.Off,
                        worldBounds = new Bounds(Place, Vector3.one * model.Radius * 4f)
                    };
                    // Instanced like in the match: that is where the shader takes colour and damage from
                    one[0] = root * part.Local;
                    Graphics.RenderMeshInstanced(settings, mesh, sub, one);
                }
            }
            // The fog of war belongs to the map, not to the studio
            Vector4 fog = Shader.GetGlobalVector(FogId);
            Shader.SetGlobalVector(FogId, Vector4.zero);
            camera.Render();
            Shader.SetGlobalVector(FogId, fog);
        }

        private void Build()
        {
            camera = new GameObject("Portrait Camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 24f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.13f, 0.17f);
            camera.allowHDR = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        public void Dispose()
        {
            if (camera != null) { UnityEngine.Object.Destroy(camera.gameObject); }
            if (Picture != null) { Picture.Release(); UnityEngine.Object.Destroy(Picture); }
            camera = null;
            Picture = null;
        }
    }
}
