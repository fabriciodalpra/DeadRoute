using DeadRoute.Combat;
using DeadRoute.Net;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Cuspidor (GDD seção 8): fica longe, avisa e cospe uma poca de acido onde o jogador esta. Ao morrer deixa uma poca
    /// menor. Alcance/recarga/aviso/dano por segundo/raio/duracao em EnemyData.
    /// </summary>
    public class SpitterAbility : SpecialAbility
    {
        private const float FlightSeconds = 0.6f;
        private const float RepathInterval = 0.5f;

        [SerializeField] private GameObject acidAreaPrefab;

        private bool _winding;
        private float _windupEnds;
        private Vector3 _aimPoint;
        private float _landsAt = -1f;
        private Vector3 _landPoint;
        private float _nextRepath;

        protected override void ServerReset()
        {
            _winding = false;
            _landsAt = -1f;
        }

        public override bool ServerTick()
        {
            if (_landsAt > 0f && Time.time >= _landsAt)
            {
                _landsAt = -1f;
                SpawnAcid(_landPoint, Data.AbilityRadius, Data.AbilityDuration);
            }

            var target = Zombie.Target;
            if (_winding)
            {
                FaceTowards(_aimPoint);
                if (Time.time < _windupEnds) return true;
                _winding = false;
                SetTelegraph(false);
                _landPoint = target != null ? target.transform.position : _aimPoint; // mira onde o alvo esta agora
                _landsAt = Time.time + FlightSeconds;
                SpitFxRpc(transform.position + Vector3.up * 1.6f, _landPoint, FlightSeconds);
                StartCooldown();
                ResumeMoving();
                return true;
            }

            if (target == null) return false;

            if (CooldownReady && FlatDistance(target.transform.position) <= Data.AbilityRange && HasLineOfSight(target))
            {
                _winding = true;
                _windupEnds = Time.time + Data.AbilityWindup;
                _aimPoint = target.transform.position;
                StopMoving();
                SetTelegraph(true);
                return true;
            }

            // Fica a meia distancia em vez de correr para o corpo a corpo.
            if (Time.time >= _nextRepath)
            {
                _nextRepath = Time.time + RepathInterval;
                KeepDistance(target, 6f, Data.AbilityRange * 0.9f);
            }
            return FlatDistance(target.transform.position) > Data.AttackRange; // longe: nao tenta morder
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            SpawnAcid(transform.position, Data.AbilityRadius * 0.6f, Data.AbilityDuration * 0.5f);
        }

        private void SpawnAcid(Vector3 point, float radius, float seconds)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || acidAreaPrefab == null) return;
            var spawned = pool.Spawn(acidAreaPrefab, point, Quaternion.identity);
            if (spawned.TryGetComponent<TimedArea>(out var area))
            {
                area.Configure(radius, Data.AbilityPower, seconds, DamageInfo.NoAttacker, 0f, DamageSource.Enemy);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpitFxRpc(Vector3 from, Vector3 to, float flight)
        {
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowThrow(from, to, flight);
        }
    }
}
