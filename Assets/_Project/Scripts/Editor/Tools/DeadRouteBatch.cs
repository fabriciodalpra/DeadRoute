using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Entradas para rodar sem abrir o editor (Claude Code / CI):
    ///   tools/unity-batch.sh DeadRoute.EditorTools.DeadRouteBatch.SetupAndBuildScene
    /// O editor do projeto precisa estar fechado.
    /// </summary>
    public static class DeadRouteBatch
    {
        /// <summary>Configura URP + Android (sem trocar de plataforma) e gera a cena de teste.</summary>
        public static void SetupAndBuildScene()
        {
            ProjectSetup.ConfigureAll(offerPlatformSwitch: false);
            GreyboxSceneBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Dead Route] Batch: setup e cena concluidos.");
        }

        /// <summary>Só gera a cena de teste de novo.</summary>
        public static void BuildScene()
        {
            GreyboxSceneBuilder.Build();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Cenas marcadas no Build Settings, na ordem (Boot, Lobby, fases).</summary>
        private static string[] EnabledScenes()
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (var scene in EditorBuildSettings.scenes) if (scene.enabled) list.Add(scene.path);
            return list.ToArray();
        }

        /// <summary>Cria os ScriptableObjects iniciais (GDD) que ainda nao existem e refaz o DataRegistry.</summary>
        public static void BuildData()
        {
            DataAssetsBuilder.Build();
        }

        /// <summary>
        /// Build de desenvolvimento para Mac (clientes de teste automatico com -dr-join/-dr-bot).
        /// Volta a plataforma ativa para Android no fim.
        /// </summary>
        public static void BuildMacDevClient()
        {
            var options = new BuildPlayerOptions
            {
                scenes = EnabledScenes(),
                locationPathName = "Builds/Mac/DeadRoute.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Dead Route] Build Mac: {report.summary.result}, {report.summary.totalErrors} erro(s).");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            }
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
            }
        }

        /// <summary>Gera um APK de desenvolvimento em Builds/Android/DeadRoute-dev.apk.</summary>
        public static void BuildAndroidDev()
        {
            var options = new BuildPlayerOptions
            {
                scenes = EnabledScenes(),
                locationPathName = "Builds/Android/DeadRoute-dev.apk",
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            };

            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.enableFrameTimingStats = true; // tempo de GPU no log de desempenho (-dr-perf)
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[Dead Route] Build Android: {report.summary.result}, {report.summary.totalErrors} erro(s).");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
            }
        }
    }
}
