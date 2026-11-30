using System;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Level
{
    /// <summary>
    /// Safe room final (GDD seção 1): quando todos os vivos estao dentro (caidos e mortos fora ficam para tras), conta
    /// alguns segundos e fecha a porta; a fase termina. Alguem saindo cancela a contagem. Host decide.
    /// Implementa IOpenSignal para a porta (OpenableBarrier): aberta enquanto a fase nao acabou.
    /// </summary>
    public class EndSafeRoom : NetworkBehaviour, IOpenSignal
    {
        private const float CheckInterval = 0.25f;

        [SerializeField] private Vector3 size = new(7.4f, 3f, 7.4f);
        [Min(0)] [SerializeField] private float closeDelay = 3f;

        private readonly NetworkVariable<bool> _closed = new();
        private readonly NetworkVariable<float> _countdown = new(-1f);

        private float _nextCheck;
        private float _closeAt = -1f;

        public bool IsOpen => !_closed.Value;
        public event Action<bool> OpenChanged;
        /// <summary>Segundos ate fechar (-1 = sem contagem). Replicado para o HUD.</summary>
        public float Countdown => _countdown.Value;
        public static EndSafeRoom Instance { get; private set; }

        private void Awake() => Instance = this;

        public override void OnNetworkSpawn()
        {
            _closed.OnValueChanged += OnClosedChanged;
            OpenChanged?.Invoke(IsOpen);
        }

        public override void OnNetworkDespawn() => _closed.OnValueChanged -= OnClosedChanged;

        private void OnClosedChanged(bool previous, bool current) => OpenChanged?.Invoke(!current);

        private void Update()
        {
            if (!IsServer || _closed.Value || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;

            if (!AllAliveInside())
            {
                _closeAt = -1f;
                if (_countdown.Value >= 0f) _countdown.Value = -1f;
                return;
            }

            if (_closeAt < 0f) _closeAt = Time.time + closeDelay;
            _countdown.Value = Mathf.Max(0f, _closeAt - Time.time);
            if (Time.time < _closeAt) return;

            _closed.Value = true;
            _countdown.Value = -1f;
            Debug.Log("[Dead Route] Porta da safe room final fechada.");
            if (LevelFlow.Instance != null) LevelFlow.Instance.ServerComplete();
        }

        private bool AllAliveInside()
        {
            var bounds = new Bounds(transform.position, size);
            var inside = 0;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.IsAlive || RescueCloset.IsTrapped(p)) continue; // caido, morto e preso ficam para tras
                if (!bounds.Contains(p.transform.position)) return false;
                inside++;
            }
            return inside > 0;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.25f);
            Gizmos.DrawCube(transform.position, size);
        }
    }
}
