using System;
using System.Collections.Generic;
using DeadRoute.Combat;
using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DeadRoute.AI
{
    /// <summary>
    /// Zumbi comum (Andarilho, Corredor). IA, vida e ataque rodam só no host; clientes veem pela NetworkTransform.
    /// Vem de um pool (<see cref="Net.NetworkObjectPool"/>): todo estado é reiniciado em OnNetworkSpawn.
    /// No M1 cada zumbi é um NetworkObject; o ZombieSyncManager compacto entra se o custo de rede pesar.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class ZombieAgent : NetworkBehaviour, IDamageable, IBackWeakPoint
    {
        private const float ThinkInterval = 0.25f;
        // Ja perseguindo, so desiste alem desta distancia x alcance de deteccao.
        private const float LoseInterestFactor = 2f;
        private const float DespawnDelay = 2.5f;

        private static readonly List<ZombieAgent> ActiveZombies = new();

        [SerializeField] private EnemyData data;
        [SerializeField] private Collider bodyCollider;
        [Tooltip("Habilidade de especial (opcional). Assume o controle enquanto age.")]
        [SerializeField] private SpecialAbility ability;

        private readonly NetworkVariable<bool> _dead = new();

        private NavMeshAgent _agent;
        private float _health;
        private float _maxHealth = 1f;
        private ulong _lastAttacker = Combat.DamageInfo.NoAttacker;
        private PlayerHealth _target;
        private float _nextThink;
        private float _nextAttack;
        private float _despawnAt;
        // Chamado por horda ou barulho: persegue sem limite de distancia ate o alvo morrer.
        private bool _alerted;
        private float _staggerUntil;
        private float _lureUntil;
        private Vector3 _lurePoint;
        private Vector3 _staggerVelocity;

        public static IReadOnlyList<ZombieAgent> Active => ActiveZombies;
        public EnemyData Data => data;
        public bool IsDead => _dead.Value;
        public bool CanReceiveDamage => IsSpawned && !_dead.Value;
        public float BackWeakPointAngle => data != null ? data.BackWeakPointAngle : 0f;
        public Vector3 Forward => transform.forward;
        public NavMeshAgent Agent => _agent;
        public bool IsStaggered => Time.time < _staggerUntil;
        /// <summary>Host: multiplica a velocidade de perseguicao (furia do boss).</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>Host: fracao de vida restante (0-1).</summary>
        public float HealthFraction => Mathf.Clamp01(_health / _maxHealth);
        /// <summary>Alvo atual (host). Habilidades podem ler e trocar.</summary>
        public PlayerHealth Target { get => _target; set => _target = value; }

        /// <summary>Disparado em todos os aparelhos quando morre ou volta do pool (true = morto).</summary>
        public event Action<bool> DeadChanged;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.enabled = false;
            if (bodyCollider == null) TryGetComponent(out bodyCollider);
            if (ability == null) TryGetComponent(out ability);
        }

        public override void OnNetworkSpawn()
        {
            _dead.OnValueChanged += OnDeadChanged;
            ActiveZombies.Add(this);

            if (IsServer) _dead.Value = false;

            // Instancia reaproveitada do pool: garante colisor e visual de vivo.
            ApplyDeadVisuals(_dead.Value);
            DeadChanged?.Invoke(_dead.Value);

            if (!IsServer) return;

            _health = ScaledMaxHealth();
            _maxHealth = _health;
            _lastAttacker = Combat.DamageInfo.NoAttacker;
            SpeedMultiplier = 1f;
            _target = null;
            _alerted = false;
            _staggerUntil = 0f;
            _lureUntil = 0f;
            _nextThink = Time.time + UnityEngine.Random.value * ThinkInterval; // espalha o custo entre frames
            _nextAttack = 0f;

            _agent.enabled = true;
            _agent.Warp(transform.position);
            _agent.speed = data.MoveSpeed;
            _agent.stoppingDistance = data.AttackRange * 0.8f;
            _agent.isStopped = false;
        }

        public override void OnNetworkDespawn()
        {
            _dead.OnValueChanged -= OnDeadChanged;
            ActiveZombies.Remove(this);
            if (_agent.enabled) _agent.enabled = false;
        }

        private void OnDeadChanged(bool previous, bool current)
        {
            if (current && !previous) Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.ZombieDeath, transform.position);
            ApplyDeadVisuals(current);
            DeadChanged?.Invoke(current);
        }

        private void ApplyDeadVisuals(bool dead)
        {
            // Morto nao bloqueia balas nem jogadores, em todos os aparelhos.
            if (bodyCollider != null) bodyCollider.enabled = !dead;
        }

        private float ScaledMaxHealth()
        {
            var rules = GameRules.Instance;
            var multiplier = rules != null && rules.Difficulty != null
                ? (data.IsBoss ? rules.Difficulty.BossHealthMultiplier(rules.PlayerCount) : rules.Difficulty.EnemyHealthMultiplier(rules.PlayerCount))
                : 1f;
            return data.MaxHealth * multiplier;
        }

        // ---------- Host ----------

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;

            if (_dead.Value)
            {
                if (Time.time >= _despawnAt) NetworkObject.Despawn();
                return;
            }

            if (Time.time < _staggerUntil)
            {
                // Atordoado: escorrega para tras pelo NavMesh (nao atravessa paredes) e nao ataca.
                _agent.Move(_staggerVelocity * Time.deltaTime);
                return;
            }
            if (_agent.isStopped) _agent.isStopped = false;

            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + ThinkInterval;
                Think();
            }

            // Especial agindo (investida, cuspe, puxao, grito): a habilidade controla o zumbi neste frame.
            if (ability != null && ability.ServerTick()) return;

            if (_target != null) TryAttack();
        }

        private void Think()
        {
            if (Time.time < _lureUntil)
            {
                // Atraido por barulho: ignora jogadores e vai ate o ponto.
                _target = null;
                _agent.speed = data.ChaseSpeed * SpeedMultiplier;
                _agent.SetDestination(_lurePoint);
                return;
            }

            var keepRange = _alerted ? float.MaxValue : data.DetectionRange * LoseInterestFactor;
            if (_target != null && !IsValidTarget(_target, keepRange)) _target = null;
            if (_target == null) _target = FindNearestTarget(_alerted ? float.MaxValue : data.DetectionRange);

            if (_target == null)
            {
                if (_agent.hasPath) _agent.ResetPath();
                _agent.speed = data.MoveSpeed;
                return;
            }

            _agent.speed = data.ChaseSpeed * SpeedMultiplier;
            _agent.SetDestination(_target.transform.position);
        }

        private void TryAttack()
        {
            var toTarget = _target.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > data.AttackRange * data.AttackRange) return;

            if (toTarget.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(toTarget), 720f * Time.deltaTime);
            }

            if (Time.time < _nextAttack) return;
            _nextAttack = Time.time + data.AttackInterval;
            _target.ApplyDamage(new DamageInfo(data.AttackDamage, DamageSource.Enemy, point: transform.position,
                direction: toTarget.normalized));
        }

        private PlayerHealth FindNearestTarget(float range)
        {
            PlayerHealth best = null;
            var bestSqr = range >= float.MaxValue ? float.MaxValue : range * range;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || player.State == LifeState.Dead || Interaction.RescueCloset.IsTrapped(player)) continue;
                var sqr = (player.transform.position - transform.position).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = player;
                }
            }
            return best;
        }

        private bool IsValidTarget(PlayerHealth player, float range)
        {
            if (player == null || !player.IsSpawned || player.State == LifeState.Dead) return false;
            if (Interaction.RescueCloset.IsTrapped(player)) return false;
            if (range >= float.MaxValue) return true;
            return (player.transform.position - transform.position).sqrMagnitude <= range * range;
        }

        public void ApplyDamage(in DamageInfo damage)
        {
            if (!IsServer || !CanReceiveDamage) return;

            var applied = ability != null ? ability.ServerModifyDamage(damage) : damage.Amount;
            _health -= applied;
            if (damage.FromPlayer)
            {
                _lastAttacker = damage.AttackerClientId;
                Level.MatchStats.AddDamage(damage.AttackerClientId, applied);
            }
            if (ability != null) ability.ServerOnDamaged(damage);
            if (damage.Knockback > 0f && damage.StaggerSeconds > 0f) Stagger(damage.Direction, damage.Knockback, damage.StaggerSeconds);

            // Levou tiro: vai atras de quem atirou, mesmo fora do alcance de deteccao.
            if (_target == null && damage.FromPlayer) _target = FindPlayer(damage.AttackerClientId);

            if (_health > 0f) return;
            Die();
        }

        /// <summary>Host: empurra e atordoa (empurrao do jogador, espingarda, explosao).</summary>
        public void Stagger(Vector3 direction, float distance, float seconds)
        {
            if (!IsServer || _dead.Value || seconds <= 0f || !_agent.enabled) return;
            if (data.IsBoss) return; // boss nao é empurrado nem atordoado
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) direction = -transform.forward;
            _staggerVelocity = direction.normalized * (distance / seconds);
            _staggerUntil = Time.time + seconds;
            _agent.isStopped = true;
            _nextAttack = Mathf.Max(_nextAttack, _staggerUntil);
        }

        /// <summary>Host: atrai o zumbi para um ponto por alguns segundos (bomba de barulho, explosao).</summary>
        public void Lure(Vector3 point, float seconds)
        {
            if (!IsServer || _dead.Value || seconds <= 0f) return;
            _lurePoint = point;
            _lureUntil = Mathf.Max(_lureUntil, Time.time + seconds);
            _alerted = true; // depois do barulho continua cacando
            _nextThink = 0f;
        }

        /// <summary>Host: manda o zumbi atras de um jogador (horda, barulho) sem desistir pela distancia.</summary>
        public void Alert(PlayerHealth target)
        {
            if (!IsServer || _dead.Value) return;
            _alerted = true;
            if (target != null) _target = target;
            _nextThink = 0f;
        }

        private void Die()
        {
            if (_dead.Value) return;
            // Marca morto ANTES da habilidade de morte: a explosao do Inchado nao pode atingir ele mesmo (recursao).
            _dead.Value = true;
            if (_lastAttacker != Combat.DamageInfo.NoAttacker) Level.MatchStats.AddKill(_lastAttacker);
            if (ability != null) ability.ServerOnDeath();
            // Especiais sempre dropam algo (GDD seção 6). Drop raro de zumbi comum entra com o diretor (loot dinamico).
            if (data.IsSpecial) Interaction.LootDrop.Drop(transform.position);
            _target = null;
            _despawnAt = Time.time + DespawnDelay;
            if (_agent.enabled)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        private static PlayerHealth FindPlayer(ulong clientId)
        {
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                if (players[i] != null && players[i].OwnerClientId == clientId) return players[i];
            }
            return null;
        }
    }
}
