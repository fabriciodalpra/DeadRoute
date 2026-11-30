using System;
using DeadRoute.AI;
using DeadRoute.Combat;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>
    /// Fim de tentativa (GDD seção 5, item 5): quando ninguem esta de pe (todos caidos, mortos ou trancados),
    /// o host avisa todos e, depois de alguns segundos, recomeca o trecho na safe room: zumbis somem, hordas,
    /// armarios e itens voltam ao inicio e os jogadores renascem com vida cheia e equipamento inicial.
    /// Na fase completa o recomeco volta a ultima safe room alcancada; aqui so existe a inicial.
    /// </summary>
    public class AttemptManager : NetworkBehaviour
    {
        private const float CheckInterval = 0.5f;

        [Tooltip("Segundos entre o aviso de falha e o recomeco.")]
        [Min(0.5f)] [SerializeField] private float restartDelay = 5f;

        /// <summary>Em todos os aparelhos: a tentativa falhou (para HUD e som).</summary>
        public static event Action AttemptFailed;
        /// <summary>Em todos os aparelhos: nova tentativa comecou.</summary>
        public static event Action AttemptRestarted;

        private float _nextCheck;
        private float _restartAt = -1f;
        private int _attempt = 1;

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;

            if (_restartAt > 0f)
            {
                if (Time.time >= _restartAt) Restart();
                return;
            }

            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;
            if (!EveryoneOut()) return;

            _restartAt = Time.time + restartDelay;
            Debug.Log($"[Dead Route] Tentativa {_attempt} falhou: ninguem de pe.");
            FailedRpc();
        }

        private static bool EveryoneOut()
        {
            var players = PlayerHealth.All;
            if (players.Count == 0) return false;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p != null && p.IsAlive && !RescueCloset.IsTrapped(p)) return false;
            }
            return true;
        }

        private void Restart()
        {
            _restartAt = -1f;
            _attempt++;

            // Zumbis e areas de arremesso voltam ao pool (de tras para frente: Despawn remove da lista).
            var zombies = ZombieAgent.Active;
            for (var i = zombies.Count - 1; i >= 0; i--) zombies[i].NetworkObject.Despawn();
            var areas = TimedArea.All;
            for (var i = areas.Count - 1; i >= 0; i--) areas[i].NetworkObject.Despawn();

            for (var i = 0; i < HordeTrigger.All.Count; i++) HordeTrigger.All[i].ServerResetForAttempt();
            for (var i = 0; i < RescueCloset.All.Count; i++) RescueCloset.All[i].ServerResetForAttempt();
            for (var i = ItemPickup.All.Count - 1; i >= 0; i--)
            {
                var pickup = ItemPickup.All[i];
                if (pickup.IsDropped) pickup.NetworkObject.Despawn(); // drops e loot do diretor somem; o diretor sorteia de novo
                else pickup.ServerResetForAttempt();
            }
            for (var i = 0; i < AttemptResets.All.Count; i++) AttemptResets.All[i].ServerResetForAttempt();

            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null) continue;
                player.ResetHealth();
                if (player.TryGetComponent<PlayerWeapons>(out var weapons)) weapons.ServerResetLoadout();
                if (player.TryGetComponent<PlayerInventory>(out var inventory)) inventory.ServerClear();
                if (player.TryGetComponent<PlayerRestraint>(out var restraint)) restraint.ServerReleaseAll();
                var spawn = SpawnPoints.Get(i);
                if (spawn != null && player.TryGetComponent<PlayerController>(out var controller))
                {
                    controller.TeleportRpc(spawn.position, spawn.rotation);
                }
            }

            Debug.Log($"[Dead Route] Tentativa {_attempt} comecou na safe room.");
            RestartedRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FailedRpc() => AttemptFailed?.Invoke();

        [Rpc(SendTo.ClientsAndHost)]
        private void RestartedRpc() => AttemptRestarted?.Invoke();
    }
}
