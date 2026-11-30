using System;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Alavancas duplas (GDD seção 7): duas alavancas distantes puxadas em ate <c>windowSeconds</c> uma da outra abrem
    /// a barreira. Cada alavanca é um <see cref="CoopInteractable"/> de 1 jogador, repetivel. Host decide.
    /// </summary>
    public class LeverPair : NetworkBehaviour, IOpenSignal, Level.IAttemptReset
    {
        [SerializeField] private CoopInteractable leverA;
        [SerializeField] private CoopInteractable leverB;
        [SerializeField] private Transform handleA;
        [SerializeField] private Transform handleB;
        [Min(0.2f)] [SerializeField] private float windowSeconds = 2f;

        private readonly NetworkVariable<bool> _open = new();
        private readonly NetworkVariable<bool> _aDown = new();
        private readonly NetworkVariable<bool> _bDown = new();

        private float _aAt = -100f;
        private float _bAt = -100f;
        private Quaternion _handleUpA, _handleUpB;

        public bool IsOpen => _open.Value;
        public event Action<bool> OpenChanged;

        private void Awake()
        {
            if (handleA != null) _handleUpA = handleA.localRotation;
            if (handleB != null) _handleUpB = handleB.localRotation;
        }

        public override void OnNetworkSpawn()
        {
            Level.AttemptResets.Register(this);
            _open.OnValueChanged += OnOpen;
            _aDown.OnValueChanged += OnHandles;
            _bDown.OnValueChanged += OnHandles;
            OnHandles(false, false);
            OpenChanged?.Invoke(_open.Value);

            if (!IsServer) return;
            leverA.ServerCompleted += OnLeverCompleted;
            leverB.ServerCompleted += OnLeverCompleted;
        }

        public override void OnNetworkDespawn()
        {
            Level.AttemptResets.Unregister(this);
            _open.OnValueChanged -= OnOpen;
            _aDown.OnValueChanged -= OnHandles;
            _bDown.OnValueChanged -= OnHandles;
            if (!IsServer) return;
            leverA.ServerCompleted -= OnLeverCompleted;
            leverB.ServerCompleted -= OnLeverCompleted;
        }

        private void OnOpen(bool previous, bool current) => OpenChanged?.Invoke(current);

        private void OnHandles(bool previous, bool current)
        {
            if (handleA != null) handleA.localRotation = _aDown.Value || _open.Value ? _handleUpA * Quaternion.Euler(70f, 0f, 0f) : _handleUpA;
            if (handleB != null) handleB.localRotation = _bDown.Value || _open.Value ? _handleUpB * Quaternion.Euler(70f, 0f, 0f) : _handleUpB;
        }

        private void OnLeverCompleted(CoopInteractable lever, PlayerHealth[] players, int count)
        {
            if (_open.Value) return;
            if (lever == leverA) { _aAt = Time.time; _aDown.Value = true; }
            else { _bAt = Time.time; _bDown.Value = true; }

            if (Mathf.Abs(_aAt - _bAt) <= windowSeconds)
            {
                _open.Value = true;
                leverA.ServerSetActive(false);
                leverB.ServerSetActive(false);
                OnHandles(false, true);
                Debug.Log($"[Dead Route] Alavancas acionadas juntas: {name} abriu.");
            }
        }

        private void Update()
        {
            if (!IsServer || _open.Value) return;
            if (_aDown.Value && Time.time - _aAt > windowSeconds) _aDown.Value = false;
            if (_bDown.Value && Time.time - _bAt > windowSeconds) _bDown.Value = false;
        }

        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _open.Value = false;
            _aDown.Value = _bDown.Value = false;
            _aAt = _bAt = -100f;
            leverA.ServerSetActive(true);
            leverB.ServerSetActive(true);
        }
    }
}
