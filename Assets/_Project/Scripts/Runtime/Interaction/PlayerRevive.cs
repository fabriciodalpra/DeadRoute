using System.Collections.Generic;
using DeadRoute.Core;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Reviver aliado caido (GDD seção 5): segurar Interagir perto dele por <c>ReviveSeconds</c>.
    /// O dono pede inicio/fim; o host valida distancia e estados, conta o tempo e cancela se o revivedor
    /// levar um dano forte. Quem revive nao anda nem atira.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerRevive : NetworkBehaviour
    {
        private const ulong NoTarget = ulong.MaxValue;
        // Folga de distancia no host (posicao do dono chega com atraso).
        private const float RangeTolerance = 0.75f;

        private static readonly List<PlayerRevive> AllRevivers = new();

        private readonly NetworkVariable<ulong> _targetId = new(NoTarget);
        private readonly NetworkVariable<float> _progress = new();
        // Acao em andamento para a animacao (todos os aparelhos): 0 nada, 1 ajudar aliado, 2 ativar, 3 subir corda, 4 preso.
        private readonly NetworkVariable<byte> _action = new();
        private float _lastHoldAt = -10f;
        private bool _lastHoldClimb;
        private PlayerInventory _inventory;

        public const byte ActionNone = 0, ActionHelp = 1, ActionInteract = 2, ActionClimb = 3, ActionTrapped = 4;
        public byte Action => _action.Value;

        private PlayerHealth _health;
        private PlayerInputReader _input;
        private bool _ownerHolding;

        /// <summary>Este jogador esta revivendo alguem (replicado).</summary>
        public bool IsReviving => _targetId.Value != NoTarget;
        public float Progress => _progress.Value;
        public ulong TargetNetworkObjectId => _targetId.Value;
        /// <summary>Só no dono: interativo que esta sendo segurado neste frame (HUD, bloqueio de tiro local).</summary>
        public IHoldInteractable HoldTarget { get; private set; }

        /// <summary>Revivedor atual de <paramref name="target"/>, ou null.</summary>
        public static PlayerRevive FindReviverOf(PlayerHealth target)
        {
            if (target == null) return null;
            var id = target.NetworkObjectId;
            for (var i = 0; i < AllRevivers.Count; i++)
            {
                if (AllRevivers[i].IsReviving && AllRevivers[i]._targetId.Value == id) return AllRevivers[i];
            }
            return null;
        }

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            TryGetComponent(out _input);
        }

        public override void OnNetworkSpawn()
        {
            AllRevivers.Add(this);
            if (IsServer) _health.ServerDamaged += OnServerDamaged;
        }

        public override void OnNetworkDespawn()
        {
            AllRevivers.Remove(this);
            if (IsServer) _health.ServerDamaged -= OnServerDamaged;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerUpdate();
            if (IsServer) ServerUpdate();
        }

        // ---------- Dono ----------

        private void OwnerUpdate()
        {
            var holding = _input != null && _input.InteractHeld && _health.IsAlive
                          && !(TryGetComponent<PlayerRestraint>(out var restraint) && restraint.IsGrabbed);

            // Sem aliado caido por perto, Interagir usa o interativo mais perto (armario, obstaculo co-op).
            HoldTarget = null;
            if (holding && !_ownerHolding && !IsReviving && FindDownedAllyInRange() == null)
            {
                var target = HoldInteractables.FindNearest(_health);
                if (target != null)
                {
                    HoldTarget = target;
                    HoldInteractableRpc(target.NetworkObjectId);
                    return;
                }
            }

            if (holding && !_ownerHolding)
            {
                var target = FindDownedAllyInRange();
                if (target != null)
                {
                    _ownerHolding = true;
                    StartReviveRpc(target.NetworkObjectId);
                }
            }
            else if (!holding && _ownerHolding)
            {
                _ownerHolding = false;
                StopReviveRpc();
            }
            else if (_ownerHolding && !IsReviving && _progress.Value <= 0f && Time.frameCount % 15 == 0)
            {
                // Host recusou ou cancelou: solta para poder tentar de novo.
                _ownerHolding = false;
            }
        }

        private PlayerHealth FindDownedAllyInRange()
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            var range = rules != null ? rules.ReviveRange : 1.8f;
            PlayerHealth best = null;
            var bestSqr = range * range;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p == _health || p.State != LifeState.Downed) continue;
                var sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = p;
                }
            }
            return best;
        }

        // ---------- Host ----------

        [Rpc(SendTo.Server)]
        private void StartReviveRpc(ulong targetNetworkObjectId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !_health.IsAlive) return;
            var target = ResolveTarget(targetNetworkObjectId);
            if (target == null || !InRange(target, RangeTolerance)) return;
            if (FindReviverOf(target) != null) return; // ja tem alguem revivendo

            _targetId.Value = targetNetworkObjectId;
            _progress.Value = 0f;
        }

        [Rpc(SendTo.Server)]
        private void StopReviveRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            Cancel();
        }

        [Rpc(SendTo.Server)]
        private void HoldInteractableRpc(ulong networkObjectId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !_health.IsAlive) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var obj)) return;
            var target = obj.GetComponentInChildren<IHoldInteractable>();
            if (target == null) return;
            var limit = target.InteractRange + 1f;
            if ((target.InteractPosition - transform.position).sqrMagnitude > limit * limit) return;
            target.ServerHold(_health);
            _lastHoldAt = Time.time;
            _lastHoldClimb = obj.name.Contains("Rope") && !obj.name.Contains("Top");
        }

        /// <summary>Host: decide a acao mostrada (prioridade: preso > reviver/usar item em aliado > segurar interativo).</summary>
        private void ServerUpdateAction()
        {
            if (_inventory == null) TryGetComponent(out _inventory);
            byte action = ActionNone;
            if (RescueCloset.IsTrapped(_health)) action = ActionTrapped;
            else if (!_health.IsAlive) action = ActionNone;
            else if (IsReviving || (_inventory != null && _inventory.IsUsing)) action = ActionHelp;
            else if (Time.time - _lastHoldAt < 0.35f) action = _lastHoldClimb ? ActionClimb : ActionInteract;
            if (_action.Value != action) _action.Value = action;
        }

        private void ServerUpdate()
        {
            ServerUpdateAction();
            if (!IsReviving) return;

            var target = ResolveTarget(_targetId.Value);
            if (target == null || !_health.IsAlive || !InRange(target, RangeTolerance))
            {
                Cancel();
                return;
            }

            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            var duration = rules != null ? rules.ReviveSeconds : 4f;
            _progress.Value = Mathf.Min(1f, _progress.Value + Time.deltaTime / duration);

            if (_progress.Value < 1f) return;
            target.Revive();
            Level.MatchStats.AddRevive(_health.ActorId);
            Debug.Log($"[Dead Route] Jogador {OwnerClientId} reviveu o jogador {target.OwnerClientId}.");
            Cancel();
        }

        private void OnServerDamaged(float amount)
        {
            if (!IsReviving) return;
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            if (rules != null && amount >= rules.ReviveInterruptDamage) Cancel();
        }

        private void Cancel()
        {
            _targetId.Value = NoTarget;
            _progress.Value = 0f;
        }

        private PlayerHealth ResolveTarget(ulong networkObjectId)
        {
            if (networkObjectId == NoTarget) return null;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var obj)) return null;
            if (!obj.TryGetComponent<PlayerHealth>(out var target)) return null;
            return target != _health && target.State == LifeState.Downed ? target : null;
        }

        private bool InRange(PlayerHealth target, float tolerance)
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            var range = (rules != null ? rules.ReviveRange : 1.8f) + tolerance;
            return (target.transform.position - transform.position).sqrMagnitude <= range * range;
        }
    }
}
