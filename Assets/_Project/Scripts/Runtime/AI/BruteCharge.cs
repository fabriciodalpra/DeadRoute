using DeadRoute.Combat;
using DeadRoute.Player;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Brutamontes (GDD seção 8): para, avisa e investe em linha reta. Quem estiver no caminho leva dano pesado.
    /// Bate na parede = fim da investida. Resposta do grupo: desviar e atirar nas costas (ponto fraco).
    /// Alcance = AbilityRange; percurso em AbilityDuration; dano = AbilityPower; raio de impacto = AbilityRadius.
    /// Longe demais para investir (ate SecondaryRange): arranca entulho do chao e arremessa onde o jogador esta
    /// (SecondaryPower de dano e derruba em SecondaryRadius). Resposta: sair do ponto marcado ou se esconder.
    /// </summary>
    public class BruteCharge : SpecialAbility
    {
        private const float MinChargeDistance = 4f;
        private const float RockSpeed = 16f;
        private enum State { Idle, Windup, Charging, ThrowWindup }

        private readonly PlayerHealth[] _hit = new PlayerHealth[4];
        private State _state;
        private float _stateEnds;
        private Vector3 _direction;
        private int _hitCount;
        private float _nextThrow;
        private Vector3 _throwPoint;
        private float _rockLandsAt = -1f;
        private Vector3 _rockPoint;

        protected override void ServerReset()
        {
            _state = State.Idle;
            _rockLandsAt = -1f;
            _nextThrow = Time.time + 3f;
        }

        public override bool ServerTick()
        {
            if (_rockLandsAt > 0f && Time.time >= _rockLandsAt)
            {
                _rockLandsAt = -1f;
                RockImpact(_rockPoint);
            }

            switch (_state)
            {
                case State.ThrowWindup:
                    var aimAt = Zombie.Target != null ? Zombie.Target.transform.position : _throwPoint;
                    FaceTowards(aimAt);
                    if (Time.time < _stateEnds) return true;
                    _state = State.Idle;
                    SetTelegraph(false);
                    Throw(aimAt);
                    ResumeMoving();
                    return true;

                case State.Windup:
                    FaceTowards(transform.position + _direction);
                    if (Time.time < _stateEnds) return true;
                    _state = State.Charging;
                    _stateEnds = Time.time + Data.AbilityDuration;
                    _hitCount = 0;
                    SetTelegraph(false);
                    return true;

                case State.Charging:
                    Charge();
                    return true;
            }

            var target = Zombie.Target;
            if (target == null || Zombie.IsStaggered) return false;
            var distance = FlatDistance(target.transform.position);

            // Longe para a investida: arremessa entulho.
            if (Data.SecondaryRange > 0f && Time.time >= _nextThrow && distance > Data.AbilityRange * 0.8f
                && distance <= Data.SecondaryRange && HasLineOfSight(target))
            {
                _state = State.ThrowWindup;
                _stateEnds = Time.time + Data.SecondaryWindup;
                _throwPoint = target.transform.position;
                StopMoving();
                SetTelegraph(true);
                return true;
            }

            if (!CooldownReady || distance < MinChargeDistance || distance > Data.AbilityRange || !HasLineOfSight(target)) return false;

            _direction = target.transform.position - transform.position;
            _direction.y = 0f;
            _direction.Normalize();
            _state = State.Windup;
            _stateEnds = Time.time + Data.AbilityWindup;
            StopMoving();
            SetTelegraph(true);
            return true;
        }

        private void Charge()
        {
            var speed = Data.AbilityRange / Mathf.Max(0.1f, Data.AbilityDuration);
            var before = transform.position;
            Zombie.Agent.Move(_direction * speed * Time.deltaTime);
            var moved = (transform.position - before).magnitude;

            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.CanReceiveDamage || WasHit(p)) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > Data.AbilityRadius * Data.AbilityRadius) continue;
                if (_hitCount < _hit.Length) _hit[_hitCount++] = p;
                p.ApplyDamage(new DamageInfo(Data.AbilityPower, DamageSource.Enemy, point: transform.position, direction: _direction));
            }

            // Parede ou fim do percurso: acaba e fica um instante atordoado (janela para os jogadores).
            if (Time.time >= _stateEnds || moved < speed * Time.deltaTime * 0.25f)
            {
                _state = State.Idle;
                StartCooldown();
                for (var i = 0; i < _hit.Length; i++) _hit[i] = null;
                ResumeMoving();
                Zombie.Stagger(-_direction, 0.2f, 0.8f);
            }
        }

        private void Throw(Vector3 point)
        {
            _nextThrow = Time.time + Data.SecondaryCooldown;
            var from = transform.position + Vector3.up * 2.4f;
            var flight = Mathf.Clamp(Vector3.Distance(from, point) / RockSpeed, 0.5f, 1.6f);
            _rockPoint = point;
            _rockLandsAt = Time.time + flight;
            RockFxRpc(from, point, flight);
        }

        private void RockImpact(Vector3 point)
        {
            var players = PlayerHealth.All;
            var radiusSqr = Data.SecondaryRadius * Data.SecondaryRadius;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.CanReceiveDamage) continue;
                var away = p.transform.position - point;
                away.y = 0f;
                if (away.sqrMagnitude > radiusSqr) continue;
                p.ApplyDamage(new DamageInfo(Data.SecondaryPower, DamageSource.Enemy, point: point,
                    direction: away.sqrMagnitude > 0.001f ? away.normalized : transform.forward));
            }
            ImpactFxRpc(point, Data.SecondaryRadius);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RockFxRpc(Vector3 from, Vector3 to, float flight)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Rock, from);
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowRock(from, to, flight);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ImpactFxRpc(Vector3 point, float radius)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Shove, point);
        }

        private bool WasHit(PlayerHealth p)
        {
            for (var i = 0; i < _hitCount; i++) if (_hit[i] == p) return true;
            return false;
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            _state = State.Idle;
        }
    }
}
