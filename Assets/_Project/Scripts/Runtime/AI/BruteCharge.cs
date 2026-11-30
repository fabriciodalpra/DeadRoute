using DeadRoute.Combat;
using DeadRoute.Player;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Brutamontes (GDD seção 8): para, avisa e investe em linha reta. Quem estiver no caminho leva dano pesado.
    /// Bate na parede = fim da investida. Resposta do grupo: desviar e atirar nas costas (ponto fraco).
    /// Alcance = AbilityRange; percurso em AbilityDuration; dano = AbilityPower; raio de impacto = AbilityRadius.
    /// </summary>
    public class BruteCharge : SpecialAbility
    {
        private const float MinChargeDistance = 4f;
        private enum State { Idle, Windup, Charging }

        private readonly PlayerHealth[] _hit = new PlayerHealth[4];
        private State _state;
        private float _stateEnds;
        private Vector3 _direction;
        private int _hitCount;

        protected override void ServerReset() => _state = State.Idle;

        public override bool ServerTick()
        {
            switch (_state)
            {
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
            if (target == null || !CooldownReady || Zombie.IsStaggered) return false;
            var distance = FlatDistance(target.transform.position);
            if (distance < MinChargeDistance || distance > Data.AbilityRange || !HasLineOfSight(target)) return false;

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
