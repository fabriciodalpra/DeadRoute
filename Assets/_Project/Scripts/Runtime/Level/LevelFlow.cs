using System;
using DeadRoute.AI;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>
    /// Ciclo de uma fase (GDD seção 1, loop): ao carregar, o host poe o grupo na safe room inicial (mortos voltam com
    /// vida reduzida); ao concluir (porta da safe room final fechada), mostra os resultados e carrega a proxima fase
    /// com o mesmo grupo — vida e itens carregam porque os jogadores atravessam a troca de cena.
    /// </summary>
    public class LevelFlow : NetworkBehaviour
    {
        [SerializeField] private string levelName = "Fase de teste";
        [Tooltip("Cena da proxima fase (vazio = repete esta).")]
        [SerializeField] private string nextScene = "";
        [Tooltip("Vida de quem chega morto na fase seguinte.")]
        [Min(1)] [SerializeField] private float deadReturnHealth = 50f;
        [Min(1)] [SerializeField] private float resultsSeconds = 10f;

        public struct PlayerResult
        {
            public ulong ClientId;
            public int Kills;
            public int Damage;
            public int Revives;
            public int FriendlyFire;
        }

        public static LevelFlow Instance { get; private set; }
        public string LevelName => levelName;
        public bool Completed { get; private set; }

        /// <summary>Em todos os aparelhos: fase concluida (nome, segundos, resultados por jogador).</summary>
        public static event Action<string, float, PlayerResult[]> ResultsShown;

        private float _startedAt;
        private float _loadAt = -1f;

        private void Awake() => Instance = this;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            _startedAt = Time.time;
            MatchStats.Reset();
            PlacePlayersAtStart();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        private void PlacePlayersAtStart()
        {
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (p.State == LifeState.Dead) p.Respawn(deadReturnHealth);
                else if (p.State == LifeState.Downed) p.Revive();
                if (p.TryGetComponent<PlayerRestraint>(out var restraint)) restraint.ServerReleaseAll();
                var spawn = SpawnPoints.Get(i);
                if (spawn != null && p.TryGetComponent<PlayerController>(out var controller)) controller.TeleportRpc(spawn.position, spawn.rotation);
            }
        }

        /// <summary>Host: chamado pela safe room final quando a porta fecha.</summary>
        public void ServerComplete()
        {
            if (!IsServer || Completed) return;
            Completed = true;

            if (AIDirector.Instance != null) AIDirector.Instance.enabled = false;
            var zombies = ZombieAgent.Active;
            for (var i = zombies.Count - 1; i >= 0; i--) zombies[i].NetworkObject.Despawn();

            var stats = MatchStats.All;
            var players = PlayerHealth.All;
            var ids = new ulong[players.Count];
            var kills = new int[players.Count];
            var damage = new int[players.Count];
            var revives = new int[players.Count];
            var friendly = new int[players.Count];
            for (var i = 0; i < players.Count; i++)
            {
                ids[i] = players[i].OwnerClientId;
                if (!stats.TryGetValue(ids[i], out var e)) continue;
                kills[i] = e.Kills;
                damage[i] = e.Damage;
                revives[i] = e.Revives;
                friendly[i] = e.FriendlyFire;
            }

            var seconds = Time.time - _startedAt;
            Debug.Log($"[Dead Route] Fase concluida em {seconds:0} s.");
            ResultsRpc(seconds, ids, kills, damage, revives, friendly);
            _loadAt = Time.time + resultsSeconds;
        }

        private void Update()
        {
            if (!IsServer || _loadAt < 0f || Time.time < _loadAt) return;
            _loadAt = -1f;
            var scene = string.IsNullOrEmpty(nextScene) ? gameObject.scene.name : nextScene;
            NetworkManager.SceneManager.LoadScene(scene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ResultsRpc(float seconds, ulong[] ids, int[] kills, int[] damage, int[] revives, int[] friendly)
        {
            var results = new PlayerResult[ids.Length];
            for (var i = 0; i < ids.Length; i++)
            {
                results[i] = new PlayerResult { ClientId = ids[i], Kills = kills[i], Damage = damage[i], Revives = revives[i], FriendlyFire = friendly[i] };
            }
            ResultsShown?.Invoke(levelName, seconds, results);
        }
    }
}
