using System;
using System.Collections.Generic;
using DeadRoute.Combat;
using DeadRoute.Interaction;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.AI
{
    /// <summary>
    /// Boss Carrasco (GDD seção 9): frente blindada, costas fracas. Gira devagar (NavMeshAgent com pouca velocidade
    /// angular), entao um jogador segura a atencao enquanto os outros flanqueiam. Pancada em cone na frente com aviso.
    /// Abaixo de 30% de vida entra em furia (mais rapido, ataca mais). Vida replicada para a barra do HUD.
    /// Numeros: AbilityRange (alcance da pancada), AbilityRadius (raio), AbilityPower (dano), AbilityWindup, AbilityCooldown.
    /// </summary>
    public class ExecutionerAbility : SpecialAbility
    {
        private const float SlamConeDegrees = 120f;
        private const float FrontArmorFactor = 0.15f;
        private const float SideArmorFactor = 0.6f;
        private const float FrontConeDegrees = 120f;
        private const float EnrageAt = 0.3f;
        private const int DropsOnDeath = 3;

        [SerializeField] private string displayName = "Carrasco";

        private static readonly List<ExecutionerAbility> ActiveBosses = new();

        private readonly NetworkVariable<float> _healthFraction = new(1f);

        private bool _winding;
        private float _windupEnds;
        private bool _enraged;

        public static IReadOnlyList<ExecutionerAbility> Active => ActiveBosses;
        public string DisplayName => displayName;
        public float HealthFraction => _healthFraction.Value;
        public bool IsAlive => IsSpawned && !Zombie.IsDead;

        /// <summary>Em todos os aparelhos: o boss caiu.</summary>
        public static event Action<ExecutionerAbility> Defeated;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            ActiveBosses.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            ActiveBosses.Remove(this);
        }

        protected override void ServerReset()
        {
            _winding = false;
            _enraged = false;
            _healthFraction.Value = 1f;
        }

        public override bool ServerTick()
        {
            var target = Zombie.Target;
            if (_winding)
            {
                if (Time.time < _windupEnds) return true;
                _winding = false;
                SetTelegraph(false);
                Slam();
                StartCooldown();
                if (_enraged) NextAbilityAt = Time.time + Data.AbilityCooldown * 0.6f;
                ResumeMoving();
                return true;
            }

            if (target == null || !CooldownReady || Zombie.IsStaggered) return false;
            var to = target.transform.position - transform.position;
            to.y = 0f;
            if (to.magnitude > Data.AbilityRange) return false;
            if (Vector3.Angle(transform.forward, to) > SlamConeDegrees * 0.5f) return false; // só bate no que esta na frente

            _winding = true;
            _windupEnds = Time.time + Data.AbilityWindup * (_enraged ? 0.7f : 1f);
            StopMoving();
            SetTelegraph(true);
            return true;
        }

        private void Slam()
        {
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || !p.CanReceiveDamage) continue;
                var to = p.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > Data.AbilityRadius || Vector3.Angle(transform.forward, to) > SlamConeDegrees * 0.5f) continue;
                p.ApplyDamage(new DamageInfo(Data.AbilityPower, DamageSource.Enemy, point: transform.position, direction: to.normalized));
            }
        }

        public override float ServerModifyDamage(in DamageInfo damage)
        {
            if (damage.WeakPoint) return damage.Amount; // costas ou placa: dano cheio (x multiplicador da arma)
            var fromDirection = -damage.Direction;
            fromDirection.y = 0f;
            if (fromDirection.sqrMagnitude < 0.0001f) return damage.Amount * SideArmorFactor;
            var angle = Vector3.Angle(transform.forward, fromDirection);
            return damage.Amount * (angle <= FrontConeDegrees * 0.5f ? FrontArmorFactor : SideArmorFactor);
        }

        public override void ServerOnDamaged(in DamageInfo damage)
        {
            _healthFraction.Value = Zombie.HealthFraction;
            if (_enraged || Zombie.HealthFraction > EnrageAt) return;
            _enraged = true;
            Zombie.SpeedMultiplier = 1.4f;
            Debug.Log($"[Dead Route] {displayName} em furia.");
        }

        public override void ServerOnDeath()
        {
            base.ServerOnDeath();
            _healthFraction.Value = 0f;
            for (var i = 0; i < DropsOnDeath; i++)
            {
                var offset = new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.5f, 1.5f));
                LootDrop.Drop(transform.position + offset, favorHealing: true, persistent: true);
            }
            Debug.Log($"[Dead Route] {displayName} derrotado.");
            DefeatedRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DefeatedRpc() => Defeated?.Invoke(this);
    }
}
