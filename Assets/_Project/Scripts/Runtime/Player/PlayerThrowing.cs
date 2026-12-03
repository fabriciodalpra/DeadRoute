using System.Collections.Generic;
using DeadRoute.Combat;
using DeadRoute.Data;
using DeadRoute.Interaction;
using DeadRoute.Net;
using DeadRoute.Presentation;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Player
{
    /// <summary>
    /// Arremessaveis (GDD seção 3): molotov (area de fogo), granada (explosao) e bomba de barulho (atrai zumbis).
    /// O dono pede com o ponto de mira; o host valida, tira o item do slot, calcula onde cai (para em parede),
    /// espera o voo e aplica o efeito. Todos veem o arco e a explosao pelo <see cref="ThrowFx"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerThrowing : NetworkBehaviour
    {
        private PlayerHealth _actorHealth;
        /// <summary>Identidade para dano/estatisticas (bot ajudante tem a sua; ver PlayerHealth.ActorId).</summary>
        private ulong Actor => (_actorHealth != null ? _actorHealth : (_actorHealth = GetComponent<PlayerHealth>())) is { } h ? h.ActorId : OwnerClientId;

        private const float ThrowHeight = 1.4f;
        private const float FlightBase = 0.15f;
        private const float FlightSpeed = 18f;
        private const float ExplosionKnockback = 2.5f;
        private const float ExplosionStagger = 0.6f;
        private const float ExplosionLureFactor = 2.5f;
        private const float ExplosionLureSeconds = 3f;

        [SerializeField] private GameObject fireAreaPrefab;
        [SerializeField] private GameObject noiseAreaPrefab;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField] private LayerMask damageMask = ~0;

        private struct PendingThrow
        {
            public float LandsAt;
            public Vector3 Point;
            public byte ItemId;
        }

        private readonly List<PendingThrow> _pending = new(4);
        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerInventory _inventory;
        private PlayerHealth _health;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _input = GetComponent<PlayerInputReader>();
            TryGetComponent(out _inventory);
            TryGetComponent(out _health);
        }

        /// <summary>Dono (barra de armas): arremessa o item na mira.</summary>
        public void RequestThrow()
        {
            if (!IsOwner || _inventory == null || _inventory.Throwable == null || (_health != null && !_health.IsAlive)) return;
            ThrowRpc(_controller.AimPoint(_inventory.Throwable.ThrowRange));
        }

        private void Update()
        {
            if (!IsSpawned) return;

            if (IsOwner && _input.ThrowPressed && _inventory != null && _inventory.Throwable != null
                && (_health == null || _health.IsAlive))
            {
                ThrowRpc(_controller.AimPoint(_inventory.Throwable.ThrowRange));
            }

            if (IsServer) ServerLandThrows();
        }

        [Rpc(SendTo.Server)]
        private void ThrowRpc(Vector3 target, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || _inventory == null) return;
            var item = _inventory.Throwable;
            if (item == null) return;

            var from = transform.position + Vector3.up * ThrowHeight;
            var flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            var distance = Mathf.Min(flat.magnitude, item.ThrowRange);
            var direction = flat.normalized;

            // Para na primeira parede no caminho.
            if (Physics.Raycast(from, direction, out var hit, distance, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                distance = Mathf.Max(0.5f, hit.distance - 0.3f);
            }

            var landing = transform.position + direction * distance;
            if (_inventory.TakeThrowable() == null) return;

            var flight = FlightBase + distance / FlightSpeed;
            _pending.Add(new PendingThrow { LandsAt = Time.time + flight, Point = landing, ItemId = item.Id });
            ThrowFxRpc(from, landing, flight, ThrowModel(item));
            Debug.Log($"[Dead Route] Jogador {OwnerClientId} jogou {item.DisplayName}.");
        }

        private void ServerLandThrows()
        {
            for (var i = _pending.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pending[i].LandsAt) continue;
                var pending = _pending[i];
                _pending.RemoveAt(i);
                Land(pending);
            }
        }

        private void Land(PendingThrow pending)
        {
            var registry = Core.GameRules.Instance != null ? Core.GameRules.Instance.Registry : null;
            if (registry == null || !registry.TryGetItem(pending.ItemId, out var item)) return;

            if (item.EffectDuration > 0f)
            {
                var prefab = item.EffectDamage > 0f ? fireAreaPrefab : noiseAreaPrefab;
                var pool = NetworkObjectPool.Instance;
                if (prefab == null || pool == null) return;
                var spawned = pool.Spawn(prefab, pending.Point, Quaternion.identity);
                if (spawned.TryGetComponent<TimedArea>(out var area))
                {
                    area.Configure(item.EffectRadius, item.EffectDamage, item.EffectDuration, Actor,
                        item.LuresZombies ? item.EffectRadius : 0f);
                }
                return;
            }

            AreaEffects.Explode(pending.Point, item.EffectRadius, item.EffectDamage, Actor,
                ExplosionKnockback, ExplosionStagger, damageMask);
            if (item.LuresZombies) AreaEffects.LureZombies(pending.Point, item.EffectRadius * ExplosionLureFactor, ExplosionLureSeconds);
            ExplosionFxRpc(pending.Point, item.EffectRadius);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ThrowFxRpc(Vector3 from, Vector3 to, float flight, byte model)
        {
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowThrow(from, to, flight, model);
        }

        /// <summary>Modelo no ar: 1 molotov, 2 granada, 3 bomba de barulho (ordem de ThrowFx.throwModels).</summary>
        private static byte ThrowModel(Data.ItemData item)
        {
            if (item == null) return 0;
            if (item.name.Contains("Molotov")) return 1;
            if (item.name.Contains("Grenade")) return 2;
            if (item.name.Contains("Noise")) return 3;
            return 0;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ExplosionFxRpc(Vector3 point, float radius)
        {
            if (ThrowFx.Instance != null) ThrowFx.Instance.ShowExplosion(point, radius);
        }
    }
}
