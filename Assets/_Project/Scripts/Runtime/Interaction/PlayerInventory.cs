using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Slots de item do jogador (pilula, atadura, arremessavel; GDD seções 2 e 4). Armas ficam em PlayerWeapons.
    /// O dono pede usar/dar; o host valida, conta o tempo de uso e aplica a cura. Itens guardados como id do DataRegistry.
    /// </summary>
    [RequireComponent(typeof(PlayerHealth))]
    public class PlayerInventory : NetworkBehaviour
    {
        private const ulong NoTarget = ulong.MaxValue;
        private const float RangeTolerance = 0.75f;

        private readonly NetworkVariable<byte> _pills = new();
        private readonly NetworkVariable<byte> _bandage = new();
        private readonly NetworkVariable<byte> _throwable = new();
        // Pilha de cada slot (mesmo tipo de item), ate PlayerData.MaxPerItem.
        private readonly NetworkVariable<byte> _pillsCount = new();
        private readonly NetworkVariable<byte> _bandageCount = new();
        private readonly NetworkVariable<byte> _throwableCount = new();
        private readonly NetworkVariable<byte> _usingItem = new();
        private readonly NetworkVariable<float> _useProgress = new();
        private readonly NetworkVariable<ulong> _useTarget = new(NoTarget);

        private PlayerHealth _health;
        private PlayerInputReader _input;
        private PlayerRevive _revive;

        public ItemData Pills => Lookup(_pills.Value);
        public ItemData Bandage => Lookup(_bandage.Value);
        public ItemData Throwable => Lookup(_throwable.Value);
        public ItemData UsingItem => Lookup(_usingItem.Value);
        public int PillsCount => _pills.Value != 0 ? Mathf.Max(1, _pillsCount.Value) : 0;
        public int BandageCount => _bandage.Value != 0 ? Mathf.Max(1, _bandageCount.Value) : 0;
        public int ThrowableCount => _throwable.Value != 0 ? Mathf.Max(1, _throwableCount.Value) : 0;
        public float UseProgress => _useProgress.Value;
        public bool IsUsing => _usingItem.Value != 0;
        /// <summary>Usando item que exige ficar parado (atadura).</summary>
        public bool IsUsingStationary
        {
            get
            {
                var item = UsingItem;
                return item != null && !item.CanMoveWhileUsing;
            }
        }
        /// <summary>Usando item em outro jogador (para HUD).</summary>
        public bool UsingOnAlly => IsUsing && _useTarget.Value != NetworkObjectId;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            TryGetComponent(out _input);
            TryGetComponent(out _revive);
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
            if (_input == null || !_health.IsAlive) return;
            if (_input.UsePillsPressed) UseSelfRpc(InventorySlot.Pills);
            if (_input.UseBandagePressed) UseSelfRpc(InventorySlot.Bandage);
            if (_input.GivePressed) GiveRpc();
        }

        // ---------- Pedidos ----------

        [Rpc(SendTo.Server)]
        private void UseSelfRpc(InventorySlot slot, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            var item = Lookup(SlotValue(slot));
            if (item == null || !_health.IsHurt) return;
            StartUse(item, _health);
        }

        [Rpc(SendTo.Server)]
        private void GiveRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !CanAct()) return;

            // 1) Passa a pilula para o aliado mais perto que nao tem.
            var pills = Pills;
            if (pills != null && pills.CanGiveToAlly)
            {
                var ally = NearestAlly(requireHurt: false, requireFreePillSlot: true);
                if (ally != null && ally.TryGetComponent<PlayerInventory>(out var allyInventory) && allyInventory.TryGive(pills))
                {
                    Consume(InventorySlot.Pills);
                    Debug.Log($"[Dead Route] Jogador {OwnerClientId} passou pilula para {ally.OwnerClientId}.");
                    return;
                }
            }

            // 2) Aplica a atadura no aliado ferido mais perto.
            var bandage = Bandage;
            if (bandage != null && bandage.CanUseOnAlly)
            {
                var ally = NearestAlly(requireHurt: true, requireFreePillSlot: false);
                if (ally != null) StartUse(bandage, ally);
            }
        }

        // ---------- Host ----------

        /// <summary>Host: guarda o item (slot vazio ou mesma pilha abaixo do maximo). Coleta e passar pilula.</summary>
        public bool TryGive(ItemData item)
        {
            if (!IsServer || item == null || _health.State == LifeState.Dead) return false;
            if (!HasFreeSlotFor(item)) return false;
            var slot = SlotVariable(item.Slot);
            var count = CountVariable(item.Slot);
            if (slot.Value == 0) count.Value = 0;
            slot.Value = item.Id;
            count.Value = (byte)(count.Value + 1);
            return true;
        }

        /// <summary>Host: gasta um da pilha do slot; esvazia quando acaba.</summary>
        private void Consume(InventorySlot which)
        {
            var slot = SlotVariable(which);
            var count = CountVariable(which);
            if (slot == null || count == null) return;
            if (count.Value > 1) count.Value = (byte)(count.Value - 1);
            else
            {
                count.Value = 0;
                slot.Value = 0;
            }
        }

        private static int MaxPerItem()
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            return rules != null ? rules.MaxPerItem : 3;
        }

        /// <summary>Host: esvazia os slots (nova tentativa).</summary>
        public void ServerClear()
        {
            if (!IsServer) return;
            CancelUse();
            _pills.Value = 0;
            _bandage.Value = 0;
            _throwable.Value = 0;
            _pillsCount.Value = _bandageCount.Value = _throwableCount.Value = 0;
        }

        /// <summary>Host: tira o arremessavel do slot para jogar. Null se vazio ou ocupado.</summary>
        public ItemData TakeThrowable()
        {
            if (!IsServer || !CanAct()) return null;
            var item = Throwable;
            if (item == null) return null;
            Consume(InventorySlot.Throwable);
            return item;
        }

        public bool HasFreeSlotFor(ItemData item)
        {
            var slot = SlotVariable(item.Slot);
            if (slot == null) return false;
            if (slot.Value == 0) return true;
            var count = CountVariable(item.Slot);
            return slot.Value == item.Id && Mathf.Max(1, count.Value) < MaxPerItem();
        }

        private void StartUse(ItemData item, PlayerHealth target)
        {
            if (!CanAct() || target == null) return;
            _usingItem.Value = item.Id;
            _useProgress.Value = 0f;
            _useTarget.Value = target.NetworkObjectId;
        }

        private void ServerUpdate()
        {
            if (!IsUsing) return;

            var item = UsingItem;
            var target = ResolveTarget();
            if (item == null || target == null || !target.IsAlive || !_health.IsAlive || !InRange(target))
            {
                CancelUse();
                return;
            }

            _useProgress.Value = item.UseTime > 0f ? Mathf.Min(1f, _useProgress.Value + Time.deltaTime / item.UseTime) : 1f;
            if (_useProgress.Value < 1f) return;

            if (item.TemporaryHealth) target.AddTemporary(item.HealAmount);
            else target.StartHealOverTime(item.HealAmount, item.HealOverSeconds);

            Consume(item.Slot);
            Debug.Log($"[Dead Route] Jogador {OwnerClientId} usou {item.DisplayName} em {target.OwnerClientId}.");
            CancelUse();
        }

        private void CancelUse()
        {
            _usingItem.Value = 0;
            _useProgress.Value = 0f;
            _useTarget.Value = NoTarget;
        }

        private bool CanAct()
        {
            if (!_health.IsAlive || IsUsing) return false;
            if (TryGetComponent<PlayerRestraint>(out var restraint) && restraint.IsGrabbed) return false;
            return _revive == null || !_revive.IsReviving;
        }

        private PlayerHealth ResolveTarget()
        {
            var id = _useTarget.Value;
            if (id == NetworkObjectId) return _health;
            if (id == NoTarget || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out var obj)) return null;
            return obj.TryGetComponent<PlayerHealth>(out var target) ? target : null;
        }

        private bool InRange(PlayerHealth target)
        {
            if (target == _health) return true;
            var range = ReviveRange() + RangeTolerance;
            return (target.transform.position - transform.position).sqrMagnitude <= range * range;
        }

        private PlayerHealth NearestAlly(bool requireHurt, bool requireFreePillSlot)
        {
            var range = ReviveRange();
            var bestSqr = range * range;
            PlayerHealth best = null;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p == null || p == _health || !p.IsAlive) continue;
                if (requireHurt && !p.IsHurt) continue;
                if (requireFreePillSlot && (!p.TryGetComponent<PlayerInventory>(out var inv) || Pills == null || !inv.HasFreeSlotFor(Pills))) continue;
                var sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; best = p; }
            }
            return best;
        }

        private static float ReviveRange()
        {
            var rules = GameRules.Instance != null ? GameRules.Instance.PlayerRules : null;
            return rules != null ? rules.ReviveRange : 1.8f;
        }

        private byte SlotValue(InventorySlot slot)
        {
            var variable = SlotVariable(slot);
            return variable != null ? variable.Value : (byte)0;
        }

        private NetworkVariable<byte> SlotVariable(InventorySlot slot)
        {
            switch (slot)
            {
                case InventorySlot.Pills: return _pills;
                case InventorySlot.Bandage: return _bandage;
                case InventorySlot.Throwable: return _throwable;
                default: return null;
            }
        }

        private NetworkVariable<byte> CountVariable(InventorySlot slot)
        {
            switch (slot)
            {
                case InventorySlot.Pills: return _pillsCount;
                case InventorySlot.Bandage: return _bandageCount;
                case InventorySlot.Throwable: return _throwableCount;
                default: return null;
            }
        }

        private static ItemData Lookup(byte id)
        {
            if (id == 0) return null;
            var registry = GameRules.Instance != null ? GameRules.Instance.Registry : null;
            return registry != null && registry.TryGetItem(id, out var item) ? item : null;
        }
    }
}
