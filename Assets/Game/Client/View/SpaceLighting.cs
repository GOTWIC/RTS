using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rts.Client
{
    /// <summary>The look of the battlefield: one hard sun, dim light from the stars, bloom and filmic colours.</summary>
    public static class SpaceLighting
    {
        public static Camera CreateCamera(Transform parent)
        {
            var camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            camera.transform.SetParent(parent, false);
            camera.fieldOfView = 40f;
            camera.nearClipPlane = 2f;
            camera.farClipPlane = 8000f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.dithering = true;
            return camera;
        }

        public static void Apply(Transform parent)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.transform.rotation = Quaternion.Euler(38f, -52f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.955f, 0.89f);
            sun.intensity = 4.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            // Light scattered by the nebula: a cool edge on the side away from the sun
            var rim = new GameObject("Nebula Light").AddComponent<Light>();
            rim.transform.SetParent(parent, false);
            rim.transform.rotation = Quaternion.Euler(24f, 140f, 0f);
            rim.type = LightType.Directional;
            rim.color = new Color(0.45f, 0.62f, 1f);
            rim.intensity = 1.1f;
            rim.shadows = LightShadows.None;

            Material sky = Resources.Load<Material>("SpaceSky");
            RenderSettings.skybox = sky;
            RenderSettings.fog = false;
            // Cool light from above and a faint warm bounce, so shadowed hulls keep their shape
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.40f, 0.50f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.25f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.12f);
            Cubemap reflections = Resources.Load<Cubemap>("SpaceReflections");
            if (reflections != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflections;
                RenderSettings.reflectionIntensity = 1f;
            }

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.transform.SetParent(parent, false);
            volume.isGlobal = true;
            VolumeProfile profile = volume.profile;
            volume.gameObject.AddComponent<OwnedProfile>().Profile = profile;
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.62f);
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var colors = profile.Add<ColorAdjustments>();
            colors.postExposure.Override(0.35f);
            colors.contrast.Override(8f);
            colors.saturation.Override(4f);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);
        }
    }

    /// <summary>Removes the settings made for one volume together with it. Unity would keep them until the scene changes.</summary>
    internal sealed class OwnedProfile : MonoBehaviour
    {
        public VolumeProfile Profile;

        private void OnDestroy()
        {
            if (Profile == null) { return; }
            foreach (VolumeComponent part in Profile.components) { Remove(part); }
            Remove(Profile);
        }

        private static void Remove(Object thing) { if (Application.isPlaying) { Destroy(thing); } else { DestroyImmediate(thing); } }
    }
}
