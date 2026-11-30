using System;
using DeadRoute.AI;
using DeadRoute.Interaction;
using DeadRoute.Net;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>
    /// Arena do boss: quando um jogador vivo entra na area, o host solta o boss no ponto marcado. A saida
    /// (IOpenSignal) só abre quando ele cai. Volta ao inicio no recomeco da tentativa.
    /// </summary>
    public class BossArena : NetworkBehaviour, IOpenSignal, IAttemptReset
    {
        [SerializeField] private GameObject bossPrefab;
        [SerializeField] private Transform bossPoint;
        [SerializeField] private Vector3 size = new(30f, 4f, 34f);

        private readonly NetworkVariable<bool> _defeated = new();
        private bool _started;
        private float _nextCheck;

        public bool IsOpen => _defeated.Value;
        public event Action<bool> OpenChanged;

        public override void OnNetworkSpawn()
        {
            AttemptResets.Register(this);
            _defeated.OnValueChanged += OnDefeatedChanged;
            ExecutionerAbility.Defeated += OnBossDefeated;
            OpenChanged?.Invoke(_defeated.Value);
        }

        public override void OnNetworkDespawn()
        {
            AttemptResets.Unregister(this);
            _defeated.OnValueChanged -= OnDefeatedChanged;
            ExecutionerAbility.Defeated -= OnBossDefeated;
        }

        private void OnDefeatedChanged(bool previous, bool current) => OpenChanged?.Invoke(current);

        private void OnBossDefeated(ExecutionerAbility boss)
        {
            if (IsServer && _started) _defeated.Value = true;
        }

        private void Update()
        {
            if (!IsServer || _started || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.25f;

            var bounds = new Bounds(transform.position, size);
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.IsAlive || !bounds.Contains(p.transform.position)) continue;
                StartFight(p);
                return;
            }
        }

        private void StartFight(PlayerHealth first)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || bossPrefab == null) return;
            _started = true;
            var spawned = pool.Spawn(bossPrefab, bossPoint.position, bossPoint.rotation);
            if (spawned.TryGetComponent<ZombieAgent>(out var boss)) boss.Alert(first);
            Debug.Log("[Dead Route] Boss: Carrasco entrou na arena.");
            BossRpc();
        }

        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _started = false;
            _defeated.Value = false;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BossRpc() => HordeTrigger.RaiseHordeIncoming();

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.2f);
            Gizmos.DrawCube(transform.position, size);
        }
    }
}
