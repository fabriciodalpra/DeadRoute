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
        private const string KeyCompanion = "dr.companion";
        private const string KeyLearnedTier = "dr.learnedTier";

        [Header("Ajuste automatico (só no modo Automatico)")]
        [Tooltip("Tempo medio de GPU por quadro acima do qual o perfil desce um nivel (30 fps = 33 ms).")]
        [SerializeField] private float gpuBudgetMs = 30f;
        [Tooltip("Segundos seguidos acima do limite antes de descer.")]
        [SerializeField] private float downgradeAfterSeconds = 6f;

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
        /// <summary>Jogando sozinho, o host ganha um bot ajudante (obstaculos de 2 jogadores, cobertura).</summary>
        public bool Companion { get; private set; } = true;

        public event Action Changed;

        // Perfil forcado por argumento de teste: nao grava nas opcoes do jogador.
        private bool _forcedByArgument;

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
            // Build de desenvolvimento no celular: o console de erros do Unity cobre a tela (avisos de rede). Desliga.
            if (Application.isMobilePlatform) Debug.developerConsoleEnabled = false;
            // Teste: -dr-quality 0|1|2 forca o perfil (Baixo/Medio/Alto) sem mexer nas opcoes salvas.
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-dr-quality" && int.TryParse(args[i + 1], out var forced))
                {
                    QualityChoice = Mathf.Clamp(forced, Auto, tiers.Length - 1);
                    _forcedByArgument = true;
                }
            }
            Apply();
            LockBrightness();
            // Linhas pintadas no chao (vagas, faixas) tremiam com a camera inclinada: filtro anisotropico leve em tudo.
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(2, 4);
            Debug.Log($"[Dead Route] Qualidade: {TierLabel(ActiveTier)} (escolha {TierLabel(QualityChoice)}), " +
                      $"memoria {SystemInfo.systemMemorySize} MB, nucleos {SystemInfo.processorCount}, GPU {SystemInfo.graphicsDeviceName}, tela {Screen.width}x{Screen.height}");
        }

        private void Load()
        {
            QualityChoice = PlayerPrefs.GetInt(KeyQuality, Auto);
            MusicVolume = PlayerPrefs.GetFloat(KeyMusic, 0.8f);
            SfxVolume = PlayerPrefs.GetFloat(KeySfx, 1f);
            AimAssist = PlayerPrefs.GetInt(KeyAimAssist, 1) == 1;
            Companion = PlayerPrefs.GetInt(KeyCompanion, 1) == 1;
        }

        private void Save()
        {
            if (_forcedByArgument) return;
            PlayerPrefs.SetInt(KeyQuality, QualityChoice);
            PlayerPrefs.SetFloat(KeyMusic, MusicVolume);
            PlayerPrefs.SetFloat(KeySfx, SfxVolume);
            PlayerPrefs.SetInt(KeyAimAssist, AimAssist ? 1 : 0);
            PlayerPrefs.SetInt(KeyCompanion, Companion ? 1 : 0);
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
        public void SetCompanion(bool value) { Companion = value; Apply(); }

        private void Apply()
        {
            ActiveTier = QualityChoice == Auto ? Mathf.Min(DetectTier(), PlayerPrefs.GetInt(KeyLearnedTier, 2)) : QualityChoice;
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
            // Medido no Moto G8 Plus (4 GB, Adreno 610): Medio = 21-29 fps, Baixo = 30 fps. 4 GB hoje é aparelho de entrada.
            if (memory < 5000 || cores < 6) return 0;
            if (memory >= 7500 && video >= 2000 && cores >= 8) return 2;
            return 1;
        }

        /// <summary>
        /// Celular: fixa o brilho da janela do jogo (o brilho automatico do Android para de escurecer a tela quando
        /// a mao cobre o sensor de luz). Usa o brilho que o aparelho tinha ao abrir, com um minimo.
        /// </summary>
        private static float _lockedBrightness = -1f;

        private static void LockBrightness()
        {
            if (!Application.isMobilePlatform) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                if (_lockedBrightness < 0f)
                {
                    // Brilho do sistema (0-255) na hora de abrir o jogo.
                    using var settings = new AndroidJavaClass("android.provider.Settings$System");
                    var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                    var system = settings.CallStatic<int>("getInt", resolver, "screen_brightness", 200);
                    _lockedBrightness = Mathf.Clamp(system / 255f, 0.55f, 1f);
                }
                var value = _lockedBrightness;
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    var window = activity.Call<AndroidJavaObject>("getWindow");
                    var attributes = window.Call<AndroidJavaObject>("getAttributes");
                    attributes.Set("screenBrightness", value);
                    window.Call("setAttributes", attributes);
                }));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Dead Route] Nao deu para fixar o brilho: " + e.Message);
            }
#else
            Screen.brightness = Mathf.Clamp(Screen.brightness > 0f ? Screen.brightness : 0.8f, 0.55f, 1f);
#endif
        }

        // Voltando ao jogo (notificacao, outro app): fixa de novo.
        private void OnApplicationFocus(bool focus)
        {
            if (focus) LockBrightness();
        }

        // ---------- Ajuste automatico pela GPU ----------

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private float _overBudgetSince = -1f;
        private double _gpuWindow;
        private int _gpuFrames;
        private float _windowEnds;

        private void Update()
        {
            if (QualityChoice != Auto || ActiveTier <= 0) return;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timings) == 0 || _timings[0].gpuFrameTime <= 0) return;
            _gpuWindow += _timings[0].gpuFrameTime;
            _gpuFrames++;
            if (Time.unscaledTime < _windowEnds) return;
            _windowEnds = Time.unscaledTime + 1f;
            var average = _gpuWindow / Mathf.Max(1, _gpuFrames);
            _gpuWindow = 0;
            _gpuFrames = 0;

            if (average <= gpuBudgetMs)
            {
                _overBudgetSince = -1f;
                return;
            }
            if (_overBudgetSince < 0f) _overBudgetSince = Time.unscaledTime;
            if (Time.unscaledTime - _overBudgetSince < downgradeAfterSeconds) return;

            // GPU nao da conta: desce um perfil e lembra para as proximas vezes.
            _overBudgetSince = -1f;
            PlayerPrefs.SetInt(KeyLearnedTier, ActiveTier - 1);
            Debug.Log($"[Dead Route] Qualidade: GPU {average:0.0} ms por quadro; descendo para {TierLabel(ActiveTier - 1)}.");
            Apply();
        }

        public static string TierLabel(int tier) => tier >= 0 && tier < TierNames.Length ? TierNames[tier] : "Automático";
    }
}
