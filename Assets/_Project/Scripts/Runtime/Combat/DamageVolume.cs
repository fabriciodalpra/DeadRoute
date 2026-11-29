using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Area que causa dano por segundo a tudo que for <see cref="IDamageable"/> dentro dela (fogo, acido, perigo de teste).
    /// Roda só no host. Usa OverlapBox em intervalos fixos em vez de eventos de trigger, porque jogadores remotos
    /// se movem por NetworkTransform e nao geram eventos de fisica no host.
    /// </summary>
    public class DamageVolume : MonoBehaviour
    {
        private const int MaxHits = 16;

        [Tooltip("Dano por segundo. Futuramente vem do ItemData (molotov) ou EnemyData (acido).")]
        [Min(0)] [SerializeField] private float damagePerSecond = 10f;
        [Min(0.1f)] [SerializeField] private float tickInterval = 0.5f;
        [SerializeField] private Vector3 size = new Vector3(3f, 2f, 3f);
        [SerializeField] private LayerMask targetLayers = ~0;
        [SerializeField] private DamageSource source = DamageSource.Environment;

        private ulong _attackerClientId = DamageInfo.NoAttacker;

        private readonly Collider[] _hits = new Collider[MaxHits];
        private float _timer;

        public void Configure(float dps, Vector3 boxSize, DamageSource damageSource, ulong attackerClientId = DamageInfo.NoAttacker)
        {
            damagePerSecond = dps;
            size = boxSize;
            source = damageSource;
            _attackerClientId = attackerClientId;
            _timer = 0f;
        }

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            _timer += Time.deltaTime;
            if (_timer < tickInterval) return;
            _timer -= tickInterval;

            var count = Physics.OverlapBoxNonAlloc(transform.position, size * 0.5f, _hits, transform.rotation,
                targetLayers, QueryTriggerInteraction.Ignore);
            if (damagePerSecond <= 0f) return;
            var damage = new DamageInfo(damagePerSecond * tickInterval, source, _attackerClientId, transform.position);

            for (var i = 0; i < count; i++)
            {
                if (_hits[i].TryGetComponent<IDamageable>(out var target) && target.CanReceiveDamage)
                {
                    target.ApplyDamage(damage);
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.35f, 0f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, size);
        }
    }
}
