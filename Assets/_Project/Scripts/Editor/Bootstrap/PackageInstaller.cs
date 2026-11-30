using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Instala os pacotes que o jogo precisa na versao mais recente compativel com o editor.
    /// Fica num assembly sem dependencias para compilar mesmo antes dos pacotes existirem.
    /// O codigo do jogo (DeadRoute.Runtime) so compila depois que estes pacotes estao instalados.
    /// </summary>
    [InitializeOnLoad]
    internal static class PackageInstaller
    {
        private static readonly string[] Required =
        {
            "com.unity.render-pipelines.universal",
            "com.unity.inputsystem",
            "com.unity.netcode.gameobjects",
            "com.unity.services.multiplayer",
            "com.unity.services.friends",
            "com.unity.multiplayer.playmode",
            "com.unity.ai.navigation",
            "com.unity.animation.rigging",
            "com.unity.probuilder",
            "com.unity.test-framework",
        };

        private const string AskedKey = "DeadRoute.PackagesAsked";

        private static ListRequest _list;
        private static AddAndRemoveRequest _add;
        private static bool _forced;

        static PackageInstaller()
        {
            if (IsPlayModeClone()) return;
            if (SessionState.GetBool(AskedKey, false)) return;
            SessionState.SetBool(AskedKey, true);
            EditorApplication.delayCall += () => Begin(false);
        }

        /// <summary>
        /// Jogadores virtuais do Multiplayer Play Mode rodam de Library/VP e nao tem acesso ao Package Manager.
        /// </summary>
        private static bool IsPlayModeClone()
        {
            var dataPath = Application.dataPath.Replace('\\', '/');
            return dataPath.Contains("/Library/VP/") ||
                   System.IO.File.Exists(System.IO.Path.Combine(dataPath, "../CloneData.json"));
        }

        [MenuItem("Dead Route/1. Instalar pacotes", priority = 1)]
        private static void InstallFromMenu() => Begin(true);

        private static void Begin(bool forced)
        {
            if (_list != null || _add != null) return;
            _forced = forced;
            _list = Client.List(offlineMode: true, includeIndirectDependencies: false);
            EditorApplication.update += PollList;
        }

        private static void PollList()
        {
            if (!_list.IsCompleted) return;
            EditorApplication.update -= PollList;

            if (_list.Status != StatusCode.Success)
            {
                Debug.LogError($"[Dead Route] Falha ao listar pacotes: {_list.Error?.message}");
                _list = null;
                return;
            }

            var installed = new HashSet<string>(_list.Result.Select(p => p.name));
            _list = null;
            var missing = Required.Where(p => !installed.Contains(p)).ToArray();

            if (missing.Length == 0)
            {
                if (_forced) Debug.Log("[Dead Route] Todos os pacotes ja estao instalados.");
                return;
            }

            var ok = EditorUtility.DisplayDialog(
                "Dead Route",
                "Faltam pacotes para o projeto:\n\n" + string.Join("\n", missing) +
                "\n\nInstalar agora? (versoes mais recentes compativeis com este editor)",
                "Instalar", "Depois");
            if (!ok) return;

            _add = Client.AddAndRemove(missing, null);
            EditorApplication.update += PollAdd;
            Debug.Log("[Dead Route] Instalando pacotes: " + string.Join(", ", missing));
        }

        private static void PollAdd()
        {
            if (!_add.IsCompleted) return;
            EditorApplication.update -= PollAdd;

            if (_add.Status == StatusCode.Success)
                Debug.Log("[Dead Route] Pacotes instalados. Proximo passo: menu Dead Route > 2. Configurar projeto.");
            else
                Debug.LogError($"[Dead Route] Falha ao instalar pacotes: {_add.Error?.message}");

            _add = null;
        }
    }
}
