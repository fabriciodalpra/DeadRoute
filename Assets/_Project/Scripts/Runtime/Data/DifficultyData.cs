using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Uma dificuldade (GDD seção 1) e a escala por numero de jogadores.</summary>
    [CreateAssetMenu(menuName = "Dead Route/Dificuldade", fileName = "Difficulty_")]
    public class DifficultyData : ScriptableObject
    {
        public const int MaxPlayers = 4;

        [SerializeField] private string displayName = "Normal";
        [Tooltip("Ordem no menu (0 = Facil).")]
        [SerializeField] private byte level = 1;

        [Header("Multiplicadores")]
        [Min(0)] [SerializeField] private float damageTakenMultiplier = 1f;
        [Min(0)] [SerializeField] private float hordeSizeMultiplier = 1f;
        [Min(0)] [SerializeField] private float specialFrequencyMultiplier = 1f;

        [Header("Fogo amigo")]
        [SerializeField] private bool friendlyFire = true;
        [Tooltip("Fração do dano da arma aplicada em aliados.")]
        [Range(0, 1)] [SerializeField] private float friendlyFireMultiplier = 0.1f;

        [Header("Escala por jogadores (indice 0 = 1 jogador ... 3 = 4 jogadores)")]
        [SerializeField] private float[] enemyHealthByPlayers = { 1f, 1f, 1.2f, 1.4f };
        [SerializeField] private float[] bossHealthByPlayers = { 1f, 1f, 1.5f, 2f };

        public string DisplayName => displayName;
        public byte Level => level;
        public float DamageTakenMultiplier => damageTakenMultiplier;
        public float HordeSizeMultiplier => hordeSizeMultiplier;
        public float SpecialFrequencyMultiplier => specialFrequencyMultiplier;
        public bool FriendlyFire => friendlyFire;
        public float FriendlyFireMultiplier => friendlyFire ? friendlyFireMultiplier : 0f;

        public float EnemyHealthMultiplier(int players) => Pick(enemyHealthByPlayers, players);
        public float BossHealthMultiplier(int players) => Pick(bossHealthByPlayers, players);

        private static float Pick(float[] table, int players)
        {
            if (table == null || table.Length == 0) return 1f;
            var index = Mathf.Clamp(players, 1, table.Length) - 1;
            return table[index];
        }

#if UNITY_EDITOR
        public void EditorSetup(string name, byte lvl, float dmgTaken, float horde, float specials, bool ff, float ffMult)
        {
            displayName = name; level = lvl;
            damageTakenMultiplier = dmgTaken; hordeSizeMultiplier = horde; specialFrequencyMultiplier = specials;
            friendlyFire = ff; friendlyFireMultiplier = ffMult;
        }
#endif
    }
}
