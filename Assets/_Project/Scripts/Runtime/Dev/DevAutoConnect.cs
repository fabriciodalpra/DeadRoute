using System;
using DeadRoute.Net;
using UnityEngine;

namespace DeadRoute.Dev
{
    /// <summary>
    /// Teste automatico sem clicar (editor e build de desenvolvimento). Argumentos de linha de comando:
    ///   -dr-host            inicia host local
    ///   -dr-join 127.0.0.1  entra como cliente local
    ///   -dr-bot             o jogador local passa a ser controlado por <see cref="BotDriver"/>
    /// Ex.: DeadRoute.app/Contents/MacOS/DeadRoute -batchmode -nographics -dr-join 127.0.0.1 -dr-bot -logFile bot1.log
    /// </summary>
    public class DevAutoConnect : MonoBehaviour
    {
        public static bool BotRequested { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private string _join;
        private bool _host;
        private float _startAt;
        private bool _done;

        private void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-dr-host": _host = true; break;
                    case "-dr-join": _join = i + 1 < args.Length ? args[i + 1] : "127.0.0.1"; break;
                    case "-dr-bot": BotRequested = true; break;
                }
            }

            if (_host || _join != null || BotRequested)
            {
                Application.runInBackground = true;
                Debug.Log($"[Dead Route] Auto: host={_host} join={_join} bot={BotRequested}");
            }
            _startAt = Time.realtimeSinceStartup + 1f;
        }

        private void Update()
        {
            if (_done || Time.realtimeSinceStartup < _startAt) return;
            var sessions = SessionManager.Instance;
            if (sessions == null) return;
            _done = true;

            if (_host)
            {
                sessions.AutoStartLevel = true; // teste automatico: sem esperar o botao Comecar
                sessions.HostLocal();
            }
            else if (_join != null) sessions.JoinLocal(_join);
        }
#endif
    }
}
