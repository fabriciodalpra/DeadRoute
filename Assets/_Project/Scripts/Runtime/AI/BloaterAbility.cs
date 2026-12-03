using DeadRoute.Combat;
using DeadRoute.Player;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Inchado (GDD seção 8): lento. Chega perto, avisa e vomita num cone (Secondary*): quem for atingido fica com a
    /// tela verde e borrada por SecondaryDuration e chama a horda (SecondaryCount zumbis + os que estiverem perto).
    /// Ao morrer explode (AbilityPower em AbilityRadius) e atrai zumbis num raio AbilityRange por AbilityDuration.
    /// Resposta: matar longe do grupo, de preferencia antes que encoste.
    /// </summary>
    public class BloaterAbility : SpecialAbility
    {
        private const float HordeAlertRadius = 30f;

        [SerializeField] private LayerMask damageMask = ~0;
        [SerializeField] private GameObject zombiePrefab;

        private bool _winding;
        private float _windupEnds;
        private Vector3 _aim;
        private float _nextVomit;

        protected override void ServerReset()
        {
            _winding = false;
            _nextVomit = Time.time + 2f;
        }

        public override bool ServerTick()
        {
            if (Data.SecondaryRange <= 0f) return false;
            var target = Zombie.Target;
            if (_winding)
            {
                if (target != null) _aim = target.transform.position;
                FaceTowards(_aim);
                if (Time.time < _windupEnds) return true;
                _winding = false;
                SetTelegraph(false);
                Vomit();
                ResumeMoving();
                return true;
            }

            if (target == null || Zombie.IsStaggered || Time.time < _nextVomit) return false;
            if (FlatDistance(target.transform.position) > Data.SecondaryRange || !HasLineOfSight(target)) return false;
            _winding = true;
            _windupEnds = Time.time + Data.SecondaryWindup;
            _aim = target.transform.position;
            StopMoving();
            SetTelegraph(true);
            return true;
        }

        private void Vomit()
        {
            _nextVomit = Time.time + Data.SecondaryCooldown;
            var origin = transform.position;
            var forward = transform.forward;
            var cosHalf = Mathf.Cos(Data.SecondaryRadius * Mathf.Deg2Rad);
            var reach = Data.SecondaryRange * 1.15f;
            var hits = 0;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.CanReceiveDamage) continue;
                var to = p.transform.position - origin;
                to.y = 0f;
                var dist = to.magnitude;
                if (dist > reach || (dist > 0.8f && Vector3.Dot(to / dist, forward) < cosHalf)) continue;
                if (!HasLineOfSight(p) || !p.TryGetComponent<PlayerBile>(out var bile)) continue;
                bile.ServerCover(Data.SecondaryDuration, HordeAlertRadius);
                hits++;
                if (zombiePrefab != null && Data.SecondaryCount > 0)
                {
                    ZombieSpawnService.SpawnAround(zombiePrefab, p.transform.position, Data.SecondaryCount, 12f, 22f, p, -forward);
                }
            }
            VomitFxRpc(origin + Vector3.up * 1.4f, forward, Data.SecondaryRange);
            Debug.Log($"[Dead Route] Inchado vomitou ({hits} atingido(s)).");
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            _winding = false;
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

        [Rpc(SendTo.ClientsAndHost)]
        private void VomitFxRpc(Vector3 from, Vector3 forward, float range)
        {
            Audio.GameAudio.Play(Audio.ProceduralSfx.Kind.Vomit, from);
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowSpray(from, forward, range);
        }
    }
}
