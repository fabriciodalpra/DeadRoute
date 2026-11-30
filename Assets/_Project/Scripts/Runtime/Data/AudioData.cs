using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Numeros do audio: volume de cada canal, vozes, distancias, ducking e musica adaptativa.</summary>
    [CreateAssetMenu(menuName = "Dead Route/Audio", fileName = "Audio")]
    public class AudioData : ScriptableObject
    {
        [Header("Canais (multiplicam o volume de efeitos/musica das opcoes)")]
        [Range(0, 1)] [SerializeField] private float weaponsVolume = 0.75f;
        [Range(0, 1)] [SerializeField] private float zombiesVolume = 0.9f;
        [Range(0, 1)] [SerializeField] private float ambientVolume = 0.3f;
        [Range(0, 1)] [SerializeField] private float uiVolume = 0.5f;
        [Range(0, 1)] [SerializeField] private float voiceVolume = 0.9f;
        [Range(0, 1)] [SerializeField] private float musicVolume = 0.45f;

        [Header("Vozes 3D")]
        [Tooltip("Fontes de audio reaproveitadas para os efeitos (a mais antiga e roubada quando acabam).")]
        [Range(4, 48)] [SerializeField] private int voices = 24;
        [Min(0.5f)] [SerializeField] private float minDistance = 4f;
        [Min(1f)] [SerializeField] private float maxDistance = 40f;
        [Tooltip("Altura do ouvinte sobre o personagem (a camera fica longe demais).")]
        [Min(0)] [SerializeField] private float listenerHeight = 1.6f;
        [Tooltip("Variacao aleatoria de tom para nao soar repetido.")]
        [Range(0, 0.3f)] [SerializeField] private float pitchVariation = 0.06f;
        [Tooltip("Intervalo minimo entre sons iguais de zumbi (horda morrendo nao vira ruido).")]
        [Min(0)] [SerializeField] private float zombieRepeatSeconds = 0.05f;

        [Header("Ducking (explosao, horda chegando)")]
        [Range(0, 1)] [SerializeField] private float duckAmount = 0.45f;
        [Min(0)] [SerializeField] private float duckSeconds = 1.5f;

        [Header("Gemidos de zumbis por perto")]
        [Min(0.1f)] [SerializeField] private float groanInterval = 0.7f;
        [Range(0, 1)] [SerializeField] private float groanChance = 0.5f;
        [Min(1)] [SerializeField] private float groanRange = 16f;

        [Header("Musica adaptativa (calma, tensao, acao, chefe)")]
        [Tooltip("Raio em volta do jogador local para contar zumbis vivos.")]
        [Min(1)] [SerializeField] private float intensityRadius = 18f;
        [Min(1)] [SerializeField] private int tensionZombies = 3;
        [Min(1)] [SerializeField] private int actionZombies = 9;
        [Tooltip("Segundos de musica de acao depois do aviso de horda.")]
        [Min(0)] [SerializeField] private float hordeBoostSeconds = 25f;
        [Tooltip("Velocidade da troca de camadas (volume por segundo).")]
        [Min(0.05f)] [SerializeField] private float layerFadeSpeed = 0.4f;

        public float WeaponsVolume => weaponsVolume;
        public float ZombiesVolume => zombiesVolume;
        public float AmbientVolume => ambientVolume;
        public float UiVolume => uiVolume;
        public float VoiceVolume => voiceVolume;
        public float MusicVolume => musicVolume;
        public int Voices => voices;
        public float MinDistance => minDistance;
        public float MaxDistance => maxDistance;
        public float ListenerHeight => listenerHeight;
        public float PitchVariation => pitchVariation;
        public float ZombieRepeatSeconds => zombieRepeatSeconds;
        public float DuckAmount => duckAmount;
        public float DuckSeconds => duckSeconds;
        public float GroanInterval => groanInterval;
        public float GroanChance => groanChance;
        public float GroanRange => groanRange;
        public float IntensityRadius => intensityRadius;
        public int TensionZombies => tensionZombies;
        public int ActionZombies => actionZombies;
        public float HordeBoostSeconds => hordeBoostSeconds;
        public float LayerFadeSpeed => layerFadeSpeed;
    }
}
