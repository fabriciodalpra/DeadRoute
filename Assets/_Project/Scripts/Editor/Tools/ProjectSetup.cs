using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Passo 2: liga o URP com um asset pensado para celular e configura o build Android
    /// (IL2CPP, ARM64, Vulkan + GLES3, Android 10+, paisagem).
    /// </summary>
    internal static class ProjectSetup
    {
        private const string SettingsFolder = "Assets/_Project/Settings";
        internal const string RendererPath = SettingsFolder + "/DR_Mobile_Renderer.asset";
        private const string PipelinePath = SettingsFolder + "/DR_Mobile_URP.asset";

        [MenuItem("Dead Route/2. Configurar projeto (URP + Android)", priority = 2)]
        private static void Configure() => ConfigureAll(offerPlatformSwitch: true);

        /// <summary>Usado pelo menu e pelo DeadRouteBatch (sem trocar de plataforma no batchmode).</summary>
        internal static void ConfigureAll(bool offerPlatformSwitch)
        {
            ConfigureUrp();
            ConfigurePlayer();
            ConfigureAndroid(offerPlatformSwitch);
            AssetDatabase.SaveAssets();
            Debug.Log("[Dead Route] Projeto configurado. Proximo passo: Dead Route > 3. Gerar cena de teste.");
        }

        private static void ConfigureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset)
            {
                Debug.Log("[Dead Route] URP ja esta ativo.");
                return;
            }

            try
            {
                EnsureFolder(SettingsFolder);

                var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (rendererData == null)
                {
                    rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, RendererPath);
                }

                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
                if (pipeline == null)
                {
                    pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                    AssetDatabase.CreateAsset(pipeline, PipelinePath);
                }

                // Perfil de celular: sem HDR, MSAA 2x, sombras curtas.
                pipeline.supportsHDR = false;
                pipeline.msaaSampleCount = 2;
                pipeline.shadowDistance = 25f;
                pipeline.renderScale = 1f;
                EditorUtility.SetDirty(pipeline);

                GraphicsSettings.defaultRenderPipeline = pipeline;
                var current = QualitySettings.GetQualityLevel();
                for (var i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = pipeline;
                }
                QualitySettings.SetQualityLevel(current, false);

                Debug.Log("[Dead Route] URP ativado com " + PipelinePath);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError("[Dead Route] Nao consegui criar o asset do URP automaticamente. " +
                               "Crie em Assets > Create > Rendering > URP Asset (with Universal Renderer) " +
                               "e coloque em Project Settings > Graphics e Quality.");
            }
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Dalpra";
            PlayerSettings.productName = "Dead Route";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.runInBackground = true;
        }

        private static void ConfigureAndroid(bool offerPlatformSwitch)
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.dalpra.deadroute");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            if (!offerPlatformSwitch || EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) return;

            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                var ok = EditorUtility.DisplayDialog("Dead Route",
                    "Trocar a plataforma ativa para Android agora? (pode demorar alguns minutos)",
                    "Trocar", "Depois");
                if (ok)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                }
            }
            else
            {
                Debug.LogWarning("[Dead Route] Modulo Android nao instalado. Instale pelo Unity Hub " +
                                 "(Installs > engrenagem > Add modules > Android Build Support).");
            }
        }

        /// <summary>
        /// Perfis de qualidade (TECH.md): Baixo 75% de resolucao sem sombra e sem MSAA; Medio 90%, sombras de 20 m,
        /// MSAA 2x; Alto 100%, sombras de 35 m, MSAA 4x. Mesmo renderer. Idempotente (atualiza se ja existem).
        /// </summary>
        internal static UniversalRenderPipelineAsset[] EnsureQualityProfiles()
        {
            EnsureFolder(SettingsFolder);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
            }

            var tiers = new[]
            {
                Tier("DR_URP_Baixo", rendererData, scale: 0.75f, shadow: 0f, msaa: 1, lightsPerPixel: false, lightsPerObject: 2),
                Tier("DR_URP_Medio", rendererData, scale: 0.9f, shadow: 20f, msaa: 2, lightsPerPixel: true, lightsPerObject: 3),
                Tier("DR_URP_Alto", rendererData, scale: 1f, shadow: 35f, msaa: 4, lightsPerPixel: true, lightsPerObject: 4),
            };
            AssetDatabase.SaveAssets();
            return tiers;
        }

        private static UniversalRenderPipelineAsset Tier(string name, UniversalRendererData renderer, float scale, float shadow, int msaa,
            bool lightsPerPixel = true, int lightsPerObject = 4)
        {
            var path = $"{SettingsFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.supportsHDR = false;
            asset.renderScale = scale;
            asset.shadowDistance = shadow;
            asset.msaaSampleCount = msaa;
            asset.shadowCascadeCount = 1;
            // Noite: postes com luz pontual. No Baixo por vertice (barato), demais por pixel; sem sombra das luzes extras.
            var so = new SerializedObject(asset);
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = lightsPerPixel ? 1 : 2;
            so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = lightsPerObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
