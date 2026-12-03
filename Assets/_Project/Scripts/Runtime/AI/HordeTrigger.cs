using System;
using DeadRoute.Core;
using DeadRoute.Net;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Horda por gatilho de area (M1): quando um jogador vivo entra na caixa, o host solta uma horda em pontos
    /// escondidos (becos, bueiros) longe do grupo, ja perseguindo. Dispara uma vez por tentativa.
    /// O tamanho base é de level design; a dificuldade multiplica (DifficultyData.HordeSizeMultiplier).
    /// O diretor de IA (M2) passa a decidir quando e onde.
    /// </summary>
    public class HordeTrigger : NetworkBehaviour
    {
        private const float CheckInterval = 0.25f;

        [SerializeField] private GameObject zombiePrefab;
        [SerializeField] private Vector3 size = new Vector3(8f, 3f, 4f);
        [Tooltip("Zumbis na dificuldade Normal; a dificuldade multiplica.")]
        [Min(1)] [SerializeField] private int baseCount = 16;
        [SerializeField] private Transform[] spawnPoints;
        [Tooltip("Nao nasce a menos desta distancia de um jogador (fora da tela).")]
        [Min(0)] [SerializeField] private float minDistanceToPlayers = 14f;
        [Tooltip("Zumbis soltos por lote, para nao travar um frame.")]
        [Min(1)] [SerializeField] private int spawnPerBatch = 3;
        [Min(0.05f)] [SerializeField] private float batchInterval = 0.2f;
        [Tooltip("Teto de zumbis vivos no mapa (orcamento de desempenho no celular).")]
        [Min(1)] [SerializeField] private int maxAliveTotal = 60;

        /// <summary>Em todos os aparelhos: uma horda comecou (para HUD e som de aviso).</summary>
        public static event Action HordeIncoming;

        private static readonly System.Collections.Generic.List<HordeTrigger> AllTriggers = new();
        public static System.Collections.Generic.IReadOnlyList<HordeTrigger> All => AllTriggers;

        private bool _triggered;
        private int _pending;
        private float _nextCheck;
        private float _nextBatch;
        private int _nextPoint;

        public override void OnNetworkSpawn()
        {
            AllTriggers.Add(this);
            _triggered = false;
            _pending = 0;
        }

        public override void OnNetworkDespawn()
        {
            AllTriggers.Remove(this);
        }

        /// <summary>Host: arma de novo para uma nova tentativa.</summary>
        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _triggered = false;
            _pending = 0;
        }

        private void Update()
        {
            if (!IsServer) return;

            if (!_triggered)
            {
                if (Time.time < _nextCheck) return;
                _nextCheck = Time.time + CheckInterval;
                if (PlayerInside()) Trigger();
                return;
            }

            if (_pending > 0 && Time.time >= _nextBatch)
            {
                _nextBatch = Time.time + batchInterval;
                SpawnBatch();
            }
        }

        /// <summary>Host: solta a horda agora (usado tambem por eventos e testes).</summary>
        public void Trigger()
        {
            if (Core.GameModes.SpecialsShowcase) return; // vitrine: sem horda
            if (!IsServer || _triggered) return;
            _triggered = true;

            var difficulty = GameRules.Instance != null ? GameRules.Instance.Difficulty : null;
            var multiplier = difficulty != null ? difficulty.HordeSizeMultiplier : 1f;
            _pending = Mathf.Max(1, Mathf.RoundToInt(baseCount * multiplier));
            Debug.Log($"[Dead Route] Horda: {_pending} zumbis.");
            HordeWarningRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HordeWarningRpc()
        {
            HordeIncoming?.Invoke();
        }

        /// <summary>Chamado localmente (em cada aparelho) por outras fontes de horda: Gritador, diretor.</summary>
        public static void RaiseHordeIncoming() => HordeIncoming?.Invoke();

        private void SpawnBatch()
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || zombiePrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            {
                _pending = 0;
                return;
            }

            for (var i = 0; i < spawnPerBatch && _pending > 0; i++)
            {
                if (ZombieAgent.Active.Count >= maxAliveTotal) return; // espera abrir espaco
                var point = PickPoint();
                if (point == null) return;

                // Pequeno espalhamento para nao nascerem empilhados.
                var offset = new Vector3(UnityEngine.Random.Range(-1f, 1f), 0f, UnityEngine.Random.Range(-1f, 1f));
                var spawned = pool.Spawn(zombiePrefab, point.position + offset, point.rotation);
                if (spawned.TryGetComponent<ZombieAgent>(out var zombie)) zombie.Alert(NearestPlayer(point.position));
                _pending--;
            }
        }

        private Transform PickPoint()
        {
            for (var tries = 0; tries < spawnPoints.Length; tries++)
            {
                var point = spawnPoints[_nextPoint];
                _nextPoint = (_nextPoint + 1) % spawnPoints.Length;
                if (point != null && NearestPlayerSqr(point.position) >= minDistanceToPlayers * minDistanceToPlayers) return point;
            }
            return null;
        }

        private bool PlayerInside()
        {
            var bounds = new Bounds(transform.position, size);
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p != null && p.IsAlive && bounds.Contains(p.transform.position)) return true;
            }
            return false;
        }

        private static PlayerHealth NearestPlayer(Vector3 position)
        {
            PlayerHealth best = null;
            var bestSqr = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p.State == LifeState.Dead) continue;
                var sqr = (p.transform.position - position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = p; }
            }
            return best;
        }

        private static float NearestPlayerSqr(Vector3 position)
        {
            var nearest = NearestPlayer(position);
            return nearest != null ? (nearest.transform.position - position).sqrMagnitude : float.MaxValue;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.1f, 0.1f, 0.25f);
            Gizmos.DrawCube(transform.position, size);
        }
    }
}
