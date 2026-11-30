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

        // Pesos simples por tipo; com o grupo ferido, cura pesa mais (loot dinamico do diretor).
        public static void Drop(Vector3 position, bool favorHealing = false, bool persistent = false)
        {
            var registry = Core.GameRules.Instance != null ? Core.GameRules.Instance.Registry : null;
            var item = registry != null ? PickWeighted(registry, favorHealing) : null;
            if (item != null) Drop(position, item, persistent);
        }

        public static void Drop(Vector3 position, ItemData item, bool persistent = false)
        {
            var pool = NetworkObjectPool.Instance;
            if (pool == null || DropPrefab == null || item == null) return;
            var spawned = pool.Spawn(DropPrefab, position + new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            if (spawned.TryGetComponent<ItemPickup>(out var pickup)) pickup.ServerSetItem(item, persistent);
        }

        private static ItemData PickWeighted(DataRegistry registry, bool favorHealing)
        {
            var items = registry.Items;
            var total = 0f;
            for (var i = 0; i < items.Count; i++) total += Weight(items[i], favorHealing);
            var roll = Random.value * total;
            for (var i = 0; i < items.Count; i++)
            {
                roll -= Weight(items[i], favorHealing);
                if (roll <= 0f) return items[i];
            }
            return null;
        }

        private static float Weight(ItemData item, bool favorHealing) => item.Kind switch
        {
            ItemKind.Pills => favorHealing ? 5f : 3f,
            ItemKind.Bandage => favorHealing ? 4f : 2f,
            ItemKind.Throwable => favorHealing ? 0.7f : 1.3f,
            _ => 0f, // pilha de municao é fixa no mapa, nao cai de inimigo
        };
    }
}
