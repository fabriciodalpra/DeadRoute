using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Numeros do diretor de IA (GDD seção 10). A dificuldade multiplica tamanho de horda e frequencia de especiais.</summary>
    [CreateAssetMenu(menuName = "Dead Route/Diretor", fileName = "Director")]
    public class DirectorData : ScriptableObject
    {
        [Header("Ciclo")]
        [Min(0)] [SerializeField] private float relaxMinSeconds = 30f;
        [Min(0)] [SerializeField] private float relaxMaxSeconds = 45f;
        [Tooltip("Tensao sobe ate o pico; se demorar mais que isto, o pico vem mesmo assim.")]
        [Min(1)] [SerializeField] private float buildUpMaxSeconds = 90f;
        [Tooltip("Intensidade (0-100) do jogador mais estressado que dispara o pico.")]
        [Range(1, 100)] [SerializeField] private float peakIntensity = 70f;
        [Tooltip("Duracao do pico antes da calmaria.")]
        [Min(1)] [SerializeField] private float peakSeconds = 20f;
        [Tooltip("Intensidade abaixo da qual a calmaria pode acabar.")]
        [Range(0, 100)] [SerializeField] private float relaxExitIntensity = 25f;

        [Header("Intensidade")]
        [Tooltip("Intensidade por ponto de vida perdido.")]
        [Min(0)] [SerializeField] private float intensityPerDamage = 1f;
        [Min(0)] [SerializeField] private float intensityWhenDowned = 40f;
        [Tooltip("Intensidade por segundo por zumbi a menos de 5 m.")]
        [Min(0)] [SerializeField] private float intensityPerNearZombie = 2f;
        [Min(0)] [SerializeField] private float intensityDecayPerSecond = 5f;
        [Tooltip("Segundos sem estresse ate a intensidade comecar a cair.")]
        [Min(0)] [SerializeField] private float intensityDecayDelay = 3f;

        [Header("Spawns")]
        [Min(0.5f)] [SerializeField] private float trickleInterval = 3.5f;
        [Min(1)] [SerializeField] private int trickleBatch = 2;
        [Tooltip("Comuns vivos na construcao de tensao (por jogador).")]
        [Min(1)] [SerializeField] private int commonsPerPlayer = 7;
        [Tooltip("Tamanho base da horda do pico (Normal); a dificuldade multiplica.")]
        [Min(1)] [SerializeField] private int peakMobSize = 16;
        [Range(0, 1)] [SerializeField] private float runnerChance = 0.2f;
        [Min(1)] [SerializeField] private float spawnMinDistance = 16f;
        [Min(2)] [SerializeField] private float spawnMaxDistance = 28f;

        [Header("Especiais")]
        [Min(1)] [SerializeField] private float specialIntervalMin = 25f;
        [Min(1)] [SerializeField] private float specialIntervalMax = 45f;
        [Min(0)] [SerializeField] private int maxSpecialsAlive = 2;

        [Header("Loot")]
        [Tooltip("Pontos de loot sao preenchidos quando um jogador chega a esta distancia.")]
        [Min(1)] [SerializeField] private float lootActivationRadius = 25f;
        [Tooltip("Vida media do grupo abaixo da qual o loot privilegia cura.")]
        [Range(0, 100)] [SerializeField] private float lowHealthThreshold = 55f;

        public float RelaxMinSeconds => relaxMinSeconds;
        public float RelaxMaxSeconds => relaxMaxSeconds;
        public float BuildUpMaxSeconds => buildUpMaxSeconds;
        public float PeakIntensity => peakIntensity;
        public float PeakSeconds => peakSeconds;
        public float RelaxExitIntensity => relaxExitIntensity;
        public float IntensityPerDamage => intensityPerDamage;
        public float IntensityWhenDowned => intensityWhenDowned;
        public float IntensityPerNearZombie => intensityPerNearZombie;
        public float IntensityDecayPerSecond => intensityDecayPerSecond;
        public float IntensityDecayDelay => intensityDecayDelay;
        public float TrickleInterval => trickleInterval;
        public int TrickleBatch => trickleBatch;
        public int CommonsPerPlayer => commonsPerPlayer;
        public int PeakMobSize => peakMobSize;
        public float RunnerChance => runnerChance;
        public float SpawnMinDistance => spawnMinDistance;
        public float SpawnMaxDistance => spawnMaxDistance;
        public float SpecialIntervalMin => specialIntervalMin;
        public float SpecialIntervalMax => specialIntervalMax;
        public int MaxSpecialsAlive => maxSpecialsAlive;
        public float LootActivationRadius => lootActivationRadius;
        public float LowHealthThreshold => lowHealthThreshold;
    }
}
