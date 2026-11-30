using DeadRoute.Data;
using DeadRoute.Player;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Item no chao (GDD seção 6): cada jogador pega o seu, sem disputa. Coleta automatica ao passar por cima
    /// se o slot estiver livre (bom para toque). Pilha de municao nao acaba: so repoe quem precisa.
    /// O host decide; quem ja pegou deixa de ver o item.
    /// </summary>
    public class ItemPickup : NetworkBehaviour
    {
        private const float CheckInterval = 0.2f;

        [SerializeField] private ItemData item;
        [Min(0.3f)] [SerializeField] private float radius = 1.2f;
        [SerializeField] private GameObject visual;

        // Bit n = cliente n ja pegou (ids de cliente pequenos; ate 64 bastam para 4 jogadores e reconexoes).
        private readonly NetworkVariable<ulong> _takenMask = new();

        private static readonly System.Collections.Generic.List<ItemPickup> AllPickups = new();
        public static System.Collections.Generic.IReadOnlyList<ItemPickup> All => AllPickups;

        /// <summary>Host: todos podem pegar de novo (nova tentativa).</summary>
        public void ServerResetForAttempt()
        {
            if (IsServer) _takenMask.Value = 0;
        }
        private float _nextCheck;

        public ItemData Item => item;

        public override void OnNetworkSpawn()
        {
            AllPickups.Add(this);
            _takenMask.OnValueChanged += OnTakenChanged;
            RefreshVisual();
        }

        public override void OnNetworkDespawn()
        {
            AllPickups.Remove(this);
            _takenMask.OnValueChanged -= OnTakenChanged;
        }

        private void OnTakenChanged(ulong previous, ulong current) => RefreshVisual();

        private void RefreshVisual()
        {
            if (visual == null || NetworkManager == null) return;
            visual.SetActive(!IsTakenBy(NetworkManager.LocalClientId));
        }

        private bool IsTakenBy(ulong clientId) => clientId < 64 && (_takenMask.Value & (1UL << (int)clientId)) != 0;

        private void Update()
        {
            if (!IsServer || item == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + CheckInterval;

            var radiusSqr = radius * radius;
            var players = PlayerHealth.All;
            for (var i = 0; i < players.Count; i++)
            {
                var player = players[i];
                if (player == null || !player.IsAlive) continue;
                if ((player.transform.position - transform.position).sqrMagnitude > radiusSqr) continue;
                TryCollect(player);
            }
        }

        private void TryCollect(PlayerHealth player)
        {
            var clientId = player.OwnerClientId;

            if (item.Kind == ItemKind.Ammo)
            {
                if (player.TryGetComponent<PlayerWeapons>(out var weapons) && weapons.NeedsAmmo && weapons.RefillReserve(item.AmmoRefillFraction))
                {
                    Debug.Log($"[Dead Route] Jogador {clientId} pegou municao.");
                }
                return;
            }

            if (IsTakenBy(clientId)) return;
            if (!player.TryGetComponent<PlayerInventory>(out var inventory) || !inventory.TryGive(item)) return;

            if (clientId < 64) _takenMask.Value |= 1UL << (int)clientId;
            Debug.Log($"[Dead Route] Jogador {clientId} pegou {item.DisplayName}.");
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
