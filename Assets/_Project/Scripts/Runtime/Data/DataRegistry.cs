using System.Collections.Generic;
using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>
    /// Lista central de dados do jogo. A rede manda só ids (byte); o registro traduz id -> asset.
    /// Um unico asset em Assets/_Project/Data/DataRegistry.asset, referenciado pelos gerenciadores de cena.
    /// </summary>
    [CreateAssetMenu(menuName = "Dead Route/Registro de dados", fileName = "DataRegistry")]
    public class DataRegistry : ScriptableObject
    {
        [SerializeField] private PlayerData playerRules;
        [SerializeField] private DifficultyData defaultDifficulty;
        [SerializeField] private DirectorData director;
        [SerializeField] private List<DifficultyData> difficulties = new();
        [SerializeField] private List<WeaponData> weapons = new();
        [SerializeField] private List<EnemyData> enemies = new();
        [SerializeField] private List<ItemData> items = new();

        private Dictionary<byte, WeaponData> _weaponsById;
        private Dictionary<byte, EnemyData> _enemiesById;
        private Dictionary<byte, ItemData> _itemsById;

        public PlayerData PlayerRules => playerRules;
        public DifficultyData DefaultDifficulty => defaultDifficulty;
        public DirectorData Director => director;
        public IReadOnlyList<DifficultyData> Difficulties => difficulties;
        public IReadOnlyList<WeaponData> Weapons => weapons;
        public IReadOnlyList<EnemyData> Enemies => enemies;
        public IReadOnlyList<ItemData> Items => items;

        public bool TryGetWeapon(byte id, out WeaponData data) => Lookup(ref _weaponsById, weapons, w => w.Id).TryGetValue(id, out data);
        public bool TryGetEnemy(byte id, out EnemyData data) => Lookup(ref _enemiesById, enemies, e => e.Id).TryGetValue(id, out data);
        public bool TryGetItem(byte id, out ItemData data) => Lookup(ref _itemsById, items, i => i.Id).TryGetValue(id, out data);

        private static Dictionary<byte, T> Lookup<T>(ref Dictionary<byte, T> cache, List<T> list, System.Func<T, byte> getId)
            where T : Object
        {
            if (cache != null) return cache;
            cache = new Dictionary<byte, T>(list.Count);
            foreach (var entry in list)
            {
                if (entry == null) continue;
                var id = getId(entry);
                if (!cache.TryAdd(id, entry))
                {
                    Debug.LogError($"[Dead Route] Id {id} repetido em {typeof(T).Name}: {entry.name} e {cache[id].name}.");
                }
            }
            return cache;
        }

        private void OnValidate()
        {
            // Lista mudou no Inspector: refaz os indices na proxima consulta.
            _weaponsById = null;
            _enemiesById = null;
            _itemsById = null;
        }

#if UNITY_EDITOR
        public void EditorSetDirector(DirectorData data) => director = data;

        public void EditorSetup(PlayerData rules, DifficultyData defaultDiff, List<DifficultyData> diffs,
            List<WeaponData> weaponList, List<EnemyData> enemyList, List<ItemData> itemList)
        {
            playerRules = rules; defaultDifficulty = defaultDiff; difficulties = diffs;
            weapons = weaponList; enemies = enemyList; items = itemList;
            OnValidate();
        }
#endif
    }
}
