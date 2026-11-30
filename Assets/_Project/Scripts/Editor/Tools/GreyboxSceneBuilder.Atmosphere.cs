using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Clima visual das cenas jogaveis, barato para celular: sol de fim de tarde com sombra suave, luz ambiente em
    /// tres cores (sem sondas), neblina linear (profundidade e esconde o fim do mapa) e um Volume global com cor
    /// pos-apocaliptica (dessaturado, contraste, vinheta). O pos fica desligado no perfil Baixo (CameraQuality).
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string VolumeProfilePath = "Assets/_Project/Art/PostFX/DR_Volume.asset";

        private static void SetupAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.47f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.55f, 0.57f, 0.55f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 95f;

            var sun = Object.FindFirstObjectByType<Light>();
            if (sun == null) sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.76f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor; // sem skybox (a camera olha para baixo; poupa a GPU)
                cam.backgroundColor = RenderSettings.fogColor;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                if (cam.GetComponent<DeadRoute.CameraRig.CameraQuality>() == null) cam.gameObject.AddComponent<DeadRoute.CameraRig.CameraQuality>();
            }

            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = PostProfile();
        }

        private static VolumeProfile PostProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) return profile;
            ProjectSetup.EnsureFolder("Assets/_Project/Art/PostFX");
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-18f);
            color.contrast.Override(12f);
            color.postExposure.Override(0.1f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }
    }
}
