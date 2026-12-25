using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rts.Client.Ui
{
    /// <summary>
    /// Photographs ships for the selection panel: the same models and light as in the match, far below the map.
    /// Works only when asked, so a picture costs one small render when the selection changes.
    /// </summary>
    internal sealed class PortraitStudio : IDisposable
    {
        private const int Size = 384;
        private static readonly Vector3 Place = new Vector3(0f, -9000f, 0f);
        private static readonly int TeamId = Shader.PropertyToID("_InstanceTeamColor"), StateId = Shader.PropertyToID("_InstanceState"), FogId = Shader.PropertyToID("_RtsFog");

        private readonly ModelSet models;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector4[] teams = new Vector4[1], states = new Vector4[1];
        private readonly Matrix4x4[] one = new Matrix4x4[1];
        private Camera camera;

        public PortraitStudio() { models = Resources.Load<ModelSet>("ModelSet"); }

        public RenderTexture Picture { get; private set; }

        /// <returns>False when there is no model to show.</returns>
        public bool Take(int unitType, int owner, Color team, float damage)
        {
            Model model = models != null ? models.Unit(unitType, owner) : null;
            if (model == null || !model.IsUsable) { return false; }
            if (camera == null) { Build(); }

            float distance = model.Radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.94f;
            camera.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            camera.transform.position = Place - camera.transform.forward * distance;
            camera.nearClipPlane = Mathf.Max(0.1f, distance - model.Radius * 3f);
            camera.farClipPlane = distance + model.Radius * 3f;

            teams[0] = new Vector4(team.r, team.g, team.b, 1f);
            states[0] = new Vector4(0f, 1f, damage, 0f);
            block.SetVectorArray(TeamId, teams);
            block.SetVectorArray(StateId, states);
            Matrix4x4 root = Matrix4x4.TRS(Place, Quaternion.Euler(0f, 142f, 0f), Vector3.one);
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
            return true;
        }

        private void Build()
        {
            Picture = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Portrait", antiAliasing = 4, useMipMap = false };
            camera = new GameObject("Portrait Camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 24f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.13f, 0.17f);
            camera.allowHDR = true;
            camera.targetTexture = Picture;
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
