using DeadRoute.Data;
using DeadRoute.Net;
using UnityEngine;

namespace DeadRoute.Interaction
{
    /// <summary>
    /// Host: larga um item no chao (especiais sempre dropam; GDD seção 6). Cada jogador pega o seu, como os pickups de
    /// cena. Prefab de drop registrado por <see cref="Core.GameRules"/>. O diretor (loot dinamico) usa o mesmo caminho.
    /// </summary>
    public static class LootDrop
    {
        public static GameObject DropPrefab { get; set; }

        // Pesos simples por tipo; o diretor vai ajustar conforme a vida do grupo.
        public static void Drop(Vector3 position)
        {
            var registry = Core.GameRules.Instance != null ? Core.GameRules.Instance.Registry : null;
            var item = registry != null ? PickWeighted(registry) : null;
            if (item != null) Drop(position, item);
        }

        public static void Drop(Vector3 position, ItemData item)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || DropPrefab == null || item == null) return;
            var spawned = pool.Spawn(DropPrefab, position + new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            if (spawned.TryGetComponent<ItemPickup>(out var pickup)) pickup.ServerSetItem(item);
        }

        private static ItemData PickWeighted(DataRegistry registry)
        {
            var items = registry.Items;
            var total = 0f;
            for (var i = 0; i < items.Count; i++) total += Weight(items[i]);
            var roll = Random.value * total;
            for (var i = 0; i < items.Count; i++)
            {
                roll -= Weight(items[i]);
                if (roll <= 0f) return items[i];
            }
            return null;
        }

        private static float Weight(ItemData item) => item.Kind switch
        {
            ItemKind.Pills => 3f,
            ItemKind.Bandage => 2f,
            ItemKind.Throwable => 1.3f,
            _ => 0f, // pilha de municao é fixa no mapa, nao cai de inimigo
        };
    }
}
