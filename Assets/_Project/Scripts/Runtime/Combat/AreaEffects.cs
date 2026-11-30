using DeadRoute.AI;
using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>Efeitos de area no host (granada, barulho). Buffers fixos, sem alocacao.</summary>
    public static class AreaEffects
    {
        private const int MaxHits = 64;
        private static readonly Collider[] Hits = new Collider[MaxHits];
        private static readonly IDamageable[] Done = new IDamageable[MaxHits];

        /// <summary>Explosao: dano igual em todos no raio e empurra para fora. Jogadores levam pelo fogo amigo.</summary>
        public static void Explode(Vector3 center, float radius, float damage, ulong attackerClientId,
            float knockback, float staggerSeconds, LayerMask mask, DamageSource source = DamageSource.Player)
        {
            var count = Physics.OverlapSphereNonAlloc(center, radius, Hits, mask, QueryTriggerInteraction.Ignore);
            var done = 0;
            for (var i = 0; i < count; i++)
            {
                var target = Hits[i].GetComponentInParent<IDamageable>();
                if (target == null || !target.CanReceiveDamage || Contains(target, done)) continue;
                Done[done++] = target;

                var targetPos = ((Component)target).transform.position;
                var away = targetPos - center;
                away.y = 0f;
                target.ApplyDamage(new DamageInfo(damage, source, attackerClientId, targetPos,
                    away.sqrMagnitude > 0.001f ? away.normalized : Vector3.forward, false, knockback, staggerSeconds));
            }
            for (var i = 0; i < done; i++) Done[i] = null;
        }

        /// <summary>Atrai zumbis vivos no raio para o ponto.</summary>
        public static int LureZombies(Vector3 point, float radius, float seconds)
        {
            var radiusSqr = radius * radius;
            var lured = 0;
            var zombies = ZombieAgent.Active;
            for (var i = 0; i < zombies.Count; i++)
            {
                var zombie = zombies[i];
                if (zombie.IsDead || (zombie.transform.position - point).sqrMagnitude > radiusSqr) continue;
                zombie.Lure(point, seconds);
                lured++;
            }
            return lured;
        }

        private static bool Contains(IDamageable target, int count)
        {
            for (var i = 0; i < count; i++)
            {
                if (ReferenceEquals(Done[i], target)) return true;
            }
            return false;
        }
    }
}
