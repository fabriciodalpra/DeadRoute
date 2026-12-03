using DeadRoute.AI;
using DeadRoute.Combat;
using DeadRoute.Core;
using DeadRoute.Interaction;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Empurrao com qualquer arma: afasta e atordoa os zumbis num cone na frente do jogador.
    /// Dono pede com a direcao da mira; host valida recarga e estado e aplica. Numeros em PlayerData.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerShove : NetworkBehaviour
    {
        private PlayerHealth _actorHealth;
        /// <summary>Identidade para dano/estatisticas (bot ajudante tem a sua; ver PlayerHealth.ActorId).</summary>
        private ulong Actor => (_actorHealth != null ? _actorHealth : (_actorHealth = GetComponent<PlayerHealth>())) is { } h ? h.ActorId : OwnerClientId;

        private const int MaxHits = 24;

        [SerializeField] private LayerMask hitMask = ~0;

        private readonly Collider[] _hits = new Collider[MaxHits];
        private readonly ZombieAgent[] _affected = new ZombieAgent[MaxHits];

        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerHealth _health;
        private PlayerRevive _revive;
        private float _ownerReadyAt;
        private float _serverReadyAt;

        /// <summary>Em todos os aparelhos: alguem empurrou (para animacao/som).</summary>
        public event System.Action<Vector3> Shoved;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _input = GetComponent<PlayerInputReader>();
            TryGetComponent(out _health);
            TryGetComponent(out _revive);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !_input.ShovePressed) return;
            if (!CanShove() || Time.time < _ownerReadyAt) return;

            _ownerReadyAt = Time.time + Cooldown();
            ShoveRpc(_controller.AimDirection);
        }

        private bool CanShove()
        {
            if (_health != null && !_health.IsAlive) return false;
            if (TryGetComponent<PlayerRestraint>(out var restraint) && restraint.IsGrabbed) return false;
            return _revive == null || !_revive.IsReviving;
        }

        [Rpc(SendTo.Server)]
        private void ShoveRpc(Vector3 aim, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !CanShove()) return;
            // Pequena folga para o atraso de rede entre o pedido do dono e o relogio do host.
            if (Time.time < _serverReadyAt - 0.1f) return;
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules == null) return;
            _serverReadyAt = Time.time + rules.ShoveCooldown;

            aim.y = 0f;
            if (aim.sqrMagnitude < 0.0001f) aim = transform.forward;
            aim.Normalize();

            var center = transform.position;
            var count = Physics.OverlapSphereNonAlloc(center + Vector3.up, rules.ShoveRange, _hits, hitMask, QueryTriggerInteraction.Ignore);
            var minDot = Mathf.Cos(rules.ShoveAngle * 0.5f * Mathf.Deg2Rad);
            var affected = 0;

            for (var i = 0; i < count; i++)
            {
                var zombie = _hits[i].GetComponentInParent<ZombieAgent>();
                if (zombie == null || !zombie.CanReceiveDamage || AlreadyAffected(zombie, affected)) continue;

                var toZombie = zombie.transform.position - center;
                toZombie.y = 0f;
                if (toZombie.sqrMagnitude > 0.01f && Vector3.Dot(aim, toZombie.normalized) < minDot) continue;

                _affected[affected++] = zombie;
                var push = toZombie.sqrMagnitude > 0.01f ? toZombie.normalized : aim;
                zombie.ApplyDamage(new DamageInfo(rules.ShoveDamage, DamageSource.Player, Actor,
                    zombie.transform.position, push, false, rules.ShoveKnockback, rules.ShoveStaggerSeconds));
            }

            for (var i = 0; i < affected; i++) _affected[i] = null;
            ShovedRpc(aim);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShovedRpc(Vector3 aim)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Shove, transform.position);
            Shoved?.Invoke(aim);
        }

        private bool AlreadyAffected(ZombieAgent zombie, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (_affected[i] == zombie) return true;
            }
            return false;
        }

        private static float Cooldown()
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            return rules != null ? rules.ShoveCooldown : 0.8f;
        }
    }
}
