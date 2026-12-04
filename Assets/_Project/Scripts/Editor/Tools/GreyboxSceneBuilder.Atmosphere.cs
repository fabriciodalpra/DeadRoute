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
            // Noite (pedido do Fabricio): luz da lua azulada, ambiente escuro mas legivel, postes acesos (Fase1Art).
            // Neblina só longe, para esconder a borda do mapa (nao embaça o que esta perto).
            RenderSettings.ambientSkyColor = new Color(0.13f, 0.16f, 0.27f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.15f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.07f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 95f;

            var sun = Object.FindFirstObjectByType<Light>();
            if (sun == null) sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.name = "Moonlight";
            sun.color = new Color(0.62f, 0.72f, 1f); // lua
            sun.intensity = 0.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(55f, 150f, 0f);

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
            color.saturation.Override(-20f);
            color.contrast.Override(15f);
            color.postExposure.Override(0f);
            color.colorFilter.Override(new Color(0.88f, 0.93f, 1.05f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.45f);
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
