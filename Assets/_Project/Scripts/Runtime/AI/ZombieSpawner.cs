using DeadRoute.Net;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Spawner de teste do M1: mantem ate N zumbis vivos, nascendo nos pontos mais longe dos jogadores.
    /// As hordas por gatilho e o diretor de IA substituem isto depois. Roda só no host.
    /// </summary>
    public class ZombieSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject zombiePrefab;
        [SerializeField] private Transform[] spawnPoints;
        [Min(0)] [SerializeField] private int maxAlive = 12;
        [Min(0.1f)] [SerializeField] private float spawnInterval = 1.5f;
        [Tooltip("Nao nasce a menos desta distancia de um jogador.")]
        [Min(0)] [SerializeField] private float minDistanceToPlayers = 10f;

        private float _nextSpawn;
        private int _nextPoint;

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || zombiePrefab == null || spawnPoints == null || spawnPoints.Length == 0) return;
            if (NetworkObjectPool.Instance == null) return;
            if (Time.time < _nextSpawn) return;
            _nextSpawn = Time.time + spawnInterval;

            if (CountAlive() >= maxAlive) return;

            var point = PickPoint();
            if (point == null) return;
            NetworkObjectPool.Instance.Spawn(zombiePrefab, point.position, point.rotation);
        }

        private static int CountAlive()
        {
            var count = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                if (!zombies[i].IsDead) count++;
            }
            return count;
        }

        private Transform PickPoint()
        {
            // Percorre os pontos em rodizio e pula os perto demais de algum jogador.
            for (var tries = 0; tries < spawnPoints.Length; tries++)
            {
                var point = spawnPoints[_nextPoint];
                _nextPoint = (_nextPoint + 1) % spawnPoints.Length;
                if (point != null && FarFromPlayers(point.position)) return point;
            }
            return null;
        }

        private bool FarFromPlayers(Vector3 position)
        {
            var players = Player.PlayerHealth.All;
            var minSqr = minDistanceToPlayers * minDistanceToPlayers;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] != null && (players[i].transform.position - position).sqrMagnitude < minSqr) return false;
            }
            return true;
        }
    }
}
