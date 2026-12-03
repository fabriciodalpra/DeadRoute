using System;
using System.Collections.Generic;
using DeadRoute.Combat;
using DeadRoute.Core;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Vida do jogador na rede. O host roda o <see cref="HealthModel"/> e publica o estado em NetworkVariables;
    /// clientes só leem. Dano chega por <see cref="IDamageable.ApplyDamage"/> (só no host).
    /// </summary>
    public class PlayerHealth : NetworkBehaviour, IDamageable
    {
        // Diferenca minima para republicar valores continuos (decaimento, sangramento) e nao gerar trafego todo frame.
        private const float PublishThreshold = 0.25f;

        private readonly NetworkVariable<float> _health = new();
        private readonly NetworkVariable<float> _temporary = new();
        private readonly NetworkVariable<LifeState> _state = new();
        private readonly NetworkVariable<byte> _downs = new();
        private readonly NetworkVariable<float> _bleedOut = new();

        private static readonly List<PlayerHealth> AllPlayers = new();

        // Bot ajudante (0 = jogador humano; 1..3 = bot do host). Definido no host antes do spawn.
        private readonly NetworkVariable<byte> _companion = new();
        public const ulong CompanionActorBase = 59;

        private HealthModel _model;
        private float _healRemaining;
        private float _healPerSecond;

        /// <summary>Jogadores spawnados neste aparelho (a IA no host itera esta lista, sem Find).</summary>
        public static IReadOnlyList<PlayerHealth> All => AllPlayers;

        /// <summary>Bot ajudante controlado pela IA no host.</summary>
        public bool IsCompanion => _companion.Value != 0;
        /// <summary>
        /// Identidade do jogador para dano, coleta, estatisticas e cor: o id do cliente para humanos e 60+ para bots
        /// (o bot tem o mesmo dono que o host). Cabe na mascara de 64 bits dos itens.
        /// </summary>
        public ulong ActorId => _companion.Value != 0 ? CompanionActorBase + _companion.Value : OwnerClientId;

        /// <summary>Host, antes do spawn: marca o jogador como bot ajudante.</summary>
        public void ServerMakeCompanion(byte index) => _companion.Value = index;

        /// <summary>Jogador vivo/spawnado com esta identidade (ver ActorId).</summary>
        public static PlayerHealth FindActor(ulong actorId)
        {
            for (var i = 0; i < AllPlayers.Count; i++) if (AllPlayers[i] != null && AllPlayers[i].ActorId == actorId) return AllPlayers[i];
            return null;
        }

        public float Health => _health.Value;
        public float TemporaryHealth => _temporary.Value;
        public float Total => _health.Value + _temporary.Value;
        public LifeState State => _state.Value;
        public int Downs => _downs.Value;
        public float BleedOutRemaining => _bleedOut.Value;
        public float MaxHealth
        {
            get
            {
                var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
                return rules != null ? rules.MaxHealth : 100f;
            }
        }
        public bool IsAlive => _state.Value == LifeState.Alive;
        /// <summary>Vivo e abaixo do maximo (pode usar cura).</summary>
        public bool IsHurt => IsAlive && Total < MaxHealth - 0.5f;
        public bool CanReceiveDamage => IsSpawned && _state.Value != LifeState.Dead;

        /// <summary>Só no host: dano ja escalado que este jogador recebeu (interrompe reviver etc.).</summary>
        public event Action<float> ServerDamaged;

        /// <summary>Disparado em todos os clientes quando o estado muda (anterior, novo).</summary>
        public event Action<LifeState, LifeState> StateChanged;

        public override void OnNetworkSpawn()
        {
            _state.OnValueChanged += OnStateChanged;
            if (!AllPlayers.Contains(this)) AllPlayers.Add(this);

            if (!IsServer) return;

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null)
            {
                Debug.LogError("[Dead Route] PlayerHealth sem PlayerData (GameRules ausente ou sem registro).");
                return;
            }

            _model = new HealthModel(HealthModel.Config.From(rules));
            Publish(force: true);
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= OnStateChanged;
            AllPlayers.Remove(this);
        }

        private void OnStateChanged(LifeState previous, LifeState current)
        {
            StateChanged?.Invoke(previous, current);
        }

        private void Update()
        {
            if (!IsServer || _model == null) return;

            if (_healRemaining > 0f)
            {
                if (_model.State != LifeState.Alive)
                {
                    _healRemaining = 0f;
                }
                else
                {
                    var step = Mathf.Min(_healRemaining, _healPerSecond * Time.deltaTime);
                    _healRemaining -= step;
                    _model.HealPermanent(step, resetDowns: false);
                    if (_healRemaining <= 0f || Mathf.Abs(_health.Value - _model.Health) >= PublishThreshold)
                    {
                        _health.Value = _model.Health;
                        _temporary.Value = _model.TemporaryHealth;
                    }
                }
            }

            var changed = _model.Tick(Time.deltaTime);
            Publish(force: changed);
            if (changed) LogState();
        }

        // ---------- Host ----------

        public void ApplyDamage(in DamageInfo damage)
        {
            if (!IsServer || _model == null || !CanReceiveDamage) return;
            if (Core.GameModes.SpecialsShowcase) return; // vitrine: só assistir
            var difficulty = GameRules.Instance != null ? GameRules.Instance.Difficulty : null;
            var amount = DamageRules.ScaleDamageToPlayer(damage.Amount, damage.Source, difficulty);
            if (amount <= 0f) return;
            if (damage.FromPlayer && damage.AttackerClientId != ActorId) Level.MatchStats.AddFriendlyFire(damage.AttackerClientId, amount);

            var changed = _model.TakeDamage(amount);
            Publish(force: true);
            ServerDamaged?.Invoke(amount);
            if (changed) LogState();
        }

        public void HealPermanent(float amount)
        {
            if (!IsServer || _model == null) return;
            _model.HealPermanent(amount);
            Publish(force: true);
        }

        /// <summary>Host: cura permanente aplicada aos poucos (atadura). Zera as quedas na hora.</summary>
        public void StartHealOverTime(float amount, float seconds)
        {
            if (!IsServer || _model == null || _model.State != LifeState.Alive || amount <= 0f) return;
            _model.ResetDowns();
            _healRemaining = amount;
            _healPerSecond = seconds > 0f ? amount / seconds : amount;
            Publish(force: true);
        }

        public void AddTemporary(float amount)
        {
            if (!IsServer || _model == null) return;
            _model.AddTemporary(amount);
            Publish(force: true);
        }

        public bool Revive()
        {
            if (!IsServer || _model == null || !_model.Revive()) return false;
            Publish(force: true);
            LogState();
            return true;
        }

        /// <summary>Host: volta um morto com vida reduzida (armario de resgate).</summary>
        public bool Respawn(float health)
        {
            if (!IsServer || _model == null || !_model.Respawn(health)) return false;
            _healRemaining = 0f;
            Publish(force: true);
            LogState();
            return true;
        }

        public void ResetHealth()
        {
            if (!IsServer || _model == null) return;
            _healRemaining = 0f;
            _model.Reset();
            Publish(force: true);
        }

        private void Publish(bool force)
        {
            if (force || Mathf.Abs(_temporary.Value - _model.TemporaryHealth) >= PublishThreshold)
            {
                _temporary.Value = _model.TemporaryHealth;
            }

            if (force || Mathf.Abs(_bleedOut.Value - _model.BleedOutRemaining) >= PublishThreshold)
            {
                _bleedOut.Value = _model.BleedOutRemaining;
            }

            if (force)
            {
                _health.Value = _model.Health;
                _state.Value = _model.State;
                _downs.Value = (byte)_model.Downs;
            }
        }

        private void LogState()
        {
            Debug.Log($"[Dead Route] Jogador {OwnerClientId}: {_model.State} (quedas {_model.Downs}).");
        }

        // ---------- Ferramentas de teste (editor e build de desenvolvimento) ----------

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Rpc(SendTo.Server)]
        public void DevReviveOrResetRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!Revive()) ResetHealth();
        }

        [Rpc(SendTo.Server)]
        public void DevDamageSelfRpc(float amount, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            ApplyDamage(new DamageInfo(Mathf.Clamp(amount, 0f, 200f), DamageSource.Environment));
        }
#endif
    }
}
