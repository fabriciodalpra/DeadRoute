using DeadRoute.Combat;
using DeadRoute.Data;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Base das habilidades de especiais. Roda no host a partir de <see cref="ZombieAgent"/>; o aviso (telegraph) é
    /// replicado e o filho Visual pulsa em todos os aparelhos. Numeros vem de EnemyData (Ability*).
    /// </summary>
    [RequireComponent(typeof(ZombieAgent))]
    public abstract class SpecialAbility : NetworkBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private LayerMask sightMask = ~0;

        private readonly NetworkVariable<bool> _telegraph = new();
        private Vector3 _visualScale;

        protected ZombieAgent Zombie { get; private set; }
        protected EnemyData Data => Zombie.Data;
        protected float NextAbilityAt { get; set; }
        public bool IsTelegraphing => _telegraph.Value;
        /// <summary>Agachado/no chao (Chorona chorando, Saltador preparando o pulo). Animacao lê em todos os aparelhos.</summary>
        public virtual bool IsCrouching => false;
        protected Transform Visual => visual;

        protected virtual void Awake()
        {
            Zombie = GetComponent<ZombieAgent>();
            if (visual == null) visual = transform.Find("Visual");
            if (visual != null) _visualScale = visual.localScale;
        }

        public override void OnNetworkSpawn()
        {
            if (visual != null) visual.localScale = _visualScale;
            if (!IsServer) return;
            _telegraph.Value = false;
            NextAbilityAt = Time.time + Data.AbilityCooldown * 0.5f;
            ServerReset();
        }

        /// <summary>Host, todo frame depois do Think. True = a habilidade controla o zumbi neste frame.</summary>
        public abstract bool ServerTick();

        public virtual void ServerOnDamaged(in DamageInfo damage) { }
        /// <summary>Host: dano final antes de aplicar (armadura do boss). Padrao: sem mudanca.</summary>
        public virtual float ServerModifyDamage(in DamageInfo damage) => damage.Amount;
        public virtual void ServerOnDeath() { SetTelegraph(false); }
        protected virtual void ServerReset() { }

        protected void SetTelegraph(bool on)
        {
            if (IsServer && _telegraph.Value != on) _telegraph.Value = on;
        }

        protected bool CooldownReady => Time.time >= NextAbilityAt;
        protected void StartCooldown() => NextAbilityAt = Time.time + Data.AbilityCooldown;

        protected float FlatDistance(Vector3 point)
        {
            var d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        protected bool HasLineOfSight(PlayerHealth target)
        {
            if (target == null) return false;
            var from = transform.position + Vector3.up * 1.4f;
            var to = target.transform.position + Vector3.up * 1.2f;
            if (!Physics.Linecast(from, to, out var hit, sightMask, QueryTriggerInteraction.Ignore)) return true;
            return hit.transform.IsChildOf(target.transform) || hit.transform.IsChildOf(transform);
        }

        protected void FaceTowards(Vector3 point)
        {
            var dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 540f * Time.deltaTime);
            }
        }

        protected void StopMoving()
        {
            var agent = Zombie.Agent;
            if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
        }

        protected void ResumeMoving()
        {
            var agent = Zombie.Agent;
            if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
        }

        /// <summary>Mantem distancia do alvo (cuspidor, gritador): se aproxima ou recua pelo NavMesh.</summary>
        protected void KeepDistance(PlayerHealth target, float min, float max)
        {
            if (target == null) return;
            var agent = Zombie.Agent;
            if (!agent.enabled || !agent.isOnNavMesh) return;
            var away = transform.position - target.transform.position;
            away.y = 0f;
            var dist = away.magnitude;
            if (dist < min && dist > 0.01f) agent.SetDestination(transform.position + away / dist * (min - dist + 2f));
            else if (dist > max) agent.SetDestination(target.transform.position);
            else agent.ResetPath();
        }

        protected virtual void Update()
        {
            if (visual == null) return;
            if (_telegraph.Value)
            {
                var pulse = 1f + 0.12f * Mathf.Sin(Time.time * 28f);
                visual.localScale = new Vector3(_visualScale.x * pulse, _visualScale.y, _visualScale.z * pulse);
            }
            else if (visual.localScale != _visualScale)
            {
                visual.localScale = _visualScale;
            }
        }
    }
}
