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

        [Tooltip("Item fixo (pickups de cena). Drops dinamicos recebem o item pelo id replicado.")]
        [SerializeField] private ItemData item;
        [Tooltip("Drop dinamico some depois de tantos segundos (0 = nunca).")]
        [Min(0)] [SerializeField] private float lifetime;
        [Min(0.3f)] [SerializeField] private float radius = 1.2f;
        [SerializeField] private GameObject visual;
        private Transform _ring;

        // Bit n = cliente n ja pegou (ids de cliente pequenos; ate 64 bastam para 4 jogadores e reconexoes).
        private readonly NetworkVariable<ulong> _takenMask = new();
        private readonly NetworkVariable<byte> _itemId = new();
        private float _despawnAt;
        private MaterialPropertyBlock _block;

        private static readonly System.Collections.Generic.List<ItemPickup> AllPickups = new();
        public static System.Collections.Generic.IReadOnlyList<ItemPickup> All => AllPickups;

        /// <summary>Host: todos podem pegar de novo (nova tentativa).</summary>
        public void ServerResetForAttempt()
        {
            if (IsServer) _takenMask.Value = 0;
        }
        private float _nextCheck;

        public ItemData Item
        {
            get
            {
                if (_itemId.Value == 0) return item;
                var registry = Core.GameRules.Instance != null ? Core.GameRules.Instance.Registry : null;
                return registry != null && registry.TryGetItem(_itemId.Value, out var dynamic) ? dynamic : item;
            }
        }

        /// <summary>Host, logo apos o spawn de um drop: define o item.</summary>
        /// <summary>Item largado em jogo (drop/loot dinamico), nao um pickup fixo da cena.</summary>
        public bool IsDropped { get; private set; }

        public void ServerSetItem(ItemData data, bool persistent = false)
        {
            if (!IsServer || data == null) return;
            IsDropped = true;
            _itemId.Value = data.Id;
            _takenMask.Value = 0;
            _despawnAt = lifetime > 0f && !persistent ? Time.time + lifetime : 0f;
        }

        public override void OnNetworkSpawn()
        {
            AllPickups.Add(this);
            _takenMask.OnValueChanged += OnTakenChanged;
            _itemId.OnValueChanged += OnItemChanged;
            if (IsServer && _itemId.Value == 0 && item != null) _itemId.Value = item.Id;
            RefreshVisual();
            Tint();
        }

        public override void OnNetworkDespawn()
        {
            AllPickups.Remove(this);
            _takenMask.OnValueChanged -= OnTakenChanged;
            _itemId.OnValueChanged -= OnItemChanged;
        }

        private void OnTakenChanged(ulong previous, ulong current) => RefreshVisual();
        private void OnItemChanged(byte previous, byte current) => Tint();

        // Cor por tipo (contorno colorido por tipo no GDD; aqui a caixa inteira no greybox).
        private void Tint()
        {
            if (visual == null) return;
            var data = Item;
            if (data == null) return;
            // Modelo 3D por item: filhos do Visual com o nome do asset (Item_Pills, Item_Molotov...). Liga só o certo.
            var model = visual.transform.Find(data.name);
            if (model != null)
            {
                foreach (Transform child in visual.transform)
                {
                    if (child.name.StartsWith("Item_")) child.gameObject.SetActive(child == model); // brilho fica
                }
                return;
            }
            if (item != null) return; // pickups de cena ja tem material proprio
            var color = data.Kind switch
            {
                ItemKind.Pills => new Color(0.45f, 0.85f, 0.35f),
                ItemKind.Bandage => new Color(0.95f, 0.95f, 0.95f),
                ItemKind.Throwable => new Color(0.95f, 0.45f, 0.15f),
                _ => new Color(0.75f, 0.65f, 0.15f),
            };
            _block ??= new MaterialPropertyBlock();
            _block.SetColor("_BaseColor", color);
            foreach (var r in visual.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(_block);
        }

        private void RefreshVisual()
        {
            if (visual == null || NetworkManager == null) return;
            visual.SetActive(!IsTakenBy(NetworkManager.LocalClientId));
        }

        private bool IsTakenBy(ulong clientId) => clientId < 64 && (_takenMask.Value & (1UL << (int)clientId)) != 0;

        private void Update()
        {
            // Gira e flutua devagar: chama atencao no chao (em todos os aparelhos).
            if (visual != null && visual.activeSelf)
            {
                var v = visual.transform;
                v.localRotation = Quaternion.Euler(0f, Time.time * 60f, 0f);
                v.localPosition = new Vector3(0f, 0.08f + Mathf.Sin(Time.time * 2.2f + transform.position.x) * 0.06f, 0f);
                if (_ring == null) _ring = v.Find("GlowRing");
                if (_ring != null) _ring.localScale = Vector3.one * (1.2f + 0.25f * Mathf.Sin(Time.time * 3.5f + transform.position.z));
            }
            if (!IsServer) return;
            if (_despawnAt > 0f && Time.time >= _despawnAt)
            {
                NetworkObject.Despawn();
                return;
            }
            if (Item == null || Time.time < _nextCheck) return;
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
            var clientId = player.ActorId;
            var item = Item;

            if (item.Kind == ItemKind.Ammo)
            {
                if (player.TryGetComponent<PlayerWeapons>(out var weapons) && weapons.NeedsAmmo && weapons.RefillReserve(item.AmmoRefillFraction))
                {
                    Debug.Log($"[Dead Route] Jogador {clientId} pegou municao.");
                    PickedUpRpc(player.NetworkObjectId);
                }
                return;
            }

            if (IsTakenBy(clientId)) return;
            if (!player.TryGetComponent<PlayerInventory>(out var inventory) || !inventory.TryGive(item)) return;

            if (clientId < 64) _takenMask.Value |= 1UL << (int)clientId;
            Debug.Log($"[Dead Route] Jogador {clientId} pegou {item.DisplayName}.");
            PickedUpRpc(player.NetworkObjectId);
        }

        /// <summary>Todos os aparelhos: o personagem que pegou faz o gesto de pegar.</summary>
        [Rpc(SendTo.ClientsAndHost)]
        private void PickedUpRpc(ulong playerObjectId)
        {
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(playerObjectId, out var obj)
                && obj.TryGetComponent<Presentation.CharacterAnimator>(out var anim)) anim.PlayPickUp();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
