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
    ///   -dr-online-host     cria sala online (Relay) e espera no lobby
    ///   -dr-name Nome       muda o nome do jogador (amigos)
    ///   -dr-add-friend N#1  manda pedido de amizade
    ///   -dr-friend-bot      aceita pedidos e convites sozinho
    ///   -dr-profile p       (SessionManager) conta anonima separada para testar 2+ contas na mesma maquina
    /// Ex.: DeadRoute.app/Contents/MacOS/DeadRoute -batchmode -nographics -dr-join 127.0.0.1 -dr-bot -logFile bot1.log
    /// </summary>
    public class DevAutoConnect : MonoBehaviour
    {
        public static bool BotRequested { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private string _join;
        private bool _host;
        private bool _onlineHost;
        private string _name;
        private string _addFriend;
        private bool _friendBot;
        private bool _friendSetupDone;
        private float _nextFriendTick;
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
                    case "-dr-showcase": Core.GameModes.SpecialsShowcase = true; break;
                    case "-dr-join": _join = i + 1 < args.Length ? args[i + 1] : "127.0.0.1"; break;
                    case "-dr-bot": BotRequested = true; break;
                    case "-dr-online-host": _onlineHost = true; break;
                    case "-dr-name": _name = i + 1 < args.Length ? args[i + 1] : null; break;
                    case "-dr-add-friend": _addFriend = i + 1 < args.Length ? args[i + 1] : null; break;
                    case "-dr-friend-bot": _friendBot = true; break;
                }
            }

            if (_host || _join != null || BotRequested || _onlineHost || _friendBot || _addFriend != null || _name != null)
            {
                Application.runInBackground = true;
                Debug.Log($"[Dead Route] Auto: host={_host} join={_join} bot={BotRequested}");
            }
            _startAt = Time.realtimeSinceStartup + 1f;
        }

        private void Update()
        {
            FriendTick();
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
            else if (_onlineHost) _ = sessions.HostOnlineAsync();
        }

        private async void FriendTick()
        {
            var friends = FriendsManager.Instance;
            if (friends == null || !friends.Ready || Time.realtimeSinceStartup < _nextFriendTick) return;
            _nextFriendTick = Time.realtimeSinceStartup + 1f;

            if (!_friendSetupDone)
            {
                _friendSetupDone = true;
                if (!string.IsNullOrEmpty(_name)) await friends.SetPlayerNameAsync(_name);
                if (!string.IsNullOrEmpty(_addFriend)) await friends.AddByNameAsync(_addFriend);
                Debug.Log($"[Dead Route] Auto amigos: nome={friends.PlayerName} amigos={friends.Friends.Count}");
                return;
            }
            if (!_friendBot) return;
            if (friends.Incoming.Count > 0)
            {
                Debug.Log("[Dead Route] Auto amigos: aceitando " + FriendsManager.NameOf(friends.Incoming[0]));
                await friends.AcceptAsync(friends.Incoming[0]);
            }
            if (friends.PendingInvite != null)
            {
                Debug.Log("[Dead Route] Auto amigos: aceitando convite para " + friends.PendingInvite.sessionCode);
                await friends.AcceptInviteAsync();
            }
        }
#endif
    }
}
