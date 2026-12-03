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
            // Anoitecer (pedido do Fabricio: "mais dark"): ceu azul escuro, chao quase sem luz refletida, neblina fria.
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.36f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.22f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.09f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.17f, 0.19f, 0.24f);
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 62f;

            var sun = Object.FindFirstObjectByType<Light>();
            if (sun == null) sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.74f, 0.58f); // ultimo sol, fraco e quente; o resto é azul do crepusculo
            sun.intensity = 0.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(24f, -62f, 0f);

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
            // Refaz sempre (os valores mudam com o clima).
            AssetDatabase.DeleteAsset(VolumeProfilePath);
            ProjectSetup.EnsureFolder("Assets/_Project/Art/PostFX");
            VolumeProfile profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-28f);
            color.contrast.Override(18f);
            color.postExposure.Override(-0.15f);
            color.colorFilter.Override(new Color(0.88f, 0.92f, 1f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.4f);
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
