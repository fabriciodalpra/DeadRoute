using DeadRoute.Data;
using Unity.Netcode;
using UnityEngine;

namespace DeadRoute.Core
{
    /// <summary>
    /// Ponto unico de acesso aos dados da partida (registro, dificuldade atual, numero de jogadores).
    /// Um por cena de fase. A escolha de dificuldade pelo lobby entra no M3; ate la usa a padrao do registro.
    /// </summary>
    public class GameRules : MonoBehaviour
    {
        [SerializeField] private DataRegistry registry;
        [Tooltip("Prefab de item largado no chao (drops de especiais e do diretor).")]
        [SerializeField] private GameObject dropPrefab;

        public static GameRules Instance { get; private set; }

        public DataRegistry Registry => registry;
        public PlayerData PlayerRules => registry != null ? registry.PlayerRules : null;
        public DifficultyData Difficulty { get; private set; }

        /// <summary>Jogadores conectados (valido no host); minimo 1.</summary>
        public int PlayerCount
        {
            get
            {
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return 1;
                return Mathf.Max(1, nm.ConnectedClientsIds.Count);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Dead Route] Mais de um GameRules na cena; ignorando o novo.");
                Destroy(this);
                return;
            }

            Instance = this;
            // Vive na cena Boot e atravessa as fases (registro e dificuldade sao da partida inteira).
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            if (registry == null)
            {
                Debug.LogError("[Dead Route] GameRules sem DataRegistry. Rode Dead Route > 4 e Dead Route > 3.");
                return;
            }

            Difficulty = registry.DefaultDifficulty;
            Interaction.LootDrop.DropPrefab = dropPrefab;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SetDifficulty(DifficultyData difficulty)
        {
            if (difficulty != null) Difficulty = difficulty;
        }
    }
}
