using DeadRoute.Net;
using DeadRoute.Player;
using UnityEngine;
using UnityEngine.AI;

namespace DeadRoute.AI
{
    /// <summary>
    /// Host: solta zumbis em pontos do NavMesh num anel em volta de um centro, sempre longe de TODOS os jogadores
    /// (fora da tela). Usado pelo Gritador e pelo diretor de IA.
    /// </summary>
    public static class ZombieSpawnService
    {
        private const int MaxAliveTotal = 70;
        private static readonly NavMeshPath Path = new();

        public static int SpawnAround(GameObject prefab, Vector3 center, int count, float minDistance, float maxDistance,
            PlayerHealth alertTarget, Vector3 preferBehindOf = default)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || prefab == null || count <= 0) return 0;

            var spawned = 0;
            var tries = count * 6;
            for (var i = 0; i < tries && spawned < count; i++)
            {
                if (ZombieAgent.Active.Count >= MaxAliveTotal) break;
                if (!TryFindPoint(center, minDistance, maxDistance, out var point, preferBehindOf)) continue;
                var networkObject = pool.Spawn(prefab, point, Quaternion.LookRotation(center - point));
                if (networkObject.TryGetComponent<ZombieAgent>(out var zombie)) zombie.Alert(alertTarget);
                spawned++;
            }
            return spawned;
        }

        /// <summary>
        /// Ponto do NavMesh no anel. Com <paramref name="forward"/> (direcao em que o grupo avanca), sorteia atras do
        /// grupo (cone de 160° nas costas), "nunca na frente do jogador" (GDD seção 10).
        /// </summary>
        public static bool TryFindPoint(Vector3 center, float minDistance, float maxDistance, out Vector3 point,
            Vector3 forward = default)
        {
            float angle;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.01f)
            {
                var back = Mathf.Atan2(-forward.z, -forward.x);
                angle = back + Random.Range(-80f, 80f) * Mathf.Deg2Rad;
            }
            else
            {
                angle = Random.value * Mathf.PI * 2f;
            }
            var distance = Random.Range(minDistance, maxDistance);
            var candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            point = default;
            if (!NavMesh.SamplePosition(candidate, out var hit, 2.5f, NavMesh.AllAreas)) return false;
            if (NearestPlayerSqr(hit.position) < minDistance * minDistance * 0.8f) return false;
            // Precisa chegar ao grupo andando (nao nasce atras de muro ou portao fechado).
            if (!NavMesh.CalculatePath(hit.position, center, NavMesh.AllAreas, Path) || Path.status != NavMeshPathStatus.PathComplete) return false;
            point = hit.position;
            return true;
        }

        private static float NearestPlayerSqr(Vector3 position)
        {
            var best = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] == null) continue;
                best = Mathf.Min(best, (players[i].transform.position - position).sqrMagnitude);
            }
            return best;
        }
    }
}
