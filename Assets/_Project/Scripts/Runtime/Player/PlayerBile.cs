using DeadRoute.AI;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Jogador coberto pelo vomito do Inchado: a tela fica verde e borrada (HUD) e os zumbis em volta vao atras dele
    /// enquanto durar. O host decide e publica o fim em tempo do servidor; todos os aparelhos leem.
    /// </summary>
    public class PlayerBile : NetworkBehaviour
    {
        private const float AlertInterval = 1f;

        private readonly NetworkVariable<double> _until = new();
        private readonly NetworkVariable<float> _duration = new();

        private PlayerHealth _health;
        private float _alertRadius;
        private float _nextAlert;

        /// <summary>Segundos restantes (0 = limpo).</summary>
        public float Remaining => IsSpawned ? Mathf.Max(0f, (float)(_until.Value - NetworkManager.ServerTime.Time)) : 0f;
        public float Duration => _duration.Value;
        public bool IsCovered => Remaining > 0f;

        private void Awake() => TryGetComponent(out _health);

        public override void OnNetworkSpawn()
        {
            if (IsServer) _until.Value = 0;
        }

        /// <summary>Host: cobre o jogador por alguns segundos; zumbis num raio vao atras dele.</summary>
        public void ServerCover(float seconds, float alertRadius)
        {
            if (!IsServer || seconds <= 0f) return;
            _duration.Value = seconds;
            _until.Value = NetworkManager.ServerTime.Time + seconds;
            _alertRadius = alertRadius;
            _nextAlert = 0f;
        }

        public void ServerClear()
        {
            if (IsServer) _until.Value = 0;
        }

        private void Update()
        {
            if (!IsServer || !IsCovered || Time.time < _nextAlert || _health == null) return;
            _nextAlert = Time.time + AlertInterval;
            if (!_health.CanReceiveDamage) return;
            var radiusSqr = _alertRadius * _alertRadius;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                var z = zombies[i];
                if (z.IsDead || z.Data == null || z.Data.IsSpecial) continue; // especiais seguem a propria logica
                if ((z.transform.position - transform.position).sqrMagnitude <= radiusSqr) z.Alert(_health);
            }
        }
    }
}
