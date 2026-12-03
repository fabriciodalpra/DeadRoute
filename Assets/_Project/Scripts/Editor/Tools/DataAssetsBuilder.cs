using System;
using System.Collections.Generic;
using DeadRoute.Data;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Cria os ScriptableObjects iniciais em Assets/_Project/Data com os numeros do GDD.
    /// Idempotente: asset que ja existe NAO e sobrescrito (preserva ajustes de balanceamento);
    /// o registro e sempre refeito com todos os assets encontrados nas pastas.
    /// </summary>
    internal static class DataAssetsBuilder
    {
        private const string Root = "Assets/_Project/Data";
        private const string WeaponsFolder = Root + "/Weapons";
        private const string EnemiesFolder = Root + "/Enemies";
        private const string ItemsFolder = Root + "/Items";
        private const string DifficultyFolder = Root + "/Difficulty";
        private const string RegistryPath = Root + "/DataRegistry.asset";
        private const string PlayerRulesPath = Root + "/PlayerRules.asset";

        private static int _created;

        [MenuItem("Dead Route/4. Gerar dados iniciais (GDD)", priority = 4)]
        internal static void Build()
        {
            _created = 0;
            ProjectSetup.EnsureFolder(WeaponsFolder);
            ProjectSetup.EnsureFolder(EnemiesFolder);
            ProjectSetup.EnsureFolder(ItemsFolder);
            ProjectSetup.EnsureFolder(DifficultyFolder);

            var rules = GetOrCreate<PlayerData>(PlayerRulesPath, _ => { });
            BuildWeapons();
            BuildEnemies();
            BuildEnemyAbilities();
            BuildItems();
            BuildDifficulties();

            var director = GetOrCreate<DirectorData>(Root + "/Director.asset", _ => { });
            var registry = GetOrCreate<DataRegistry>(RegistryPath, _ => { });
            registry.EditorSetDirector(director);
            var difficulties = LoadAll<DifficultyData>(DifficultyFolder);
            difficulties.Sort((a, b) => a.Level.CompareTo(b.Level));
            var defaultDifficulty = difficulties.Find(d => d.Level == 1) ?? (difficulties.Count > 0 ? difficulties[0] : null);

            registry.EditorSetup(rules, defaultDifficulty, difficulties,
                SortedById(LoadAll<WeaponData>(WeaponsFolder), w => w.Id),
                SortedById(LoadAll<EnemyData>(EnemiesFolder), e => e.Id),
                SortedById(LoadAll<ItemData>(ItemsFolder), i => i.Id));
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Dead Route] Dados: {_created} asset(s) novo(s). Registro em {RegistryPath}.");
        }

        // ---------- Armas (GDD seção 3; uma por categoria no greybox) ----------

        private static void BuildWeapons()
        {
            Weapon("Pistol", w => w.EditorSetup(1, "Pistola", WeaponCategory.Pistol, InventorySlot.Secondary,
                dmg: 20, pel: 1, pen: 1, weak: 2f, push: 0, rate: 4f, rng: 25, spread: 2, auto: false,
                infinite: true, mag: 15, reserve: 0, reload: 1.2f));
            Weapon("Revolver", w => w.EditorSetup(2, "Revolver", WeaponCategory.HeavyPistol, InventorySlot.Secondary,
                dmg: 60, pel: 1, pen: 2, weak: 2f, push: 0.5f, rate: 1.5f, rng: 30, spread: 1, auto: false,
                infinite: false, mag: 6, reserve: 36, reload: 2.2f));
            Weapon("Smg", w => w.EditorSetup(3, "Submetralhadora", WeaponCategory.Smg, InventorySlot.Primary,
                dmg: 14, pel: 1, pen: 1, weak: 1.5f, push: 0, rate: 12f, rng: 20, spread: 6, auto: true,
                infinite: false, mag: 30, reserve: 240, reload: 1.8f));
            Weapon("Shotgun", w => w.EditorSetup(4, "Espingarda", WeaponCategory.Shotgun, InventorySlot.Primary,
                dmg: 15, pel: 8, pen: 1, weak: 1.25f, push: 2f, rate: 1.2f, rng: 10, spread: 14, auto: false,
                infinite: false, mag: 8, reserve: 40, reload: 3f));
            Weapon("AssaultRifle", w => w.EditorSetup(5, "Fuzil de assalto", WeaponCategory.AssaultRifle, InventorySlot.Primary,
                dmg: 28, pel: 1, pen: 1, weak: 1.75f, push: 0, rate: 8f, rng: 30, spread: 3, auto: true,
                infinite: false, mag: 30, reserve: 210, reload: 2f));
            Weapon("PrecisionRifle", w => w.EditorSetup(6, "Fuzil de precisao", WeaponCategory.PrecisionRifle, InventorySlot.Primary,
                dmg: 120, pel: 1, pen: 5, weak: 2.5f, push: 1f, rate: 0.8f, rng: 45, spread: 0.5f, auto: false,
                infinite: false, mag: 5, reserve: 30, reload: 2.8f));
            Weapon("Bat", w => w.EditorSetup(7, "Taco", WeaponCategory.Melee, InventorySlot.Melee,
                dmg: 40, pel: 1, pen: 3, weak: 1.5f, push: 1.5f, rate: 1.8f, rng: 2f, spread: 90, auto: true,
                infinite: true, mag: 1, reserve: 0, reload: 0, combo: 3, dur: 120));
        }

        // ---------- Inimigos (GDD seção 8; HP do GDD, demais valores iniciais para playtest) ----------

        private static void BuildEnemies()
        {
            Enemy("Walker", e => e.EditorSetup(1, "Andarilho", EnemyKind.Walker, false,
                hp: 50, speed: 0.9f, chase: 1.9f, detect: 12, dmg: 6, atkRange: 1.4f, atkInterval: 1.2f, drop: 0.03f));
            Enemy("Runner", e => e.EditorSetup(2, "Corredor", EnemyKind.Runner, false,
                hp: 40, speed: 1.6f, chase: 3.4f, detect: 16, dmg: 5, atkRange: 1.4f, atkInterval: 0.9f, drop: 0.03f));
            Enemy("Brute", e => e.EditorSetup(3, "Brutamontes", EnemyKind.Brute, true,
                hp: 600, speed: 1.6f, chase: 3.0f, detect: 20, dmg: 30, atkRange: 2.2f, atkInterval: 2.5f, drop: 1f));
            Enemy("Spitter", e => e.EditorSetup(4, "Cuspidor", EnemyKind.Spitter, true,
                hp: 150, speed: 1.4f, chase: 2.0f, detect: 20, dmg: 8, atkRange: 1.5f, atkInterval: 1.5f, drop: 1f));
            Enemy("Grabber", e => e.EditorSetup(5, "Agarrador", EnemyKind.Grabber, true,
                hp: 200, speed: 1.6f, chase: 3.0f, detect: 18, dmg: 10, atkRange: 1.5f, atkInterval: 1.5f, drop: 1f));
            Enemy("Screamer", e => e.EditorSetup(6, "Gritador", EnemyKind.Screamer, true,
                hp: 120, speed: 1.3f, chase: 2.3f, detect: 22, dmg: 0, atkRange: 1.5f, atkInterval: 2f, drop: 1f));
            Enemy("Executioner", e =>
            {
                e.EditorSetup(8, "Carrasco", EnemyKind.Executioner, true,
                    hp: 3000, speed: 1.1f, chase: 2.1f, detect: 35, dmg: 15, atkRange: 2.4f, atkInterval: 2f, drop: 1f);
                e.EditorSetBoss(true);
            });
            Enemy("Bloater", e => e.EditorSetup(7, "Inchado", EnemyKind.Bloater, true,
                hp: 80, speed: 0.9f, chase: 1.4f, detect: 10, dmg: 6, atkRange: 1.5f, atkInterval: 1.5f, drop: 1f));
            // Chorona: parada; ChaseSpeed é a corrida furiosa (mais rapida que o jogador, 4 m/s). Golpe derruba.
            Enemy("Weeper", e => e.EditorSetup(9, "Chorona", EnemyKind.Weeper, true,
                hp: 700, speed: 0f, chase: 6.5f, detect: 2, dmg: 12, atkRange: 1.6f, atkInterval: 0.6f, drop: 1f));
            Enemy("Pouncer", e => e.EditorSetup(10, "Saltador", EnemyKind.Pouncer, true,
                hp: 160, speed: 2f, chase: 3.6f, detect: 22, dmg: 6, atkRange: 1.4f, atkInterval: 1f, drop: 1f));
        }

        // Habilidades dos especiais (M2). Preenche só quando ainda nao foram ajustadas (alcance e recarga em zero),
        // entao assets antigos ganham os valores e ajustes feitos depois sao preservados.
        private static void BuildEnemyAbilities()
        {
            Ability("Brute", range: 12f, cooldown: 6f, windup: 0.9f, power: 30f, radius: 1.6f, duration: 0.9f, count: 0);
            Ability("Spitter", range: 14f, cooldown: 6f, windup: 0.6f, power: 8f, radius: 2.5f, duration: 6f, count: 0);
            Ability("Grabber", range: 9f, cooldown: 7f, windup: 0.6f, power: 10f, radius: 0f, duration: 0f, count: 0);
            Ability("Screamer", range: 18f, cooldown: 25f, windup: 1.8f, power: 0f, radius: 0f, duration: 0f, count: 12);
            Ability("Executioner", range: 3.6f, cooldown: 4.5f, windup: 1.1f, power: 35f, radius: 4f, duration: 0f, count: 0);
            Ability("Bloater", range: 15f, cooldown: 0f, windup: 0f, power: 25f, radius: 3.5f, duration: 5f, count: 0);
            // Chorona: raio de incomodo 8 m, grito de 1 s, golpe de 150 (derruba de vida cheia), rasga por 6 s.
            Ability("Weeper", range: 8f, cooldown: 0f, windup: 1f, power: 150f, radius: 0f, duration: 6f, count: 0);
            // Saltador: pulo de ate 12 m, agacha 0.8 s, 12 de dano por segundo preso, recarga 6 s.
            Ability("Pouncer", range: 12f, cooldown: 6f, windup: 0.8f, power: 12f, radius: 0f, duration: 0f, count: 0);

            // Segunda habilidade: entulho do Brutamontes (12-25 m) e vomito do Inchado (cone de 35°, 4.5 m, 12 s).
            Secondary("Brute", range: 25f, cooldown: 9f, windup: 1.2f, power: 20f, radius: 2.2f, duration: 0f, count: 0);
            Secondary("Bloater", range: 4.5f, cooldown: 14f, windup: 0.7f, power: 0f, radius: 35f, duration: 12f, count: 10);
        }

        private static void Secondary(string name, float range, float cooldown, float windup, float power, float radius, float duration, int count)
        {
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyData>($"{EnemiesFolder}/Enemy_{name}.asset");
            if (enemy == null || enemy.SecondaryRange > 0f) return;
            enemy.EditorSetupSecondary(range, cooldown, windup, power, radius, duration, count);
            EditorUtility.SetDirty(enemy);
        }

        private static void Ability(string name, float range, float cooldown, float windup, float power, float radius, float duration, int count)
        {
            var enemy = AssetDatabase.LoadAssetAtPath<EnemyData>($"{EnemiesFolder}/Enemy_{name}.asset");
            if (enemy == null || enemy.AbilityRange > 0f || enemy.AbilityCooldown > 0f) return;
            enemy.EditorSetupAbility(range, cooldown, windup, power, radius, duration, count);
            EditorUtility.SetDirty(enemy);
        }

        // ---------- Itens (GDD seções 3, 4 e 6) ----------

        private static void BuildItems()
        {
            Item("Pills", i => i.EditorSetupHeal(1, "Pilula", ItemKind.Pills, InventorySlot.Pills,
                use: 0.5f, move: true, onAlly: false, give: true, heal: 40, temporary: true, over: 0));
            Item("Bandage", i => i.EditorSetupHeal(2, "Atadura", ItemKind.Bandage, InventorySlot.Bandage,
                use: 4f, move: false, onAlly: true, give: false, heal: 60, temporary: false, over: 8f));
            Item("Molotov", i => i.EditorSetupThrowable(3, "Molotov", rangeM: 12, radius: 3.5f, dmg: 25, duration: 8, lure: false));
            Item("Grenade", i => i.EditorSetupThrowable(4, "Granada", rangeM: 14, radius: 5f, dmg: 150, duration: 0, lure: true));
            Item("NoiseBomb", i => i.EditorSetupThrowable(5, "Bomba de barulho", rangeM: 14, radius: 12f, dmg: 0, duration: 6, lure: true));
            Item("AmmoPile", i => i.EditorSetupAmmo(6, "Pilha de municao", refill: 1f));
        }

        // ---------- Dificuldades (GDD seção 1) ----------

        private static void BuildDifficulties()
        {
            Difficulty("0_Easy", d => d.EditorSetup("Facil", 0, dmgTaken: 0.5f, horde: 0.75f, specials: 0.75f, ff: false, ffMult: 0f));
            Difficulty("1_Normal", d => d.EditorSetup("Normal", 1, dmgTaken: 1f, horde: 1f, specials: 1f, ff: true, ffMult: 0.1f));
            Difficulty("2_Hard", d => d.EditorSetup("Dificil", 2, dmgTaken: 1.5f, horde: 1.25f, specials: 1.25f, ff: true, ffMult: 0.3f));
            Difficulty("3_Nightmare", d => d.EditorSetup("Pesadelo", 3, dmgTaken: 2.5f, horde: 1.5f, specials: 1.5f, ff: true, ffMult: 0.5f));
        }

        // ---------- Utilitarios ----------

        private static void Weapon(string name, Action<WeaponData> setup) => GetOrCreate($"{WeaponsFolder}/Weapon_{name}.asset", setup);
        private static void Enemy(string name, Action<EnemyData> setup) => GetOrCreate($"{EnemiesFolder}/Enemy_{name}.asset", setup);
        private static void Item(string name, Action<ItemData> setup) => GetOrCreate($"{ItemsFolder}/Item_{name}.asset", setup);
        private static void Difficulty(string name, Action<DifficultyData> setup) => GetOrCreate($"{DifficultyFolder}/Difficulty_{name}.asset", setup);

        private static T GetOrCreate<T>(string path, Action<T> setupWhenNew) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            setupWhenNew(asset);
            AssetDatabase.CreateAsset(asset, path);
            _created++;
            return asset;
        }

        private static List<T> LoadAll<T>(string folder) where T : ScriptableObject
        {
            var list = new List<T>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) list.Add(asset);
            }
            return list;
        }

        private static List<T> SortedById<T>(List<T> list, Func<T, byte> getId)
        {
            list.Sort((a, b) => getId(a).CompareTo(getId(b)));
            return list;
        }
    }
}
