using UnityEngine;

namespace DeadRoute.Combat
{
    /// <summary>
    /// Raycast de bala com penetracao. No host aplica dano; nos clientes só calcula o ponto final do traçante.
    /// Buffer fixo, sem alocacao.
    /// </summary>
    public static class HitscanResolver
    {
        private const int MaxHits = 24;
        private static readonly RaycastHit[] Hits = new RaycastHit[MaxHits];

        public struct Shot
        {
            public Vector3 Origin;
            public Vector3 Direction;
            public float Range;
            public int Penetration;
            public float Damage;
            public float WeakPointMultiplier;
            public ulong AttackerClientId;
            public float Knockback;
            public float StaggerSeconds;
            public Transform IgnoreRoot;
        }

        /// <summary>Resolve um projetil. Retorna o ponto final (parede, ultimo alvo ou alcance maximo).</summary>
        public static Vector3 Resolve(in Shot shot, LayerMask mask, bool applyDamage)
        {
            var count = Physics.RaycastNonAlloc(shot.Origin, shot.Direction, Hits, shot.Range, mask, QueryTriggerInteraction.Ignore);
            SortByDistance(count);

            var end = shot.Origin + shot.Direction * shot.Range;
            var remaining = Mathf.Max(1, shot.Penetration);
            IDamageable last = null;

            for (var i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (shot.IgnoreRoot != null && hit.transform.IsChildOf(shot.IgnoreRoot)) continue;

                var target = hit.collider.GetComponentInParent<IDamageable>();
                if (target == null)
                {
                    end = hit.point; // parede ou cenario para a bala
                    break;
                }

                if (ReferenceEquals(target, last)) continue; // varios colisores do mesmo alvo
                last = target;

                if (applyDamage && target.CanReceiveDamage)
                {
                    var weak = hit.collider.TryGetComponent<WeakPoint>(out _)
                               || (target is IBackWeakPoint back
                                   && WeakPointRules.IsBackHit(shot.Direction, back.Forward, back.BackWeakPointAngle));
                    var amount = weak ? shot.Damage * shot.WeakPointMultiplier : shot.Damage;
                    target.ApplyDamage(new DamageInfo(amount, DamageSource.Player, shot.AttackerClientId,
                        hit.point, shot.Direction, weak, shot.Knockback, shot.StaggerSeconds));
                }

                if (--remaining <= 0)
                {
                    end = hit.point;
                    break;
                }
            }

            return end;
        }

        private static void SortByDistance(int count)
        {
            for (var i = 1; i < count; i++)
            {
                var key = Hits[i];
                var j = i - 1;
                while (j >= 0 && Hits[j].distance > key.distance)
                {
                    Hits[j + 1] = Hits[j];
                    j--;
                }
                Hits[j + 1] = key;
            }
        }
    }
}
