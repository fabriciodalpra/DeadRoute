using System;
using System.Collections.Generic;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Obstaculo co-op generico (GDD seção 7): precisa de <c>requiredPlayers</c> segurando Interagir ao mesmo tempo
    /// por <c>holdSeconds</c>. Mais gente que o minimo deixa mais rapido; abaixo do minimo o progresso decai.
    /// Validado no host; progresso, numero de pessoas e conclusao replicados. Quem segura nao atira (opcional).
    /// </summary>
    public class CoopInteractable : NetworkBehaviour, IHoldInteractable, IOpenSignal, Level.IAttemptReset
    {
        private const int MaxHolders = 4;
        private const float PingTimeout = 0.3f;

        [SerializeField] private string prompt = "Segure Interagir";
        [Min(1)] [SerializeField] private int requiredPlayers = 2;
        [Min(0.1f)] [SerializeField] private float holdSeconds = 3f;
        [Min(0.5f)] [SerializeField] private float range = 2f;
        [Tooltip("Velocidade extra por jogador acima do minimo (0,5 = cada um a mais soma 50%).")]
        [Min(0)] [SerializeField] private float speedPerExtraPlayer = 0.5f;
        [Tooltip("Progresso perdido por segundo quando falta gente (0 = guarda o progresso).")]
        [Min(0)] [SerializeField] private float decayPerSecond = 0.5f;
        [Tooltip("Volta a zero depois de concluir e pode ser usado de novo (corda, alavanca).")]
        [SerializeField] private bool repeatable;
        [SerializeField] private bool blockFireWhileHolding = true;
        [Tooltip("Exige linha de visao ate o ponto (nao segura atraves de parede).")]
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private bool startActive = true;
        [SerializeField] private Transform interactPoint;
        [SerializeField] private LayerMask sightMask = ~0;

        private static readonly List<CoopInteractable> AllInteractables = new();

        private readonly NetworkVariable<float> _progress = new();
        private readonly NetworkVariable<byte> _holderCount = new();
        private readonly NetworkVariable<bool> _completed = new();
        private readonly NetworkVariable<bool> _active = new(true);

        private readonly PlayerHealth[] _holders = new PlayerHealth[MaxHolders];
        private readonly float[] _lastPing = new float[MaxHolders];
        private readonly PlayerHealth[] _completedBy = new PlayerHealth[MaxHolders];

        public static IReadOnlyList<CoopInteractable> All => AllInteractables;
        /// <summary>Comeca ligado (falso = passo seguinte de uma sequencia, como a corda do muro).</summary>
        public bool StartsActive => startActive;
        public bool IsRepeatable => repeatable;
        public string Prompt => prompt;
        public int RequiredPlayers => requiredPlayers;
        public float Progress => _progress.Value;
        public int HolderCount => _holderCount.Value;
        public bool IsCompleted => _completed.Value;
        public bool IsActive => _active.Value;
        public bool IsOpen => _completed.Value;
        public bool BlocksFire => blockFireWhileHolding;
        public Vector3 InteractPosition => interactPoint != null ? interactPoint.position : transform.position;
        public float InteractRange => range;

        public event Action<bool> OpenChanged;
        /// <summary>Só no host: concluido pelos jogadores listados (os primeiros <c>count</c> itens).</summary>
        public event Action<CoopInteractable, PlayerHealth[], int> ServerCompleted;
        /// <summary>Em todos os aparelhos: progresso mudou (veiculo empurrado se move por isto).</summary>
        public event Action<float> ProgressChanged;

        public override void OnNetworkSpawn()
        {
            AllInteractables.Add(this);
            HoldInteractables.Register(this);
            Level.AttemptResets.Register(this);
            _completed.OnValueChanged += OnCompletedChanged;
            _progress.OnValueChanged += OnProgressChanged;
            if (IsServer) _active.Value = startActive;
            OpenChanged?.Invoke(_completed.Value);
            ProgressChanged?.Invoke(_progress.Value);
        }

        public override void OnNetworkDespawn()
        {
            AllInteractables.Remove(this);
            HoldInteractables.Unregister(this);
            Level.AttemptResets.Unregister(this);
            _completed.OnValueChanged -= OnCompletedChanged;
            _progress.OnValueChanged -= OnProgressChanged;
        }

        private void OnCompletedChanged(bool previous, bool current) => OpenChanged?.Invoke(current);
        private void OnProgressChanged(float previous, float current) => ProgressChanged?.Invoke(current);

        /// <summary>Host: algum interativo que bloqueia tiro esta sendo segurado por este jogador.</summary>
        public static bool IsBlockingFire(PlayerHealth player)
        {
            for (var i = 0; i < AllInteractables.Count; i++)
            {
                var item = AllInteractables[i];
                if (item.blockFireWhileHolding && item.IsHeldBy(player)) return true;
            }
            return false;
        }

        public bool CanBeHeldBy(PlayerHealth player)
        {
            if (player == null || !player.IsAlive || !_active.Value) return false;
            if (_completed.Value && !repeatable) return false;
            if (!requireLineOfSight) return true;
            var eye = player.transform.position + Vector3.up * 1.2f;
            var target = InteractPosition + Vector3.up * 0.2f;
            return !Physics.Linecast(eye, target, out var hit, sightMask, QueryTriggerInteraction.Ignore)
                   || hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform)
                   || hit.collider.GetComponentInParent<PlayerHealth>() != null; // outro jogador no ponto nao tapa a visao
        }

        // ---------- Host ----------

        public void ServerHold(PlayerHealth player)
        {
            if (!IsServer || !CanBeHeldBy(player)) return;
            if ((player.transform.position - InteractPosition).sqrMagnitude > (range + 0.75f) * (range + 0.75f)) return;

            var free = -1;
            for (var i = 0; i < MaxHolders; i++)
            {
                if (_holders[i] == player)
                {
                    _lastPing[i] = Time.time;
                    return;
                }
                if (free < 0 && (_holders[i] == null || Time.time - _lastPing[i] > PingTimeout)) free = i;
            }
            if (free < 0) return;
            _holders[free] = player;
            _lastPing[free] = Time.time;
        }

        /// <summary>Host: liga/desliga (corda que so existe depois de jogada).</summary>
        public void ServerSetActive(bool active)
        {
            if (IsServer) _active.Value = active;
        }

        /// <summary>Host: volta ao estado inicial (nova tentativa).</summary>
        public void ServerResetForAttempt()
        {
            if (!IsServer) return;
            _progress.Value = 0f;
            _completed.Value = false;
            _holderCount.Value = 0;
            _active.Value = startActive;
            for (var i = 0; i < MaxHolders; i++) _holders[i] = null;
        }

        public bool IsHeldBy(PlayerHealth player)
        {
            for (var i = 0; i < MaxHolders; i++)
            {
                if (_holders[i] == player && Time.time - _lastPing[i] <= PingTimeout) return true;
            }
            return false;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;

            var count = 0;
            for (var i = 0; i < MaxHolders; i++)
            {
                var holder = _holders[i];
                if (holder == null) continue;
                if (Time.time - _lastPing[i] > PingTimeout || !holder.IsAlive)
                {
                    _holders[i] = null;
                    continue;
                }
                count++;
            }
            if (_holderCount.Value != count) _holderCount.Value = (byte)count;

            if (!_active.Value || (_completed.Value && !repeatable)) return;

            if (count >= requiredPlayers)
            {
                var rate = (1f + (count - requiredPlayers) * speedPerExtraPlayer) / holdSeconds;
                _progress.Value = Mathf.Min(1f, _progress.Value + rate * Time.deltaTime);
            }
            else if (_progress.Value > 0f && decayPerSecond > 0f)
            {
                _progress.Value = Mathf.Max(0f, _progress.Value - decayPerSecond * Time.deltaTime);
            }

            if (_progress.Value < 1f) return;
            Complete();
        }

        private void Complete()
        {
            var done = 0;
            for (var i = 0; i < MaxHolders; i++)
            {
                if (_holders[i] != null) _completedBy[done++] = _holders[i];
            }

            if (repeatable)
            {
                _progress.Value = 0f;
                for (var i = 0; i < MaxHolders; i++) _holders[i] = null; // precisa soltar e segurar de novo
            }
            else
            {
                _completed.Value = true;
            }

            Debug.Log($"[Dead Route] Co-op concluido: {name} ({done} jogador(es)).");
            ServerCompleted?.Invoke(this, _completedBy, done);
            for (var i = 0; i < MaxHolders; i++) _completedBy[i] = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
            Gizmos.DrawWireSphere(InteractPosition, range);
        }
    }
}
