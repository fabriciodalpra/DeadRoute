using UnityEngine;

namespace DeadRoute.Data
{
    /// <summary>Regras do jogador: vida, caido e reviver (GDD seções 2 e 5).</summary>
    [CreateAssetMenu(menuName = "Dead Route/Jogador", fileName = "PlayerRules")]
    public class PlayerData : ScriptableObject
    {
        [Header("Vida")]
        [Min(1)] [SerializeField] private float maxHealth = 100f;
        [Tooltip("HP por segundo que a vida temporaria (pilula, reviver) perde.")]
        [Min(0)] [SerializeField] private float temporaryDecayPerSecond = 1f;

        [Header("Caido e reviver")]
        [Tooltip("Segundos de sangramento antes de morrer quando caido.")]
        [Min(1)] [SerializeField] private float bleedOutSeconds = 30f;
        [Tooltip("Segundos segurando Interagir para reviver.")]
        [Min(0.5f)] [SerializeField] private float reviveSeconds = 4f;
        [Tooltip("Distancia maxima para reviver um aliado.")]
        [Min(0.5f)] [SerializeField] private float reviveRange = 1.8f;
        [Tooltip("HP temporario ao ser revivido.")]
        [Min(1)] [SerializeField] private float reviveTemporaryHealth = 30f;
        [Tooltip("Dano que um jogador caido aguenta: cada ponto de dano corta BleedOutSeconds / este valor segundos.")]
        [Min(1)] [SerializeField] private float downedDamageCapacity = 100f;
        [Tooltip("Dano unico que interrompe o reviver.")]
        [Min(0)] [SerializeField] private float reviveInterruptDamage = 15f;
        [Tooltip("Quedas permitidas antes da proxima ser morte (2 = a 3a queda mata).")]
        [Min(0)] [SerializeField] private int downsBeforeDeath = 2;

        [Header("Armas iniciais (provisorio ate a mesa da safe room)")]
        [Tooltip("Id da arma secundaria inicial (pistola).")]
        [SerializeField] private byte startingSecondaryWeaponId = 1;
        [Tooltip("Id da arma primaria inicial (0 = nenhuma).")]
        [SerializeField] private byte startingPrimaryWeaponId = 3;

        [Header("Movimento")]
        [Min(0)] [SerializeField] private float rollCooldown = 3f;

        public float MaxHealth => maxHealth;
        public float TemporaryDecayPerSecond => temporaryDecayPerSecond;
        public float DownedDamageCapacity => downedDamageCapacity;
        public float BleedOutSeconds => bleedOutSeconds;
        public float ReviveSeconds => reviveSeconds;
        public float ReviveRange => reviveRange;
        public float ReviveTemporaryHealth => reviveTemporaryHealth;
        public float ReviveInterruptDamage => reviveInterruptDamage;
        public int DownsBeforeDeath => downsBeforeDeath;
        public float RollCooldown => rollCooldown;
        public byte StartingSecondaryWeaponId => startingSecondaryWeaponId;
        public byte StartingPrimaryWeaponId => startingPrimaryWeaponId;
    }
}
