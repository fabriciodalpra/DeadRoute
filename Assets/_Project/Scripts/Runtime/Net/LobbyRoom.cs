using DeadRoute.Core;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Net
{
    /// <summary>
    /// Sala no Lobby (NetworkObject da cena Lobby): o host escolhe a dificuldade (replicada) e comeca a partida;
    /// os jogadores marcam pronto (<see cref="PlayerProfile"/>). Ao comecar, a dificuldade vai para o GameRules do host.
    /// </summary>
    public class LobbyRoom : NetworkBehaviour
    {
        private readonly NetworkVariable<byte> _difficulty = new(1);

        public static LobbyRoom Instance { get; private set; }
        public int DifficultyIndex => _difficulty.Value;

        private void Awake() => Instance = this;

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public string DifficultyName
        {
            get
            {
                var registry = GameRules.Instance != null ? GameRules.Instance.Registry : null;
                if (registry == null || registry.Difficulties.Count == 0) return "-";
                var i = Mathf.Clamp(_difficulty.Value, 0, registry.Difficulties.Count - 1);
                return registry.Difficulties[i].DisplayName;
            }
        }

        /// <summary>Host: muda a dificuldade em +1/-1.</summary>
        public void ServerStepDifficulty(int step)
        {
            if (!IsServer) return;
            var registry = GameRules.Instance != null ? GameRules.Instance.Registry : null;
            var count = registry != null ? registry.Difficulties.Count : 4;
            _difficulty.Value = (byte)((_difficulty.Value + step + count) % count);
        }

        public static bool AllReady()
        {
            var players = PlayerHealth.All;
            if (players.Count == 0) return false;
            for (var i = 0; i < players.Count; i++)
            {
                if (!players[i].TryGetComponent<PlayerProfile>(out var profile) || !profile.IsReady) return false;
            }
            return true;
        }

        /// <summary>Host: aplica a dificuldade e carrega a primeira fase.</summary>
        public void ServerStartGame()
        {
            if (!IsServer) return;
            var registry = GameRules.Instance != null ? GameRules.Instance.Registry : null;
            if (registry != null && registry.Difficulties.Count > 0)
            {
                GameRules.Instance.SetDifficulty(registry.Difficulties[Mathf.Clamp(_difficulty.Value, 0, registry.Difficulties.Count - 1)]);
            }
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i].TryGetComponent<PlayerProfile>(out var profile)) profile.ServerClearReady();
            }
            SessionManager.Instance?.StartGame();
        }
    }
}
