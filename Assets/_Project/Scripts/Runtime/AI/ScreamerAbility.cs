using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Gritador (GDD seção 8): mantem distancia; ao ver o grupo, para e grita por AbilityWindup segundos (aviso). Se nao
    /// morrer antes, chama AbilityCount zumbis (x dificuldade) que nascem fora da tela e vem perseguindo.
    /// </summary>
    public class ScreamerAbility : SpecialAbility
    {
        private const float RepathInterval = 0.5f;

        [SerializeField] private GameObject zombiePrefab;

        private bool _screaming;
        private float _screamEnds;
        private float _nextRepath;

        protected override void ServerReset() => _screaming = false;

        public override bool ServerTick()
        {
            var target = Zombie.Target;
            if (_screaming)
            {
                if (target != null) FaceTowards(target.transform.position);
                if (Time.time < _screamEnds) return true;
                _screaming = false;
                SetTelegraph(false);
                StartCooldown();
                ResumeMoving();
                CallHorde(target);
                return true;
            }

            if (target == null) return false;

            if (CooldownReady && FlatDistance(target.transform.position) <= Data.AbilityRange && HasLineOfSight(target))
            {
                _screaming = true;
                _screamEnds = Time.time + Data.AbilityWindup;
                StopMoving();
                SetTelegraph(true);
                return true;
            }

            if (Time.time >= _nextRepath)
            {
                _nextRepath = Time.time + RepathInterval;
                KeepDistance(target, 9f, Data.AbilityRange * 0.8f);
            }
            return true; // nunca morde: só grita e foge
        }

        private void CallHorde(PlayerHealth target)
        {
            var difficulty = Core.GameRules.Instance != null ? Core.GameRules.Instance.Difficulty : null;
            var count = Mathf.RoundToInt(Data.AbilityCount * (difficulty != null ? difficulty.HordeSizeMultiplier : 1f));
            var center = target != null ? target.transform.position : transform.position;
            var spawned = ZombieSpawnService.SpawnAround(zombiePrefab, center, count, 15f, 24f, target);
            Debug.Log($"[Dead Route] Gritador chamou {spawned} zumbis.");
            HordeCalledRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HordeCalledRpc() => HordeTrigger.RaiseHordeIncoming();
    }
}
