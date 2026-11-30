using DeadRoute.Combat;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Inchado (GDD seção 8): lento; ao morrer explode (AbilityPower de dano em AbilityRadius, inclusive em quem estiver
    /// perto) e atrai zumbis num raio de AbilityRange por AbilityDuration segundos. Resposta: matar longe do grupo.
    /// </summary>
    public class BloaterAbility : SpecialAbility
    {
        [SerializeField] private LayerMask damageMask = ~0;

        public override bool ServerTick() => false;

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            var center = transform.position;
            AreaEffects.Explode(center, Data.AbilityRadius, Data.AbilityPower, DamageInfo.NoAttacker, 2f, 0.5f, damageMask, DamageSource.Enemy);
            AreaEffects.LureZombies(center, Data.AbilityRange, Data.AbilityDuration);
            ExplodeFxRpc(center, Data.AbilityRadius);
            Debug.Log("[Dead Route] Inchado explodiu.");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ExplodeFxRpc(Vector3 point, float radius)
        {
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowExplosion(point, radius);
        }
    }
}
