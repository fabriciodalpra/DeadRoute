using DeadRoute.Combat;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Saltador (especial): rodeia o grupo a meia distancia, agacha (aviso de AbilityWindup) e salta de longe
    /// (ate AbilityRange) em cima de um jogador. Acertou: prende no chao e rasga (AbilityPower por segundo); o preso
    /// nao anda nem atira e só um ALIADO solta (tiro ou empurrao no Saltador). Errou: fica atordoado um instante.
    /// O arco do pulo é desenhado em todos os aparelhos a partir do inicio replicado.
    /// </summary>
    public class PouncerAbility : SpecialAbility
    {
        private const float LeapSpeed = 13f;
        private const float LeapHeight = 1.8f;
        private const float CatchRadius = 1.4f;
        private const float DamageTick = 0.5f;
        private const float MinLeapDistance = 3.5f;

        private enum State { Stalk, Crouch, Leap, Pin }

        private readonly NetworkVariable<bool> _crouched = new();
        private readonly NetworkVariable<double> _leapStart = new(-1);
        private readonly NetworkVariable<float> _leapDuration = new();

        private State _state;
        private float _stateEnds;
        private Vector3 _from;
        private Vector3 _to;
        private float _leapStartLocal;
        private PlayerHealth _victim;
        private PlayerRestraint _restraint;
        private float _nextDamage;
        private float _nextRepath;
        private Vector3 _visualBase;
        private bool _hasVisualBase;

        public override bool IsCrouching => _crouched.Value;

        protected override void Awake()
        {
            base.Awake();
            if (Visual != null) { _visualBase = Visual.localPosition; _hasVisualBase = true; }
        }

        protected override void ServerReset()
        {
            Release();
            _state = State.Stalk;
            _crouched.Value = false;
            _leapStart.Value = -1;
            NextAbilityAt = Time.time + 2f;
        }

        public override bool ServerTick()
        {
            switch (_state)
            {
                case State.Crouch: return Crouch();
                case State.Leap: return Leap();
                case State.Pin: return Pin();
            }

            var target = Zombie.Target;
            if (target == null || !target.IsAlive || Zombie.IsStaggered) return false;
            var distance = FlatDistance(target.transform.position);
            var taken = target.TryGetComponent<PlayerRestraint>(out var r) && r.IsGrabbed;
            if (CooldownReady && !taken && distance >= MinLeapDistance && distance <= Data.AbilityRange && HasLineOfSight(target))
            {
                _state = State.Crouch;
                _stateEnds = Time.time + Data.AbilityWindup;
                _crouched.Value = true;
                StopMoving();
                SetTelegraph(true);
                return true;
            }

            if (distance <= Data.AttackRange) return false; // encostou: arranha como zumbi comum
            if (Time.time >= _nextRepath)
            {
                _nextRepath = Time.time + 0.5f;
                KeepDistance(target, MinLeapDistance + 1.5f, Data.AbilityRange * 0.8f);
            }
            return true;
        }

        private bool Crouch()
        {
            var target = Zombie.Target;
            if (target != null) FaceTowards(target.transform.position);
            if (Time.time < _stateEnds) return true;
            SetTelegraph(false);
            _crouched.Value = false;
            if (target == null || !target.IsAlive)
            {
                _state = State.Stalk;
                StartCooldown();
                ResumeMoving();
                return true;
            }
            _from = transform.position;
            _to = target.transform.position;
            var duration = Mathf.Clamp(FlatDistance(_to) / LeapSpeed, 0.3f, 0.9f);
            _leapDuration.Value = duration;
            _leapStart.Value = NetworkManager.ServerTime.Time;
            _leapStartLocal = Time.time;
            _stateEnds = Time.time + duration;
            _state = State.Leap;
            LeapFxRpc();
            return true;
        }

        private bool Leap()
        {
            var t = Mathf.Clamp01((Time.time - _leapStartLocal) / Mathf.Max(0.05f, _leapDuration.Value));
            var desired = Vector3.Lerp(_from, _to, t);
            var step = desired - transform.position;
            step.y = 0f;
            var agent = Zombie.Agent;
            if (agent.enabled && agent.isOnNavMesh) agent.Move(step);
            FaceTowards(_to);

            // Pega quem estiver no caminho (o alvo ou outro jogador).
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.IsAlive) continue;
                var d = p.transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > CatchRadius * CatchRadius) continue;
                if (!p.TryGetComponent<PlayerRestraint>(out var restraint) || restraint.IsGrabbed) continue;
                EndLeap();
                Catch(p, restraint);
                return true;
            }

            if (t >= 1f)
            {
                EndLeap();
                _state = State.Stalk;
                StartCooldown();
                ResumeMoving();
                Zombie.Stagger(-transform.forward, 0.3f, 0.9f); // errou: janela para atirar
            }
            return true;
        }

        private void EndLeap()
        {
            _leapStart.Value = -1;
        }

        private void Catch(PlayerHealth victim, PlayerRestraint restraint)
        {
            _victim = victim;
            _restraint = restraint;
            _state = State.Pin;
            _nextDamage = Time.time + DamageTick;
            StopMoving();
            _restraint.ServerGrab(NetworkObjectId, transform.position);
            Debug.Log($"[Dead Route] Saltador prendeu o jogador {victim.OwnerClientId}.");
        }

        private bool Pin()
        {
            if (_victim == null || !_victim.IsSpawned || _victim.State == LifeState.Dead || Zombie.IsStaggered)
            {
                Release();
                return true;
            }
            StopMoving();
            FaceTowards(_victim.transform.position);
            _restraint.ServerUpdatePull(transform.position);
            if (Time.time >= _nextDamage)
            {
                _nextDamage = Time.time + DamageTick;
                _victim.ApplyDamage(new DamageInfo(Data.AbilityPower * DamageTick, DamageSource.Enemy, point: transform.position));
            }
            return true;
        }

        public override void ServerOnDamaged(in DamageInfo damage)
        {
            if (_victim == null || !damage.FromPlayer || damage.AttackerClientId == _victim.OwnerClientId) return;
            var away = transform.position - _victim.transform.position;
            Release();
            Zombie.Stagger(away, 2f, 1.2f);
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            Release();
            if (IsServer)
            {
                _crouched.Value = false;
                _leapStart.Value = -1;
            }
        }

        private void Release()
        {
            if (_restraint != null) _restraint.ServerRelease(NetworkObjectId);
            if (_victim != null)
            {
                StartCooldown();
                ResumeMoving();
                _state = State.Stalk;
            }
            _victim = null;
            _restraint = null;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void LeapFxRpc()
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Pouncer, transform.position);
        }

        protected override void Update()
        {
            base.Update();
            if (!_hasVisualBase || !IsSpawned) return;
            var start = _leapStart.Value;
            var height = 0f;
            if (start >= 0)
            {
                var t = (float)((NetworkManager.ServerTime.Time - start) / Mathf.Max(0.05f, _leapDuration.Value));
                if (t > 0f && t < 1f) height = 4f * LeapHeight * t * (1f - t);
            }
            var wanted = _visualBase + Vector3.up * height;
            if (Visual.localPosition != wanted) Visual.localPosition = wanted;
        }
    }
}
