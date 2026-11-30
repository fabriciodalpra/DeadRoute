using DeadRoute.Combat;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Agarrador (GDD seção 8): avisa e prende um jogador de longe, puxando-o ate si e causando dano. Preso nao anda nem
    /// atira; só um ALIADO solta (qualquer dano ou empurrao de outro jogador no Agarrador). A lingua é desenhada em
    /// todos os aparelhos a partir do alvo replicado.
    /// </summary>
    public class GrabberAbility : SpecialAbility
    {
        private const float DamageTick = 0.5f;
        private const float ReachDistance = 1.3f;
        private const ulong None = ulong.MaxValue;

        [SerializeField] private LineRenderer tongue;

        private readonly NetworkVariable<ulong> _grabbedId = new(None);

        private bool _winding;
        private float _windupEnds;
        private PlayerHealth _victim;
        private PlayerRestraint _restraint;
        private float _nextDamage;
        private float _nextRepath;

        protected override void ServerReset()
        {
            Release();
            _winding = false;
            NextAbilityAt = Time.time + 1.5f; // agarra cedo: é a ameaca dele
        }

        public override bool ServerTick()
        {
            if (_victim != null)
            {
                Hold();
                return true;
            }

            var target = Zombie.Target;
            if (_winding)
            {
                if (target != null) FaceTowards(target.transform.position);
                if (Time.time < _windupEnds) return true;
                _winding = false;
                SetTelegraph(false);
                if (target != null && HasLineOfSight(target) && FlatDistance(target.transform.position) <= Data.AbilityRange * 1.2f)
                {
                    Grab(target);
                }
                else
                {
                    StartCooldown();
                    ResumeMoving();
                }
                return true;
            }

            if (target == null || Zombie.IsStaggered || !target.IsAlive) return false;
            var distance = FlatDistance(target.transform.position);
            var alreadyGrabbed = target.TryGetComponent<PlayerRestraint>(out var r) && r.IsGrabbed;
            var canGrab = CooldownReady && !alreadyGrabbed && distance >= 2f && distance <= Data.AbilityRange && HasLineOfSight(target);

            if (!canGrab)
            {
                // Esperando a habilidade: fica a meia distancia (morde só se o jogador encostar).
                if (distance <= Data.AttackRange) return false;
                if (Time.time >= _nextRepath)
                {
                    _nextRepath = Time.time + 0.5f;
                    KeepDistance(target, 4f, Data.AbilityRange * 0.85f);
                }
                return true;
            }

            _winding = true;
            _windupEnds = Time.time + Data.AbilityWindup;
            StopMoving();
            SetTelegraph(true);
            return true;
        }

        private void Grab(PlayerHealth target)
        {
            if (!target.TryGetComponent(out _restraint)) return;
            _victim = target;
            _grabbedId.Value = target.NetworkObjectId;
            _restraint.ServerGrab(NetworkObjectId, transform.position);
            _nextDamage = Time.time + DamageTick;
            Debug.Log($"[Dead Route] Agarrador prendeu o jogador {target.OwnerClientId}.");
        }

        private void Hold()
        {
            if (_victim == null || !_victim.IsSpawned || !_victim.IsAlive || Zombie.IsStaggered)
            {
                Release();
                return;
            }

            StopMoving();
            FaceTowards(_victim.transform.position);
            _restraint.ServerUpdatePull(transform.position);

            if (FlatDistance(_victim.transform.position) <= ReachDistance && Time.time >= _nextDamage)
            {
                _nextDamage = Time.time + DamageTick;
                _victim.ApplyDamage(new DamageInfo(Data.AbilityPower * DamageTick, DamageSource.Enemy, point: transform.position));
            }
        }

        public override void ServerOnDamaged(in DamageInfo damage)
        {
            // Só o aliado solta: o preso atirando nao conta.
            if (_victim == null || !damage.FromPlayer || damage.AttackerClientId == _victim.OwnerClientId) return;
            Release();
            Zombie.Stagger(damage.Direction, 0.6f, 1f);
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            Release();
        }

        private void Release()
        {
            if (_restraint != null) _restraint.ServerRelease(NetworkObjectId);
            if (_victim != null)
            {
                StartCooldown();
                ResumeMoving();
            }
            _victim = null;
            _restraint = null;
            if (IsServer && _grabbedId.Value != None) _grabbedId.Value = None;
        }

        protected override void Update()
        {
            base.Update();
            if (tongue == null) return;
            NetworkObject victim = null;
            var id = _grabbedId.Value;
            var show = id != None && NetworkManager != null && NetworkManager.SpawnManager != null
                       && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out victim);
            if (tongue.enabled != show) tongue.enabled = show;
            if (!show) return;
            tongue.SetPosition(0, transform.position + Vector3.up * 1.4f);
            tongue.SetPosition(1, victim.transform.position + Vector3.up * 1.1f);
        }
    }
}
