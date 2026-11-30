using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadRoute.Core
{
    /// <summary>
    /// Opcoes do jogador salvas no aparelho (PlayerPrefs): qualidade grafica (Baixo/Medio/Alto ou automatico pelo
    /// aparelho), volumes e mira assistida. Vive na cena Boot. Troca o asset do URP em runtime (TECH.md: perfis
    /// escolhidos pelo aparelho e ajustaveis nas opcoes).
    /// </summary>
    public class GameSettings : MonoBehaviour
    {
        public const int Auto = -1;
        public static readonly string[] TierNames = { "Baixo", "Médio", "Alto" };

        private const string KeyQuality = "dr.quality";
        private const string KeyMusic = "dr.music";
        private const string KeySfx = "dr.sfx";
        private const string KeyAimAssist = "dr.aimassist";

        [Tooltip("Assets do URP por perfil, na ordem Baixo, Medio, Alto.")]
        [SerializeField] private RenderPipelineAsset[] tiers = new RenderPipelineAsset[3];
        [Tooltip("Limite do Mesh LOD por perfil (maior = troca para malha simples mais cedo). Baixo, Medio, Alto.")]
        [SerializeField] private float[] meshLodThresholds = { 10f, 6f, 3f };

        public static GameSettings Instance { get; private set; }

        /// <summary>Perfil escolhido (-1 = automatico).</summary>
        public int QualityChoice { get; private set; } = Auto;
        /// <summary>Perfil em uso (0-2).</summary>
        public int ActiveTier { get; private set; } = 1;
        public float MusicVolume { get; private set; } = 0.8f;
        public float SfxVolume { get; private set; } = 1f;
        public bool AimAssist { get; private set; } = true;

        public event Action Changed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            Load();
            Apply();
        }

        private void Load()
        {
            QualityChoice = PlayerPrefs.GetInt(KeyQuality, Auto);
            MusicVolume = PlayerPrefs.GetFloat(KeyMusic, 0.8f);
            SfxVolume = PlayerPrefs.GetFloat(KeySfx, 1f);
            AimAssist = PlayerPrefs.GetInt(KeyAimAssist, 1) == 1;
        }

        private void Save()
        {
            PlayerPrefs.SetInt(KeyQuality, QualityChoice);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetInt(KeyAimAssist, AimAssist ? 1 : 0);
            PlayerPrefs.Save();
        }

        public void SetQuality(int choice)
        {
            QualityChoice = Mathf.Clamp(choice, Auto, tiers.Length - 1);
            Apply();
        }

        public void SetMusicVolume(float value) { MusicVolume = Mathf.Clamp01(value); Apply(); }
        public void SetSfxVolume(float value) { SfxVolume = Mathf.Clamp01(value); Apply(); }
        public void SetAimAssist(bool value) { AimAssist = value; Apply(); }

        private void Apply()
        {
            ActiveTier = QualityChoice == Auto ? DetectTier() : QualityChoice;
            var asset = ActiveTier >= 0 && ActiveTier < tiers.Length ? tiers[ActiveTier] : null;
            if (asset != null) QualitySettings.renderPipeline = asset;
            if (ActiveTier >= 0 && ActiveTier < meshLodThresholds.Length) QualitySettings.meshLodThreshold = meshLodThresholds[ActiveTier];

            // Celular: 30 fps travados (meta); 60 opcional só no perfil Alto. Desktop/editor sem limite.
            if (Application.isMobilePlatform) Application.targetFrameRate = ActiveTier == 2 ? 60 : 30;

            Save();
            Changed?.Invoke();
        }

        /// <summary>Escolha automatica pelo aparelho (memoria, nucleos, memoria de video).</summary>
        public static int DetectTier()
        {
            if (!Application.isMobilePlatform) return 2;
            var memory = SystemInfo.systemMemorySize;
            var cores = SystemInfo.processorCount;
            var video = SystemInfo.graphicsMemorySize;
            if (memory < 3500 || cores < 6) return 0;
            if (memory >= 7000 && video >= 2000 && cores >= 8) return 2;
            return 1;
        }

        public static string TierLabel(int tier) => tier >= 0 && tier < TierNames.Length ? TierNames[tier] : "Automático";
    }
}
