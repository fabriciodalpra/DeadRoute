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
        [Tooltip("Quantos de cada item (pilula, atadura, arremessavel do mesmo tipo) o jogador carrega.")]
        [Range(1, 9)] [SerializeField] private int maxPerItem = 3;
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
        [Tooltip("Id da arma corpo a corpo inicial (0 = nenhuma).")]
        [SerializeField] private byte startingMeleeWeaponId = 7;

        [Header("Armario de resgate")]
        [Tooltip("Segundos depois da morte ate o jogador aparecer trancado num armario.")]
        [Min(0)] [SerializeField] private float rescueDelaySeconds = 8f;
        [Tooltip("Vida ao sair do armario.")]
        [Min(1)] [SerializeField] private float rescueHealth = 50f;
        [Tooltip("Segundos segurando Interagir para abrir o armario.")]
        [Min(0.1f)] [SerializeField] private float rescueOpenSeconds = 1.5f;
        [Tooltip("O armario escolhido fica pelo menos a esta distancia dos vivos (mais a frente, fora da briga).")]
        [Min(0)] [SerializeField] private float rescueMinDistance = 12f;

        [Header("Empurrao (qualquer arma)")]
        [Min(0.5f)] [SerializeField] private float shoveRange = 2f;
        [Tooltip("Abertura do cone na frente do jogador, em graus.")]
        [Range(10, 360)] [SerializeField] private float shoveAngle = 110f;
        [Tooltip("Distancia que o zumbi e empurrado, em metros.")]
        [Min(0)] [SerializeField] private float shoveKnockback = 1.8f;
        [Min(0)] [SerializeField] private float shoveStaggerSeconds = 0.7f;
        [Min(0)] [SerializeField] private float shoveDamage = 5f;
        [Min(0.1f)] [SerializeField] private float shoveCooldown = 0.8f;
        [Tooltip("Atordoamento quando uma bala tem empurrao (espingarda).")]
        [Min(0)] [SerializeField] private float weaponStaggerSeconds = 0.35f;

        [Header("Movimento")]
        [Min(0)] [SerializeField] private float rollCooldown = 3f;

        [Header("Mira assistida (opcao do jogador; só com o analogico de mira)")]
        [Tooltip("Meia abertura do cone em graus: zumbis dentro dele puxam a mira.")]
        [Range(0, 60)] [SerializeField] private float aimAssistAngle = 30f;
        [Min(0)] [SerializeField] private float aimAssistRange = 18f;

        public float MaxHealth => maxHealth;
        public float TemporaryDecayPerSecond => temporaryDecayPerSecond;
        public float DownedDamageCapacity => downedDamageCapacity;
        public float BleedOutSeconds => bleedOutSeconds;
        public float ReviveSeconds => reviveSeconds;
        public float ReviveRange => reviveRange;
        public int MaxPerItem => maxPerItem;
        public float ReviveTemporaryHealth => reviveTemporaryHealth;
        public float ReviveInterruptDamage => reviveInterruptDamage;
        public int DownsBeforeDeath => downsBeforeDeath;
        public float RollCooldown => rollCooldown;
        public float AimAssistAngle => aimAssistAngle;
        public float AimAssistRange => aimAssistRange;
        public float RescueDelaySeconds => rescueDelaySeconds;
        public float RescueHealth => rescueHealth;
        public float RescueOpenSeconds => rescueOpenSeconds;
        public float RescueMinDistance => rescueMinDistance;
        public float ShoveRange => shoveRange;
        public float ShoveAngle => shoveAngle;
        public float ShoveKnockback => shoveKnockback;
        public float ShoveStaggerSeconds => shoveStaggerSeconds;
        public float ShoveDamage => shoveDamage;
        public float ShoveCooldown => shoveCooldown;
        public float WeaponStaggerSeconds => weaponStaggerSeconds;
        public byte StartingSecondaryWeaponId => startingSecondaryWeaponId;
        public byte StartingPrimaryWeaponId => startingPrimaryWeaponId;
        public byte StartingMeleeWeaponId => startingMeleeWeaponId;
    }
}
