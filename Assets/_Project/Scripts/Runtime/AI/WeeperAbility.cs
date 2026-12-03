using DeadRoute.Combat;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Chorona (especial): fica sentada chorando no caminho e nao caca ninguem. Jogadores por perto (AbilityRange) vao
    /// enchendo a raiva dela, mais rapido quanto mais perto; atirar nela enfurece na hora. Furiosa, grita (aviso de
    /// AbilityWindup), corre muito (ChaseSpeed) atras de quem a irritou e derruba com um golpe (AbilityPower). Depois
    /// rasga o caido por AbilityDuration e foge para chorar em outro canto. Resposta: contornar no silencio ou
    /// juntar o grupo e matar de uma vez.
    /// </summary>
    public class WeeperAbility : SpecialAbility
    {
        private const float RageDecay = 0.12f;
        private const float RageGain = 0.9f;
        private const float WarnRage = 0.45f;
        private const float FleeDistance = 26f;
        private const float RepathInterval = 0.25f;

        private enum State { Crying, Startled, Rampage, Mauling, Fleeing }

        private readonly NetworkVariable<bool> _crouched = new(true);

        private State _state;
        private float _rage;
        private float _stateEnds;
        private PlayerHealth _victim;
        private float _nextHit;
        private float _nextRepath;

        public override bool IsCrouching => _crouched.Value;
        /// <summary>Host: raiva atual 0-1 (testes e HUD de depuracao).</summary>
        public float Rage => _rage;

        protected override void ServerReset() => Calm();

        private void Calm()
        {
            _state = State.Crying;
            _rage = 0f;
            _victim = null;
            _crouched.Value = true;
            SetTelegraph(false);
        }

        public override bool ServerTick()
        {
            switch (_state)
            {
                case State.Crying: Cry(); break;
                case State.Startled:
                    StopMoving();
                    if (_victim != null) FaceTowards(_victim.transform.position);
                    if (Time.time >= _stateEnds)
                    {
                        _state = State.Rampage;
                        SetTelegraph(false);
                        ResumeMoving();
                    }
                    break;
                case State.Rampage: Rampage(); break;
                case State.Mauling: Maul(); break;
                case State.Fleeing: Flee(); break;
            }
            return true; // nunca usa a IA comum
        }

        private void Cry()
        {
            StopMoving();
            Zombie.Target = null;
            var players = PlayerHealth.All;
            var range = Mathf.Max(0.1f, Data.AbilityRange);
            var gain = 0f;
            PlayerHealth closest = null;
            var closestSqr = float.MaxValue;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.IsAlive) continue;
                var sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (sqr > range * range) continue;
                gain += 1f - Mathf.Sqrt(sqr) / range;
                if (sqr < closestSqr) { closestSqr = sqr; closest = p; }
            }
            _rage = Mathf.Clamp01(_rage + (gain > 0f ? gain * RageGain : -RageDecay) * Time.deltaTime);
            SetTelegraph(_rage >= WarnRage);
            if (_rage >= 1f && closest != null) Startle(closest);
        }

        private void Startle(PlayerHealth victim)
        {
            _victim = victim;
            _state = State.Startled;
            _stateEnds = Time.time + Data.AbilityWindup;
            _crouched.Value = false;
            SetTelegraph(true);
            Debug.Log($"[Dead Route] Chorona enfurecida com o jogador {victim.OwnerClientId}.");
        }

        private void Rampage()
        {
            if (_victim == null || !_victim.CanReceiveDamage)
            {
                StartFlee();
                return;
            }
            Zombie.Target = _victim;
            var agent = Zombie.Agent;
            agent.speed = Data.ChaseSpeed * Zombie.SpeedMultiplier;
            if (Time.time >= _nextRepath && agent.isOnNavMesh)
            {
                _nextRepath = Time.time + RepathInterval;
                agent.SetDestination(_victim.transform.position);
            }
            if (FlatDistance(_victim.transform.position) > Data.AttackRange) return;

            FaceTowards(_victim.transform.position);
            var dir = _victim.transform.position - transform.position;
            dir.y = 0f;
            _victim.ApplyDamage(new DamageInfo(Data.AbilityPower, DamageSource.Enemy, point: transform.position,
                direction: dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward));
            _state = State.Mauling;
            _stateEnds = Time.time + Data.AbilityDuration;
            _nextHit = Time.time + Data.AttackInterval;
            StopMoving();
        }

        private void Maul()
        {
            StopMoving();
            if (_victim == null || !_victim.CanReceiveDamage || Time.time >= _stateEnds)
            {
                StartFlee();
                return;
            }
            FaceTowards(_victim.transform.position);
            if (Time.time < _nextHit) return;
            _nextHit = Time.time + Data.AttackInterval;
            _victim.ApplyDamage(new DamageInfo(Data.AttackDamage, DamageSource.Enemy, point: transform.position));
        }

        private void StartFlee()
        {
            _state = State.Fleeing;
            _victim = null;
            _stateEnds = Time.time + 12f;
            ResumeMoving();
        }

        private void Flee()
        {
            Zombie.Target = null;
            var agent = Zombie.Agent;
            agent.speed = Data.ChaseSpeed * 0.8f;
            var nearestSqr = NearestPlayer(out var nearest);
            if (nearest == null || nearestSqr > FleeDistance * FleeDistance || Time.time >= _stateEnds)
            {
                Calm();
                return;
            }
            if (Time.time < _nextRepath || !agent.isOnNavMesh) return;
            _nextRepath = Time.time + 0.5f;
            var away = transform.position - nearest.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            agent.SetDestination(transform.position + away.normalized * 10f);
        }

        private float NearestPlayer(out PlayerHealth nearest)
        {
            nearest = null;
            var best = float.MaxValue;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p.State == LifeState.Dead) continue;
                var sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (sqr < best) { best = sqr; nearest = p; }
            }
            return best;
        }

        public override void ServerOnDamaged(in DamageInfo damage)
        {
            // Tiro (ou empurrao) acorda na hora e ela vai atras de quem atirou.
            if (!damage.FromPlayer || (_state != State.Crying && _state != State.Fleeing)) return;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p != null && p.OwnerClientId == damage.AttackerClientId && p.CanReceiveDamage)
                {
                    _rage = 1f;
                    Startle(p);
                    return;
                }
            }
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            _victim = null;
            _crouched.Value = false;
        }
    }
}
